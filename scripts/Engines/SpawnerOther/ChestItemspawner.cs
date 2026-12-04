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

/* Scripts\Engines\Spawner\ChestItemspawner.cs
 * CHANGELOG
 *  11/27/2026, Adam (Spawner definitions)
 *     - Carry custom chest spawn items with the spawner as a portable loot definition.
 *     - Upgrade legacy loot pack references when loading and persist only the definition.
 *  11/25/2026, Adam (FreezeDry packages)
 *     - Resolve serialized entity references through the active reader.
 *  7/15/2024, Adam
 *      Complete rewrite:
 *      1. Obsolete ChestLootPackSpawner. ChestItemspawner now supports loot packs
 *      2. Allow the specification of up to 6 target containers
 *      3. Select: Allow a random 'select'ion of n of those 6 target containers
 *      4. RandomItem:
 *          a. When RandomItem is true, Count represents the total number of items to spawn into each container (selected randomly.)
 *          b. When RandomItem is false, Count represents the number of items of a particular type to spawn into each container
 *      5. Loot Pack support: Loot packs are not special, they are simply added to the list of available items to spawn. Equal weighted with the 'list items'
 *          a. The function of loot packs is to allow GMs to construct custom items for distribution from the spawner
 *      6. Rare items: You spawn rare items with a combination of Min/Max delay + ChanceToSpawn
 *	3/1/11, Adam
 *		Add a ChanceToSpawn. This powerful fearure allows us to randomly spawn over time.
 *		Example: chanceToSpawn=0.1 and a spawn time of every hour will result in roughly one item spawned every 10 hours. Perfect!
 *	5/13/10, adam
 *		Change LogType.Mobile to LogType.Item when logging lootpacks (was causing blank lines in the output log)
 *	3/22/10, adam
 *		1) Restore the ability to spawn one random item from list. Keep the defalut that all items are spawned (needed for AI prison chests)
 *		2) Add the ability for spawn from a LootPack object
 *		3) add new ChestLootPackSpawner for spawning raw items usually constructed by staff (Differs from normal spawners that spawn TYPE items.)
 *  02/28/05, erlein
 *    Added logging of Count property change & deletion of ChestItemSpawner.
 *    Now logs all changes to these in /logs/spawnerchange.log
 *  4/23/04 Pulse
 * 	 Spawner no longer spawns a single random item each Spawn() attempt
 * 	   but instead spawns on of each item type listed in m_ItemsNames
 * 	 The limit of items in a chest is no longer m_Count items but is now
 *      m_Count of each item type listed in m_ItemsNames
 *  4/13/04 pixie
 *    Removed a couple unnecessary checks that were throwing warnings.
 *  4/11/04 pixie
 *    Initial Revision.
 *  4/06/04 Created by Pixie;
 */

using Server.Mobiles;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace Server.Items
{
    [NoSort]
    public class ChestItemSpawner : Item
    {
        public override Item Dupe(int amount)
        {
            ChestItemSpawner copy = new ChestItemSpawner();

            Utility.CopyProperties(this, copy);

            copy.m_MyItemNames = m_MyItemNames != null
                ? new ArrayList(m_MyItemNames)
                : new ArrayList();

            copy.m_MyItems = new ArrayList();
            copy.m_LootDefinition = m_LootDefinition;
            copy.m_DefinitionItemCount = m_DefinitionItemCount;

            return base.Dupe(copy, amount);
        }
        private int m_Count;                    //how many items to spawn
        private TimeSpan m_MinDelay;            //min delay to respawn
        private TimeSpan m_MaxDelay;            //max delay to respawn
        private ArrayList m_MyItemNames;          //list of item names
        private ArrayList m_MyItems;              //list of items spawned
        private DateTime m_End;                 //time to next respawn
        private InternalTimer m_Timer;          //internaltimer
        private bool m_RandomItem;              //spawn all items in the list or only one?
        private double m_DropChance = 1.0;      //chance of spawning an item. Default to always for backwards compat
        //private double m_LootPackChance = 1.0;//chance of spawning an item from the lootpack.
        private ushort m_Select = 0;            // select randomly this many containers to spawn into
        public ArrayList MyItemNames
        {
            get
            {
                return m_MyItemNames;
            }
            set
            {
                m_MyItemNames = value;
                // If no itemname, no spawning 
                if (m_MyItemNames.Count < 1)
                    Stop();

                InvalidateProperties();
            }
        }

        public ArrayList MyItems
        {
            get
            {
                return m_MyItems;
            }
            set
            {
                m_MyItems = value;
                InvalidateProperties();
            }
        }

        #region Loot Pack
        private const int DefinitionSaveVersion = 8;
        internal Container? LegacyLootPack { get; set; }
        private SpawnObjectDefinition? m_LootDefinition;
        private int m_DefinitionItemCount;

        internal SpawnObjectDefinition? GetLootDefinition() => m_LootDefinition;

        internal void CaptureLootDefinition(IEntity source)
        {
            if (source is not Container pack)
                throw new InvalidOperationException("Select a container as the chest spawner loot pack.");
            SpawnObjectDefinition definition = SpawnObjectDefinition.Capture(pack);
            using (definition.Create()) { }
            InstallLootDefinition(definition, pack.PeekItems.Count);
        }

        internal void InstallLootDefinition(SpawnObjectDefinition definition, int count)
        {
            m_LootDefinition = definition;
            m_DefinitionItemCount = count;
            InvalidateProperties();
        }

        internal void ClearLootDefinition()
        {
            m_LootDefinition = null;
            m_DefinitionItemCount = 0;
            InvalidateProperties();
        }
        #endregion Loot Pack

        [CommandProperty(AccessLevel.GameMaster)]
        public int Count
        {
            get
            {
                return m_Count;
            }
            set
            {
                int oldCount = m_Count;

                m_Count = value;

                if (oldCount != value)
                    Respawn();

                InvalidateProperties();
            }
        }
        [CommandProperty(AccessLevel.GameMaster)]
        public virtual bool Running
        {
            get { return base.IsRunning; }
            set
            {
                base.IsRunning = value;
                if (base.IsRunning)
                    Start();
                else
                    Stop();

                InvalidateProperties();
            }
        }
        [CommandProperty(AccessLevel.GameMaster)]
        public virtual bool RandomItem
        {
            get { return m_RandomItem; }
            set
            {
                bool respawn = m_RandomItem != value;
                m_RandomItem = value;
                if (respawn == true)
                    Respawn();
                InvalidateProperties();
            }
        }
        [CommandProperty(AccessLevel.GameMaster)]
        public TimeSpan MinDelay { get { return m_MinDelay; } set { m_MinDelay = value; InvalidateProperties(); } }
        [CommandProperty(AccessLevel.GameMaster)]
        public TimeSpan MaxDelay { get { return m_MaxDelay; } set { m_MaxDelay = value; InvalidateProperties(); } }
        [CommandProperty(AccessLevel.GameMaster)]
        public TimeSpan NextSpawn
        {
            get
            {
                if (Running)
                    return m_End - DateTime.UtcNow;
                else
                    return TimeSpan.FromSeconds(0);
            }
            set
            {
                Start();
                DoTimer(value);
            }
        }
        [CommandProperty(AccessLevel.GameMaster)]
        public double DropChance
        {
            get { return m_DropChance; }
            set
            {
                m_DropChance = value;
                InvalidateProperties();
            }
        }
        [CommandProperty(AccessLevel.GameMaster)]
        public ushort Select
        {
            get { return m_Select; }
            set
            {
                ushort oldSelect = m_Select;

                m_Select = value;

                if (oldSelect != value)
                    Respawn();

                InvalidateProperties();
            }
        }
        #region Target Containers 
        public List<Container> ContainerList = new List<Container>(6) { null, null, null, null, null, null };
        private Container GetContainer(int index)
        {
            return ContainerList != null && index < ContainerList.Count
                ? ContainerList[index]
                : null;
        }

        private void SetContainer(int index, Container value)
        {
            if (ContainerList == null)
                ContainerList = new List<Container>(6);

            while (ContainerList.Count <= index)
                ContainerList.Add(null);

            ContainerList[index] = value;
        }
        [CommandProperty(AccessLevel.GameMaster)]
        public Container Container1
        {
            get { return GetContainer(0); }
            set { SetContainer(0, value); }
        }

        [CommandProperty(AccessLevel.GameMaster)]
        public Container Container2
        {
            get { return GetContainer(1); }
            set { SetContainer(1, value); }
        }

        [CommandProperty(AccessLevel.GameMaster)]
        public Container Container3
        {
            get { return GetContainer(2); }
            set { SetContainer(2, value); }
        }

        [CommandProperty(AccessLevel.GameMaster)]
        public Container Container4
        {
            get { return GetContainer(3); }
            set { SetContainer(3, value); }
        }

        [CommandProperty(AccessLevel.GameMaster)]
        public Container Container5
        {
            get { return GetContainer(4); }
            set { SetContainer(4, value); }
        }

        [CommandProperty(AccessLevel.GameMaster)]
        public Container Container6
        {
            get { return GetContainer(5); }
            set { SetContainer(5, value); }
        }
        #endregion Target Containers 
        #region Construction
        [Constructable]
        public ChestItemSpawner(int amount, int minDelay, int maxDelay, string itemName)
            : base(0x1f13)
        {
            ArrayList itemsName = new ArrayList();
            itemsName.Add(itemName.ToLower());
            InitSpawn(amount, TimeSpan.FromMinutes(minDelay), TimeSpan.FromMinutes(maxDelay), itemsName);
        }
        [Constructable]
        public ChestItemSpawner(string itemName)
            : base(0x1f13)
        {
            ArrayList itemsName = new ArrayList();
            itemsName.Add(itemName.ToLower());
            InitSpawn(1, TimeSpan.FromMinutes(20), TimeSpan.FromMinutes(60), itemsName);
        }
        [Constructable]
        public ChestItemSpawner()
            : base(0x1f13)
        {
            ArrayList itemsName = new ArrayList();
            InitSpawn(1, TimeSpan.FromMinutes(20), TimeSpan.FromMinutes(60), itemsName);
        }
        public ChestItemSpawner(int amount, TimeSpan minDelay, TimeSpan maxDelay, ArrayList itemsName)
            : base(0x1f13)
        {
            InitSpawn(amount, minDelay, maxDelay, itemsName);
        }
        public override string DefaultName { get { return "Chest Item Spawner"; } }
        public void InitSpawn(int amount, TimeSpan minDelay, TimeSpan maxDelay, ArrayList itemsName)
        {
            Visible = false;
            Movable = true;
            Running = true;
            m_MinDelay = minDelay;
            m_MaxDelay = maxDelay;
            m_Count = amount;
            m_MyItemNames = itemsName;
            m_MyItems = new ArrayList();              //create new list of items
            DoTimer(TimeSpan.FromSeconds(1));       //spawn in 1 sec 
        }
        public ChestItemSpawner(Serial serial)
            : base(serial)
        {
        }
        #endregion Construction
        [CommandProperty(AccessLevel.GameMaster)]
        public bool IsFull
        {   // broken... needs rework
            get { return m_MyItems.Count >= m_Count; }
        }
        public override void OnDoubleClick(Mobile from)
        {
            from.CloseGump(typeof(ChestItemSpawnerGump));
            ChestItemSpawnerGump g = new ChestItemSpawnerGump(this);
            from.SendGump(g);
        }
        public override void GetProperties(ObjectPropertyList list)
        {
            base.GetProperties(list);

            if (Running)
            {
                list.Add(1060742); // active 

                list.Add(1060656, m_Count.ToString()); // amount to make: ~1_val~ 
                list.Add(1060660, "speed\t{0} to {1}", m_MinDelay, m_MaxDelay); // ~1_val~: ~2_val~ 
            }
            else
            {
                list.Add(1060743); // inactive 
            }
        }
        public override void OnSingleClick(Mobile from)
        {
            base.OnSingleClick(from);

            if (Running)
                LabelTo(from, "[Running]");
            else
                LabelTo(from, "[Off]");
        }
        public void Start()
        {
            if (!Running)
            {
                if (m_MyItemNames.Count > 0)
                {
                    Running = true;
                    DoTimer();
                }
            }
        }
        public void Stop()
        {
            if (Running)
            {
                m_Timer.Stop();
                Running = false;
            }
        }
        private bool IsInContainer(Item item)
        {
            for (int ix = 0; ix < ContainerList.Count; ix++)
                if (ContainerList[ix] != null && ContainerList[ix].Items != null)
                    if (ContainerList[ix].Items.Contains(item))
                        return true;
            return false;
        }
        public void Defrag()
        {
            // first defrag our list of containers
            for (int ix = 0; ix < ContainerList.Count; ix++)
                if (ContainerList[ix] != null && ContainerList[ix].Deleted)
                    ContainerList[ix] = null;

            int deleted = 0;
            if (ValidContainers().Count > 0)
                for (int i = m_MyItems.Count - 1; i >= 0; --i)
                    if (!IsInContainer(m_MyItems[i] as Item))
                    {
                        m_MyItems.RemoveAt(i);
                        deleted++;
                    }

            // something was deleted
            if (deleted > 0)
                InvalidateProperties();
        }
        public void OnTick()
        {
            DoTimer();
            //if (m_Select != 0)
            //    RemoveItems();
            Spawn();
        }
        #region Spawn
        public void Respawn()
        {
            try
            {

                //for (int i = 0; i < m_Count; i++)
                Spawn(total: true);
            }
            catch (Exception ex) { EventSink.InvokeLogException(new LogExceptionEventArgs(ex)); }
        }
        public void Spawn(bool total = false)
        {
            List<Container> validContainers = ValidContainers();

            if (total == true)
                RemoveItems();                      // remove all items
            else
                RemoveItems(validContainers);       // remove only items that are not in 'valid containers'

            // spawn one of each item type
            for (int i = 0; i < AvailableItems(); i++)
            {
                Spawn(i, validContainers);
            }
            //if (m_RandomItem == false)
            //{
            //    // spawn one of each item type
            //    for (int i = 0; i < AvailableItems(); i++)
            //    {
            //        Spawn(i, validContainers);
            //    }
            //}
            //else
            //{
            //    //if there are item to spawn in list 
            //    if (AvailableItems() > 0)
            //    {
            //        if (total)
            //            for (int i = 0; i < AvailableItems(); i++)
            //                Spawn(GetIndexes(validContainers.Count), validContainers); //spawn all by index 
            //        else
            //            Spawn(GetIndexes(validContainers.Count), validContainers); //spawn one by index 
            //    }
            //}
        }
        public void Spawn(string itemName)
        {
            for (int i = 0; i < m_MyItemNames.Count; i++)
            {
                if ((string)m_MyItemNames[i] == itemName)
                {
                    Spawn(i, ValidContainers());
                    break;
                }
            }
        }
        public void Spawn(int index, List<Container> validContainers)
        {
            try
            {
                if (AvailableItems() == 0 || index >= AvailableItems() || validContainers.Count == 0)
                    return;

                Defrag();

                InitItemCache();

                foreach (var container in validContainers)
                    try
                    {
                        // See if we have reached the limit of random items
                        //  ANY display cache items match
                        if (m_RandomItem && CountContainerObjects(container) >= m_Count)
                            continue;

                        Item? dcItem = null;
                        if (m_RandomItem)
                            dcItem = ItemCache[Utility.Random(ItemCache.Count)].Key;
                        else
                            dcItem = ItemCache[index].Key;

                        // See if we have reached the limit for this type of item
                        if (CountContainerObjects(container, dcItem) >= m_Count)
                            continue;

                        if (m_DropChance >= Utility.RandomDouble())
                        {
                            Item? item = Utility.Dupe(dcItem);
                            m_MyItems.Add(item);              //add it to the list 
                            InvalidateProperties();
                            container.DropItem(item);       //spawn it in the container 
                        }
                    }
                    catch (Exception ex) { EventSink.InvokeLogException(new LogExceptionEventArgs(ex)); }

            }
            finally
            {
                foreach (var record in ItemCache)
                    record.Key.Delete();
            }
        }
        #endregion Spawn
        private int DisplayID(Item item)
        {
            return Utility.GetStableHashCode(item.GetType().Name + "_" + item.ItemID.ToString() + "_" + item.Hue.ToString());
        }
        private int CountContainerObjects(Container cont, Item item)
        {
            int itemID = DisplayID(item);
            int count = 0;
            if (cont != null && cont.Items != null && cont.Items.Count > 0)
                foreach (Item contained_item in cont.Items)
                    if (DisplayID(contained_item) == itemID)
                        count++;
            return count;
        }
        private int CountContainerObjects(Container cont)
        {
            int count = 0;
            foreach (var record in ItemCache)
            {
                int itemID = DisplayID(record.Key);
                if (cont != null && cont.Items != null && cont.Items.Count > 0)
                    foreach (Item contained_item in cont.Items)
                        if (DisplayID(contained_item) == itemID)
                            count++;
            }
            return count;
        }
        private List<Container> ValidContainers()
        {
            List<Container> list = new List<Container>();
            foreach (var x in ContainerList)
                if (x != null)
                    list.Add(x);

            Utility.Shuffle(list);

            if (m_Select > 0)
                list = list.Take(m_Select).ToList();

            return list;
        }
        private List<KeyValuePair<Item, int>> ItemCache = new();
        private void InitItemCache()
        {
            //if (m_RandomItem && m_Select != 0)
            //    RemoveItems();

            ItemCache.Clear();
            if (m_MyItemNames != null && m_MyItemNames.Count > 0)
            {
                foreach (object itemName in m_MyItemNames)
                {
                    Type? type = SpawnerType.GetType((string)itemName);
                    if (type != null)
                    {
                        object? o = Activator.CreateInstance(type);
                        if (o is Item item)
                            ItemCache.Add(new KeyValuePair<Item, int>(item, DisplayID(item)));
                        else if (o is IEntity ent)
                            ent.Delete();
                    }
                }
            }

            using SpawnObjectDefinition.Instance? instance = m_LootDefinition?.Create();
            Container? pack = instance?.Root as Container;
            if (pack is { Deleted: false } && pack.PeekItems.Count > 0)
            {
                Item[] contents = pack.PeekItems.ToArray();
                foreach (Item item in contents)
                    pack.RemoveItem(item);

                try
                {
                    foreach (Item item in contents)
                        ItemCache.Add(new KeyValuePair<Item, int>(Utility.Dupe(item), DisplayID(item)));
                }
                finally
                {
                    foreach (Item item in contents)
                        pack.AddItem(item);
                }
            }

            if (m_RandomItem)
                Utility.Shuffle(ItemCache);
        }
        private int AvailableItems()
        {
            int total = 0;
            if (m_MyItemNames != null)
                total += m_MyItemNames.Count;

            total += m_DefinitionItemCount;

            return total;
        }
        public void DoTimer()
        {
            if (!Running)
                return;

            int minSeconds = (int)m_MinDelay.TotalSeconds;
            int maxSeconds = (int)m_MaxDelay.TotalSeconds;

            TimeSpan delay = TimeSpan.FromSeconds(Utility.RandomMinMax(minSeconds, maxSeconds));
            DoTimer(delay);
        }
        public void DoTimer(TimeSpan delay)
        {
            if (!Running)
                return;

            m_End = DateTime.UtcNow + delay;

            if (m_Timer != null)
                m_Timer.Stop();

            m_Timer = new InternalTimer(this, delay);
            m_Timer.Start();
        }
        private class InternalTimer : Timer
        {
            private ChestItemSpawner m_Spawner;

            public InternalTimer(ChestItemSpawner spawner, TimeSpan delay)
                : base(delay)
            {
                Priority = TimerPriority.OneSecond;
                m_Spawner = spawner;
            }

            protected override void OnTick()
            {
                if (m_Spawner != null)
                    if (!m_Spawner.Deleted)
                        m_Spawner.OnTick();
            }
        }
        public int CountItems(string? itemName)
        {

            Defrag();

            int count = 0;

            for (int i = 0; i < m_MyItems.Count; ++i)
                if (Insensitive.Equals(itemName, m_MyItems[i].GetType().Name))
                    ++count;

            return count;
        }

        #region Remove Items
        public void RemoveItems(string itemName)
        {
            Defrag();

            itemName = itemName.ToLower();

            for (int i = 0; i < m_MyItems.Count; ++i)
            {
                object? o = m_MyItems[i];

                if (Insensitive.Equals(itemName, o.GetType().Name))
                {
                    if (o is Item)
                        ((Item)o).Delete();

                }
            }

            InvalidateProperties();
        }
        public void RemoveItems()
        {
            Defrag();

            for (int i = 0; i < m_MyItems.Count; ++i)
            {
                object? o = m_MyItems[i];

                if (o is Item item)
                {
                    if (item.Parent is Container c)
                        c.RemoveItem(item);
                    item.Delete();
                }
            }

            InvalidateProperties();
        }
        public void RemoveItems(List<Container> validContainers)
        {
            List<Container> allContainers = new(ContainerList);

            var result = allContainers.Except(validContainers).ToList();

            Defrag();

            foreach (var container in result)
                if (container != null)
                    RemoveItems(container);

            InvalidateProperties();
        }
        public void RemoveItems(Container cont)
        {
            for (int i = 0; i < m_MyItems.Count; ++i)
            {
                object? o = m_MyItems[i];

                if (o is Item item)
                {
                    if (item.Parent == cont)
                    {
                        cont.RemoveItem(item);
                        item.Delete();
                    }
                }
            }

            InvalidateProperties();
        }
        #endregion Remove Items

        public override void OnDelete()
        {
            base.OnDelete();
            try
            {
                RemoveItems();
            }
            catch (Exception ex) { EventSink.InvokeLogException(new LogExceptionEventArgs(ex)); }
            if (m_Timer != null)
                m_Timer.Stop();

        }

        public override void Serialize(GenericWriter writer)
        {
            base.Serialize(writer);

            writer.Write(DefinitionSaveVersion);
            writer.Write(m_LootDefinition?.Text);
            if (m_LootDefinition != null)
                writer.WriteEncodedInt(m_DefinitionItemCount);

            // version 6 - added container list
            for (int ix = 0; ix < ContainerList.Count; ix++)
                // we write the nulls too. May want to optimize this
                writer.Write(ContainerList[ix]);
            writer.Write(m_Select);
            //writer.Write(m_LootPackChance);

            // version 4 - removed in version 5
            //writer.Write(m_LastChange);

            // version 2
            writer.Write(m_DropChance);

            // version 1
            writer.Write(m_RandomItem);

            // version 0
            //writer.Write(m_Container); // obsolete in version 6
            writer.Write(m_MinDelay);
            writer.Write(m_MaxDelay);
            writer.Write(m_Count);
            // obsolete in version 3
            //writer.Write(Running);

            if (Running)
                writer.Write(m_End - DateTime.UtcNow);

            writer.Write(m_MyItemNames.Count);

            for (int i = 0; i < m_MyItemNames.Count; ++i)
                writer.Write((string)m_MyItemNames[i]);

            writer.Write(m_MyItems.Count);

            for (int i = 0; i < m_MyItems.Count; ++i)
            {
                object? o = m_MyItems[i];

                if (o is Item)
                    writer.Write((Item)o);
                else
                    writer.Write(Serial.MinusOne);
            }
        }
        public override void Deserialize(GenericReader reader)
        {
            base.Deserialize(reader);

            int version = reader.ReadInt();

            switch (version)
            {
                case DefinitionSaveVersion:
                case 7:
                    m_LootDefinition = SpawnObjectDefinition.Read(reader.ReadString(), mobile: false);
                    if (m_LootDefinition != null)
                        m_DefinitionItemCount = reader.ReadEncodedInt();
                    goto case 6;
                case 6:
                    {   // read back the list - may contain nulls
                        for (int ix = 0; ix < ContainerList.Count; ix++)
                            ContainerList[ix] = reader.ReadItem() as Container;
                        if (version < DefinitionSaveVersion)
                            LegacyLootPack = reader.ReadItem() as Container;
                        m_Select = reader.ReadUShort();
                        //m_LootPackChance = reader.ReadDouble();
                        goto case 5;
                    }
                case 5:
                    {
                        goto case 3; // skip version 4
                    }
                case 4:
                    {
                        //m_LastChange = reader.ReadString();
                        base.LastChange = reader.ReadString();
                        goto case 3;
                    }
                case 3:
                    {
                        goto case 2;
                    }
                case 2:
                    {
                        m_DropChance = reader.ReadDouble();
                        goto case 1;
                    }

                case 1:
                    {
                        m_RandomItem = reader.ReadBool();
                        goto case 0;
                    }
                case 0:
                    {
                        if (version < 6)
                        {
                            Container c /*m_Container*/ = reader.ReadItem() as Container;
                            ContainerList[0] = c;
                        }
                        m_MinDelay = reader.ReadTimeSpan();
                        m_MaxDelay = reader.ReadTimeSpan();
                        m_Count = reader.ReadInt();
                        if (version < 3)
                            Running = reader.ReadBool();

                        if (Running)
                        {
                            TimeSpan delay = reader.ReadTimeSpan();
                            DoTimer(delay);
                        }

                        int size = reader.ReadInt();

                        m_MyItemNames = new ArrayList(size);

                        for (int i = 0; i < size; ++i)
                        {
                            string? typeName = reader.ReadString();

                            if (version < 6)
                            {   // convert the kooky serial string to an actual lootpack
                                int result = 0;
                                if (SpawnerType.GetType(typeName) == null)
                                    if (Utility.StringToInt(typeName, ref result))
                                        if (reader.ResolveEntity(result) is Container pack)
                                        {
                                            System.Diagnostics.Debug.Assert(LegacyLootPack == null);
                                            LegacyLootPack = pack;
                                            continue;
                                        }
                            }
                            // make sure it's a valid type
                            if (SpawnerType.GetType(typeName) != null)
                                m_MyItemNames.Add(typeName);
                            else
                                ;

                            //if (ChestItemSpawnerType.GetType(typeName) == null && ChestItemSpawnerType.GetLootPack(typeName) == null)
                            //{
                            //    ; // this is a bad loot spawner. It will be picked up elsewhere (OnLoad())
                            //      // This may be a bug in loot packs getting deleted. So far the codelooks good, but I'm tracking it.
                            //      //	In any case, we are logging this and can investegate/delete the spawner.
                            //}
                        }

                        int count = reader.ReadInt();

                        m_MyItems = new ArrayList(count);

                        for (int i = 0; i < count; ++i)
                        {
                            IEntity? e = reader.ReadEntity();

                            if (e != null)
                                m_MyItems.Add(e);
                        }
                    }
                    break;
            }

            if (version < 6)
            {
                if (Name == "ChestItemSpawner")
                    Name = null;
            }

            NormalizeContainerList();
        }
        private void NormalizeContainerList()
        {
            if (ContainerList == null)
                ContainerList = new List<Container>(6);

            while (ContainerList.Count < 6)
                ContainerList.Add(null);

            if (ContainerList.Count > 6)
                ContainerList.RemoveRange(6, ContainerList.Count - 6);
        }
    }
}