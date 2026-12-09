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

/* Scripts/Engines/RemoteAdmin/Network.cs
 * Changelog:
 *  12/9/26, Adam (Console output)
 *      Route console output through Utility.Monitor.
 *  6/5/04, Pix
 *		Merged in 1.0RC0 code.
 */

using Server.Accounting;
using Server.Network;
using System;
using System.Collections;
using System.Text;

namespace Server.Admin
{
    public class AdminNetwork
    {
        private static ArrayList m_Auth = new ArrayList();
        private static bool m_NewLine = true;
        private static StringBuilder m_ConsoleData = new StringBuilder();

        private const string DateFormat = "MMMM dd hh:mm:ss.f tt";

        public static void Configure()
        {
            PacketHandlers.Register(0xF1, 0, false, new OnPacketReceive(OnReceive));

            Core.MultiConsoleOut.Add(new EventTextWriter(new EventTextWriter.OnConsoleChar(OnConsoleChar), new EventTextWriter.OnConsoleLine(OnConsoleLine), new EventTextWriter.OnConsoleStr(OnConsoleString)));
            Timer.DelayCall(TimeSpan.FromMinutes(2.5), TimeSpan.FromMinutes(2.5), new TimerCallback(CleanUp));
        }

        public static void OnConsoleString(string str)
        {
            string outStr;
            if (m_NewLine)
            {
                outStr = string.Format("[{0}]: {1}", DateTime.UtcNow.ToString(DateFormat), str);
                m_NewLine = false;
            }
            else
            {
                outStr = str;
            }

            m_ConsoleData.Append(outStr);
            if (m_ConsoleData.Length >= 4096)
                m_ConsoleData.Remove(0, 2048);

            for (int i = 0; i < m_Auth.Count; i++)
                ((NetState)m_Auth[i]).Send(new ConsoleData(str));
        }

        public static void OnConsoleChar(char ch)
        {
            if (m_NewLine)
            {
                string outStr;
                outStr = string.Format("[{0}]: {1}", DateTime.UtcNow.ToString(DateFormat), ch);

                m_ConsoleData.Append(outStr);

                for (int i = 0; i < m_Auth.Count; i++)
                    ((NetState)m_Auth[i]).Send(new ConsoleData(outStr));

                m_NewLine = false;
            }
            else
            {
                m_ConsoleData.Append(ch);

                for (int i = 0; i < m_Auth.Count; i++)
                    ((NetState)m_Auth[i]).Send(new ConsoleData(ch));
            }

            if (m_ConsoleData.Length >= 4096)
                m_ConsoleData.Remove(0, 2048);
        }

        public static void OnConsoleLine(string line)
        {
            string outStr;
            if (m_NewLine)
                outStr = string.Format("[{0}]: {1}{2}", DateTime.UtcNow.ToString(DateFormat), line, Console.Out.NewLine);
            else
                outStr = string.Format("{0}{1}", line, Console.Out.NewLine);

            m_ConsoleData.Append(outStr);
            if (m_ConsoleData.Length >= 4096)
                m_ConsoleData.Remove(0, 2048);

            for (int i = 0; i < m_Auth.Count; i++)
                ((NetState)m_Auth[i]).Send(new ConsoleData(outStr));

            m_NewLine = true;
        }

        public static void OnReceive(NetState state, PacketReader pvSrc)
        {
            byte cmd = pvSrc.ReadByte();
            if (cmd == 0x02)
            {
                Authenticate(state, pvSrc);
            }
            else if (cmd == 0xFF)
            {
                string statStr = string.Format(", Name={0}, Age={1}, Clients={2}, Items={3}, Chars={4}, Mem={5}K", Core.Server, (int)(DateTime.UtcNow - Server.Items.Clock.ServerStart).TotalHours, NetState.Instances.Count, World.Items.Count, World.Mobiles.Count, (int)(System.GC.GetTotalMemory(false) / 1024));
                state.Send(new UOGInfo(statStr));
                state.Dispose();
            }
            else if (!IsAuth(state))
            {
                Utility.Monitor.WriteLineFormat("ADMIN: Unauthorized packet from {0}, disconnecting", state);
                Disconnect(state);
            }
            else
            {
                if (!RemoteAdminHandlers.Handle(cmd, state, pvSrc))
                    Disconnect(state);
            }
        }

        private static void DelayedDisconnect(NetState state)
        {
            Timer.DelayCall(TimeSpan.FromSeconds(15.0), new TimerStateCallback(Disconnect), state);
        }

        private static void Disconnect(object state)
        {
            m_Auth.Remove(state);
            ((NetState)state).Dispose();
        }

        public static void Authenticate(NetState state, PacketReader pvSrc)
        {
            string user = pvSrc.ReadString(30);
            string pw = pvSrc.ReadString(30);

            Account a = Accounts.GetAccount(user);
            if (a == null)
            {
                state.Send(new Login(LoginResponse.NoUser));
                Utility.Monitor.WriteLineFormat("ADMIN: Invalid username '{0}' from {1}", user, state);
                DelayedDisconnect(state);
            }
            else if (!a.HasAccess(state))
            {
                state.Send(new Login(LoginResponse.BadIP));
                Utility.Monitor.WriteLineFormat("ADMIN: Access to '{0}' from {1} denied.", user, state);
                DelayedDisconnect(state);
            }
            else if (!a.CheckPassword(pw))
            {
                state.Send(new Login(LoginResponse.BadPass));
                Utility.Monitor.WriteLineFormat("ADMIN: Invalid password '{0}' for user '{1}' from {2}", pw, user, state);
                DelayedDisconnect(state);
            }
            else if (a.AccessLevel != AccessLevel.Administrator || a.Banned)
            {
                Utility.Monitor.WriteLineFormat("ADMIN: Account '{0}' does not have admin access. Connection Denied.", user);
                state.Send(new Login(LoginResponse.NoAccess));
                DelayedDisconnect(state);
            }
            else
            {
                Utility.Monitor.WriteLineFormat("ADMIN: Access granted to '{0}' from {1}", user, state);
                state.Account = a;
                a.LogAccess(state);
                a.LastLogin = DateTime.UtcNow;

                state.Send(new Login(LoginResponse.OK));
                state.Send(Compress(new ConsoleData(m_ConsoleData.ToString())));
                m_Auth.Add(state);
            }
        }

        public static bool IsAuth(NetState state)
        {
            return m_Auth.Contains(state);
        }

        private static void CleanUp()
        {//remove dead instances from m_Auth
            ArrayList list = new ArrayList();
            for (int i = 0; i < m_Auth.Count; i++)
            {
                NetState? ns = (NetState?)m_Auth[i];
                if (ns.Running)
                    list.Add(ns);
            }

            m_Auth = list;
        }

        public static Packet Compress(Packet p)
        {
            int length;
            byte[] source = p.Compile(false, out length);

            if (source.Length > 100 && source.Length < 60000)
            {
                byte[] dest = new byte[(int)(source.Length * 1.001) + 1];
                int destSize = dest.Length;

                ZLibError error = Compression.Pack(dest, ref destSize, source, length, ZLibQuality.Default);

                if (error != ZLibError.Okay)
                {
                    Utility.Monitor.WriteLineFormat("WARNING: Unable to compress admin packet, zlib error: {0}", error);
                    return p;
                }
                else
                {
                    return new AdminCompressedPacket(dest, destSize, length);
                }
            }
            else
            {
                return p;
            }
        }
    }

    public class EventTextWriter : System.IO.TextWriter
    {
        public delegate void OnConsoleChar(char ch);
        public delegate void OnConsoleLine(string line);
        public delegate void OnConsoleStr(string str);

        private OnConsoleChar m_OnChar;
        private OnConsoleLine m_OnLine;
        private OnConsoleStr m_OnStr;

        public EventTextWriter(OnConsoleChar onChar, OnConsoleLine onLine, OnConsoleStr onStr)
        {
            m_OnChar = onChar;
            m_OnLine = onLine;
            m_OnStr = onStr;
        }

        public override void Write(char ch)
        {
            if (m_OnChar != null)
                m_OnChar(ch);
        }

        public override void Write(string? str)
        {
            if (m_OnStr != null)
                m_OnStr(str);
        }

        public override void WriteLine(string? line)
        {
            if (m_OnLine != null)
                m_OnLine(line);
        }

        public override System.Text.Encoding Encoding { get { return System.Text.Encoding.ASCII; } }
    }
}