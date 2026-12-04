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

/* Scripts\Engines\Spawner\Spawner.Lifecycle.cs
 * CHANGELOG:
 *  11/28/2026, Adam (Faithful item duplication)
 *      Construct the concrete spawner type and give it an independent list of spawn entries.
 *  11/27/2026, Adam (Spawner definitions)
 *      Copy spawner definitions without sharing template objects.
 *   11/25/2026, Adam:
 *      - Initialize the spawn roster before staged deserialization so rollback can delete a spawner safely.
 *   5/22/2026, Adam:
 *      - New Module checkin
 *	02/28/05, erlein
 *		Now also logs addition and deletion of spawners.
 */

using Server.Diagnostics;
using Server.Engines;
using System;
using System.Collections;
using System.Collections.Generic;

namespace Server.Mobiles
{
    public partial class Spawner
    {
        public static List<Spawner> Instances = new List<Spawner>();

        public override Item Dupe(int amount)
        {
            if (Activator.CreateInstance(GetType()) is not Spawner new_spawner)
                return null;

            new_spawner.ObjectNamesRaw = new ArrayList(ObjectNamesRaw);
            Utility.CopyProperties(this, new_spawner);
            return base.Dupe(new_spawner, amount);
        }

        [Constructable]
        public Spawner(int amount, int minDelay, int maxDelay, int team, int homeRange, string objectName)
            : base(0x1f13)
        {
            ArrayList objectNames = new ArrayList();
            objectNames.Add(objectName.ToLower());
            InitSpawn(amount, TimeSpan.FromMinutes(minDelay), TimeSpan.FromMinutes(maxDelay), team, homeRange, objectNames);
        }
        [Constructable]
        public Spawner(string objectName)
            : base(0x1f13)
        {
            ArrayList objectNames = new ArrayList();
            objectNames.Add(objectName.ToLower());
            InitSpawn(1, TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(10), 0, 4, objectNames);
        }
        [Constructable]
        public Spawner()
            : base(0x1f13)
        {
            ArrayList objectNames = new ArrayList();
            InitSpawn(1, TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(10), 0, 4, objectNames);
        }
        public Spawner(int amount, TimeSpan minDelay, TimeSpan maxDelay, int team, int homeRange, ArrayList objectNames)
            : base(0x1f13)
        {
            InitSpawn(amount, minDelay, maxDelay, team, homeRange, objectNames);
        }
        public void InitSpawn(int amount, TimeSpan minDelay, TimeSpan maxDelay, int team, int homeRange, ArrayList objectNames)
        {

            Visible = false;
            Movable = false;
            Running = true;
            m_Group = false;
            m_MobDirection = Direction.North;
            Name = "Spawner";
            m_MinDelay = minDelay;
            m_MaxDelay = maxDelay;
            SetSlotCount(index: 0, amount);
            m_Team = team;
            m_HomeRange = homeRange;
            m_ObjectNames = objectNames;
            m_Objects = new ArrayList();
            DoTimer(TimeSpan.FromSeconds(1));

            if (Core.RuleSets.StandardShardRules())
            {
                m_Shard = ShardConfig.Mortalis | ShardConfig.Siege | ShardConfig.Seasons | ShardConfig.Upheaval;
                m_CoreSpawn = false;
                Distro = SpawnerModeAttribs.ModeAI;
                _defaultSpawnMap();
            }
            else if (Core.RuleSets.AngelIslandRules())
            {
                m_Shard = ShardConfig.AngelIsland;
                m_CoreSpawn = false;
                Distro = SpawnerModeAttribs.ModeAI;
                _defaultSpawnMap();
            }
            else
            {   // error
                m_Shard = ShardConfig.None;
                m_CoreSpawn = false;
                Distro = SpawnerModeAttribs.None;
                _defaultSpawnMap();
            }

            // inform our spawner cache this spawner has been created
            try { CacheFactory.UpdateQuickTables(this, CacheFactory.QuickTableUpdate.Changed); }
            catch (Exception ex)
            {
                LogHelper.LogException(ex);
            }

            Instances.Add(this);
        }

        public Spawner(Serial serial)
            : base(serial)
        {
            m_Objects = new ArrayList();
            Instances.Add(this);
        }
    }
}
