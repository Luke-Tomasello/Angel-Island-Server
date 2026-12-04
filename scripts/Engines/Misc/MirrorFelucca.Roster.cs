/* Scripts/Engines/Misc/MirrorFelucca.Roster.cs
 * Changelog
 *  12/3/2026, Adam (Mirror rosters)
 *      Save the Trammel mirror roster and support formatting and legacy adoption.
 *      Protect live guildstones during mirror teardown.
 *      Use the shared West Britain Bank location when adopting a legacy giving stone.
 */

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Server.Commands;
using Server.Diagnostics;
using Server.Engines.ChampionSpawn;
using Server.Items;
using Server.Multis;
using Server.Mobiles;
using Server.Multis.StaticHousing;
using Server.Regions;

namespace Server.Engines
{
    public static partial class MirrorFelucca
    {
        public sealed class MirrorRoster : FreezeDryPackage.Receipt
        {
            internal List<string> EventCopies { get; } = new();

            internal MirrorRoster() : base("Felucca to Trammel", Array.Empty<IEntity>(),
                destinationFacets: new[] { Map.Trammel })
            {
                Name = "Felucca to Trammel mirror roster";
            }

            public MirrorRoster(Serial serial) : base(serial)
            {
            }

            public override void Serialize(GenericWriter writer)
            {
                base.Serialize(writer);
                writer.Write(0);
                writer.Write(EventCopies.Count);
                foreach (string id in EventCopies)
                    writer.Write(id);
            }

            public override void Deserialize(GenericReader reader)
            {
                base.Deserialize(reader);
                int version = reader.ReadInt();
                if (version != 0)
                    throw new InvalidDataException($"Unknown Felucca mirror roster version {version}.");
                int count = reader.ReadInt();
                if (count < 0)
                    throw new InvalidDataException("Invalid mirrored event count.");
                for (int i = 0; i < count; i++)
                    EventCopies.Add(reader.ReadString());
            }
        }

        private static MirrorRoster? FindRoster()
        {
            MirrorRoster[] rosters = World.Items.Values.OfType<MirrorRoster>().Where(roster => !roster.Deleted).Take(2).ToArray();
            return rosters.Length switch
            {
                0 => null,
                1 => rosters[0],
                _ => throw new InvalidOperationException("Multiple Trammel mirror rosters exist. Review the saved rosters before continuing.")
            };
        }

        internal static MirrorRoster RequireRoster() => FindRoster() ??
            throw new InvalidOperationException("No mirror roster. Use [F2T -roster for an existing mirror or [F2T -mirror to install one.");

        private static IEnumerable<IEntity> WorldEntities() =>
            World.Items.Values.Cast<IEntity>().Concat(World.Mobiles.Values);

        private static IEnumerable<FreezeDryPackage.Receipt> MirrorEventCopies(MirrorRoster roster) =>
            FreezeDryPackage.ActiveReceipts().Where(receipt => roster.EventCopies.Contains(receipt.RestoreId));

        private static IEnumerable<StaticRegion> OwnedRegions(MirrorRoster roster) =>
            StaticRegion.XmlDatabase.Where(region => region.MirrorRosterId == roster.RestoreId);

        private static IEnumerable<Item> HouseFixtures(HouseFoundation house) =>
            house.Doors.OfType<Item>().Concat(house.Fixtures.OfType<Item>()).Concat(house.Addons.OfType<Item>())
                .Concat(new Item?[] { house.Sign, house.SignHanger, house.Signpost }.OfType<Item>());

        private static IEnumerable<IEntity> TeardownDependents(IEntity entity)
        {
            if (entity is Spawner spawner)
                return spawner.Objects.OfType<IEntity>().Where(spawn => spawn switch
                {
                    Item item => item.Parent == null && !item.GetItemBool(Item.ItemBoolTable.IsLinked),
                    BaseCreature creature => !creature.Controlled && !creature.IsAnyStabled &&
                        !creature.GetCreatureBool(CreatureBoolTable.IsTownshipLivestock) &&
                        !creature.GetMobileBool(Mobile.MobileBoolTable.IsLinked),
                    Mobile mobile => !mobile.GetMobileBool(Mobile.MobileBoolTable.IsLinked),
                    _ => false
                });
            if (entity is ChampEngine champion)
                return champion.GetMobiles();
            if (entity is BaseCamp camp)
                return camp.ItemComponents.OfType<Item>().Where(item => !item.Movable).Cast<IEntity>()
                    .Concat(camp.MobileComponents.OfType<Mobile>());
            if (entity is BaseHouse house)
                return TownshipNPCHelper.GetHouseNPCs(house).Cast<IEntity>()
                    .Concat(house.FindAllItems(typeof(MemberStorage)) ?? Array.Empty<Item>())
                    .Concat(house.Secures.OfType<SecureInfo>().Select(info => info.Item).OfType<StrongBox>());
            return Array.Empty<IEntity>();
        }

        private static List<IEntity> CollectMirrorGraph(IEnumerable<IEntity> roots,
            Func<IEntity, IEnumerable<IEntity>>? teardownDependents = null)
        {
            List<IEntity> graph = new();
            HashSet<IEntity> seen = new(ReferenceEqualityComparer.Instance);

            void Add(IEnumerable<IEntity> entities)
            {
                foreach (IEntity entity in entities)
                    if (!entity.Deleted && seen.Add(entity))
                        graph.Add(entity);
            }

            Add(roots);
            for (int i = 0; i < graph.Count; i++)
            {
                IEntity owner = graph[i];
                Add(Utility.DirectlyOwnedItems(owner));
                if (owner is HouseFoundation house)
                    Add(HouseFixtures(house));
                if (owner is ChampEngine champion)
                    Add(champion.GetItems());
                if (teardownDependents != null)
                    Add(teardownDependents(owner));
            }
            return graph;
        }

        private static void RecordMirrorMembers(MirrorRoster roster, HashSet<IEntity> existing)
        {
            // Record the base mirror before installing its events. An event can store a base
            // teleporter on Internal, and its own receipt tracks just the event objects.
            IEnumerable<IEntity> copies = WorldEntities().Where(entity => !existing.Contains(entity) &&
                entity.Map == Map.Trammel && entity is not (FreezeDryPackage.Receipt or PlayerMobile));
            roster.AddMembers(CollectMirrorGraph(copies)
                .Where(part => !existing.Contains(part)));
        }

        private static bool IsLiveGuildstone(Item item) => item is Guildstone { Guild: { Disbanded: false } };

        private static bool CanRemoveFromMirror(IEntity entity, HashSet<Item> protectedItems) =>
            (entity.Map == Map.Trammel || entity.Map == Map.Internal) && entity switch
            {
                Item item => item.RootParent is not PlayerMobile && !IsLiveGuildstone(item) &&
                    !protectedItems.Contains(GetWorldItem(item)),
                Mobile mobile => mobile is not PlayerMobile && !IsProtectedLocation(mobile.Location),
                _ => false
            };

        private static void ReleaseSpawn(Spawner owner, IEntity spawn)
        {
            owner.Objects.Remove(spawn);
            if (spawn is Item item && item.Spawner == owner)
            {
                item.SetItemBool(Item.ItemBoolTable.OnSpawner, false);
                item.Spawner = null;
            }
            else if (spawn is Mobile mobile && mobile.Spawner == owner)
                mobile.Spawner = null;
        }

        private static string FormatMirror()
        {
            MirrorRoster roster = RequireRoster();
            FreezeDryPackage.Receipt[] children = MirrorEventCopies(roster).ToArray();
            FreezeDryPackage.Receipt[] independent = FreezeDryPackage.ActiveReceipts().Where(receipt => !children.Contains(receipt)).ToArray();
            var conflicts = independent.Where(receipt =>
                (receipt.Members.Any(member => !member.Deleted && member.Map == Map.Trammel) ||
                receipt.AppliedActions.Any(action => !action.Item.Deleted && action.Site.Map == Map.Trammel))).ToArray();
            if (conflicts.Length != 0)
                throw new InvalidOperationException("Archive or format the independent Trammel event installations first. " +
                    string.Join(", ", conflicts.Select(receipt => $"{receipt.PackageName} ({receipt.RestoreId})")));

            List<IEntity> members = FreezeDryPackage.ValidateFormat(roster);
            HashSet<IEntity> reserved = new(independent.SelectMany(receipt => receipt.Members), ReferenceEqualityComparer.Instance);
            HashSet<IEntity> memberSet = new(members, ReferenceEqualityComparer.Instance);
            HashSet<Item> protectedItems = GetProtectedItems(Map.Trammel);
            var releases = new List<(Spawner Owner, IEntity Spawn)>();

            IEnumerable<IEntity> RemovableDependents(IEntity owner)
            {
                // A roaming spawn can reach a protected area. Drop its spawner's cleanup
                // reference so deleting the spawner leaves the spawn in place.
                foreach (IEntity dependent in TeardownDependents(owner).Where(dependent => !dependent.Deleted))
                {
                    if (owner is Spawner spawner && !memberSet.Contains(dependent) &&
                        (reserved.Contains(dependent) || !CanRemoveFromMirror(dependent, protectedItems)))
                        releases.Add((spawner, dependent));
                    else
                        yield return dependent;
                }
            }

            List<IEntity> teardown = CollectMirrorGraph(members, RemovableDependents);
            foreach (IEntity member in teardown)
            {
                if (reserved.Contains(member))
                    throw new InvalidOperationException($"Mirror teardown would affect independent event member {member.Serial}.");
                if (!CanRemoveFromMirror(member, protectedItems))
                    throw new InvalidOperationException($"Move mirror-owned object {member.Serial} to an unprotected Trammel location before formatting.");
            }
            foreach (FreezeDryPackage.Receipt child in children)
                FreezeDryPackage.ValidateFormat(child);

            StaticRegion[] regions = OwnedRegions(roster).ToArray();
            return FreezeDryPackage.RunWhileNetworkPaused(() =>
            {
                int eventObjects = 0;
                foreach (FreezeDryPackage.Receipt child in children)
                    eventObjects += FreezeDryPackage.Format(child);
                foreach (StaticRegion region in regions)
                {
                    region.Registered = false;
                    StaticRegion.XmlDatabase.Remove(region);
                }
                foreach (var (owner, spawn) in releases)
                    ReleaseSpawn(owner, spawn);
                int count = FreezeDryPackage.Format(roster);
                int dependents = teardown.Count(entity => entity.Deleted && !memberSet.Contains(entity));
                return $"F2T: formatted {count} mirror objects, {dependents} objects removed with their owners, {regions.Length} regions, " +
                    $"and {eventObjects} objects in {children.Length} mirrored events. Preserved {releases.Count} spawner dependents outside the teardown.";
            });
        }

        private readonly record struct CopyIdentity(Type Type, Point3D Location, int ItemID, int Hue, Direction Direction, string? Name)
        {
            internal static CopyIdentity From(Item item) =>
                new(item.GetType(), item.Location, item.ItemID, item.Hue, item.Direction, item.Name);
        }

        private sealed record LegacyCopies(HashSet<IEntity> Members, int Ambiguous, int Unmatched);

        private static LegacyCopies FindLegacyCopies(Item[] sources, CustomHousingAreaSnapshot housing,
            HashSet<Item> excluded, HashSet<Serial> feluccaAttachments, LogHelper? audit = null)
        {
            var receipts = FreezeDryPackage.ActiveReceipts().ToArray();
            HashSet<IEntity> reserved = new(receipts.SelectMany(receipt => receipt.Members)
                .Concat(receipts.SelectMany(receipt => receipt.AppliedActions).SelectMany(action =>
                    action.Attachments.Select(part => (IEntity)part.Item).Append(action.Item))), ReferenceEqualityComparer.Instance);
            HashSet<Item> protectedItems = GetProtectedItems(Map.Trammel);
            Item[] placed = World.Items.Values.Where(item => !item.Deleted && item.Map == Map.Trammel &&
                item.Parent == null && item.HeldBy == null && item is not FreezeDryPackage.Receipt &&
                !protectedItems.Contains(GetWorldItem(item)) && !reserved.Contains(item)).ToArray();
            foreach (Item owner in placed)
                foreach (Utility.OwnedItemAttachment part in Utility.OwnedItemAttachments(owner))
                    excluded.Add(part.Item);

            var sourceKeys = sources.ToLookup(CopyIdentity.From);
            var matches = new HashSet<IEntity>(ReferenceEqualityComparer.Instance);
            int ambiguous = 0;
            int unmatched = 0;

            void Enroll(IEntity root)
            {
                List<IEntity> graph = CollectMirrorGraph(new[] { root });
                if (graph.Any(part => reserved.Contains(part) || feluccaAttachments.Contains(part.Serial) ||
                    (part.Map != Map.Trammel && part.Map != Map.Internal) ||
                    part.Map == Map.Trammel && IsProtectedLocation(part.Location)))
                {
                    ambiguous++;
                    audit?.Log($"Review {root.Serial} ({root.GetType().Name}) at {root.Location}. Its graph has a shared or protected part.");
                }
                else
                    matches.UnionWith(graph);
            }

            foreach (var group in placed.Where(item => ShouldCopy(item, excluded, protectedItems, Map.Trammel)).GroupBy(CopyIdentity.From))
            {
                Item[] originals = sourceKeys[group.Key].ToArray();
                Item[] copies = group.ToArray();
                if (originals.Length == 1 && copies.Length == 1 && copies[0].Created >= originals[0].Created)
                {
                    Enroll(copies[0]);
                    continue;
                }

                string label = originals.Length == 0 ? "Unmatched" : "Ambiguous";
                if (originals.Length == 0)
                    unmatched += copies.Length;
                else
                    ambiguous += copies.Length;
                if (audit != null)
                    foreach (Item copy in copies)
                        audit.Log($"{label} {copy.Serial} ({copy.GetType().Name}) at {copy.Location}. " +
                            $"{originals.Length} matching Felucca items and {copies.Length} Trammel candidates.");
            }

            foreach (var group in housing.Houses.GroupBy(house => (house.HouseLocation, house.HouseBlueprintID)))
            {
                StaticHouse[] houses = placed.OfType<StaticHouse>().Where(house => house.Location == group.Key.HouseLocation &&
                    house.HouseBlueprintID == group.Key.HouseBlueprintID).ToArray();
                if (houses.Length == 0)
                    continue;
                if (houses.Length != 1 || group.Count() != 1)
                {
                    ambiguous += houses.Length;
                    if (audit != null)
                        foreach (StaticHouse house in houses)
                            audit.Log($"Ambiguous housing display {house.Serial} at {house.Location}.");
                    continue;
                }

                StaticHouse copy = houses[0];
                Enroll(copy);
                Point3D vendorLocation = group.First().VendorLocation;
                PlayerVendor[] vendors = World.Mobiles.Values.OfType<PlayerVendor>().Where(vendor => !vendor.Deleted &&
                    vendor.Map == Map.Trammel && vendor.IsStaffOwned && vendor.House == copy &&
                    vendor.Location == vendorLocation && !reserved.Contains(vendor)).ToArray();
                if (vendors.Length == 1 && matches.Contains(copy))
                    Enroll(vendors[0]);
                else
                {
                    ambiguous += vendors.Length;
                    if (audit != null)
                        foreach (PlayerVendor vendor in vendors)
                            audit.Log($"Ambiguous housing vendor {vendor.Serial} at {vendor.Location}.");
                }
            }

            TestCenterStone[] stones = placed.OfType<TestCenterStone>()
                .Where(stone => stone.Location == TestCenterStone.WestBritainBankLocation).ToArray();
            if (stones.Length == 1)
                Enroll(stones[0]);
            else
            {
                ambiguous += stones.Length;
                if (audit != null)
                    foreach (TestCenterStone stone in stones)
                        audit.Log($"Ambiguous Test Center stone {stone.Serial} at {stone.Location}.");
            }

            return new(matches, ambiguous, unmatched);
        }

        private static bool SameRegionFootprint(StaticRegion first, StaticRegion second) =>
            first.GetType() == second.GetType() && first.Name == second.Name && first.Priority == second.Priority &&
            first.Coords.SequenceEqual(second.Coords);

        private static string AdoptMirror()
        {
            if (FindRoster() is MirrorRoster current)
                return $"F2T: the mirror roster is already installed ({current.Members.Count(member => !member.Deleted)} live objects). Use [EditMirror to edit it.";

            HashSet<Item> excluded = CalcIneligibleItems();
            foreach (FreezeDryPackage.Receipt receipt in FreezeDryPackage.ActiveReceipts())
                excluded.UnionWith(receipt.Members.OfType<Item>());
            var owned = CollectOwnedItems(excluded);
            HashSet<Item> protectedItems = GetProtectedItems(Map.Felucca);
            Item[] sources = World.Items.Values.Where(item => ShouldCopy(item, excluded, protectedItems)).ToArray();
            using var audit = new LogHelper("Mirror Roster.log", overwrite: true, sline: true, quiet: true);
            LegacyCopies legacy = FindLegacyCopies(sources, CaptureCustomHousingArea(), excluded, owned.Keys.ToHashSet(), audit);
            string remaining = $"{legacy.Ambiguous} ambiguous candidates and {legacy.Unmatched} unmatched Trammel items. See Mirror Roster.log.";
            if (legacy.Members.Count == 0)
                return $"F2T: no confident mirror matches. {remaining}";

            var roster = new MirrorRoster();
            roster.AddMembers(legacy.Members);
            StaticRegion[] regions = StaticRegion.XmlDatabase.Where(region => region.GetType() == typeof(StaticRegion)).ToArray();
            int adoptedRegions = 0;
            foreach (StaticRegion region in regions.Where(region => region.Map == Map.Trammel &&
                region.MirrorRosterId == null && region.Name != StartingAreaRegionName))
            {
                if (regions.Count(source => source.Map == Map.Felucca && SameRegionFootprint(source, region)) == 1 &&
                    regions.Count(other => other.Map == Map.Trammel && SameRegionFootprint(other, region)) == 1)
                {
                    region.MirrorRosterId = roster.RestoreId;
                    adoptedRegions++;
                }
            }

            return $"F2T: adopted {roster.Members.Count} objects and {adoptedRegions} regions. " +
                $"{remaining} Review with [EditMirror and save the world.";
        }
    }
}
