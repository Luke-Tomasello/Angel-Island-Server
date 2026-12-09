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

/* Scripts\Engines\Misc\MirrorFelucca.cs
 * CHANGELOG
 *  12/9/2026, Adam (Console output)
 *      Route console output through Utility.Monitor.
 *  12/3/2026, Adam (ScrubUndefinedRegions)
 *      Extract PatchV199's "Custom Region" cleanup into MirrorFelucca.ScrubUndefinedRegions(): delete and unregister
 *      any still-default-named "Custom Region" controllers and regions, world-wide (not just one facet). PatchV199
 *      and the [F2T command both call it before the mirror, so [F2T now matches PatchV199's behavior.
 *      Add mirror, format, and legacy roster modes and save the created objects.
 *      Clear the rebuildable Trammel footprint before copying and keep legacy guessing in the roster command.
 *      Copy lamps with their addon roots and skip loose internal lights.
 *      Keep live guildstones on their own facet and exclude them from duplication.
 *      Detach cauldron liquid shared with Felucca before clearing an old Trammel copy.
 *      Install the West Britain giving stone only on the standalone Test Center shard.
 *      Keep the startup setup path for PatchV199 and preserve independent Trammel objects during a staff rebuild.
 *  11/30/2026, Adam (FreezeDry event mirrors)
 *      Protect installed Trammel events and restore Felucca-only packages under separate receipts.
 *  11/29/2026, Adam (Door duplication)
 *      Reclaim shared Felucca house doors before deleting the old Trammel addons.
 *  11/28/2026, Adam
 *      Count unsupported functional dupes as copy failures.
 *      Exclude personal storage, redeemable rewards, docked boats, and ownership-bound controllers.
 *  11/27/2026, Adam
 *      Discover attachments through the shared ownership walk and match each to its owner's duplicate.
 *      Mirror placed containers without copying their contents as loose items.
 *  11/25/2026, Adam
 *      Use one table of protected rectangles for the Trammel wipe and Felucca copy.
 *      Protect the Test Center portal footprint on both facets, including during fixture setup.
 *      Report one failed addon per type before canceling the rebuild.
 *      Copy marked attachments with their owners and index them for the map-wide relink.
 *      Keep Felucca-owned attachments from older mirrors out of the Trammel wipe.
 *  11/24/2026, Adam
 *      F2T rebuilds Trammel with functional addons, preserves the starting area, and installs Test Center fixtures.
 *      The addon-component -> Static flatten now calls the shared DupeUtility.FlattenComponentToStatic
 *      (was an inline new Static + CopyProperties); behavior unchanged, one flatten implementation shared.
 *  11/24/2026, Adam
 *      Relink and validate now use the shared, authoritative Utility.ItemReferenceProperties walk and
 *      the shared DupeUtility.ValidateDupe (map-aware), instead of local reflection copies. Behavior of
 *      the mirror is unchanged; the validator is now map-aware (tells an intentionally shared reference
 *      from a failed relink) and ValidateDupe takes the itemMap.
 *  4/23/2026, Adam
 *      Initial version
 */

using Server.Commands;
using Server.Diagnostics;
using Server.Engines.ChampionSpawn;
using Server.Items;
using Server.Mobiles;
using Server.Multis;
using Server.Multis.StaticHousing;
using Server.Network;
using Server.Regions;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml;
using static Server.Multis.StaticHousing.StaticHouseHelper;

namespace Server.Engines
{
    public static partial class MirrorFelucca
    {
        private const string StartingAreaRegionName = "New Player Starting Zone";
        private static readonly Rectangle2D[] ProtectedAreas =
        {
            Utility.WorldMap.NewPlayerStartingArea,
            new Rectangle2D(1168, 3622, 8, 6), // Test Center portals, through (1175, 3627) inclusive
        };
        private static readonly Point3D[] TestCenterPortalLocations = { new Point3D(1173, 3625, 5), new Point3D(1172, 3625, 5) };

        public static void Initialize()
        {
            CommandSystem.Register("F2T", AccessLevel.Owner, F2T_OnCommand);
            CommandSystem.Register("FeluccaToTrammel", AccessLevel.Owner, F2T_OnCommand);
        }

        [Usage("F2T -mirror | -format | -roster")]
        [Description("Install, format, or adopt a roster for the Felucca mirror on Trammel.")]
        private static void F2T_OnCommand(CommandEventArgs e)
        {
            if (Core.RuleSets.LoginServerRules())
            {
                e.Mobile.SendMessage("F2T is available on game shards.");
                return;
            }

            const string usage = "Usage: [F2T -mirror | -format | -roster";
            if (e.Length != 1)
            {
                e.Mobile.SendMessage(usage);
                return;
            }

            FreezeDryPackage.RunCommand(e.Mobile, "F2T", () => e.GetString(0).ToLowerInvariant() switch
            {
                "-mirror" => $"F2T: mirror installed with {MirrorToTrammel(e)} updates. Save the world to keep its roster.",
                "-format" => FormatMirror(),
                "-roster" => AdoptMirror(),
                _ => usage
            });
        }

        public static string DataFileName { get { return Path.Combine(Core.DataDirectory, "StaticRegions.xml"); } }
        public static string SaveFileName = "Saves/StaticRegions.xml";

        public static int MirrorToTrammel(CommandEventArgs e)
        {
            Mobile? m = e?.Mobile;
            bool initialSetup = m == null; // PatchV199 sets up a world for the first time.
            if (FindRoster() != null)
            {
                if (initialSetup)
                    return 0;
                throw new InvalidOperationException("Felucca has already been mirrored. Run [F2T -format first.");
            }

            Utility.Monitor.WriteLine("MirrorFelucca: starting Felucca -> Trammel mirror...");

            CustomHousingAreaSnapshot housing = CaptureCustomHousingArea();
            var displays = housing.Houses.Select(house => (house.HouseLocation, house.HouseBlueprintID)).ToHashSet();
            HashSet<BaseHouse> protectedHouses = BaseHouse.Instances.Keys.Where(house =>
                !house.Deleted && house.Map == Map.Trammel && house.Owner is PlayerMobile owner &&
                (owner.AccessLevel == AccessLevel.Player || house is not StaticHouse display ||
                    !displays.Contains((display.Location, display.HouseBlueprintID)))).ToHashSet();

            bool InProtectedHouse(Point3D location, int height) =>
                protectedHouses.Count != 0 &&
                BaseHouse.FindHouseAt(location, Map.Trammel, height, parcel: true) is BaseHouse house &&
                protectedHouses.Contains(house);

            bool ProtectedPlacement(Point3D location) => IsProtectedLocation(location) || InProtectedHouse(location, 16);

            var events = FreezeDryPackage.PrepareFeluccaEventMirrors(ProtectedPlacement);
            NetState.FlushAll();
            bool pause = !NetState.IsPaused;
            if (pause)
                NetState.Pause();
            try
            {
                HashSet<IEntity> existing = new(WorldEntities(), ReferenceEqualityComparer.Instance);
                var roster = new MirrorRoster();
                bool installed = false;
                try
                {
                    MirrorSetupResult setup;
                    MirrorResult result;
                    FreezeDryPackage.SetFeluccaMirrorBaseline(events, baseline: true);
                    try
                    {
                        (setup, result) = RebuildTrammel(events, roster, initialSetup, housing, protectedHouses, InProtectedHouse);
                    }
                    finally
                    {
                        try { FreezeDryPackage.SetFeluccaMirrorBaseline(events, baseline: false); }
                        finally { RecordMirrorMembers(roster, existing); }
                    }

                    int restored = FreezeDryPackage.RestoreMirroredEvents(events, roster);
                    installed = true;
                    MirrorFeluccaReport.Output(m, setup, result);
                    return result.TotalUpdated + restored;
                }
                finally
                {
                    if (!installed && roster.Members.Count == 0 && !OwnedRegions(roster).Any() && !MirrorEventCopies(roster).Any())
                        roster.Delete();
                }
            }
            finally
            {
                if (pause)
                    NetState.Resume();
            }
        }

        /// <summary>
        /// Delete and unregister any still-default-named custom regions -- those left with the placeholder name
        /// "Custom Region" -- world-wide (the name is the only discriminator; there is no facet filter). These are
        /// leftover, unconfigured custom regions and their controllers. Returns the number scrubbed. Called by the
        /// [F2T command and by PatchV199 before the Felucca -> Trammel rebuild.
        /// </summary>
        public static int ScrubUndefinedRegions() => ScrubUndefinedRegions(null);

        private static int ScrubUndefinedRegions(Func<Point3D, int, bool>? inProtectedHouse)
        {
            int count = 0;
            HashSet<Region> protectedRegions = new();

            foreach (Item item in World.Items.Values)
                if (item is CustomRegionControl crc)
                    if (crc.CustomRegion is StaticRegion sr && sr.Name == "Custom Region")
                    {
                        if ((crc.Map == Map.Felucca || crc.Map == Map.Trammel) && IsProtectedLocation(crc.Location) ||
                            crc.Map == Map.Trammel && inProtectedHouse?.Invoke(crc.Location, crc.ItemData.Height) == true)
                        {
                            protectedRegions.Add(sr);
                            continue;
                        }

                        crc.Registered = false;
                        crc.Delete();
                        count++;
                    }

            foreach (Region region in Region.Regions)
            {
                if (region is StaticRegion sRegion)
                {
                    if (sRegion.Name == "Custom Region" && !protectedRegions.Contains(sRegion) &&
                        !((sRegion.Map == Map.Felucca || sRegion.Map == Map.Trammel) &&
                            sRegion.Coords.Any(area => ProtectedAreas.Any(rectangle => rectangle.Intersects(area)))))
                    {
                        sRegion.Registered = false;
                        count++;
                    }
                }
            }

            return count;
        }

        private static (MirrorSetupResult Setup, MirrorResult Result) RebuildTrammel(
            FreezeDryPackage.FeluccaEventMirror[] events, MirrorRoster roster, bool initialSetup,
            CustomHousingAreaSnapshot housing, HashSet<BaseHouse> protectedHouses, Func<Point3D, int, bool> inProtectedHouse)
        {
            StaticRegion startingRegion = GetStartingAreaRegion();
            HashSet<Item> protectedTrammelItems = GetProtectedItems(Map.Trammel);
            foreach (BaseHouse house in protectedHouses)
            {
                protectedTrammelItems.Add(house);
                if (house.Sign != null)
                    protectedTrammelItems.Add(house.Sign);
                protectedTrammelItems.UnionWith(house.Doors.OfType<Item>());
                protectedTrammelItems.UnionWith(house.Addons.OfType<Item>());
                protectedTrammelItems.UnionWith(house.LockDowns.OfType<Item>());
                protectedTrammelItems.UnionWith(house.Secures.OfType<SecureInfo>().Select(secure => secure.Item));
            }
            if (protectedHouses.Count != 0)
                protectedTrammelItems.UnionWith(World.Items.Values.Where(item =>
                    !item.Deleted && item.Map == Map.Trammel && item.Parent == null &&
                    inProtectedHouse(item.Location, item.ItemData.Height)).Select(GetWorldItem));

            protectedTrammelItems.UnionWith(CollectMirrorGraph(protectedTrammelItems).OfType<Item>());
            HashSet<Item> protectedFeluccaItems = GetProtectedItems(Map.Felucca);
            HashSet<Item> ineligibleItems = CalcIneligibleItems();
            ineligibleItems.UnionWith(events.SelectMany(plan => plan.Source.Members).OfType<Item>());
            var ownedItems = CollectOwnedItems(ineligibleItems);
            Item[] sources = World.Items.Values
                .Where(item => ShouldCopy(item, ineligibleItems, protectedFeluccaItems) &&
                    !inProtectedHouse(item.Location, item.ItemData.Height)).ToArray();
            housing.Houses.RemoveAll(house => inProtectedHouse(house.HouseLocation, 16));

            // Construct and check addon graphs before changing the destination.
            Dictionary<BaseAddon, BaseAddon> addons = PrepareAddons(sources);
            try
            {
                foreach (BaseHouseDoorAddon source in addons.Keys.OfType<BaseHouseDoorAddon>())
                    source.ReclaimDoorFromOldMirror();

                MirrorSetupResult setup = new MirrorSetupResult
                {
                    CustomHousesCaptured = housing.Houses.Count,
                    ProtectedItemsPreserved = protectedTrammelItems.Count,
                    IneligibleItems = ineligibleItems.Count
                };
                if (!initialSetup)
                    setup.UndefinedRegionsScrubbed = ScrubUndefinedRegions(inProtectedHouse);

                setup.RegionsUnregistered = UnregisterTrammelRegions(startingRegion, protectedTrammelItems);
                setup.TrammelItemsDeleted = WipeTrammel(protectedTrammelItems, protectedFeluccaItems, ownedItems, inProtectedHouse);

                int regionsBefore = Region.Regions.Count;
                LoadTrammelRegions(SaveFileName, false, roster.RestoreId, out bool loadedDefinitions);
                if (!loadedDefinitions)
                    LoadTrammelRegions(DataFileName, true, roster.RestoreId, out _);
                if (!StaticRegion.XmlDatabase.Contains(startingRegion))
                    StaticRegion.XmlDatabase.Add(startingRegion);
                startingRegion.ShardConfig = Spawner.ShardConfig.Core;
                startingRegion.Registered = true;
                setup.RegionsLoaded = Region.Regions.Count - regionsBefore;

                return (setup, FeluccaToTrammel(sources, housing, addons, ownedItems));
            }
            finally
            {
                foreach (BaseAddon addon in addons.Values)
                    addon.Delete();
            }
        }

        private static Dictionary<BaseAddon, BaseAddon> PrepareAddons(IEnumerable<Item> sources)
        {
            Dictionary<BaseAddon, BaseAddon> copies = new();
            Dictionary<Type, BaseAddon> failedByType = new();
            try
            {
                foreach (BaseAddon source in sources.OfType<BaseAddon>())
                {
                    Item? copy = DupeUtility.Dupe(source, DupeUtility.DupeFlags.None);
                    if (copy is not BaseAddon addon || !source.HasMatchingComponents(addon))
                    {
                        if (copy != source)
                            copy?.Delete();
                        failedByType.TryAdd(source.GetType(), source);
                        continue;
                    }

                    copies.Add(source, addon);
                    addon.Map = Map.Internal;
                }

                if (failedByType.Count != 0)
                {
                    string details = string.Join(", ", failedByType.Values.Select(addon =>
                        $"{addon.GetType().Name} {addon.Serial} at {addon.Location}"));
                    throw new InvalidOperationException($"Trammel was left intact. Could not copy addon types: {details}.");
                }

                return copies;
            }
            catch
            {
                foreach (BaseAddon addon in copies.Values)
                    addon.Delete();
                throw;
            }
        }

        public static class MirrorFeluccaReport
        {
            public static void Output(Mobile? m, MirrorSetupResult setup, MirrorResult mirror)
            {
                foreach (string line in BuildLines(setup, mirror))
                {
                    Utility.Monitor.WriteLineFormat("MirrorFelucca: {0}", line);

                    if (m != null)
                        m.SendMessage(line);
                }
            }

            private static IEnumerable<string> BuildLines(MirrorSetupResult setup, MirrorResult mirror)
            {
                yield return mirror.ItemsFailed == 0 ? "Trammel conversion complete." : "Trammel conversion completed with item copy failures.";
                yield return string.Format("protected item roots preserved: {0}", setup.ProtectedItemsPreserved);
                yield return string.Format("ineligible items skipped: {0}", setup.IneligibleItems);
                if (setup.UndefinedRegionsScrubbed != 0)
                    yield return $"scrubbed {setup.UndefinedRegionsScrubbed} undefined Custom Region objects.";
                yield return string.Format("regions unregistered: {0}", setup.RegionsUnregistered);
                yield return string.Format("Trammel static regions loaded: {0}", setup.RegionsLoaded);
                yield return string.Format("objects cleared from Trammel: {0}", setup.TrammelItemsDeleted);

                yield return string.Format("items considered: {0}", mirror.ItemsConsidered);
                yield return string.Format("items copied from Felucca: {0}", mirror.ItemsCopied);
                yield return string.Format("items failed: {0}", mirror.ItemsFailed);

                yield return string.Format("custom houses captured: {0}", setup.CustomHousesCaptured);
                yield return string.Format("custom houses rebuilt: {0}", mirror.CustomHousesRebuilt);
                yield return string.Format("functional addons copied: {0}", mirror.AddonsCopied);
                yield return string.Format("Test Center stones and portals configured: {0}", mirror.TestCenterFixturesConfigured);

                yield return string.Format("general item references relinked: {0}", mirror.GeneralRelinked);
                yield return string.Format("spawners defragged: {0}", mirror.SpawnersDefragged);
                yield return string.Format("total updated: {0}", mirror.TotalUpdated);
            }
        }
        private static HashSet<Item> CalcIneligibleItems()
        {
            HashSet<Item> list = new();

            // spawned items
            foreach (Spawner s in Spawner.Instances)
            {
                if (s == null)
                    continue;

                var items = s.GetItems();
                if (items != null)
                {
                    foreach (Item item in items)
                        list.Add(item);
                }
            }

            // Champ Engines
            foreach (ChampEngine engine in ChampEngine.Instances)
            {   // these are the alter, platform, skulls, etc.
                DecomposeItems(engine.GetItems(), list);
            }

            // Tents
            foreach (KeyValuePair<BaseHouse, bool> bh in BaseHouse.Instances)
            {   // roof, walls, backpack, bed roll, etc.
                if (bh.Key is Tent tent)
                    DecomposeItems(tent.GetItems(), list);

                if (bh.Key is SiegeTent siegeTent)
                    DecomposeItems(siegeTent.GetItems(), list);
            }

            return list;
        }
        private static Dictionary<Serial, (Item Owner, Utility.OwnedItemAttachment Attachment)> CollectOwnedItems(HashSet<Item> ineligibleItems)
        {
            Dictionary<Serial, (Item Owner, Utility.OwnedItemAttachment Attachment)> ownedItems = new();
            foreach (Item owner in World.Items.Values)
            {
                if (owner.Deleted || owner.Map != Map.Felucca)
                    continue;

                foreach (Utility.OwnedItemAttachment attachment in Utility.OwnedItemAttachments(owner))
                {
                    ineligibleItems.Add(attachment.Item);
                    ownedItems.TryAdd(attachment.Item.Serial, (owner, attachment));
                }
            }

            return ownedItems;
        }

        private static void DecomposeItems(IEnumerable<Item> items, HashSet<Item> list)
        {
            if (items == null || list == null)
                return;

            foreach (Item item in items)
                DecomposeItemGraph(item, list);
        }
        private static void DecomposeItemGraph(Item item, HashSet<Item> list)
        {
            if (item == null || item.Deleted)
                return;

            // Always add the item itself: backpack, rug, addon, component, etc.
            if (!list.Add(item))
                return;

            if (item is not BaseAddon addon)
                return;

            foreach (Utility.OwnedItemAttachment attachment in Utility.OwnedItemAttachments(addon))
            {
                DecomposeItemGraph(attachment.Item, list);

                // Some components point to another addon; decompose that addon too.
                if (attachment.Item is AddonComponent { Addon: { } componentOwner } && componentOwner != addon)
                    DecomposeItemGraph(componentOwner, list);
            }
        }
        public static void LoadRegions()
        {
            if (LoadTrammelRegions(SaveFileName, false) == 0)
                LoadTrammelRegions(DataFileName, true);
        }
        public static int LoadTrammelRegions(string fileName, bool initRegistration) =>
            LoadTrammelRegions(fileName, initRegistration, null, out _);

        private static int LoadTrammelRegions(string fileName, bool initRegistration, string? rosterId, out bool loadedDefinitions)
        {
            loadedDefinitions = false;
            int count = 0;

            try
            {
                if (!File.Exists(fileName))
                    return 0;

                Utility.Monitor.WriteFormat("Loading Trammel static regions from \"{0}\"...\n", Utility.GetShortPath(fileName));

                XmlDocument xmlDoc = new XmlDocument();
                xmlDoc.Load(fileName);

                XmlElement? xmlRoot = xmlDoc["StaticRegions"];

                if (xmlRoot == null)
                    return 0;

                foreach (XmlElement xmlElem in xmlRoot.GetElementsByTagName("region"))
                {
                    if (xmlElem.GetAttribute("type") != "StaticRegion")
                        continue;

                    if (!string.Equals(xmlElem.GetAttribute("map"), "Felucca", StringComparison.OrdinalIgnoreCase))
                        continue;

                    string name = xmlElem.GetAttribute("name");

                    if (ShouldSkipMirroredRegion(name))
                        continue;

                    xmlElem.SetAttribute("map", "Trammel");

                    StaticRegion region = new StaticRegion();
                    region.Load(xmlElem);
                    loadedDefinitions = true;
                    if (rosterId != null)
                    {
                        if (region.Name == StartingAreaRegionName ||
                            StaticRegion.XmlDatabase.Any(existing => existing.Map == Map.Trammel && SameRegionFootprint(existing, region)))
                            continue;
                        region.MirrorRosterId = rosterId;
                    }

                    if (initRegistration)
                        region.Registered = Spawner.ShouldShardEnable(region.ShardConfig);
                    else
                        region.Registered = region.WasRegistered;

                    StaticRegion.XmlDatabase.Add(region);
                    count++;
                }

                Utility.Monitor.WriteLineFormat("Done! Loaded {0} Trammel static region(s).", count);
            }
            catch (Exception ex)
            {
                EventSink.InvokeLogException(new LogExceptionEventArgs(ex));
            }

            return count;
        }
        private static bool ShouldSkipMirroredRegion(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return false;

            //if (string.Equals(name, "Jail", StringComparison.OrdinalIgnoreCase))
            //    return true;

            //if (string.Equals(name, "Angel Island", StringComparison.OrdinalIgnoreCase))
            //    return true;

            return false;
        }
        private static int UnregisterTrammelRegions(StaticRegion startingRegion, HashSet<Item> protectedItems)
        {
            HashSet<Region> preserved = new() { startingRegion };
            foreach (Item item in protectedItems)
            {
                if (item is CustomRegionControl custom && custom.CustomRegion != null)
                    preserved.Add(custom.CustomRegion);
                else if (item is StaticRegionControl control && control.StaticRegion != null)
                    preserved.Add(control.StaticRegion);
                else if (item is BaseHouse { Region: { } region })
                    preserved.Add(region);
            }

            Region[] regions = new Region[Region.Regions.Count];
            Region.Regions.CopyTo(regions, 0);
            int count = 0;
            foreach (Region region in regions)
            {
                if (region == null || region.Map != Map.Trammel || preserved.Contains(region))
                    continue;

                Region.RemoveRegion(region);
                count++;
            }

            StaticRegion.XmlDatabase.RemoveAll(region => region.Map == Map.Trammel && !preserved.Contains(region));
            return count;
        }

        private static MirrorResult FeluccaToTrammel(Item[] sources, CustomHousingAreaSnapshot cha,
            Dictionary<BaseAddon, BaseAddon> addons,
            Dictionary<Serial, (Item Owner, Utility.OwnedItemAttachment Attachment)> ownedItems)
        {
            // Result object capturing metrics for this mirror operation
            MirrorResult result = new MirrorResult();

            // Mapping of original Felucca item serial -> duplicated Trammel item
            // This is the backbone of all post-duplication fixups
            Dictionary<Serial, Item> itemMap = new Dictionary<Serial, Item>();

            HashSet<Type> seenNullDupes = new HashSet<Type>();

            // Duplicate eligible world items and record the source owners for the attachment pass.
            foreach (Item item in sources)
            {
                if (item.Deleted)
                    continue;

                if (item is BaseAddon sourceAddon)
                {
                    BaseAddon addon = addons[sourceAddon];
                    addon.MoveToWorld(sourceAddon.Location, Map.Trammel);
                    addons.Remove(sourceAddon);
                    itemMap.Add(sourceAddon.Serial, addon);
                    result.ItemsConsidered++;
                    result.ItemsCopied++;
                    result.AddonsCopied++;
                    continue;
                }

                // Track all items we attempt to process
                result.ItemsConsidered++;

                // Temporarily unregister region controllers to avoid duplication side-effects
                bool wasRegistered = UnregisterRegionController(item);

                // Perform the duplication
                Item? newItem = DupeUtility.Dupe(item);

                // Handle failure case (rare but important for diagnostics)
                if (newItem == null)
                {
                    result.ItemsFailed++;

                    Type t = item.GetType();

                    if (seenNullDupes.Add(t))
                    {
                        Utility.Monitor.WriteLineFormat(
                            "MirrorFelucca ERROR: Dupe returned null for {0} (Serial: {1}, Map: {2}, Location: {3})",
                            item.GetType().FullName,
                            item.Serial,
                            item.Map,
                            item.Location);
                    }

                    RestoreSourceRegistration(item, wasRegistered);
                    continue;
                }

                // Successful duplication
                result.ItemsCopied++;

                // Record mapping for later fixup phase
                itemMap[item.Serial] = newItem;

                // Remap item to Trammel and restore region controller state
                RemapItemToTrammel(newItem);
                RestoreRegionControllerRegistration(item, newItem, wasRegistered);
            }

            // --- Phase 2a: Rebuild Custom Housing Area ---
            Utility.Monitor.WriteLine("MirrorFelucca: rebuilding Custom Housing Area...");
            result.CustomHousesRebuilt = RebuildCustomHousingArea(cha);
            Utility.Monitor.WriteLineFormat(
                "MirrorFelucca: rebuilt {0} custom house display(s).",
                result.CustomHousesRebuilt);

            // Install the map's fixed fixtures and repair relationships to the new objects.
            result.TestCenterFixturesConfigured = EnsureTestCenterFixtures(itemMap);

            LogHelper logger = new LogHelper("Link Failures.log", overwrite: true, sline: true, quiet: true);
            HashSet<Item> jumpList = new HashSet<Item>();
            foreach (var owned in ownedItems)
            {
                (Item owner, Utility.OwnedItemAttachment attachment) = owned.Value;
                if (!itemMap.TryGetValue(owner.Serial, out Item copy) || copy.GetType() != owner.GetType())
                    continue;

                if (attachment.FindOn(copy) is Item { Deleted: false } attached && attached.Serial != owned.Key
                    && attached.Map == copy.Map)
                {
                    itemMap.TryAdd(owned.Key, attached);
                }
                else
                {
                    logger.Log($"Owned item {owned.Key} was not copied with {owner}.{attachment.Name}.");
                    jumpList.Add(owner);
                }
            }

            result.GeneralRelinked = RelinkItemReferences(itemMap);

            #region Validate Dupe
            foreach (var kvp in itemMap)
            {
                Item? source = World.FindItem(kvp.Key);   // original serial
                Item dest = kvp.Value; // cloned item

                if (!ValidateDupe(source, dest, itemMap, logger, jumpList))
                {
                    ; // log / break / debug
                }
            }
            if (World.GetAdminAcct() is PlayerMobile admin)
            {
                admin.JumpIndex = 0;
                admin.JumpList = new ArrayList(jumpList.ToArray());
            }
            logger.Finish();
            #endregion Validate Dupe

            // --- Phase 2d: Defrag spawners to clean up any fragmentation from item moves during relinking ---
            result.SpawnersDefragged = DefragSpawners(itemMap);

            return result;
        }

        private static int EnsureTestCenterFixtures(Dictionary<Serial, Item> itemMap)
        {
            int configured = 0;
            if (Core.RuleSets.TestCenterRules() && !IsProtectedLocation(TestCenterStone.WestBritainBankLocation))
            {
                new TestCenterStone().MoveToWorld(TestCenterStone.WestBritainBankLocation, Map.TestCenter);
                configured++;
            }

            foreach (Point3D point in TestCenterPortalLocations)
            {
                if (IsProtectedLocation(point))
                    continue;

                EnsureTestCenterPortal(Map.Felucca, point, Map.TestCenter, new Point3D(1420, 1698, 0),
                    TestCenterTeleporter.TestCenterMode.To);
                EnsureTestCenterPortal(Map.TestCenter, point, Map.Felucca, new Point3D(1171, 3627, 0),
                    TestCenterTeleporter.TestCenterMode.From);
                configured += 2;
            }

            Item? sign = World.FindItem(0x4004118A);
            if (sign != null && sign.Map == Map.Felucca && itemMap.TryGetValue(sign.Serial, out Item? copy))
            {
                sign.Name = "Test Center";
                copy.Name = "Felucca";
            }

            return configured;
        }

        private static void EnsureTestCenterPortal(Map map, Point3D location, Map destinationMap, Point3D destination,
            TestCenterTeleporter.TestCenterMode mode)
        {
            List<Item> portals = Utility.FindItemAt(location, map, typeof(Teleporter), lenientZ: 2);
            TestCenterTeleporter portal = portals.OfType<TestCenterTeleporter>().FirstOrDefault() ?? new TestCenterTeleporter();
            foreach (Item other in portals)
                if (other != portal)
                    other.Delete();

            portal.Mode = mode;
            portal.MapDest = destinationMap;
            portal.PointDest = destination;
            portal.NoGhosts = mode == TestCenterTeleporter.TestCenterMode.To;
            portal.Running = true;
            portal.MoveToWorld(location, map);
        }

        private static int RebuildCustomHousingArea(CustomHousingAreaSnapshot cha)
        {
            if (cha == null || cha.Houses == null)
                return 0;

            int rebuilt = 0;

            foreach (CustomHousingHouseSnapshot h in cha.Houses)
            {
                if (string.IsNullOrEmpty(h.HouseBlueprintID))
                    continue;

                // 1. Create StaticHouse from h.HouseBlueprintID
                HouseBlueprint blueprint = StaticHouseHelper.GetBlueprint(h.HouseBlueprintID);
                if (blueprint == null)
                    continue;

                StaticHouse house = new StaticHouse(World.GetAdminAcct(), blueprint);
                if (house == null)
                    continue;

                // 2. Move it to h.HouseLocation on Map.Trammel
                house.MoveToWorld(h.HouseLocation, Map.Trammel);

                // 3. Create PlayerVendor at h.VendorLocation on 
                PlayerVendor pv = new PlayerVendor(World.GetAdminAcct(), house);
                pv.MoveToWorld(h.VendorLocation, Map.Trammel);

                // 4. Set vendor owner/admin/staff-owned/facing south
                pv.IsStaffOwned = true;
                pv.Direction = h.VendorDirection;

                // 5. Add 10 deeds from house.GetDeed() to vendor backpack
                for (int ix = 0; ix < 10; ix++)
                    pv.AddToBackpack(house.GetDeed());

                rebuilt++;
            }

            return rebuilt;
        }
        private static int RelinkItemReferences(Dictionary<Serial, Item> itemMap)
        {
            int count = 0;

            foreach (KeyValuePair<Serial, Item> kvp in itemMap)
            {
                Item? source = World.FindItem(kvp.Key);
                Item dest = kvp.Value;

                if (source == null || source.Deleted || dest == null || dest.Deleted)
                    continue;

                count += RelinkItemReferences(source, dest, itemMap);
            }

            return count;
        }
        private static int RelinkItemReferences(Item source, Item dest, Dictionary<Serial, Item> itemMap)
        {
            int count = 0;

            if (source == null || source.Deleted || dest == null || dest.Deleted)
                return 0;

            // Discovery of which properties hold an item reference (indexers, CopyableAttribute and
            // Item/IEntity typing) is the shared, authoritative Utility.ItemReferenceProperties walk.
            foreach (PropertyInfo prop in Utility.ItemReferenceProperties(source))
            {
                try
                {
                    object? sourceValue = prop.GetValue(source, null);

                    if (sourceValue == null)
                        continue;

                    Item? oldTarget = sourceValue as Item;

                    if (oldTarget == null && sourceValue is IEntity entity)
                        oldTarget = entity as Item;

                    if (oldTarget == null || oldTarget.Deleted)
                        continue;

                    if (!itemMap.TryGetValue(oldTarget.Serial, out Item? newTarget))
                        continue;

                    if (newTarget == null || newTarget.Deleted)
                        continue;

                    if (newTarget.Map != dest.Map)
                        continue;

                    if (!prop.PropertyType.IsAssignableFrom(newTarget.GetType()))
                        continue;

                    prop.SetValue(dest, newTarget, null);
                    count++;
                }
                catch
                {
                    // Ignore reflection/property side effects for now.
                }
            }

            return count;
        }
        private static int DefragSpawners(Dictionary<Serial, Item> itemMap)
        {
            int defragged = 0;

            if (itemMap == null)
                return 0;

            foreach (Item item in itemMap.Values)
            {
                if (item == null || item.Deleted)
                    continue;

                if (item is ChestItemSpawner cis)
                {
                    cis.Defrag();
                    defragged++;
                }
                else if (item is Spawner spawner)
                {
                    spawner.Defrag();
                    defragged++;
                }
            }

            return defragged;
        }
        private static bool ShouldCopy(Item item, HashSet<Item> ineligibleItems, HashSet<Item> protectedItems, Map? sourceMap = null)
        {
            if (item == null || item.Deleted)
                return false;

            if (ineligibleItems.Contains(item))
                return false;

            if (item.Map != (sourceMap ?? Map.Felucca) || protectedItems.Contains(GetWorldItem(item)))
                return false;

            // The addon root owns its components. The fixed Test Center fixtures are installed separately.
            if (item is AddonComponent { Addon: { Deleted: false } } ||
                item is BaseAddonLight.InternalLight ||
                item is TestCenterTeleporter { Mode: TestCenterTeleporter.TestCenterMode.To } ||
                item is TestCenterStone)
                return false;

            if (item.CampComponent)
                return false;

            // Only placed roots are sources. Copying a contained item here would place it loose on Trammel.
            if (item.Parent != null)
                return false;

            if (item is BaseHouse || BaseHouse.FindHouseAt(item, parcel: true) != null)
                return false;

            if (item is BaseBoat or BaseDockedBoat || BaseBoat.FindBoatAt(item) != null)
                return false;

            // Static region controllers remain authoritative on Felucca only.
            if (item is StaticRegionControl)
                return false;

            if (item is Corpse or BankBox or StrongBox or MemberStorage or UnemploymentCheck or TreasureMap)
                return false;

            if (item is Guildstone or TownshipStone or CTFControl)
                return false;

            if (item is TentBackpack)
                return false;

            if (item is BaseUnusualContainer)
                return false;

            if (item is HouseSign hs && hs.Structure is BaseHouse)
                return false;

            // these are generated dynamically at the end of a quest. we don't want to accidentially pick one up.
            if (item is AIEscapeExit)
                return false;

            return true;
        }
        private static bool UnregisterRegionController(Item item)
        {
            switch (item)
            {
                case CustomRegionControl crc:
                    bool crcWasRegistered = crc.Registered;
                    crc.Registered = false;
                    return crcWasRegistered;

                case StaticRegionControl src:
                    bool srcWasRegistered = src.Registered;
                    src.Registered = false;
                    return srcWasRegistered;

                default:
                    return false;
            }
        }
        private static void RestoreSourceRegistration(Item source, bool wasRegistered)
        {
            switch (source)
            {
                case CustomRegionControl crc:
                    crc.Registered = wasRegistered;
                    break;

                case StaticRegionControl src:
                    src.Registered = wasRegistered;
                    break;
            }
        }
        private static void RemapItemToTrammel(Item item)
        {
            item.Map = Map.Trammel;

            if (item is Teleporter tele)
                tele.MapDest = Map.Trammel;

            switch (item)
            {
                case ChampEngine engine:
                    if (engine.Running)
                    {   // kickstart
                        engine.ClearMonsters = true;
                        engine.Running = false;
                        engine.Running = true;
                    }
                    break;
                case CustomRegionControl crc:
                    if (crc.CustomRegion != null)
                        crc.CustomRegion.Map = Map.Trammel;
                    break;

                case StaticRegionControl src:
                    if (src.StaticRegion != null)
                        src.StaticRegion.Map = Map.Trammel;
                    break;
            }
        }
        private static void RestoreRegionControllerRegistration(Item source, Item copy, bool wasRegistered)
        {
            switch (copy)
            {
                case CustomRegionControl crc:
                    crc.Registered = wasRegistered;
                    break;

                case StaticRegionControl src:
                    src.Registered = wasRegistered;
                    break;
            }

            switch (source)
            {
                case CustomRegionControl crc:
                    crc.Registered = wasRegistered;
                    break;

                case StaticRegionControl src:
                    src.Registered = wasRegistered;
                    break;
            }
        }
        private static int WipeTrammel(HashSet<Item> protectedItems, HashSet<Item> protectedFeluccaItems,
            Dictionary<Serial, (Item Owner, Utility.OwnedItemAttachment Attachment)> ownedItems,
            Func<Point3D, int, bool> inProtectedHouse)
        {
            bool PreserveMobile(Mobile mobile) =>
                mobile is PlayerMobile or BaseCreature { Controlled: true, ControlMaster: PlayerMobile } ||
                IsProtectedLocation(mobile.Location) || inProtectedHouse(mobile.Location, 16);

            int count = 0;

            // --- Items ---
            Item[] items = new Item[World.Items.Values.Count];
            World.Items.Values.CopyTo(items, 0);

            foreach (Item item in items)
            {
                if (item == null || item.Deleted)
                    continue;

                if (item.Map != Map.Trammel)
                    continue;

                if (item.RootParent is Mobile || item.HeldBy != null || IsLiveGuildstone(item) ||
                    protectedItems.Contains(GetWorldItem(item)))
                    continue;

                if (ownedItems.TryGetValue(item.Serial, out var source))
                {
                    // Older mirrors could move a loose attachment across facets with the copied owner.
                    if (item.Parent == null && !protectedFeluccaItems.Contains(source.Owner))
                        item.MoveToWorld(item.Location, source.Owner.Map);
                    continue;
                }

                // An old Trammel cauldron can still share its liquid with the Felucca original.
                if (item is NecromancersCauldron { Liquid: { } liquid } cauldron &&
                    ownedItems.TryGetValue(liquid.Serial, out var liquidOwner) &&
                    liquidOwner.Owner is NecromancersCauldron)
                    cauldron.Liquid = null;

                if (item is Spawner spawner)
                {
                    // The spawner's delete path also removes the objects it owns.
                    foreach (IEntity spawned in spawner.Objects.OfType<IEntity>()
                        .Where(spawned => spawned.Map != Map.Trammel || !CanRemoveFromMirror(spawned, protectedItems) ||
                            spawned is Mobile mobile && PreserveMobile(mobile)).ToArray())
                        ReleaseSpawn(spawner, spawned);
                }

                item.Delete();
                count++;
            }

            // --- Mobiles ---
            Mobile[] mobiles = new Mobile[World.Mobiles.Values.Count];
            World.Mobiles.Values.CopyTo(mobiles, 0);

            foreach (Mobile m in mobiles)
            {
                if (m == null || m.Deleted)
                    continue;

                if (m.Map != Map.Trammel)
                    continue;

                if (PreserveMobile(m))
                    continue;

                m.Delete();
                count++;
            }

            return count;
        }
        private static bool ValidateDupe(Item? source, Item dest, Dictionary<Serial, Item> itemMap, LogHelper logger, HashSet<Item> jumpList)
        {
            // Delegate to the shared, map-aware validator (DupeUtility.ValidateDupe). The identity map is
            // what lets it tell an intentionally shared reference (the target was never duplicated) from a
            // FAILED relink (the target WAS duplicated, yet the copy still points at the original) -- the
            // distinction the old local walk missed, since it accepted any preserved source reference.
            bool valid = DupeUtility.ValidateDupe(source, dest, itemMap, msg => logger.Log(msg));

            if (!valid && source != null)
                jumpList.Add(source);

            return valid;
        }
        #region Protected areas
        internal static bool IsProtectedLocation(Point3D location)
        {
            return ProtectedAreas.Any(area => area.Contains(location));
        }

        private static Item GetWorldItem(Item item)
        {
            if (item is AddonComponent { Addon: { Deleted: false } addon })
                item = addon;

            return item.RootParent as Item ?? item;
        }

        private static HashSet<Item> GetProtectedItems(Map map)
        {
            HashSet<Item> items = new();
            foreach (Rectangle2D area in ProtectedAreas)
            {
                var nearby = map.GetItemsInBounds(area);
                try
                {
                    foreach (Item item in nearby)
                        if (!item.Deleted)
                            items.Add(GetWorldItem(item));
                }
                finally
                {
                    nearby.Free();
                }
            }
            return items;
        }

        private static StaticRegion GetStartingAreaRegion()
        {
            StaticRegion? existing = StaticRegion.XmlDatabase.FirstOrDefault(region =>
                region.Map == Map.Trammel && string.Equals(region.Name, StartingAreaRegionName, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
                return existing;

            XmlDocument doc = new XmlDocument();
            doc.Load(DataFileName);
            XmlElement? root = doc["StaticRegions"];
            if (root != null)
            {
                foreach (XmlElement element in root.GetElementsByTagName("region"))
                    if (element.GetAttribute("type") == "StaticRegion" &&
                        string.Equals(element.GetAttribute("map"), "Trammel", StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(element.GetAttribute("name"), StartingAreaRegionName, StringComparison.OrdinalIgnoreCase))
                    {
                        StaticRegion region = new StaticRegion();
                        region.Load(element);
                        return region;
                    }
            }

            throw new InvalidOperationException($"Starting-area region '{StartingAreaRegionName}' is missing from {DataFileName}.");
        }
        #endregion Protected areas

        #region Custom Housing

        private sealed class CustomHousingAreaSnapshot
        {
            public List<CustomHousingHouseSnapshot> Houses { get; } = new();
        }
        private sealed class CustomHousingHouseSnapshot
        {
            public string HouseBlueprintID;
            public Point3D HouseLocation;
            public Map HouseMap;

            public Point3D VendorLocation;
            public Direction VendorDirection;
            public Map VendorMap;
        }
        private static CustomHousingAreaSnapshot CaptureCustomHousingArea()
        {
            CustomHousingAreaSnapshot snapshot = new CustomHousingAreaSnapshot();
            Dictionary<BaseHouse, CustomHousingHouseSnapshot> houseMap = new();

            Region? chaRegion = Region.FindByName("Custom Housing Area", Map.Felucca);

            if (chaRegion == null)
                return snapshot;

            // 1. Capture StaticHouse entries
            foreach (Item item in World.Items.Values)
            {
                if (item == null || item.Deleted)
                    continue;

                if (item is not StaticHouse sh)
                    continue;

                if (item.Map != Map.Felucca || !chaRegion.Contains(item.Location))
                    continue;

                CustomHousingHouseSnapshot entry = new CustomHousingHouseSnapshot
                {
                    HouseBlueprintID = sh.HouseBlueprintID,
                    HouseLocation = sh.Location,
                    HouseMap = sh.Map
                };

                snapshot.Houses.Add(entry);
                houseMap[sh] = entry;
            }

            // 2. Backfill vendors by exact containing house
            foreach (Mobile m in World.Mobiles.Values)
            {
                if (m == null || m.Deleted)
                    continue;

                if (m is not PlayerVendor pv)
                    continue;

                if (pv.Map != Map.Felucca || !chaRegion.Contains(pv.Location))
                    continue;

                BaseHouse house = BaseHouse.GetHouseAtOrNear(pv.Location, pv.Map, radius: 1, parcel: true);

                if (house != null && houseMap.TryGetValue(house, out CustomHousingHouseSnapshot? entry))
                {
                    entry.VendorLocation = pv.Location;
                    entry.VendorDirection = pv.Direction;
                    entry.VendorMap = pv.Map;
                }
            }
            // sanity
            var missing = snapshot.Houses
                .Where(h => h.VendorLocation == Point3D.Zero)
                .ToList();

            if (missing.Count > 0)
            {
                Utility.Monitor.WriteLineFormat(
                    "MirrorFelucca WARNING: {0} house(s) missing vendor location.",
                    missing.Count);
            }

            return snapshot;
        }

        #endregion Custom Housing
        public class MirrorResult
        {
            public int ItemsConsidered { get; set; }
            public int ItemsCopied { get; set; }
            public int ItemsFailed { get; set; }

            // custom houses
            public int CustomHousesRebuilt { get; set; }

            // historical preservation
            public int AddonsCopied { get; set; }
            public int TestCenterFixturesConfigured { get; set; }

            // spawner  defrag
            public int SpawnersDefragged { get; set; }

            // everything else
            public int GeneralRelinked { get; set; }

            public int TotalFixups =>
                GeneralRelinked;

            public int TotalUpdated =>
                ItemsCopied +
                CustomHousesRebuilt +
                TotalFixups +
                SpawnersDefragged;
        }

        public class MirrorSetupResult
        {
            public int CustomHousesCaptured { get; set; }
            public int ProtectedItemsPreserved { get; set; }
            public int IneligibleItems { get; set; }
            public int RegionsUnregistered { get; set; }
            public int UndefinedRegionsScrubbed { get; set; }
            public int RegionsLoaded { get; set; }
            public int TrammelItemsDeleted { get; set; }
        }
    }
}