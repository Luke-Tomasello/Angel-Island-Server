/***************************************************************************
 *
 *   RunUO                   : May 1, 2002
 *   portions copyright      : (C) The RunUO Software Team
 *   email                   : info@runuo.com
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

/* Scripts\misc\RazorNegotiator.cs
 * ChangeLog:
 *  12/9/2026, Adam (Console output)
 *      Route console output through Utility.Monitor.
 *  11/23/2026, Adam (client enforcement enum; staff see the dialog; Razor 'Code' test keyed to the Razor policy)
 *      The Force/Warn bool pairs are one CoreAI.ClientEnforcement enum now (GMNCUOPolicy / GMNRZRPolicy). The CUO and
 *      Razor 'Code' tests share one routine, RazorFeatureControl.EnforceClientCodeTest. Two fixes fall out of it:
 *      the Razor 'Code' test was gated on ForceGMNCUO (the CUO flag) and so never read the Razor setting -- it now
 *      reads GMNRZRPolicy; and staff see the warning dialog again (they asked for it, to test it) while staying free
 *      of the console line, the log, the account flag and the disconnect. The policy itself is a pure function,
 *      DecideClientAction, so it can be checked on its own (the ClientEnforcementTests harness) apart from the
 *      gump/log/disconnect it drives. The Razor negotiate timeout is left as it was: it is a different failure (no
 *      Razor at all), still gated by RazorNegotiateWarnAndKick and KickOnFailure. The 'Code'-test dialog text now
 *      names the shard from Core.Server instead of a hardcoded "Siege Perilous or Angel Island", and the Warn
 *      wording recommends ("strongly recommend") rather than demanding ("must be running").
 *  11/10/2026, Adam (staff skip the Razor checks' penalties)
 *      Staff were never disconnected for failing Razor negotiation or the Razor 'Code' test, but they
 *      still got the warning gump, the red console line, the Failed Code Tests.log entry and the
 *      InvalidRazor account flag. Staff tools that log in without Razor (UOAdmin) made that noise on
 *      every login. Both timeouts now return early for staff. Players are unchanged.
 *  6/12/2023, Adam (GMN Razor Enforcement)
 *      We now define new packets to support a mild cryptographic handshake with Razor.
 *      If Razor fails the handshake, and ForceGMNRZR is set, the user will get a dialog
 *      about 20s after logging in informing them of the rule, and that they will be 
 *      disconnected shortly.
 *      Mechanism: We encode the netstate seed and send it to razor disguised as a 
 *          standard RazorFeatureControl packet. Our version of razor will recognize this 
 *          encoded packet, and respond with one of three new packets.
 *          Any wrong answers will invalidate any future correct answers (for this session.)
 *          I.e., you can't just blast all three packets and expect to snake through.
 *          The encoded packet instructs Razor which of the packets to use. Without this
 *          knowledge, Razor will fail the check, and the player will be disconnected.
 */
using Server.Accounting;
using Server.Diagnostics;
using Server.Network;
using System;
using System.Collections;

namespace Server.Misc
{
    public class RazorFeatureControl
    {
        public const bool Enabled = true; // Is the "Feature Enforced" turned on?
        public const bool KickOnFailure = true; // When true, this will cause anyone who does not negotiate (include those not running Razor at all) to be disconnected from the server.
        public static readonly TimeSpan HandshakeTimeout = TimeSpan.FromSeconds(20.0); // How long to wait for a handshake response before showing warning and disconnecting
        public static readonly TimeSpan DisconnectDelay = TimeSpan.FromSeconds(10.0); // How long to show warning message before they are disconnected
        public const string RazorNegotiateMessage =
            "The server was unable to negotiate features with Razor on your system." +
            "<BR>You must be running the latest version of Razor from " +
            "<a href=\"http://www.game-master.net/\">game-master.net</a>" +
            " to play on Siege Perilous or Angel Island." +
            "<BR>Once you have Razor installed and running, go to the <B>Options</B> tab and" +
            " check the box in the lower right-hand corner marked <B>Negotiate features with server</B>." +
            "  Once you have this box checked, you may log in and play normally.<BR>" +
            "You will be disconnected shortly.";
        // The shard name is pulled from Core.Server so each shard names itself (not a hardcoded list), and the Kick
        //  dialog states the requirement firmly ("must be running"; "disconnected shortly") while the Warn dialog
        //  only recommends it ("strongly recommend") -- a warning isn't an ultimatum. Properties, not consts, because
        //  Core.Server isn't a compile-time constant.
        public static string RazorCodeMessage =>
            "Invalid Assistant detected." +
            "<BR>You must be running the latest version of Razor from " +
            "<a href=\"http://www.game-master.net/\">game-master.net</a>" +
            " to play on " + Core.Server + ".<BR>" +
            "You will be disconnected shortly.";
        public static string RazorCodeWarning =>
            "Invalid Assistant detected." +
            "<BR>We strongly recommend running the latest version of Razor from " +
            "<a href=\"http://www.game-master.net/\">game-master.net</a>" +
            " to play on " + Core.Server + ".";

        // Which dialog a failed 'Code' test should show, if any.
        public enum CodeTestGump
        {
            None,   // show nothing
            Warn,   // the warning dialog (no pending-disconnect line); the player stays
            Kick,   // the disconnect dialog (warns of the pending disconnect)
        }

        // What a failed 'Code' test should do. Pure data, so the decision can be unit-tested on its own
        //  (see the ClientEnforcementTests harness) apart from the gump/log/disconnect it drives.
        public readonly struct CodeTestOutcome
        {
            public readonly bool Record;        // write the console line, the log entry and the account flag
            public readonly CodeTestGump Gump;  // which dialog to show
            public readonly bool Disconnect;    // schedule the disconnect

            public CodeTestOutcome(bool record, CodeTestGump gump, bool disconnect)
            {
                Record = record;
                Gump = gump;
                Disconnect = disconnect;
            }
        }

        // Decide what a failed 'Code' test means -- the whole policy, as a pure function of its inputs:
        //      policy       - the shard's setting for this client (GMNCUOPolicy / GMNRZRPolicy)
        //      isStaff      - the mobile's access level is above Player
        //      connected    - the mobile still has a live, running NetState
        //      hasException - the account is on the client-exception list (treated as Off)
        //  Rules: a client exception is good enough, so it collapses to Off. A player's failure is always recorded
        //  (console/log/flag); staff are never recorded, so staff tools (UOAdmin and the like) that log in without our
        //  client don't spam the console on every connection. The dialog and the disconnect need a live connection;
        //  under Warn/Kick staff still see the dialog (so staff can test it) but staff are never disconnected.
        public static CodeTestOutcome DecideClientAction(ClientEnforcement policy, bool isStaff, bool connected, bool hasException)
        {
            if (hasException)
                policy = ClientEnforcement.Off;

            bool record = !isStaff;
            CodeTestGump gump = CodeTestGump.None;
            bool disconnect = false;

            if (connected)
            {
                switch (policy)
                {
                    case ClientEnforcement.Warn:
                        gump = CodeTestGump.Warn;           // everyone sees it; nobody is disconnected
                        break;
                    case ClientEnforcement.Kick:
                        gump = CodeTestGump.Kick;           // everyone sees it
                        disconnect = !isStaff;              // ...but staff are never disconnected
                        break;
                }
            }

            return new CodeTestOutcome(record, gump, disconnect);
        }

        // Apply a client's 'Code'-test result (see DecideClientAction). Shared by the ClassicUO test in HardwareInfo
        //  and the Razor test in RazorFeatureEnforcer, so both clients are judged by one set of rules.
        //      label    - "CUO" or "Razor", for the console line and the log
        //      flag     - the account flag that records the failure (InvalidClient / InvalidRazor)
        //      warnText - the dialog shown under Warn
        //      kickText - the dialog shown under Kick
        //      kick     - schedules the disconnect; invoked only when the decision says so (players only)
        public static void EnforceClientCodeTest(Mobile m, ClientEnforcement policy, bool hasException,
            string label, Account.AccountFlags flag, string warnText, string kickText, Action<Mobile> kick)
        {
            if (m == null || m.NetState == null)
                return;

            CodeTestOutcome outcome = DecideClientAction(policy,
                isStaff: m.AccessLevel > AccessLevel.Player, connected: m.NetState.Running, hasException: hasException);

            if (outcome.Record)
            {
                string text = string.Format("Player '{0}' failed the {1} 'Code' test{2}.",
                    m, label, hasException ? ", but has a client exception" : "");
                Utility.Monitor.WriteLine(text, ConsoleColor.Red);

                LogHelper logger = new LogHelper("Failed Code Tests.log", overwrite: false, sline: true, quiet: true);
                if (!logger.Contains(text))
                    logger.Log(text);
                logger.Finish();

                if (m.Account is Account acct)
                    acct.SetFlag(flag, true);
            }

            switch (outcome.Gump)
            {
                case CodeTestGump.Warn:
                    m.SendGump(new Gumps.WarningGump(1060635, 30720, warnText, 0xFFC000, 420, 250, null, null));
                    break;
                case CodeTestGump.Kick:
                    m.SendGump(new Gumps.WarningGump(1060635, 30720, kickText, 0xFFC000, 420, 250, null, null));
                    break;
            }

            if (outcome.Disconnect)
                kick(m);
        }

        public static void Configure()
        {
            // TODO: Add your server's feature allowances here
            // For example, the following line will disallow all looping macros on your server
            //DisallowFeature( RazorFeatures.LoopedMacros );
            DisallowFeature(RazorFeatures.FilterLight);
            DisallowFeature(RazorFeatures.PoisonedChecks);
            DisallowFeature(RazorFeatures.OverheadHealth);
        }

        [Flags]
        public enum RazorFeatures : ulong
        {
            None = 0,

            FilterWeather = 1 << 0, // Weather Filter
            FilterLight = 1 << 1, // Light Filter
            SmartTarget = 1 << 2, // Smart Last Target
            RangedTarget = 1 << 3, // Range Check Last Target
            AutoOpenDoors = 1 << 4, // Automatically Open Doors
            DequipOnCast = 1 << 5, // Unequip Weapon on spell cast
            AutoPotionEquip = 1 << 6, // Un/Re-equip weapon on potion use
            PoisonedChecks = 1 << 7, // Block heal If poisoned/Macro IIf Poisoned condition/Heal or Cure self
            LoopedMacros = 1 << 8, // Disallow Looping macros, For loops, and macros that call other macros
            UseOnceAgent = 1 << 9, // The use once agent
            RestockAgent = 1 << 10,// The restock agent
            SellAgent = 1 << 11,// The sell agent
            BuyAgent = 1 << 12,// The buy agent
            PotionHotkeys = 1 << 13,// All potion hotkeys
            RandomTargets = 1 << 14,// All random target hotkeys (Not target next, last target, target self)
            ClosestTargets = 1 << 15,// All closest target hotkeys
            OverheadHealth = 1 << 16,// Health and Mana/Stam messages shown over player's heads

            All = 0xFFFFFFFFFFFFFFFF  // Every feature possible
        }

        private static RazorFeatures m_DisallowedFeatures = RazorFeatures.None;

        public static void DisallowFeature(RazorFeatures feature)
        {
            SetDisallowed(feature, true);
        }

        public static void AllowFeature(RazorFeatures feature)
        {
            SetDisallowed(feature, false);
        }

        public static void SetDisallowed(RazorFeatures feature, bool value)
        {
            if (value)
                m_DisallowedFeatures |= feature;
            else
                m_DisallowedFeatures &= ~feature;
        }

        public static RazorFeatures DisallowedFeatures { get { return m_DisallowedFeatures; } }
    }

    public class RazorFeatureEnforcer
    {
        private static Hashtable m_Table = new Hashtable();
        private static TimerStateCallback OnHandshakeTimeout_Callback = new TimerStateCallback(OnRazorNegotiateTimeout);
        private static TimerStateCallback OnRazorCodeTimeout_Callback = new TimerStateCallback(OnRazorCodeTimeout);
        private static TimerStateCallback OnForceDisconnect_Callback = new TimerStateCallback(OnForceDisconnect);

        public static void Initialize()
        {
            if (RazorFeatureControl.Enabled)
            {
                EventSink.Login += new LoginEventHandler(EventSink_Login);

                ProtocolExtensions.Register(0xFF, true, new OnPacketReceive(OnRazorNegotiateResponse));

                ProtocolExtensions.Register(0xFE, true, new OnPacketReceive(OnHandshakeCode1Response));
                ProtocolExtensions.Register(0xFD, true, new OnPacketReceive(OnHandshakeCode2Response));
                ProtocolExtensions.Register(0xFC, true, new OnPacketReceive(OnHandshakeCode3Response));
            }
        }
        private const string RazorCodeHandshake = "RazorCodeHandshake";
        private static void EventSink_Login(LoginEventArgs e)
        {
            if (CoreAI.IsDynamicFeatureSet(CoreAI.FeatureBits.RazorNegotiateFeaturesEnabled))
            {
                Mobile m = e.Mobile;
                if (m != null && m.NetState != null && m.NetState.Running)
                {
                    uint seed = 0;
                    #region RazorCode
                    seed = (uint)Utility.GetStableHashCode(string.Format("{0}{1}", RazorCodeHandshake, (uint)m.NetState.m_Seed));
                    if (CoreAI.FakeBadGMNRZR)
                        // pervert the seed to force a failure
                        seed = ~seed;
                    Timer? razorCodeTimer;
                    m.Send(new ExchangeRazorCode(seed));
                    if (m_Table.ContainsKey(seed))
                    {
                        razorCodeTimer = m_Table[seed] as Timer;
                        if (razorCodeTimer != null && razorCodeTimer.Running)
                            razorCodeTimer.Stop();
                    }

                    m_Table[seed] = razorCodeTimer = Timer.DelayCall(RazorFeatureControl.HandshakeTimeout, OnRazorCodeTimeout_Callback, m);
                    razorCodeTimer.Start();
                    #endregion RazorCode

                    #region Razor Feature Negotiation
                    if (true)
                    {
                        Timer? handshakeTimer;
                        m.Send(new BeginRazorHandshake());

                        if (m_Table.ContainsKey(m))
                        {
                            handshakeTimer = m_Table[m] as Timer;
                            if (handshakeTimer != null && handshakeTimer.Running)
                                handshakeTimer.Stop();
                        }

                        m_Table[m] = handshakeTimer = Timer.DelayCall(RazorFeatureControl.HandshakeTimeout, OnHandshakeTimeout_Callback, m);
                        handshakeTimer.Start();
                    }
                    #endregion Razor Feature Negotiation
                }
            }
        }
        private static void OnRazorNegotiateResponse(NetState state, PacketReader pvSrc)
        {
            pvSrc.Trace(state);

            if (state == null || state.Mobile == null || !state.Running)
                return;

            Mobile m = state.Mobile;
            Timer? t = null;
            if (m_Table.Contains(m))
            {
                t = m_Table[m] as Timer;

                if (t != null)
                    t.Stop();

                m_Table.Remove(m);
            }
        }
        public enum Talker
        {
            Unknown,
            Razor,
            CUO
        }
        private static Talker GetTalker(uint data, ref uint seed)
        {
            uint razor = (uint)Utility.GetStableHashCode(string.Format("{0}{1}", RazorCodeHandshake, (uint)seed));
            uint razor_payload, dont_care;
            MakePacket(out razor_payload, out dont_care, razor);
            if (data == razor_payload)
            {
                seed = razor;
                return Talker.Razor;
            }
            else
            {
                seed = 0;
                return Talker.Unknown;
            }
        }
        private static void HandleHandshakeCode(NetState state, uint code, PacketReader pvSrc)
        {
            uint data = pvSrc.ReadUInt32(); // chunk1
            uint seed = (uint)state.m_Seed;
            uint ResponseCode = code;

            // Early out for unknown talker
            switch (GetTalker(data, ref seed))
            {
                case Talker.Unknown:
                    return;
                case Talker.Razor:
                case Talker.CUO:
                    break;
            }

            uint NeededCode = ServerVerify(seed);

            // Safely get account name (handles null Mobile or null Account)
            string accountName = GetAccountName(state);

            if (NeededCode == ResponseCode)
            {
                if (m_Table.Contains(seed))
                {
                    Timer? t = m_Table[seed] as Timer;
                    if (t != null)
                        t.Stop();

                    m_Table.Remove(seed);

                    Utility.Monitor.WriteLine($"Valid Razor detected for: {state}: Account '{accountName}'",
                        ConsoleColor.Yellow);
                }
                else
                {
                    Utility.Monitor.WriteLine($"Previous invalid Razor detected for: {state}: Account '{accountName}'",
                        ConsoleColor.Red);
                }
            }
            else
            {
                Utility.Monitor.WriteLine($"Invalid Razor detected for: {state}: Account '{accountName}'",
                    ConsoleColor.Red);

                // Remove from table but don't stop timer (anti-spam protection)
                if (m_Table.Contains(seed))
                    m_Table.Remove(seed);
            }
        }

        /// <summary>
        /// Safely extracts account username or returns "no account"
        /// </summary>
        private static string GetAccountName(NetState state)
        {
            if (state?.Mobile?.Account is Accounting.Account acct)
                return acct.Username;

            return "no account";
        }
        private static void OnHandshakeCode1Response(NetState state, PacketReader pvSrc)
        {
            pvSrc.Trace(state);

            if (state == null || state.Mobile == null || !state.Running)
                return;

            HandleHandshakeCode(state, 0xfe, pvSrc);
        }
        private static void OnHandshakeCode2Response(NetState state, PacketReader pvSrc)
        {
            pvSrc.Trace(state);

            if (state == null || state.Mobile == null || !state.Running)
                return;

            HandleHandshakeCode(state, 0xfd, pvSrc);
        }
        private static void OnHandshakeCode3Response(NetState state, PacketReader pvSrc)
        {
            pvSrc.Trace(state);

            if (state == null || state.Mobile == null || !state.Running)
                return;

            HandleHandshakeCode(state, 0xfc, pvSrc);
        }
        public static uint ServerVerify(uint seed)
        {
            uint packet = 0;
            uint session_low = seed & 0x0000ffff;   // clip to 4 bytes
            uint lookup = session_low << 16;            // special value
            int[] table = new[] { 0xfe, 0xfd, 0xfc };   // our table of legal packets
            packet = (uint)table[~lookup % table.Length];     // the right packet
            return packet;
        }
        // Razor never negotiated features at all (likely not running Razor). This is a different failure from the
        //  'Code' test above and keeps its own controls: the RazorNegotiateWarnAndKick feature bit and the
        //  KickOnFailure constant, not GMNRZRPolicy. Staff are skipped entirely here -- staff tools don't run Razor,
        //  so warning them on every login would be pure noise.
        private static void OnRazorNegotiateTimeout(object state)
        {
            Timer? t = null;
            Mobile? m = state as Mobile;
            if (m == null)
                return;

            m_Table.Remove(m);

            if (m.AccessLevel > AccessLevel.Player)
                return;

            if (CoreAI.IsDynamicFeatureSet(CoreAI.FeatureBits.RazorNegotiateWarnAndKick))
            {
                if (!RazorFeatureControl.KickOnFailure)
                {
                    Utility.Monitor.WriteLine(string.Format("Player '{0}' failed to negotiate Razor features.", m), ConsoleColor.Red);
                }
                else if (m.NetState != null && m.NetState.Running)
                {
                    m.SendGump(new Gumps.WarningGump(1060635, 30720, RazorFeatureControl.RazorNegotiateMessage, 0xFFC000, 420, 250, null, null));

                    if (m.AccessLevel <= AccessLevel.Player)
                    {
                        m_Table[m] = t = Timer.DelayCall(RazorFeatureControl.DisconnectDelay, OnForceDisconnect_Callback, m);
                        t.Start();
                    }
                }
            }
        }
        private static void OnRazorCodeTimeout(object state)
        {
            if (state is not Mobile m || m.NetState == null)
                return;

            // the handshake is over; drop its pending-timer entry
            uint seed = (uint)Utility.GetStableHashCode(string.Format("{0}{1}", RazorCodeHandshake, (uint)m.NetState.m_Seed));
            m_Table.Remove(seed);

            // our Razor didn't answer the 'Code' test correctly -- apply the shard's Razor policy
            RazorFeatureControl.EnforceClientCodeTest(m, CoreAI.GMNRZRPolicy, ClientException.IsException(m),
                "Razor", Account.AccountFlags.InvalidRazor,
                RazorFeatureControl.RazorCodeWarning, RazorFeatureControl.RazorCodeMessage,
                player =>
                {
                    Timer t = Timer.DelayCall(RazorFeatureControl.DisconnectDelay, OnForceDisconnect_Callback, player);
                    m_Table[player] = t;
                    t.Start();
                });
        }
        private static void OnForceDisconnect(object state)
        {
            if (state is Mobile)
            {
                Mobile m = (Mobile)state;

                if (m.NetState != null && m.NetState.Running)
                    m.NetState.Dispose();
                m_Table.Remove(m);

                Utility.Monitor.WriteLineFormat("Player {0} kicked (Failed Razor handshake)", m);
            }
        }
        private sealed class BeginRazorHandshake : ProtocolExtension
        {
            public BeginRazorHandshake()
                : base(0xFE, 8)
            {
                m_Stream.Write((uint)((ulong)RazorFeatureControl.DisallowedFeatures >> 32));
                m_Stream.Write((uint)((ulong)RazorFeatureControl.DisallowedFeatures & 0xFFFFFFFF));
            }
        }
        private sealed class ExchangeRazorCode : ProtocolExtension
        {
            public ExchangeRazorCode(uint seed)
                : base(0xFE, 8)
            {
                uint chunk1, chunk2;
                MakePacket(out chunk1, out chunk2, seed);
                m_Stream.Write(chunk1);
                m_Stream.Write(chunk2);
            }
        }
        public static bool MakePacket(out uint chunk1, out uint chunk2, uint seed)
        {
            chunk1 = chunk2 = 0;
            uint session_low = seed & 0x0000ffff;               // clip to 4 bytes

            uint flag = 0x0000beef;                             // special flag beef
            flag = ~flag;                                       // 4110 (obscure)

            chunk1 = session_low << 16;                         // set high word
            chunk1 = chunk1 & 0xFFFF0000 | flag & 0x0000FFFF;   // set low

            chunk2 = ~seed;                                     // (obscure)           

            return chunk1 != 0 && chunk2 != 0;
        }
    }
}