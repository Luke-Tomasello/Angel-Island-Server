/* scripts/Engines/FreezeDry/FDFile.EventEditor.cs
 * Changelog
 *  12/3/2026, Adam (Mirror rosters)
 *     - Reuse the event editor for Trammel mirror edits and publish to the live roster.
 *  12/2/2026, Adam (EditEvent)
 *     - Find nearby installations by their live roster items and facet, with a picker for overlapping events.
 *     - Reorganize the editor and offer Disable in place on eligible Internalize rows.
 *     - Give each change one Undo button and show when Internalize stopped a running object.
 *     - Show the newest recorded edit first within each manual change group.
 *  12/1/2026, Adam (EditEvent building)
 *     - Add and move event items, undo placements, and publish the receipt roster.
 *     - Include placed items in an event and report existing receipt ownership.
 *     - Allow Administrators to use the editor and point staff to it from Add and Move.
 *  11/30/2026, Adam (EditEvent)
 *     - Author reversible world changes with a target cursor and save them in the portable package.
 *     - Keep live edits on the receipt, publish explicitly, and report unpublished changes on close.
 */

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text.Json;
using Server.Engines;
using Server.Gumps;
using Server.Items;
using Server.Network;
using Server.Targeting;

namespace Server.Commands
{
    public static partial class FreezeDryPackage
    {
        private const AccessLevel EventEditorAccess = AccessLevel.Administrator;
        private const int NearbyEventRange = 18;
        private const int NearbyEventHeight = 16;

        internal static void SendEventEditReminder(Mobile from, string? name = null)
        {
            string command = name == null ? "[EditEvent <name>" : $"[EditEvent {QuotePackageName(name)}";
            string guidance = from.AccessLevel >= EventEditorAccess ? $"use {command}" :
                $"ask an Administrator to use {command}";
            from.SendMessage($"If this is for an event, {guidance} so the change is tracked.");
        }

        internal static void RemindEventMove(Mobile from, Item item)
        {
            Item root = OwnerOrSelf(item);
            Receipt? receipt = ActiveRosters().FirstOrDefault(candidate => candidate.Members.Contains(root) ||
                candidate.AppliedActions.Any(action => action.Item == root));
            if (receipt is MirrorFelucca.MirrorRoster)
            {
                string guidance = from.AccessLevel >= EventEditorAccess ? "use [EditMirror" : "ask an Administrator to use [EditMirror";
                from.SendMessage($"If this is for the mirror, {guidance} so the change is tracked.");
            }
            else if (receipt != null)
                SendEventEditReminder(from, receipt.PackageName);
        }

        private static Manifest ReadEventPackage(string path)
        {
            using FileStream file = File.OpenRead(path);
            using ZipArchive zip = new(file, ZipArchiveMode.Read);
            return ReadManifest(zip);
        }

        private static HashSet<Item> EventBackupExclusions(string path, Manifest manifest)
        {
            string existing = ResolvePackageForRead(Path.GetFileNameWithoutExtension(path));
            if (File.Exists(existing))
            {
                Manifest? previous;
                try { previous = ReadEventPackage(existing); }
                catch (Exception failure) when (failure is InvalidDataException or JsonException)
                {
                    // Backups can replace an invalid drop-zone file.
                    previous = null;
                }
                if (previous?.EventActions is { Length: > 0 } actions)
                {
                    manifest.EventActions = previous.FacetIndexes?.Length > 1 || manifest.FacetIndexes?.Length > 1
                        ? actions : actions.Select(action => action.Remap(previous.SourceMapIndex, manifest.SourceMapIndex)).ToArray();
                    ValidateEventActions(manifest);
                }
            }

            HashSet<Item> excluded = new(ActiveRosters().SelectMany(receipt => receipt.AppliedActions)
                .Select(action => action.Item), ReferenceEqualityComparer.Instance);
            foreach (EventAction action in manifest.EventActions ?? Array.Empty<EventAction>())
                foreach (Item item in action.Site.Map.GetSector(action.Site.X, action.Site.Y).Items)
                    if (item != null && item.Map == action.Site.Map && IsEventActionTarget(item) &&
                        action.Matches(item, EventSite.At(item.Map, item.Location)))
                        excluded.Add(item);
            foreach (Item root in excluded.ToArray())
                excluded.UnionWith(Utility.OwnedObjectGraph(root).OfType<Item>());
            return excluded;
        }

        private static void SaveEventPackage(string path, Manifest manifest, EventAction[] actions,
            IReadOnlyList<IEntity>? roster, Map installedFacet)
        {
            manifest.EventActions = actions.Length == 0 ? null : actions;
            ValidateEventActions(manifest);
            string temporary = TemporaryPath(path);
            try
            {
                if (roster == null)
                {
                    File.Copy(path, temporary);
                    using ZipArchive zip = ZipFile.Open(temporary, ZipArchiveMode.Update);
                    RequireEntry(zip, ManifestEntry).Delete();
                    using Stream output = zip.CreateEntry(ManifestEntry, CompressionLevel.Optimal).Open();
                    JsonSerializer.Serialize(output, manifest);
                }
                else
                {
                    if (roster.Count == 0)
                        throw new InvalidOperationException("There are no event members to publish.");

                    HashSet<Serial> serials = new(roster.Select(member => member.Serial));
                    Map? source = manifest.FacetIndexes?.Length > 1 ? null : ReadFacet(manifest.SourceMapIndex);
                    Capture capture = new(includeInternalReferences: false, roster: serials, installedFacet: installedFacet,
                        sourceFacet: source);
                    int[] facets = manifest.FacetIndexes ?? new[] { manifest.SourceMapIndex };
                    foreach (IEntity member in roster)
                    {
                        if (member.Map == null || member.Map != Map.Internal &&
                            !facets.Contains(capture.PackageMap(member.Map).MapIndex))
                            throw new InvalidOperationException($"Return event member {member.Serial} to an installation facet before publishing.");
                        if (member is Item item && (item.HeldBy != null ||
                            item.Parent is IEntity parent && !serials.Contains(parent.Serial)))
                            throw new InvalidOperationException($"Return event item {member.Serial} to the installation before publishing.");
                        capture.Add(member);
                    }

                    manifest.Types.Clear();
                    WritePackage(temporary, capture, manifest);
                }
                File.Move(temporary, path, overwrite: true);
            }
            finally
            {
                File.Delete(temporary);
            }
        }

        public static void OnEditEvent(CommandEventArgs e)
        {
            Mobile from = e.Mobile;
            if (from.AccessLevel < EventEditorAccess)
                return;

            if (e.Length == 0)
            {
                RunCommand(from, "EditEvent", () => OpenNearbyEvent(from));
                return;
            }

            if (e.Length != 1 || !IsPackageName(e.GetString(0)))
            {
                from.SendMessage("Usage: [EditEvent [event name | restore ID]");
                return;
            }

            RunCommand(from, "EditEvent", () =>
            {
                string key = e.GetString(0);
                Receipt? receipt = FindReceipts(key).Length == 0 ? null : GetReceipt(key, from.Map);
                return OpenEventEditor(from, receipt?.PackageName ?? key, receipt);
            });
        }

        private static void OnEditMirror(CommandEventArgs e)
        {
            if (e.Length != 0)
            {
                e.Mobile.SendMessage("Usage: [EditMirror");
                return;
            }

            RunCommand(e.Mobile, "EditMirror", () =>
            {
                MirrorFelucca.MirrorRoster roster = MirrorFelucca.RequireRoster();
                var manifest = new Manifest { SourceMapIndex = Map.Trammel.MapIndex };
                var editor = new EventEditor(roster.PackageName, roster, Map.Trammel, manifest, path: null);
                CancelEventSelection(e.Mobile);
                e.Mobile.CloseGump(typeof(EditEventGump));
                ShowEventEditor(e.Mobile, editor);
                return $"EditMirror: opened the Trammel mirror roster ({roster.RestoreId}).";
            });
        }

        private static string EditorCommand(Receipt? receipt) =>
            receipt is MirrorFelucca.MirrorRoster ? "EditMirror" : "EditEvent";

        private static string OpenEventEditor(Mobile from, string name, Receipt? receipt)
        {
            string path = ResolvePackageForRead(name);
            Manifest manifest = ReadEventPackage(path);
            Map facet = receipt?.DestinationFacet ?? LiveEventFacetsOrDefault(receipt, from.Map);
            var editor = new EventEditor(name, receipt, facet, manifest, path);
            CancelEventSelection(from);
            from.CloseGump(typeof(EditEventGump));
            ShowEventEditor(from, editor);
            return $"EditEvent: opened {name}" + (receipt == null ? "." : $" ({receipt.RestoreId}).");
        }

        private static void CancelEventSelection(Mobile from)
        {
            Target? pending = from.Target;
            if (pending is EventEditorTarget or EventRosterTarget)
                pending.Cancel(from, TargetCancelType.Overriden);
            from.CloseGump(typeof(EditEventPickerGump));
        }

        private static string OpenNearbyEvent(Mobile from)
        {
            if (from.Map is not Map facet || facet == Map.Internal)
                return "EditEvent: Enter the world or use [EditEvent <event name | restore ID>.";

            NearbyEvent[] choices = FindNearbyEvents(facet, from.Location);
            if (choices.Length == 1)
            {
                Receipt receipt = choices[0].Receipt;
                return OpenEventEditor(from, receipt.PackageName, receipt);
            }

            CancelEventSelection(from);
            if (choices.Length > 1)
            {
                from.SendGump(new EditEventPickerGump(facet, choices));
                return $"EditEvent: choose one of {choices.Length} nearby installations on {facet.Name}.";
            }

            from.Target = new EventRosterTarget();
            return "EditEvent: Target a roster item or use [EditEvent <event name | restore ID>.";
        }

        private sealed record NearbyEvent(Receipt Receipt, Item Item, int Distance);

        private static bool CanSelectEventReceipt(Receipt receipt) =>
            !receipt.Deleted && ReferenceEquals(World.FindItem(receipt.Serial), receipt) &&
            receipt.ArchiveEntries?.Any(entry => FindArchivedEntity(entry) != null) != true;

        private static NearbyEvent[] FindNearbyEvents(Map facet, Point3D location)
        {
            List<NearbyEvent> choices = new();
            foreach (Receipt receipt in ActiveReceipts().Where(CanSelectEventReceipt))
            {
                Item? closest = null;
                int distance = NearbyEventRange + 1;
                foreach (IEntity member in receipt.Members)
                {
                    if (member is not Item { Deleted: false, Parent: null, HeldBy: null } item || item.Map != facet ||
                        Math.Abs(item.Z - location.Z) > NearbyEventHeight)
                        continue;

                    int tiles = Math.Max(Math.Abs(item.X - location.X), Math.Abs(item.Y - location.Y));
                    if (tiles < distance && ReferenceEquals(World.FindItem(item.Serial), item))
                    {
                        closest = item;
                        distance = tiles;
                    }
                }

                if (closest != null)
                    choices.Add(new NearbyEvent(receipt, closest, distance));
            }

            return choices.OrderBy(choice => choice.Distance)
                .ThenBy(choice => choice.Receipt.PackageName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(choice => choice.Receipt.RestoreId, StringComparer.Ordinal).ToArray();
        }

        private static Map LiveEventFacetsOrDefault(Receipt? receipt, Map fallback) =>
            receipt == null ? fallback : LiveEventFacets(receipt).Take(2).ToArray() is [Map only] ? only : fallback;

        private sealed class EventEditor(string name, Receipt? receipt, Map facet, Manifest package, string? path)
        {
            private EventAction[] m_Published = EventActionsOn(package, facet);
            private (DateTime Time, long Length) m_PackageStamp = path == null ? default : ReadPackageStamp(path);

            private static (DateTime, long) ReadPackageStamp(string file)
            {
                FileInfo info = new(file);
                return (info.LastWriteTimeUtc, info.Length);
            }

            internal string Name => name;
            internal Map Facet => facet;
            internal Receipt? Receipt => receipt;
            internal bool IsMirror => receipt is MirrorFelucca.MirrorRoster;
            internal string Command => EditorCommand(receipt);
            internal EventAction[]? Draft { get; set; }
            internal EventAction[] Actions => Receipt?.EventActions ?? Draft ?? m_Published;

            private EventAction[] ToPackage(EventAction[] actions, Manifest manifest) => manifest.FacetIndexes?.Length > 1
                ? actions : actions.Select(action => action.Remap(facet.MapIndex, manifest.SourceMapIndex)).ToArray();

            internal void Validate(EventAction[] actions) => ValidateEventActions(package, ToPackage(actions, package));

            internal string Publish()
            {
                if (receipt is MirrorFelucca.MirrorRoster)
                {
                    Receipt mirror = RequireLiveReceipt(this);
                    int members = LiveReceiptMembers(mirror).Count;
                    mirror.ItemEditsPending = false;
                    return $"EditMirror: published changes to the current roster of {members} objects. Save the world to keep them.";
                }

                List<IEntity>? roster = Receipt == null ? null : LiveReceiptMembers(Receipt);
                bool publishItems = Receipt?.ItemEditsPending == true ||
                    Receipt?.ItemEdits.Any(edit => edit.Origin == null && !edit.Item.Deleted && edit.Item.Map != Map.Internal) == true;
                if (publishItems)
                    RequireLiveReceipt(this);

                string currentPath = ResolvePackageForRead(Name);
                Manifest latest = ReadEventPackage(currentPath);
                EventAction[] published = EventActionsOn(latest, facet);
                EventAction[] actions = Actions;
                if (publishItems || !actions.SequenceEqual(published))
                {
                    if (path == null || currentPath != path || ReadPackageStamp(path) != m_PackageStamp || !published.SequenceEqual(m_Published))
                        throw new InvalidOperationException("The package changed while the editor was open. Open EditEvent again before publishing.");
                    SaveEventPackage(path, latest, ToPackage(actions, latest), publishItems ? roster : null, facet);
                    m_PackageStamp = ReadPackageStamp(path);
                }

                if (Receipt != null)
                    Receipt.ItemEditsPending = false;
                m_Published = actions;
                string items = publishItems ? $" and {roster!.Count} roster objects" : string.Empty;
                return $"EditEvent: published {actions.Length} rules{items} to {Path.GetFileName(path)}.";
            }

            internal void WarnIfUnpublished(Mobile from, bool closing)
            {
                if (from.Deleted || from.AccessLevel < EventEditorAccess || Receipt?.Deleted == true)
                    return;

                if (IsMirror)
                {
                    if (Receipt!.ItemEditsPending)
                        from.SendMessage("EditMirror: Unsaved roster changes. Use Publish to confirm the live edits, then save the world.");
                    return;
                }

                if (Receipt?.ItemEditsPending != true && Actions.SequenceEqual(m_Published))
                    return;

                string outcome = !closing ? "Use Publish to keep them in the package." :
                    Receipt == null ? "The draft was discarded." : "A world save keeps the installed edits.";
                from.SendMessage($"EditEvent: Unsaved package changes for {Name}. {outcome}");
            }
        }

        private static void ShowEventEditor(Mobile from, EventEditor editor)
        {
            if (!from.Deleted && from.AccessLevel >= EventEditorAccess)
                from.SendGump(new EditEventGump(editor));
        }

        private static void EditEvent(Mobile from, EventEditor editor, EventAction action, bool remove)
        {
            if (from.Deleted || from.AccessLevel < EventEditorAccess)
                return;

            RunCommand(from, editor.Command, () =>
            {
                EventAction[] before = editor.Actions;
                EventAction[] after = remove ? before.Where(entry => entry != action).ToArray() :
                    before.Where(entry => entry.TargetIdentity != action.TargetIdentity).Append(action).ToArray();
                if (remove && after.Length == before.Length)
                    throw new InvalidOperationException("That action changed. Reopen the editor.");

                editor.Validate(after);
                if (editor.Receipt is Receipt receipt)
                {
                    List<IEntity> members = LiveReceiptMembers(receipt);
                    if (editor.IsMirror || LiveEventFacets(receipt).Any())
                        ReplaceAppliedEventActions(receipt, after, EditorPortals(receipt, members),
                            changes => ChangeEventActions(changes, apply: true));
                    else
                        receipt.EventActions = after;

                    if (editor.IsMirror)
                        receipt.ItemEditsPending = true;
                    else
                        foreach (Teleporter teleporter in members.OfType<Teleporter>())
                            teleporter.MarkFreezeDryPlacement();
                }
                else
                    editor.Draft = after;

                string destination = action.MoveTo is EventSite site ? $" to {site}" : string.Empty;
                string description = action.Kind == EventActionKind.KeepInPlace ? "Keep in place" : action.Kind.ToString();
                return $"{editor.Command}: {(remove ? "removed" : "recorded")} {description} at {action.Site}{destination} for {editor.Name}.";
            });
        }

        internal sealed record EventItemEdit(Item Item, EventSite? Origin, IReadOnlyList<IEntity>? IncludedMembers = null)
        {
            internal bool Included => IncludedMembers != null;
            internal string ActionName => Origin != null ? "Move" : Included ? "Include" : "Add";

            internal void Write(GenericWriter writer, int version)
            {
                writer.Write(Item);
                writer.Write(Origin.HasValue);
                if (Origin is EventSite origin)
                    origin.Write(writer);
                if (version >= 7)
                {
                    writer.Write(IncludedMembers?.Count ?? -1);
                    if (IncludedMembers != null)
                        foreach (IEntity member in IncludedMembers)
                            writer.Write(member.Deleted ? Serial.MinusOne : member.Serial);
                }
            }

            internal static EventItemEdit? Read(GenericReader reader, int version)
            {
                Item? item = reader.ReadItem();
                EventSite? origin = reader.ReadBool() ? EventSite.Read(reader) : null;
                List<IEntity>? included = null;
                int count = version >= 7 ? reader.ReadInt() : -1;
                if (count >= 0)
                {
                    included = new();
                    for (int i = 0; i < count; i++)
                        if (reader.ReadEntity() is IEntity member)
                            included.Add(member);
                }

                return item == null ? null : new(item, origin, included);
            }
        }

        private static Receipt RequireLiveReceipt(EventEditor editor)
        {
            Receipt receipt = editor.Receipt ?? throw new InvalidOperationException("Restore the event before editing its items.");
            if (receipt.Deleted || World.FindItem(receipt.Serial) != receipt)
                throw new InvalidOperationException("This installation is no longer in the world.");
            if (!editor.IsMirror && (!LiveEventFacets(receipt).Any() ||
                receipt.ArchiveEntries?.Any(entry => FindArchivedEntity(entry) != null) == true))
                throw new InvalidOperationException("Unarchive the event before editing its items.");
            return receipt;
        }

        private static void RequireEventFacet(Receipt receipt, EventSite site)
        {
            IEnumerable<Map> facets = receipt.DestinationFacets.Count == 0 ? LiveEventFacets(receipt) : receipt.DestinationFacets;
            if (!facets.Contains(site.Map))
                throw new InvalidOperationException("Choose a position on one of the installation's facets.");
            if (receipt is MirrorFelucca.MirrorRoster && MirrorFelucca.IsProtectedLocation(site.Location))
                throw new InvalidOperationException("Choose a position outside the protected mirror areas.");
        }

        private static EventSite TargetEventSite(Mobile from, object target)
        {
            if (target is not IPoint3D point || from.Map == null || from.Map == Map.Internal)
                throw new InvalidOperationException("Target a position in the world.");
            if (target is Item item)
                point = item.GetWorldTop();
            return EventSite.At(from.Map, new Point3D(point));
        }

        private static Item PlacedEventItem(object target)
        {
            if (target is Item selected)
            {
                Item item = OwnerOrSelf(selected);
                if (IsEventActionTarget(item) && item.Map != null && item.Map != Map.Internal)
                    return item;
            }
            throw new InvalidOperationException("Target a placed world item.");
        }

        private static Item TargetEventItem(EventEditor editor, object target, bool allowMember)
        {
            Item item = PlacedEventItem(target);
            if (editor.IsMirror)
                foreach (Item part in Utility.OwnedObjectGraph(item).OfType<Item>())
                    if (part.Map != Map.Internal)
                        RequireEventFacet(editor.Receipt!, EventSite.At(part.Map, part.Location));

            foreach (Receipt receipt in ActiveRosters())
            {
                bool mirrorBase = receipt is MirrorFelucca.MirrorRoster && !editor.IsMirror;
                if (!mirrorBase && receipt.Members.Contains(item) && (!allowMember || receipt != editor.Receipt))
                    throw new InvalidOperationException($"This item belongs to the {receipt.PackageName} installation.");
                if (receipt != editor.Receipt && receipt.AppliedActions.Any(action => action.Item == item))
                    throw new InvalidOperationException($"The {receipt.PackageName} installation already manages this item.");
            }
            return item;
        }

        private static void RecordWorldAction(Mobile from, EventEditor editor, Item item, EventActionKind kind,
            EventSite? moveTo = null)
        {
            if (editor.IsMirror && moveTo is EventSite destination)
                RequireMirrorPlacement(editor.Receipt!, item, destination);
            EventSite origin = editor.Receipt?.AppliedActions.FirstOrDefault(action => action.Item == item)?.Site ??
                EventSite.At(item.Map, item.Location);
            EditEvent(from, editor, EventAction.For(item, kind, origin, moveTo), remove: false);
        }

        private static IEnumerable<EventSite> EditorPortals(Receipt receipt, IEnumerable<IEntity> members) =>
            receipt is MirrorFelucca.MirrorRoster ? Array.Empty<EventSite>() : PlacedEventPortals(members);

        private static void RefreshEventPlacement(Receipt receipt) =>
            ReplaceAppliedEventActions(receipt, receipt.EventActions, EditorPortals(receipt, receipt.Members),
                changes => ChangeEventActions(changes, apply: true));

        private static HashSet<IEntity> EventItemGraph(Item item)
        {
            if (!IsEventActionTarget(item) || item is FDCapture or FDRegionMarker or Corpse)
                throw new InvalidOperationException("Choose an item that can be placed in a FreezeDry package.");

            HashSet<IEntity> graph = new(Utility.OwnedObjectGraph(item), ReferenceEqualityComparer.Instance);
            foreach (IEntity member in graph)
                RequireSerialConstructor(member.GetType());
            return graph;
        }

        private static void EnrollEventItem(Receipt receipt, Item item, HashSet<IEntity> graph, bool included)
        {
            receipt.AddMembers(graph);
            try
            {
                if (!included)
                    SetEventSchedules(graph, archived: false, receipt.Members);
                RefreshEventPlacement(receipt);
            }
            catch
            {
                receipt.RemoveMembers(graph);
                throw;
            }

            receipt.ItemEdits.Add(new(item, null, included ? graph.ToArray() : null));
            receipt.ItemEditsPending = true;
        }

        private static void IncludeEventItem(Mobile from, EventEditor editor, object target)
        {
            RunCommand(from, editor.Command, () =>
            {
                Receipt receipt = RequireLiveReceipt(editor);
                Item item = PlacedEventItem(target);

                if (receipt.Members.Contains(item))
                    return $"{editor.Command}: {item.Serial} is already part of {receipt.PackageName}.";

                HashSet<IEntity> graph = EventItemGraph(item);
                foreach (Receipt owner in ActiveRosters())
                {
                    bool overlaps = owner.Members.Any(graph.Contains);
                    bool borrowed = owner.AppliedActions.Any(action => graph.Contains(action.Item) ||
                        action.Attachments.Any(attachment => graph.Contains(attachment.Item)));
                    if (owner != receipt && (overlaps || borrowed))
                    {
                        string ownerDescription = owner is MirrorFelucca.MirrorRoster ? "the Trammel mirror" :
                            $"another event, {owner.PackageName}";
                        return $"{editor.Command}: {item.Serial} belongs to {ownerDescription} ({owner.RestoreId}).";
                    }
                    if (overlaps)
                        throw new InvalidOperationException($"An owned part is already on the {receipt.PackageName} roster.");
                    if (borrowed)
                        throw new InvalidOperationException("Undo the temporary action on this item before including it.");
                }

                foreach (IEntity member in graph)
                {
                    Map map = member.Map ?? throw new InvalidOperationException($"Place {member.Serial} before including it.");
                    if (map != Map.Internal)
                        RequireEventFacet(receipt, EventSite.At(map, member.Location));
                }

                EnrollEventItem(receipt, item, graph, included: true);
                return $"{editor.Command}: added {item.GetType().Name} {item.Serial} to {receipt.PackageName}.";
            });
        }

        private static void AddEventItem(Mobile from, EventEditor editor, string[] args, EventSite destination)
        {
            RunCommand(from, editor.Command, () =>
            {
                Receipt receipt = RequireLiveReceipt(editor);
                RequireEventFacet(receipt, destination);
                Item? added = null;
                Add.InvokeForEvent(from, destination.Location, args, item =>
                {
                    try
                    {
                        HashSet<IEntity> graph = EventItemGraph(item);
                        PlaceEventItem(item, destination);
                        if (!editor.IsMirror)
                            foreach (Teleporter portal in graph.OfType<Teleporter>())
                                portal.MarkFreezeDryPlacement();
                        else
                            foreach (Item part in graph.OfType<Item>())
                                if (part.Map != Map.Internal)
                                    RequireEventFacet(receipt, EventSite.At(part.Map, part.Location));
                        EnrollEventItem(receipt, item, graph, included: false);
                        added = item;
                    }
                    catch
                    {
                        item.Delete();
                        throw;
                    }
                });
                return added == null ? $"{editor.Command}: no item was added to {editor.Name}." :
                    $"{editor.Command}: added {added.GetType().Name} {added.Serial} at {destination} to {editor.Name}.";
            });
        }

        private static void RequireMirrorPlacement(Receipt receipt, Item item, EventSite destination)
        {
            foreach (Item part in Utility.OwnedObjectGraph(item).OfType<Item>())
            {
                if (part.Parent != null || part.Map != item.Map)
                    continue;
                var location = new Point3D(destination.X + part.X - item.X, destination.Y + part.Y - item.Y,
                    destination.Z + part.Z - item.Z);
                RequireEventFacet(receipt, EventSite.At(destination.Map, location));
            }
        }

        private static void MoveRosterItem(Receipt receipt, Item item, EventSite destination)
        {
            if (receipt is MirrorFelucca.MirrorRoster)
                RequireMirrorPlacement(receipt, item, destination);
            MoveEventGraph(item, destination, () => RefreshEventPlacement(receipt));
        }

        private static void MoveEventItem(Mobile from, EventEditor editor, Item item, EventSite destination)
        {
            if (editor.Receipt?.Members.Contains(item) != true)
            {
                RecordWorldAction(from, editor, item, EventActionKind.Move, destination);
                return;
            }

            RunCommand(from, editor.Command, () =>
            {
                Receipt receipt = RequireLiveReceipt(editor);
                RequireEventFacet(receipt, destination);
                EventSite origin = EventSite.At(item.Map, item.Location);
                if (origin == destination)
                    return $"{editor.Command}: {item.Serial} is already at {destination}.";

                MoveRosterItem(receipt, item, destination);
                if (!receipt.ItemEdits.Any(edit => edit.Item == item && edit.Origin != null))
                    receipt.ItemEdits.Add(new(item, origin));
                receipt.ItemEditsPending = true;
                return $"{editor.Command}: moved {item.Serial} to {destination} for {editor.Name}.";
            });
        }

        private static void UndoEventItem(Mobile from, EventEditor editor, EventItemEdit edit)
        {
            RunCommand(from, editor.Command, () =>
            {
                Receipt receipt = RequireLiveReceipt(editor);
                Item item = edit.Item;
                if (!receipt.ItemEdits.Contains(edit) || !receipt.Members.Contains(item) || item.Deleted)
                    throw new InvalidOperationException($"That item edit changed. Reopen {editor.Command}.");

                if (edit.Origin is EventSite origin)
                {
                    if (!IsEventActionTarget(item) || item.Map == null || item.Map == Map.Internal)
                        throw new InvalidOperationException("Place the event item in the world before undoing its move.");
                    MoveRosterItem(receipt, item, origin);
                    receipt.ItemEdits.Remove(edit);
                }
                else
                {
                    HashSet<IEntity> graph = new(edit.IncludedMembers ?? Utility.OwnedObjectGraph(item),
                        ReferenceEqualityComparer.Instance);
                    if (edit.Included)
                    {
                        graph.IntersectWith(receipt.Members);
                        receipt.RemoveMembers(graph);
                        try { RefreshEventPlacement(receipt); }
                        catch
                        {
                            receipt.AddMembers(graph);
                            throw;
                        }
                    }
                    else
                    {
                        var remaining = receipt.Members.Where(member => !graph.Contains(member));
                        ReplaceAppliedEventActions(receipt, receipt.EventActions, EditorPortals(receipt, remaining),
                            changes => ChangeEventActions(changes, apply: true));
                        item.Delete();
                        if (!item.Deleted)
                        {
                            RefreshEventPlacement(receipt);
                            throw new InvalidOperationException($"Could not delete the addition {item.Serial}.");
                        }
                        receipt.RemoveMembers(graph);
                    }

                    receipt.ItemEdits.RemoveAll(change => graph.Contains(change.Item));
                }

                receipt.ItemEditsPending = true;
                return $"{editor.Command}: undid {edit.ActionName} for {item.Serial} in {editor.Name}.";
            });
        }

        private sealed class EventEditorTarget(EventEditor editor, bool allowGround, Action<Mobile, object> select)
            : Target(12, allowGround, TargetFlags.None)
        {
            private bool m_Dismissed;

            protected override void OnTarget(Mobile from, object target)
            {
                if (from.AccessLevel < EventEditorAccess)
                    return;
                try
                {
                    select(from, target);
                }
                catch (Exception failure)
                {
                    from.SendMessage($"{editor.Command}: {failure.Message}");
                }
            }

            protected override void OnTargetCancel(Mobile from, TargetCancelType cancelType)
            {
                m_Dismissed = cancelType is TargetCancelType.Overriden or TargetCancelType.Disconnected;
                if (cancelType != TargetCancelType.Disconnected)
                    editor.WarnIfUnpublished(from, closing: m_Dismissed);
            }

            protected override void OnTargetFinish(Mobile from)
            {
                if (!m_Dismissed && from.Target is not EventEditorTarget && from.FindGump(typeof(EditEventGump)) == null)
                    ShowEventEditor(from, editor);
            }
        }

        private sealed class EventRosterTarget() : Target(NearbyEventRange, false, TargetFlags.None)
        {
            protected override void OnTarget(Mobile from, object targeted)
            {
                if (from.AccessLevel < EventEditorAccess)
                    return;

                RunCommand(from, "EditEvent", () =>
                {
                    if (targeted is not Item { Deleted: false } item)
                        return "EditEvent: Target an installed roster item.";

                    Item root = OwnerOrSelf(item);
                    Receipt[] matches = ActiveReceipts().Where(CanSelectEventReceipt)
                        .Where(receipt => receipt.Members.Contains(item) || receipt.Members.Contains(root)).Take(2).ToArray();
                    if (matches.Length == 1)
                        return OpenEventEditor(from, matches[0].PackageName, matches[0]);

                    return matches.Length == 0 ? "EditEvent: That item has no live restore receipt." :
                        "EditEvent: Several receipts claim that item. Use [EditEvent <restore ID>.";
                });
            }
        }

        private sealed class EditEventPickerGump : Gump
        {
            private const int RowsPerPage = 6;
            private readonly Map m_Facet;
            private readonly NearbyEvent[] m_Choices;

            internal EditEventPickerGump(Map facet, NearbyEvent[] choices) : base(105, 95)
            {
                m_Facet = facet;
                m_Choices = choices;
                int pages = (choices.Length + RowsPerPage - 1) / RowsPerPage;
                int footer = 54 + Math.Min(choices.Length, RowsPerPage) * 36;
                AddPage(0);
                AddBackground(0, 0, 415, footer + 48, 9270);
                AddLabel(22, 16, 1152, $"Nearby events - {facet.Name}");
                AddButton(310, footer, 4005, 4007, 0, GumpButtonType.Reply, 0);
                AddLabel(347, footer + 1, 1152, "Close");
                for (int page = 1; page <= pages; page++)
                {
                    AddPage(page);
                    for (int row = 0; row < RowsPerPage; row++)
                    {
                        int index = (page - 1) * RowsPerPage + row;
                        if (index >= choices.Length)
                            break;

                        NearbyEvent choice = choices[index];
                        int y = 45 + row * 36;
                        AddButton(22, y + 2, 4005, 4007, index + 1, GumpButtonType.Reply, 0);
                        AddLabelCropped(59, y, 330, 18, 1152, choice.Receipt.PackageName);
                        AddLabelCropped(59, y + 16, 330, 18, 1152, $"{choice.Distance} tiles - {choice.Item.GetType().Name}");
                    }

                    if (page > 1)
                        AddButton(22, footer, 4014, 4016, 0, GumpButtonType.Page, page - 1);
                    if (page < pages)
                        AddButton(125, footer, 4005, 4007, 0, GumpButtonType.Page, page + 1);
                    if (pages > 1)
                        AddLabel(62, footer + 1, 1152, $"{page} of {pages}");
                }
            }

            public override void OnResponse(NetState sender, RelayInfo info)
            {
                if (sender.Mobile is not Mobile from || from.AccessLevel < EventEditorAccess ||
                    info.ButtonID < 1 || info.ButtonID > m_Choices.Length)
                    return;

                Receipt receipt = m_Choices[info.ButtonID - 1].Receipt;
                RunCommand(from, "EditEvent", () => from.Map == m_Facet && CanSelectEventReceipt(receipt)
                    ? OpenEventEditor(from, receipt.PackageName, receipt)
                    : "EditEvent: The selection has changed. Run [EditEvent again.");
            }
        }

        private sealed class EditEventGump : Gump
        {
            private const int RowsPerPage = 6;
            private readonly EventEditor m_Editor;
            private readonly EventAction[] m_Actions;
            private readonly AppliedEventAction[] m_Automatic;
            private readonly EventItemEdit[] m_ItemEdits;

            public EditEventGump(EventEditor editor) : base(105, 95)
            {
                m_Editor = editor;
                m_Actions = editor.Actions.Reverse().ToArray();
                m_Automatic = editor.Receipt?.AppliedActions.Where(action => action.Automatic && !action.Item.Deleted).ToArray()
                    ?? Array.Empty<AppliedEventAction>();
                m_ItemEdits = editor.Receipt?.ItemEdits.Where(edit => !edit.Item.Deleted).Reverse().ToArray()
                    ?? Array.Empty<EventItemEdit>();
                int itemEnd = m_Actions.Length + m_ItemEdits.Length;
                int count = itemEnd + m_Automatic.Length;
                int pages = Math.Max(1, (count + RowsPerPage - 1) / RowsPerPage);
                var autoDisabled = editor.Receipt?.AppliedActions.Where(action =>
                    action.Kind == EventActionKind.Internalize && action.OriginalRunning == true &&
                    !action.Automatic && !action.Item.Deleted).ToLookup(action => action.Site);

                AddPage(0);
                AddBackground(0, 0, 575, 398, 9270);
                string heading = editor.IsMirror ? "Editing Mirror" : "Editing Event";
                AddHtml(22, 16, 412, 20, $"<BASEFONT COLOR=#FFFFFF>{heading} - </BASEFONT>" +
                    $"<BASEFONT COLOR=#FFFF00>{WebUtility.HtmlEncode(editor.Name)}</BASEFONT>", false, false);
                AddLabelCropped(447, 16, 106, 20, 1152, editor.Facet.Name);

                AddButton(22, 48, 4005, 4007, 2, GumpButtonType.Reply, 0);
                AddLabel(59, 49, 1152, "Internalize object");
                AddButton(206, 48, 4005, 4007, 5, GumpButtonType.Reply, 0);
                AddLabel(243, 49, 1152, "Move object");
                AddButton(374, 48, 4005, 4007, 6, GumpButtonType.Reply, 0);
                AddLabel(411, 49, 1152, "Include object");

                AddButton(22, 82, 4005, 4007, 4, GumpButtonType.Reply, 0);
                AddLabel(59, 83, 1152, "Add object");
                AddBackground(137, 77, 416, 28, 3000);
                AddTextEntry(145, 83, 400, 20, 1152, 0, "");

                AddImageTiled(22, 113, 531, 235, 2624);
                AddAlphaRegion(22, 113, 531, 235);
                AddButton(375, 360, 4005, 4007, 3, GumpButtonType.Reply, 0);
                AddLabel(412, 361, 1152, "Publish");
                AddButton(475, 360, 4005, 4007, 0, GumpButtonType.Reply, 0);
                AddLabel(512, 361, 1152, "Close");

                for (int page = 1; page <= pages; page++)
                {
                    AddPage(page);
                    for (int row = 0; row < RowsPerPage; row++)
                    {
                        int index = (page - 1) * RowsPerPage + row;
                        if (index >= count)
                            break;

                        int y = 122 + row * 36;
                        string label;
                        string detail;
                        if (index < m_Actions.Length)
                        {
                            EventAction action = m_Actions[index];
                            string type = action.Type.Split('.').Last();
                            label = action.Kind == EventActionKind.KeepInPlace ? $"Keep {type} in place" : $"{action.Kind} {type}";
                            detail = action.MoveTo is EventSite move ? $"{action.Site.Location} to {move.Location}" :
                                action.Site.ToString();
                            if (action.Kind == EventActionKind.Internalize &&
                                autoDisabled?[action.Site].Any(change => action.Matches(change.Item, change.Site)) == true)
                                label += " (auto disabled)";
                        }
                        else if (index < itemEnd)
                        {
                            EventItemEdit edit = m_ItemEdits[index - m_Actions.Length];
                            label = $"{edit.ActionName} {edit.Item.GetType().Name}";
                            detail = edit.Item.Serial.ToString();
                        }
                        else
                        {
                            AppliedEventAction action = m_Automatic[index - itemEnd];
                            label = $"Internalize {action.Item.GetType().Name} {(action.OriginalRunning == true ? "(auto disabled)" : "(auto)")}";
                            detail = action.Site.ToString();
                        }

                        AddLabelCropped(31, y, 435, 18, 1152, label);
                        AddLabelCropped(31, y + 16, 435, 18, 1152, detail);
                        AddButton(481, y + 5, 4017, 4019, 10 + index, GumpButtonType.Reply, 0);
                        AddLabel(513, y + 6, 1152, "Undo");
                    }

                    if (count == 0)
                        AddLabel(31, 122, 1152, "Choose an object action or enter a type beside Add object.");
                    if (page > 1)
                        AddButton(22, 360, 4014, 4016, 0, GumpButtonType.Page, page - 1);
                    if (page < pages)
                        AddButton(125, 360, 4005, 4007, 0, GumpButtonType.Page, page + 1);
                    if (pages > 1)
                        AddLabel(62, 361, 1152, $"{page} of {pages}");
                }
            }

            public override void OnResponse(NetState sender, RelayInfo info)
            {
                Mobile? from = sender.Mobile;
                if (from == null || from.AccessLevel < EventEditorAccess)
                    return;

                if (info.ButtonID == 0)
                    m_Editor.WarnIfUnpublished(from, closing: true);
                else if (info.ButtonID == 2)
                {
                    from.SendMessage($"Target the world item to internalize for {m_Editor.Name}.");
                    from.Target = new EventEditorTarget(m_Editor, false, (actor, target) =>
                        RecordWorldAction(actor, m_Editor, TargetEventItem(m_Editor, target, allowMember: m_Editor.IsMirror),
                            EventActionKind.Internalize));
                }
                else if (info.ButtonID == 3)
                {
                    RunCommand(from, m_Editor.Command, m_Editor.Publish);
                    ShowEventEditor(from, m_Editor);
                }
                else if (info.ButtonID == 4)
                {
                    string? input = info.GetTextEntry(0)?.Text?.Trim();
                    if (string.IsNullOrEmpty(input))
                    {
                        from.SendMessage($"{m_Editor.Command}: enter an item type and any Add arguments next to Add object.");
                        ShowEventEditor(from, m_Editor);
                        return;
                    }

                    from.SendMessage($"Target the placement for the item to add to {m_Editor.Name}.");
                    from.Target = new EventEditorTarget(m_Editor, true, (actor, target) =>
                        AddEventItem(actor, m_Editor, CommandSystem.Split(input), TargetEventSite(actor, target)));
                }
                else if (info.ButtonID == 5)
                {
                    from.SendMessage($"Target the world item to move for {m_Editor.Name}.");
                    from.Target = new EventEditorTarget(m_Editor, false, (actor, target) =>
                    {
                        Item item = TargetEventItem(m_Editor, target, allowMember: true);
                        actor.SendMessage($"Target the new position for {item.Serial}.");
                        actor.Target = new EventEditorTarget(m_Editor, true, (mover, location) =>
                            MoveEventItem(mover, m_Editor, TargetEventItem(m_Editor, item, allowMember: true),
                                TargetEventSite(mover, location)));
                    });
                }
                else if (info.ButtonID == 6)
                {
                    from.SendMessage($"Target an existing item to include in {m_Editor.Name}.");
                    from.Target = new EventEditorTarget(m_Editor, false, (actor, target) => IncludeEventItem(actor, m_Editor, target));
                }
                else if (info.ButtonID >= 10)
                {
                    int index = info.ButtonID - 10;
                    int itemEnd = m_Actions.Length + m_ItemEdits.Length;
                    if (index < m_Actions.Length)
                        EditEvent(from, m_Editor, m_Actions[index], remove: true);
                    else if (index < itemEnd)
                        UndoEventItem(from, m_Editor, m_ItemEdits[index - m_Actions.Length]);
                    else if (index - itemEnd < m_Automatic.Length)
                    {
                        AppliedEventAction action = m_Automatic[index - itemEnd];
                        if (m_Editor.Receipt?.AppliedActions.Contains(action) == true && !action.Item.Deleted)
                            EditEvent(from, m_Editor, EventAction.For(action.Item, EventActionKind.KeepInPlace, action.Site), remove: false);
                        else
                            from.SendMessage("EditEvent: that automatic action changed. Reopen the editor.");
                    }
                    ShowEventEditor(from, m_Editor);
                }
            }

            public override void OnServerClose(NetState owner)
            {
                if (owner.Mobile is Mobile from)
                    m_Editor.WarnIfUnpublished(from, closing: true);
            }
        }
    }
}
