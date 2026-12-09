/***************************************************************************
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

/* Scripts/Misc/StaffAlerts.cs
 * ChangeLog:
 *  12/9/2026, Adam (Admin events)
 *      Send tagged System Messages to staff who subscribe for the current session.
 *  11/11/2026, Adam
 *      First version. The Herald's first subscriber: Staff-audience events (exceptions) go, as a System Message in
 *      red, to online staff who asked for them (PlayerMobile.ServerAlerts; UOAdmin sets it at login). Other staff in
 *      game see nothing. Also runs the Herald's pump on the game thread, four times a second.
 */

using Server.Commands;
using Server.Diagnostics;
using Server.Mobiles;
using Server.Network;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Server.Misc
{
    public sealed class StaffAlerts : IHeraldSubscriber
    {
        public static void Initialize()
        {
            CommandSystem.Register("AdminEvents", AccessLevel.GameMaster, AdminEvents_OnCommand);
            Utility.Monitor.LineWritten += line => Herald.Publish(line.Category, line.Text);
            Herald.Subscribe(new StaffAlerts());
            Timer.DelayCall(TimeSpan.FromSeconds(1.0), TimeSpan.FromSeconds(0.25), new TimerCallback(Herald.Pump));
        }

        [Usage("AdminEvents [Connection Command Exception|none]")]
        [Description("Show or replace the admin event subscriptions for this connection.")]
        private static void AdminEvents_OnCommand(CommandEventArgs e)
        {
            NetState? state = e.Mobile.NetState;
            if (state == null)
            {
                e.Mobile.SendMessage("Admin events require an active connection.");
                return;
            }

            if (e.Length > 0)
            {
                HashSet<AdminEvent> subscriptions = new();
                if (e.Length != 1 || !e.GetString(0).Equals("none", StringComparison.OrdinalIgnoreCase))
                {
                    foreach (string tag in e.Arguments)
                    {
                        Herald.AdminEventDefinition? definition = Herald.AdminEvents.FirstOrDefault(
                            entry => entry.Tag.Equals(tag, StringComparison.OrdinalIgnoreCase));
                        if (definition == null)
                        {
                            string choices = string.Join(", ", Herald.AdminEvents.Select(entry => entry.Tag));
                            e.Mobile.SendMessage($"Unknown admin event '{tag}'. Choose {choices}, or none.");
                            return;
                        }

                        subscriptions.Add(definition.Category);
                    }
                }

                state.AdminEventSubscriptions = subscriptions;
            }

            string active = string.Join(", ", Herald.AdminEvents
                .Where(entry => state.AdminEventSubscriptions?.Contains(entry.Category) == true)
                .Select(entry => entry.Tag));
            e.Mobile.SendMessage($"Admin events active: {(active.Length == 0 ? "none" : active)}.");
        }

        public void Deliver(HeraldEvent e)
        {
            if (e.Audience != Audience.Staff)
                return;

            Herald.AdminEventDefinition? definition = Herald.AdminEvents.FirstOrDefault(entry => entry.Interest == e.Interest);
            if (definition == null)
                return;

            string text = $"[{definition.Tag}] {e.Text}";
            foreach (NetState state in NetState.Instances.ToArray())
            {
                if (state.Mobile is PlayerMobile pm && pm.AccessLevel >= AccessLevel.GameMaster &&
                    state.AdminEventSubscriptions?.Contains(definition.Category) == true)
                {
                    pm.SendMessage(text);
                }
            }
        }
    }
}
