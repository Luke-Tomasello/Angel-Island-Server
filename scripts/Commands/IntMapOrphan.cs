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

/* Scripts/Commands/IntMapOrphan.cs
 * CHANGELOG:
 *  11/27/2026, Adam (Spawner definitions)
 *      Audit remaining legacy storage for live references before releasing or deleting it.
 *	10/21/08, Comment out console messages
 *	10/17/08, Adam
 *		Find and destroy orphaned items on the internal map specifically used the in SpawnerTempMob, SpawnerTempItem, and IsIntMapStorage storage models.
 *		Initial Version
 */

using Server.Diagnostics;
using Server.Mobiles;
using System;
using System.Collections.Generic;

namespace Server.Commands
{

    public class IntMapOrphan
    {
        public static void Initialize()
        {
            Server.CommandSystem.Register("IntMapOrphan", AccessLevel.Owner, new CommandEventHandler(IntMapOrphan_OnCommand));
        }

        [Usage("IntMapOrphan List | Mark(for cleanup) | clean")]
        [Description("Find and destroy orphaned items on the internal map.")]
        public static void IntMapOrphan_OnCommand(CommandEventArgs e)
        {
            try
            {
                DoCommand(e);
            }
            catch (Exception ex)
            {
                LogHelper.LogException(ex);
            }
        }

        private static void DoCommand(CommandEventArgs e)
        {
            string operation = e.ArgString.ToLowerInvariant();
            if (operation is not ("list" or "mark" or "clean"))
            {
                e.Mobile.SendMessage("Usage: IntMapOrphan List | Mark | Clean");
                return;
            }

            const string logName = "IntMapOrphan.log";
            LogHelper logger = new(logName, e.Mobile, true);
            int total = 0, orphans = 0, changed = 0;
            try
            {
                foreach ((IEntity source, string? reason) in LegacySpawnerTemplates.InspectLegacyStorage())
                {
                    total++;
                    string action;
                    if (reason != null)
                        action = reason;
                    else
                    {
                        orphans++;
                        switch (operation)
                        {
                            case "mark":
                                LegacySpawnerTemplates.ReleaseStorage(source);
                                action = "Released for Cron.";
                                changed++;
                                break;
                            case "clean":
                                source.Delete();
                                action = source.Deleted ? "Deleted." : "Deletion refused.";
                                if (source.Deleted)
                                    changed++;
                                break;
                            default:
                                action = "Orphan.";
                                break;
                        }
                    }
                    logger.Log(source is Item ? LogType.Item : LogType.Mobile, source, action);
                }
            }
            finally
            {
                logger.Finish();
            }
            e.Mobile.SendMessage($"IntMapOrphan: {total} legacy roots, {orphans} orphans, {changed} changed. See {logName}.");
        }

    }
}