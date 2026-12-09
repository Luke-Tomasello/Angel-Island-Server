/* scripts/Engines/FreezeDry/FDFile.EventActions.cs
 * Changelog
 *  12/9/2026, Adam (Console output)
 *      Route console output through Utility.Monitor.
 *  12/3/2026, Adam (Mirror rosters)
 *     - Share reversible world edits and track the event installs created by a mirror.
 *  12/2/2026, Adam (EditEvent)
 *     - Identify items that support Disable in place.
 *     - Stop running objects before internalizing them and restore their prior state.
 *     - Let editors undo automatic teleporter storage with a portable keep-in-place rule.
 *  12/1/2026, Adam (EditEvent Move)
 *     - Save and reverse temporary moves of base-world items with the event receipt.
 *  11/30/2026, Adam (FreezeDry event actions)
 *     - Store and reverse event changes to placed world items, including overlapping teleporters.
 *     - Mirror single-facet Felucca events through their packages and separate Trammel receipts.
 *     - Validate staged event actions independently of the published package.
 */

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Server.Engines;
using Server.Items;
using Server.Multis;
using Server.Network;

namespace Server.Commands
{
    public static partial class FreezeDryPackage
    {
        internal enum EventActionKind : byte { Disable, Internalize, Move, KeepInPlace }

        internal readonly record struct EventSite(int Facet, int X, int Y, int Z)
        {
            internal Point3D Location => new(X, Y, Z);
            internal Map Map => ReadFacet(Facet);

            internal static EventSite At(Map map, Point3D point) => new(map.MapIndex, point.X, point.Y, point.Z);
            internal EventSite Remap(int source, int destination) => Facet == source ? this with { Facet = destination } : this;
            internal void Write(GenericWriter writer)
            {
                writer.Write(Facet);
                writer.Write(Location);
            }

            internal static EventSite Read(GenericReader reader) => At(reader.ReadInt(), reader.ReadPoint3D());
            private static EventSite At(int facet, Point3D point) => new(facet, point.X, point.Y, point.Z);

            public override string ToString() => $"{Location} on {Map}";
        }

        internal sealed record EventAction(EventActionKind Kind, EventSite Site, string Type, int ItemID, EventSite? Destination,
            [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] EventSite? MoveTo = null)
        {
            internal static EventAction For(Item item, EventActionKind kind, EventSite site, EventSite? moveTo = null) =>
                new(kind, site, item.GetType().FullName!, item.ItemID, item is Teleporter teleporter
                    ? AtDestination(teleporter, site) : null, moveTo);

            internal EventAction TargetIdentity => this with { Kind = default, MoveTo = null };

            private static EventSite AtDestination(Teleporter teleporter, EventSite origin) =>
                At(teleporter.MapDest is Map map && map != Map.Internal ? map.MapIndex : origin.Facet, teleporter.PointDest);

            private static EventSite At(int facet, Point3D point) => new(facet, point.X, point.Y, point.Z);

            internal EventAction Remap(int source, int destination) => this with
            {
                Site = Site.Remap(source, destination),
                Destination = Destination?.Remap(source, destination),
                MoveTo = MoveTo?.Remap(source, destination)
            };

            internal bool Matches(Item item, EventSite site) =>
                Site == site && Type == item.GetType().FullName && (item is Teleporter teleporter
                    ? Destination == AtDestination(teleporter, site)
                    : Destination == null && ItemID == item.ItemID);
        }

        internal readonly record struct StoredAttachment(Item Item, bool Stored);

        internal sealed record AppliedEventAction(Item Item, EventActionKind Kind, EventSite Site, bool Stored, bool? OriginalRunning,
            bool Automatic, StoredAttachment[] Attachments, EventSite? MoveTo = null)
        {
            internal static AppliedEventAction Capture(Item item, EventActionKind kind, bool automatic, EventSite? moveTo)
            {
                StoredAttachment[] attachments = kind == EventActionKind.Internalize
                    ? Utility.OwnedObjectGraph(item).OfType<Item>().Where(child => child != item && child.Parent == null)
                        .Select(child => new StoredAttachment(child, child.IsIntMapStorage)).ToArray()
                    : Array.Empty<StoredAttachment>();
                if (attachments.Any(child => child.Item.Map != item.Map))
                    throw new InvalidOperationException($"{item.Serial} has an attachment on another facet.");
                PropertyInfo? running = kind switch
                {
                    EventActionKind.Disable => RunningProperty(item),
                    EventActionKind.Internalize => FindRunningProperty(item),
                    _ => null
                };
                return new(item, kind, EventSite.At(item.Map, item.Location), item.IsIntMapStorage,
                    (bool?)running?.GetValue(item), automatic, attachments, moveTo);
            }

            internal void Set(bool apply)
            {
                if (Item.Deleted)
                    return;

                if (Kind == EventActionKind.Disable)
                    RunningProperty(Item).SetValue(Item, !apply && OriginalRunning == true);
                else if (Kind == EventActionKind.Move)
                    MoveEventGraph(Item, apply ? MoveTo!.Value : Site);
                else
                {
                    PropertyInfo? running = OriginalRunning.HasValue ? RunningProperty(Item) : null;
                    if (apply)
                        running?.SetValue(Item, false);

                    foreach (StoredAttachment attachment in Attachments)
                        if (!attachment.Item.Deleted)
                            attachment.Item.IsIntMapStorage = apply || attachment.Stored;
                    if (apply)
                    {
                        if (!Item.MoveToIntStorage(PreserveLocation: true) || Item.Map != Map.Internal ||
                            Item.Location != Site.Location || !Item.IsIntMapStorage ||
                            Attachments.Any(attachment => !attachment.Item.Deleted && attachment.Item.Map != Map.Internal))
                            throw new InvalidOperationException($"Could not store {Item.Serial} at {Site} with its attachments.");
                    }
                    else
                    {
                        Item.IsIntMapStorage = Stored;
                        Item.MoveToWorld(Site.Location, Site.Map);
                        if (Item.Map != Site.Map || Item.Location != Site.Location)
                            throw new InvalidOperationException($"Could not return {Item.Serial} to {Site}.");
                        running?.SetValue(Item, OriginalRunning);
                    }
                }
            }

            internal void Write(GenericWriter writer, int version)
            {
                writer.Write(Item);
                writer.Write((byte)Kind);
                Site.Write(writer);
                writer.Write(Stored);
                writer.Write(OriginalRunning == true);
                if (version >= 8)
                    writer.Write(OriginalRunning.HasValue);
                writer.Write(Automatic);
                writer.Write(Attachments.Length);
                foreach (StoredAttachment attachment in Attachments)
                {
                    writer.Write(attachment.Item);
                    writer.Write(attachment.Stored);
                }
                if (Kind == EventActionKind.Move)
                    MoveTo!.Value.Write(writer);
            }

            internal static AppliedEventAction? Read(GenericReader reader, int version)
            {
                Item? item = reader.ReadItem();
                EventActionKind kind = (EventActionKind)reader.ReadByte();
                EventSite site = EventSite.Read(reader);
                bool stored = reader.ReadBool();
                bool running = reader.ReadBool();
                // Previous receipts only recorded Running for the Disable action.
                bool tracksRunning = version >= 8 ? reader.ReadBool() : kind == EventActionKind.Disable;
                bool automatic = reader.ReadBool();
                int count = reader.ReadInt();
                var attachments = new List<StoredAttachment>();
                for (int i = 0; i < count; i++)
                {
                    Item? child = reader.ReadItem();
                    bool childStored = reader.ReadBool();
                    if (child != null)
                        attachments.Add(new(child, childStored));
                }
                EventSite? moveTo = kind == EventActionKind.Move ? EventSite.Read(reader) : null;
                return item == null ? null : new(item, kind, site, stored, tracksRunning ? running : null,
                    automatic, attachments.ToArray(), moveTo);
            }
        }

        private static PropertyInfo? FindRunningProperty(Item item)
        {
            PropertyInfo? property = item.GetType().GetProperty(nameof(Teleporter.Running));
            return property?.PropertyType == typeof(bool) && property.GetMethod?.IsPublic == true &&
                property.SetMethod?.IsPublic == true ? property : null;
        }

        private static PropertyInfo RunningProperty(Item item) => FindRunningProperty(item) ??
            throw new InvalidOperationException($"{item.GetType().Name} has no writable Running property.");

        private static void PlaceEventItem(Item item, EventSite site)
        {
            item.MoveToWorld(site.Location, site.Map);
            if (item.Deleted || item.Map != site.Map || item.Location != site.Location)
                throw new InvalidOperationException($"Could not place {item.Serial} at {site}.");
        }

        private static void MoveEventGraph(Item item, EventSite site, Action? afterMove = null)
        {
            Point3D origin = item.Location;
            List<ArchiveState> current = Utility.OwnedObjectGraph(item).OfType<Item>()
                .Where(part => part.Parent == null && part.Map == item.Map).Select(ArchiveState.Capture).ToList();
            List<ArchiveState> destination = current.Select(state => state with
            {
                Map = site.Map,
                Location = new Point3D(site.X + state.Location.X - origin.X,
                    site.Y + state.Location.Y - origin.Y, site.Z + state.Location.Z - origin.Z)
            }).ToList();

            ChangeArchiveState(current, destination, afterMove);
        }

        private static bool IsEventActionTarget(Item item) =>
            !item.Deleted && item.Parent == null && item.HeldBy == null && item is not (Receipt or BaseMulti) &&
            OwnerOrSelf(item) == item;

        private static void ValidateEventActions(Manifest manifest, EventAction[]? actions = null)
        {
            int[] facets = manifest.FacetIndexes ?? new[] { manifest.SourceMapIndex };
            var seen = new HashSet<EventAction>();
            foreach (EventAction action in actions ?? manifest.EventActions ?? Array.Empty<EventAction>())
            {
                if (action == null || !Enum.IsDefined(action.Kind) || !facets.Contains(action.Site.Facet) ||
                    string.IsNullOrWhiteSpace(action.Type) || !seen.Add(action.TargetIdentity) ||
                    (action.Kind == EventActionKind.Move) != action.MoveTo.HasValue ||
                    (action.Kind == EventActionKind.KeepInPlace && !action.Destination.HasValue) ||
                    (action.MoveTo is EventSite moved && !facets.Contains(moved.Facet)))
                    throw new InvalidDataException("The package has an invalid or duplicate event action.");
                if (action.Destination is EventSite destination)
                    ReadFacet(destination.Facet);
            }
        }

        private static EventAction[] EventActionsOn(Manifest manifest, Map destination) =>
            (manifest.EventActions ?? Array.Empty<EventAction>()).Select(action => manifest.FacetIndexes?.Length > 1
                ? action : action.Remap(manifest.SourceMapIndex, destination.MapIndex)).ToArray();

        private static IEnumerable<EventSite> PlacedEventPortals(IEnumerable<IEntity> entities) =>
            entities.OfType<Teleporter>().Where(tele => !tele.Deleted && tele.Parent == null && tele.Map != Map.Internal)
                .Select(tele => EventSite.At(tele.Map, tele.Location));

        private static AppliedEventAction[] ResolveEventActions(IEnumerable<EventAction> actions, IEnumerable<EventSite> portals,
            IEnumerable<IEntity> members, Receipt? receipt, out int absent)
        {
            HashSet<IEntity> owned = new(members, ReferenceEqualityComparer.Instance);
            Receipt[] otherReceipts = ActiveRosters().Where(other => other != receipt).ToArray();
            // Event actions can borrow mirror objects while the mirror keeps their ownership.
            HashSet<IEntity> otherMembers = new(otherReceipts.Where(other => other is not MirrorFelucca.MirrorRoster)
                .SelectMany(other => other.Members), ReferenceEqualityComparer.Instance);
            AppliedEventAction[] otherChanges = otherReceipts.SelectMany(other => other.AppliedActions)
                .Where(change => !change.Item.Deleted).ToArray();
            HashSet<Item> otherTargets = new(otherChanges.Select(change => change.Item), ReferenceEqualityComparer.Instance);
            var otherActions = otherChanges.ToLookup(change => (change.Site.Facet, change.Site.X, change.Site.Y));
            var resolved = new Dictionary<Item, AppliedEventAction>(ReferenceEqualityComparer.Instance);
            var kept = new HashSet<Item>(ReferenceEqualityComparer.Instance);
            absent = 0;

            IEnumerable<(Item Item, EventSite Site)> Candidates(EventSite site)
            {
                var occupied = otherActions[(site.Facet, site.X, site.Y)];
                foreach (AppliedEventAction action in occupied)
                    yield return (action.Item, action.Site);

                foreach (Item item in site.Map.GetSector(site.X, site.Y).Items)
                    if (item != null && item.Map == site.Map && item.X == site.X && item.Y == site.Y &&
                        (receipt is MirrorFelucca.MirrorRoster || !owned.Contains(item)) &&
                        IsEventActionTarget(item) && !occupied.Any(change => change.Item == item))
                        yield return (item, EventSite.At(item.Map, item.Location));
            }

            void Resolve(Item item, EventActionKind kind, EventSite site, bool automatic, EventSite? moveTo = null)
            {
                if (otherMembers.Contains(item) || otherTargets.Contains(item))
                    throw new InvalidOperationException($"Another event manages {item.Serial} at {site}.");
                if (!resolved.TryAdd(item, AppliedEventAction.Capture(item, kind, automatic, moveTo)) && !automatic)
                    throw new InvalidOperationException($"Multiple event actions target {item.Serial} at {site}.");
            }

            foreach (EventAction action in actions)
            {
                var matches = Candidates(action.Site).Where(candidate => action.Matches(candidate.Item, candidate.Site)).ToArray();
                if (matches.Length == 0)
                    absent++;
                else if (matches.Length > 1)
                    throw new InvalidOperationException($"Multiple {action.Type} items match the event action at {action.Site}.");
                else if (action.Kind == EventActionKind.KeepInPlace)
                    kept.Add(matches[0].Item);
                else
                    Resolve(matches[0].Item, action.Kind, matches[0].Site, automatic: false, action.MoveTo);
            }

            foreach (EventSite portal in portals)
                foreach (var candidate in Candidates(portal))
                    if (candidate.Item is Teleporter teleporter && !resolved.ContainsKey(teleporter) &&
                        !kept.Contains(teleporter) && OverlappingTriggers(portal, teleporter, candidate.Site))
                        Resolve(teleporter, EventActionKind.Internalize, candidate.Site, automatic: true);

            return resolved.Values.ToArray();
        }

        private static bool OverlappingTriggers(EventSite portal, Teleporter stock, EventSite stockSite)
        {
            // Mobile.Move checks a 15-high mobile against a tile's art height, or an exact Z match.
            int eventTop = portal.Z + Math.Max(0, TileData.ItemTable[Teleporter.FreezeDryMarkerItemID].Height - 1);
            int stockTop = stockSite.Z + Math.Max(0, stock.ItemData.Height - 1);
            return portal.Z - 14 <= stockTop && stockSite.Z - 14 <= eventTop;
        }

        private static bool m_ChangingEventActions;

        private static void ChangeEventActions(IEnumerable<AppliedEventAction> changes, bool apply)
        {
            bool previous = m_ChangingEventActions;
            m_ChangingEventActions = true;
            var changed = new Stack<AppliedEventAction>();
            try
            {
                foreach (AppliedEventAction change in apply ? changes : changes.Reverse())
                {
                    changed.Push(change);
                    change.Set(apply);
                }
            }
            catch (Exception failure)
            {
                List<Exception> errors = new() { failure };
                foreach (AppliedEventAction change in changed)
                    TryRollback(() => change.Set(!apply), errors);
                if (errors.Count > 1)
                    throw new AggregateException("Some event changes could not be rolled back.", errors);
                throw;
            }
            finally
            {
                m_ChangingEventActions = previous;
            }
        }

        private static void ReplaceAppliedEventActions(Receipt receipt, EventAction[] actions,
            IEnumerable<EventSite> portals, Action<AppliedEventAction[]> replace)
        {
            AppliedEventAction[] before = receipt.AppliedActions;
            ChangeEventActions(before, apply: false);
            try
            {
                AppliedEventAction[] after = ResolveEventActions(actions, portals, LiveReceiptMembers(receipt), receipt, out int absent);
                replace(after);
                receipt.EventActions = actions;
                receipt.AppliedActions = after;
                ReportEventActions(receipt, absent);
            }
            catch (Exception failure)
            {
                List<Exception> errors = new() { failure };
                TryRollback(() => ChangeEventActions(before, apply: true), errors);
                if (errors.Count > 1)
                    throw new AggregateException("Could not restore the previous event changes.", errors);
                throw;
            }
        }

        private static readonly HashSet<Teleporter> m_MovedEventPortals = new(ReferenceEqualityComparer.Instance);

        internal static void EventPortalMoved(Teleporter teleporter)
        {
            if (!World.Loaded || World.Loading || teleporter.Deleted || m_ChangingEventActions || NetState.IsPaused)
                return;

            void Queue(Teleporter entry)
            {
                if (m_MovedEventPortals.Add(entry) && m_MovedEventPortals.Count == 1)
                    Timer.DelayCall(TimeSpan.Zero, RefreshMovedEventPortals);
            }

            if (teleporter.ItemID == Teleporter.FreezeDryMarkerItemID)
                Queue(teleporter);
            else if (teleporter.Map is Map map && map != Map.Internal && teleporter.Parent == null)
            {
                EventSite site = EventSite.At(map, teleporter.Location);
                foreach (Teleporter entry in map.GetSector(site.X, site.Y).Items.OfType<Teleporter>())
                    if (entry.ItemID == Teleporter.FreezeDryMarkerItemID && entry.Map == map &&
                        entry.X == site.X && entry.Y == site.Y &&
                        OverlappingTriggers(EventSite.At(map, entry.Location), teleporter, site))
                        Queue(entry);
            }
        }

        private static void RefreshMovedEventPortals()
        {
            var moved = new HashSet<Teleporter>(m_MovedEventPortals, ReferenceEqualityComparer.Instance);
            m_MovedEventPortals.Clear();

            foreach (Receipt receipt in ActiveReceipts().Where(receipt => receipt.Members.OfType<Teleporter>().Any(moved.Contains)))
                try
                {
                    if (LiveEventFacets(receipt).Any())
                        ReplaceAppliedEventActions(receipt, receipt.EventActions, PlacedEventPortals(receipt.Members),
                            changes => ChangeEventActions(changes, apply: true));
                }
                catch (Exception failure)
                {
                    Utility.Monitor.WriteLine($"EditEvent: {receipt.PackageName} portal placement could not be reconciled. {failure.Message}");
                    EventSink.InvokeLogException(new LogExceptionEventArgs(failure));
                }
        }

        private static void ReportEventActions(Receipt receipt, int absent)
        {
            if (receipt.AppliedActions.Length != 0 || absent != 0)
                Utility.Monitor.WriteLine($"FreezeDry {receipt.PackageName} ({receipt.RestoreId}): " +
                    $"{receipt.AppliedActions.Length} world changes applied, {absent} targets absent.");
        }

        private static IEnumerable<Map> LiveEventFacets(Receipt receipt) =>
            LiveReceiptMembers(receipt).Select(member => member.Map)
                .Concat(receipt.AppliedActions.Select(change => change.Site.Map))
                .Where(map => map != null && map != Map.Internal).Distinct();

        internal sealed record FeluccaEventMirror(Receipt Source, byte[]? Package);

        internal static FeluccaEventMirror[] PrepareFeluccaEventMirrors(Func<Point3D, bool> protectedLocation)
        {
            var plans = new List<Receipt>();
            var blockers = new List<string>();
            foreach (Receipt receipt in ActiveReceipts())
            {
                Map[] facets = LiveEventFacets(receipt).ToArray();
                if (!facets.Contains(Map.Felucca) && !facets.Contains(Map.TestCenter))
                    continue;
                if (facets.Length != 1 || receipt.DestinationFacets.Count > 1 || facets[0] == Map.TestCenter)
                    blockers.Add($"{receipt.PackageName} on {FacetNames(facets)} ([FDArchive {receipt.RestoreId} or [FDFormat {receipt.RestoreId})");
                else
                    plans.Add(receipt);
            }

            if (blockers.Count != 0)
                throw new InvalidOperationException($"Archive or format these installations before rebuilding Trammel. {string.Join("; ", blockers)}");

            var mirrors = new List<FeluccaEventMirror>();
            foreach (Receipt source in plans)
            {
                string path = ResolvePackageForRead(source.PackageName);
                if (!File.Exists(path))
                    throw new InvalidOperationException($"The Felucca event {source.PackageName} needs its .fddb for the mirror. " +
                        $"Supply the package or run [FDArchive {source.RestoreId}.");
                byte[] package = File.ReadAllBytes(path);
                using ZipArchive zip = new(new MemoryStream(package, writable: false), ZipArchiveMode.Read);
                Manifest manifest = ReadManifest(zip);
                if (manifest.FacetIndexes?.Length > 1)
                    throw new InvalidOperationException($"{source.PackageName} is a multi-facet package. Run [FDArchive {source.RestoreId} before mirroring.");
                Receipt[] conflicts = RestoreConflicts(source.PackageName, manifest.LegacyPackageNames, source).ToArray();
                if (conflicts.Length == 1 && conflicts[0].DestinationFacet == Map.TestCenter &&
                    !LiveEventFacets(conflicts[0]).Any())
                {
                    // Its archived Trammel copy keeps its own objects and progress.
                    mirrors.Add(new(source, null));
                    continue;
                }
                if (conflicts.Length != 0)
                    throw new InvalidOperationException(GetRestoreConflict(source.PackageName, manifest.LegacyPackageNames, source));

                ConstructorInfo[] constructors = manifest.Types.Select(RequireSavedType).ToArray();
                var records = ReadRecords(RequireEntry(zip, ObjectsEntry), manifest, constructors, out _);
                if (records.Any(record => !record.Internal && protectedLocation(record.Location)) ||
                    EventActionsOn(manifest, Map.TestCenter).Any(action => protectedLocation(action.Site.Location)))
                    throw new InvalidOperationException($"{source.PackageName} overlaps a protected Trammel area. " +
                        $"Run [FDArchive {source.RestoreId} before mirroring.");
                mirrors.Add(new(source, package));
            }
            return mirrors.ToArray();
        }

        internal static void SetFeluccaMirrorBaseline(IEnumerable<FeluccaEventMirror> events, bool baseline) =>
            ChangeEventActions(events.SelectMany(plan => plan.Source.AppliedActions), apply: !baseline);

        internal static int RestoreMirroredEvents(IEnumerable<FeluccaEventMirror> events, MirrorFelucca.MirrorRoster? roster = null)
        {
            var installed = new List<Receipt>();
            try
            {
                foreach (FeluccaEventMirror mirror in events)
                {
                    if (mirror.Package == null)
                    {
                        Utility.Monitor.WriteLine($"F2T: kept the archived Trammel copy of {mirror.Source.PackageName}.");
                        continue;
                    }

                    using ZipArchive zip = new(new MemoryStream(mirror.Package, writable: false), ZipArchiveMode.Read);
                    Receipt copy = Restore(mirror.Source.PackageName, Map.TestCenter, zip, ReadManifest(zip),
                        out int missing, mirror.Source);
                    installed.Add(copy);
                    roster?.EventCopies.Add(copy.RestoreId);
                    Utility.Monitor.WriteLine($"F2T: restored {copy.PackageName} on Trammel ({copy.RestoreId}), {missing} unresolved references.");
                }
                return installed.Sum(receipt => receipt.Members.Count);
            }
            catch (Exception failure)
            {
                List<Exception> errors = new() { failure };
                foreach (Receipt receipt in installed.AsEnumerable().Reverse())
                    TryRollback(() => Format(receipt), errors);
                if (errors.Count > 1)
                    throw new AggregateException("The Trammel event restores failed and some copies could not be removed.", errors);
                throw;
            }
        }
    }
}
