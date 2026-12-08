/***************************************************************************
 *
 *                   The Angel Island Music System (AIMS)
 *
 *   Angel Island UO Shards  : March 25, 2004
 *   portions copyright      : (C) 2004-2026 Tomasello Software LLC.
 *   email                   : luke@tomasello.com
 *
 ***************************************************************************/

/***************************************************************************
 *
 *   This program is free software; you can redistribute it and/or modify
 *   it under the terms of the GNU General Public License as published by
 *   the Free Software Foundation; either version 2 of the License, or
 *   (at your option) any later version.
 *
 ***************************************************************************/

/* Scripts\Engines\Music\CoreMusicPlayer.cs
 * Changelog
 *  12/7/26, Adam (local-sound regions)
 *      MusicAudience.Resolve: a source -- a music box OR a performer -- standing in a LocalSound region
 *      (via AimsHost.IsLocalSound) plays to its listener alone, so composition books and rolled sheet music
 *      go private there too, not just boxes. Region wins over a public box; the listener is the performer.
 *      SendWords gains a Mobile overload for a performer source.
 *  11/22/26, Adam (listening in)
 *      MusicAudience: who hears a source that plays to its listener alone (the listener, and whoever the host says
 *      overhears them: AimsHost.Overhears), for its notes (PlaySound) and its words (RazorInstrument, MusicBox).
 *  11/19/26, Adam (public music boxes; music box range)
 *      IMusicAudience: a source (a music box) that plays to its listener alone is heard by no one else (PlaySound).
 *      IMusicAudience.Range: a source that carries less far than usual (a music box's Range) is heard only that far.
 *  11/5/26, Adam (2026 modernization, 10/24/26 to 11/5/26)
 *      PlayNote and PlaySound play on a session (a player's MusicContext, or a music device's own) and take the
 *      instrument type; PlaySound no longer creates a context (and its items) for a missing mobile. Sound and packet
 *      costs are reported to MusicEngineMetrics. Same sounds, same recipients.
 *      Portable AIMS: logging, the stable hash, Shuffle, LocalTimer and the Data folder go through AimsLog and AimsUtil
 *      (Host\), so this folder drops into other RunUO servers.
 *      AimsHost: the music filter. Angel Island only (#if ANGEL_ISLAND): the award instruments.
 *  2/26/22, Adam
 *      Add support for volume
 *      Move PlaySound here from Mobile
 *  2/23/22, Adam (int.TryParse)
 *      Replace int.Parse with int.TryParse
 *  2/7/22, Adam
 *      Check for illegal sound ids
 *  2/4/22, Adam
 *      Add meta-note for sound effects
 *          +NNN
 *      remove 'pick instrument' logic
 *  1/21/22, Adam (GetInstrumentType)
 *      Add provisions for RazorInstrument
 *  1/2/21, Adam (PlayNote)
 *      PlayNote now accepts BaseInstrument and checkMusicianship as configuration parameters.
 *  12/13/21, Adam (Music System)
 *      Map Award instruments to the appropriate sounds. 
 *  12/10/21, Adam (Music System)
 *      Move the 'play music' system from PlayerMobile down to Mobile. 
 *      We therefore replaces most all instances of PlayerMobile with Mobile.
 *      This was done so that NPC can eventually 'play music'.
 *	3/22/08, Adam
 *		Have exception handler in PlayNote() log the exception.
 *	12/05/06, Pix
 *		Added null sanity checks, array bounds checking, and a try/catch block to PlayNote()
 *  08/20/06, Rhiannon
 *		Changed the way PlaySound is called to use new argument list in Mobile.PlaySound().
 *	08/05/06, Rhiannon
 *		Initial creation.
 */
using Server.Commands;
using Server.Items;
using Server.Mobiles;
using Server.Network;
using System;

namespace Server.Misc
{
    /// <summary>A music source that may play to one listener alone (a public music box in a practice room).</summary>
    public interface IMusicAudience
    {
        bool ListenerOnly { get; }
        Mobile? Listener { get; }
        int Range { get; }          // tiles; 0: the usual range
    }

    /// <summary>Who hears a music source: everyone in range, or (ListenerOnly) its listener and whoever overhears them.</summary>
    public static class MusicAudience
    {
        public static bool Hears(IMusicAudience? audience, Mobile m)
        {
            return audience == null || !audience.ListenerOnly || m == audience.Listener || AimsHost.Current.Overhears(m, audience.Listener);
        }

        /// <summary>The words of a source that plays to its listener alone: to the listener, and to whoever overhears them in range.</summary>
        public static void SendWords(Item source, IMusicAudience audience, int hue, string text)
        {
            Mobile? listener = audience.Listener;
            if (listener?.NetState != null)
                listener.NetState.Send(new AsciiMessage(source.Serial, source.ItemID, MessageType.Regular, hue, 3, source.Name ?? "", text));

            if (listener == null || source.Map == null)
                return;

            Point3D where = source.GetWorldLocation();
            IPooledEnumerable clients = audience.Range > 0 ? source.Map.GetClientsInRange(where, audience.Range) : source.Map.GetClientsInRange(where);
            foreach (NetState ns in clients)
                if (ns.Mobile != null && ns.Mobile != listener && AimsHost.Current.Overhears(ns.Mobile, listener))
                    ns.Send(new AsciiMessage(source.Serial, source.ItemID, MessageType.Regular, hue, 3, source.Name ?? "", text));
            clients.Free();
        }

        /// <summary>As SendWords, but the source is the performer (a composition book or sheet in a LocalSound region).</summary>
        public static void SendWords(Mobile source, IMusicAudience audience, int hue, string text)
        {
            Mobile? listener = audience.Listener;
            if (listener?.NetState != null)
                listener.NetState.Send(new AsciiMessage(source.Serial, source.Body.BodyID, MessageType.Regular, hue, 3, source.Name ?? "", text));

            if (listener == null || source.Map == null)
                return;

            IPooledEnumerable clients = audience.Range > 0 ? source.Map.GetClientsInRange(source.Location, audience.Range) : source.Map.GetClientsInRange(source.Location);
            foreach (NetState ns in clients)
                if (ns.Mobile != null && ns.Mobile != listener && AimsHost.Current.Overhears(ns.Mobile, listener))
                    ns.Send(new AsciiMessage(source.Serial, source.Body.BodyID, MessageType.Regular, hue, 3, source.Name ?? "", text));
            clients.Free();
        }

        /// <summary>
        /// The effective audience for a music source. A box keeps its own audience; but any source -- a box OR a
        /// performer -- standing in a LocalSound region (via AimsHost.IsLocalSound) plays to its listener alone, the
        /// performer, so composition books and rolled sheet music go private there too. Region wins over a public box.
        /// Returns null when everyone in range should hear (the normal case).
        /// </summary>
        public static IMusicAudience? Resolve(IEntity? source, Mobile? performer)
        {
            IMusicAudience? self = source as IMusicAudience;

            if (source != null && source.Map != null)
            {
                Point3D loc = source is Item it ? it.GetWorldLocation() : source.Location;
                if (AimsHost.Current.IsLocalSound(loc, source.Map))
                {
                    Mobile? listener = self?.Listener ?? performer ?? source as Mobile;
                    if (listener != null)
                        return new RegionLocalAudience(listener, self?.Range ?? 0);
                }
            }

            return self;
        }
    }

    /// <summary>A synthesized audience for playback inside a LocalSound region: heard only by the performer (and staff listening in).</summary>
    public sealed class RegionLocalAudience : IMusicAudience
    {
        private readonly Mobile m_Listener;
        private readonly int m_Range;
        public RegionLocalAudience(Mobile listener, int range) { m_Listener = listener; m_Range = range; }
        public bool ListenerOnly { get { return true; } }
        public Mobile? Listener { get { return m_Listener; } }
        public int Range { get { return m_Range; } }
    }

    public enum NoteValue
    {
        c_low,
        c_sharp_low,
        d,
        d_sharp,
        e,
        f,
        f_sharp,
        g,
        g_sharp,
        a,
        a_sharp,
        b,
        c,
        c_sharp,
        d_high,
        d_sharp_high,
        e_high,
        f_high,
        f_sharp_high,
        g_high,
        g_sharp_high,
        a_high,
        a_sharp_high,
        b_high,
        c_high
    }

    public enum InstrumentType
    {
        Harp,
        LapHarp,
        Lute
    }

    public class CoreMusicPlayer
    {
        public static void PlayNote(Mobile from, string note, BaseInstrument instrument)
        {
            //Pix: added sanity checks
            if (from == null || instrument == null) return;

            PlayNote(from, note, GetInstrumentType(instrument));
        }
        public static void PlayNote(Mobile from, string note, InstrumentType instrument)
        {
            try
            {
                //Pix: added sanity checks
                if (from == null) return;

                PlayNote(SystemMusicPlayer.MusicConfig[from], from, note, instrument);
            }
            catch (Exception ex)
            {
                AimsLog.LogException(ex);
            }
        }
        // session: the context to play on (from's, or a music device's own session, which has no mobile: from == null)
        public static void PlayNote(Server.Commands.MusicContext session, Mobile? from, string note, InstrumentType instrument)
        {
            try
            {
                //Pix: added sanity checks
                if (session == null) return;

                int it = (int)instrument;
                //Utility.ConsoleOut("instrument {0}", ConsoleColor.Red, ((InstrumentType)it).ToString());
                int nv;

                if (note[0] == '+')
                {
                    int sound = 0;
                    if (int.TryParse(note.Substring(1), out sound))
                    {
                        if (sound >= 0x00 && sound <= 0x5CF)
                            CoreMusicPlayer.PlaySound(session, from, sound, session.Volume, session.ConcertMode);
                        else
                            from?.SendMessage("Error: illegal sound id.");
                    }
                    else
                        from?.SendMessage("Error: illegal sound id.");
                    return;
                }
                else
                {
                    nv = (int)GetNoteValue(note);
                }

                //Pix: added bounds checking
                if (nv >= 0 && it >= 0 &&
                    nv < NoteSounds.Length && it < NoteSounds[nv].Length)
                {
                    int sound = NoteSounds[nv][it];

                    CoreMusicPlayer.PlaySound(session, from, sound, session.Volume, session.ConcertMode);
                }
            }
            catch (Exception ex)
            {
                AimsLog.LogException(ex);
            }
        }

        public static NoteValue GetNoteValue(string note)
        {
            if (note == "cl") return NoteValue.c_low;
            if (note == "csl") return NoteValue.c_sharp_low;
            if (note == "d") return NoteValue.d;
            if (note == "ds") return NoteValue.d_sharp;
            if (note == "e") return NoteValue.e;
            if (note == "f") return NoteValue.f;
            if (note == "fs") return NoteValue.f_sharp;
            if (note == "g") return NoteValue.g;
            if (note == "gs") return NoteValue.g_sharp;
            if (note == "a") return NoteValue.a;
            if (note == "as") return NoteValue.a_sharp;
            if (note == "b") return NoteValue.b;
            if (note == "c") return NoteValue.c;
            if (note == "cs") return NoteValue.c_sharp;
            if (note == "dh") return NoteValue.d_high;
            if (note == "dsh") return NoteValue.d_sharp_high;
            if (note == "eh") return NoteValue.e_high;
            if (note == "fh") return NoteValue.f_high;
            if (note == "fsh") return NoteValue.f_sharp_high;
            if (note == "gh") return NoteValue.g_high;
            if (note == "gsh") return NoteValue.g_sharp_high;
            if (note == "ah") return NoteValue.a_high;
            if (note == "ash") return NoteValue.a_sharp_high;
            if (note == "bh") return NoteValue.b_high;
            if (note == "ch") return NoteValue.c_high;
            else return 0;
        }

        public static InstrumentType GetInstrumentType(BaseInstrument instrument)
        {
            // Can't play notes on drums or tamborines
#if ANGEL_ISLAND
            if (instrument is Harp || instrument is AwardHarp) return InstrumentType.Harp;
            if (instrument is LapHarp || instrument is AwardLapHarp) return InstrumentType.LapHarp;
            if (instrument is Lute || instrument is AwardLute) return InstrumentType.Lute;
#else
            if (instrument is Harp) return InstrumentType.Harp;
            if (instrument is LapHarp) return InstrumentType.LapHarp;
            if (instrument is Lute) return InstrumentType.Lute;
#endif
            if (instrument is RazorInstrument) return (instrument as RazorInstrument).GetInstrumentType();
            else return 0;
        }

        private static int[][] NoteSounds = new int[][]
        {
			// Each array represents the sounds for each note on harp, lap harp, and lute
			new int[] { 1181, 976, 1028 }, // c_low
			new int[] { 1184, 979, 1031 }, // c_sharp_low
			new int[] { 1186, 981, 1033 }, // d
			new int[] { 1188, 983, 1036 }, // d_sharp
			new int[] { 1190, 985, 1038 }, // e
			new int[] { 1192, 987, 1040 }, // f
			new int[] { 1194, 989, 1042 }, // f_sharp
			new int[] { 1196, 991, 1044 }, // g
			new int[] { 1198, 993, 1046 }, // g_sharp
			new int[] { 1175, 970, 1021 }, // a
			new int[] { 1177, 972, 1023 }, // a_sharp
			new int[] { 1179, 974, 1025 }, // b
			new int[] { 1182, 977, 1029 }, // c
			new int[] { 1185, 980, 1032 }, // c_sharp
			new int[] { 1187, 982, 1034 }, // d_high
			new int[] { 1189, 984, 1037 }, // d_sharp_high
			new int[] { 1191, 986, 1039 }, // e_high
			new int[] { 1193, 988, 1041 }, // f_high
			new int[] { 1195, 990, 1043 }, // f_sharp_high
			new int[] { 1197, 992, 1045 }, // g_high
			new int[] { 1199, 994, 1047 }, // g_sharp_high
			new int[] { 1176, 971, 1022 }, // a_high
			new int[] { 1178, 973, 1024 }, // a_sharp_high
			new int[] { 1180, 975, 1026 }, // b_high
			new int[] { 1183, 978, 1030 }  // c_high
		};

        public static int[] VolumeMap =
        {
            20,19,18,17,16,15,14,13,12,11,10,9,8,7,6,5,4,3,2,1,0
        };
        public static int MapVolume(int volume)
        {
            if (volume < 0) volume = 0;
            if (volume >= VolumeMap.Length) volume = VolumeMap.Length - 1;
            return VolumeMap[volume];
        }
        public static void PlaySound(Mobile mobile, int soundID, int volume, bool concertMode)
        {
            if (soundID == -1)
                return;

            if (SystemMusicPlayer.MusicConfig.ContainsKey(mobile) == false)
            {   // never create a context for a deleted mobile: nothing would release it
                if (mobile == null || mobile.Deleted)
                    return;
                SystemMusicPlayer.MusicConfig.Add(mobile, new Server.Commands.MusicContext(true));
            }
            PlaySound(SystemMusicPlayer.MusicConfig[mobile], mobile, soundID, volume, concertMode);
        }
        // session: the context to play on (mobile's, or a music device's own session, which has no mobile: mobile == null)
        public static void PlaySound(Server.Commands.MusicContext session, Mobile? mobile, int soundID, int volume, bool concertMode)
        {
            if (soundID == -1)
                return;

            if (session.Source == null)
                session.Source = mobile;

            // what object is this music emanating from? mobile or Item?
            IEntity source = session.Source;

            // remap volume
            volume = MapVolume(volume);

            if (source?.Map != null)
            {
                Packet? p = null;
                long start = System.Diagnostics.Stopwatch.GetTimestamp(), sendTicks = 0;   // MusicEngineMetrics

                // the effective audience: a box's own listener-only/range, or (in a LocalSound region) the performer alone
                IMusicAudience? audience = MusicAudience.Resolve(source, mobile);
                int range = audience?.Range ?? 0;
                IPooledEnumerable eable = range > 0 ? source.Map.GetClientsInRange(source.Location, range) : source.Map.GetClientsInRange(source.Location);
                foreach (NetState state in eable)
                {
                    // a source that plays to its listener alone (a practice-room music box): no one else hears it (but staff listening in)
                    if (!MusicAudience.Hears(audience, state.Mobile))
                        continue;
                    // invisible is okay (music motion controller,) but if it's visible, you need to be able to see it (xmas tree)
                    if (!Visible(source) || state.Mobile.CanSee(source))
                    {
                        // If the mobile is a player who has toggled FilterMusic on, don't play.
                        if (state.Mobile is PlayerMobile pm && AimsHost.Current.GetFilterMusic(pm))
                            continue;

                        long send = System.Diagnostics.Stopwatch.GetTimestamp();
                        if (concertMode)
                            // need a separate packet per player
                            // we set volume based on distance to the sound if we're in *concert mode*
                            p = Packet.Acquire(new PlaySound(soundID, new Point3D(state.Mobile.Location.X + volume, state.Mobile.Location.Y, state.Mobile.Location.Z)));
                        else
                            p = Packet.Acquire(new PlaySound(soundID, source.Location));

                        state.Send(p);
                        MusicEngineMetrics.Packet();

                        Packet.Release(p);
                        p = null;
                        sendTicks += System.Diagnostics.Stopwatch.GetTimestamp() - send;
                    }
                }

                eable.Free();
                MusicEngineMetrics.Sound(start, sendTicks);
            }
        }
        private static bool Visible(IEntity source)
        {
            // invisible is okay (music motion controller,) but if it's visible, you need to be able to see it (xmas tree)
            bool entity_visible = false;
            if (source is Item item)
                entity_visible = item.Visible;
            else if (source is Mobile mx)
                entity_visible = !mx.Hidden;

            return entity_visible;
        }
    }
}