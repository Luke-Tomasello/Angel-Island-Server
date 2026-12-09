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

/* Scripts/Commands/FDFile.cs
 * Changelog
 *  12/9/2026, Adam (Console output)
 *      Route console output through Utility.Monitor.
 *  12/3/2026, Adam (Mirror rosters)
 *     - Route FD and FreezeDry through the existing capture, restore, and format commands.
 *     - Share saved membership and teardown with the Felucca mirror roster.
 *  12/2/2026, Adam (EditEvent)
 *     - Persist the original Running state of internalized world objects.
 *     - Accept event titles and package names in Restore and Format and clarify facet confirmations.
 *  12/1/2026, Adam (EditEvent building)
 *     - Give the event editor Administrator access and persist item additions and undo positions.
 *     - Save Include actions separately so undo releases the original world item.
 *     - Publish the tracked roster with portable facets and receipt-only object references.
 *  11/30/2026, Adam (Event world changes)
 *     - Edit portable event actions and use saved prior state throughout the restore receipt lifecycle.
 *     - Save archive return positions with their world objects and keep the legacy archive reader.
 *     - Inspect an item for super addon membership, restore time, and creation age with FDQuery.
 *  11/29/2026, Adam (FreezeDry Format)
 *     - Delete receipt containers with their current contents during Format.
 *     - Show the package filename in restore facet confirmations.
 *  11/28/2026, Adam (FreezeDry package location)
 *     - Read restorable packages from Data/FreezeDry first, then the working directory, so curated events
 *       live under Data while transient recovery captures stay in the working-directory drop zone.
 *  11/28/2026, Adam (FreezeDry archives)
 *     - Archive a restore receipt across its recorded world facets and return each object to its original site.
 *     - Start receipt-managed event objects on restore or unarchive and expire them when archived.
 *  11/27/2026, Adam (FreezeDry capture definitions)
 *     - Replace FDRegionControl with a reusable FDCapture item and store its per-facet areas in the package.
 *     - Restore multi-facet events to their recorded facets under one restore receipt.
 *     - Support a reviewed legacy adoption roster for PatchV279 and protect items outside the verified ownership graph.
 *     - Share portable object type and ownership checks with spawner definitions.
 *     - Upgrade legacy spawners after import hydration and discard unreferenced staged templates.
 *     - Use the shared object ownership walk for capture, archives, and restore validation.
 *  11/26/2026, Adam (legacy FreezeDry archives)
 *     - Restore region controls packed in legacy event captures and translate the older chest item spawner link.
 *     - Keep indexed container contents that predate the rollback roster and validate their captured ownership.
 *     - Ask for confirmation before restoring a package on a different facet.
 *     - Require Format before restoring the same package again and record the destination facet in the receipt.
 *  11/25/2026, Adam (FreezeDry packages)
 *     - Add portable single-file Backup and Restore and use world-saved receipts for Format.
 *     - Move region archives and mobile definitions into FreezeDryPackage, with validated reads and safe updates.
 *     - Convert legacy capture directories to portable packages without placing their objects on a world facet.
 *     - Direct legacy Restore and Format requests to FDConvert and bracket bulk commands with a network receive pause.
 *     - Broadcast the player notice after basic validation and before pausing network receives.
 *     - Preserve legacy format identities during conversion so a shard can adopt a verified legacy restore.
 *     - Copy the legacy adoption receipt ID to the clipboard when adoption is applied.
 *     - Retire the original backup, restore and format implementation in place while preserving legacy capture and saved region compatibility.
 *  11/4/2026, Adam (FDFormat -force)
 *      [FDFormat <filename> [-force]: a handle mismatch (objects instantiated on a different server) now stops the format;
 *          -force overrides it. Previously the mismatch printed "Fail" but the delete went ahead anyway.
 *  5/5/2024, Adam (FDToIntMap, FDToWorld)
 *      Add FDToIntMap, and FDToWorld to move established setups from the world to int map storage and back again.
 *      This differs from FDBackup and FDRestore as it simply moves items to int map storage. This cannot be used to move items across shards
 *          as the serial numbers are not changed. This effectively allows you to archive one quest/event (christmas 2023 for example,) and instantiate a different one.
 *          These two functions make use of an FDRegion control to define:
 *          1. the rectangles to backup
 *          2. the map
 *          3. the name
 *  2/27/2024, Adam (MovingCrates)
 *      Disallow the capture of moving crates because of their special behaviors.
 *      MovingCrates auto delete when the last item us removed. Part of the [FDBackup create temp objects and adds/removes item from them.
 *      This behavior is problematic.
 *      Future possible solution: Just like Item has a Dupe override, we could add a DeepDupe override so that the chain of connected objects
 *          could be communicated back up to [FDBackup. 
 *          For now however, we will simply disallow the operation.
 *  2/12/2024, Adam: HOW THE SYSTM WORKS
 *  ------- Source Computer -------
 *  --- [FDBackup <name>
 *  --- Copy folder named <name>.fddb to destination computer (same folder from where it was copied.)
 *  ------- Destination Computer -------
 *  --- [FDRestore <name>
 *  * Copies items 'in whole', from one location to another, or more importantly, from one shard to another 
 *  * In Whole means that not only are the items copied, but any items they may contain (sub items), or reference (properties)
 *  1. Sub Items Example: a container that has an Enchanted Scroll in it.
 *  a. The Container 'contains' the scroll, so that is copied.
 *  2. Properties Example I:
 *  a. The scroll in the above example has a property called "Item" and it points to a weapon stashed on the internal map.
 *  aa. A copy is made of the weapon  on the internal map and relinked to the copied scroll, which is places in the copied container.
 *  2a. Properties Example II: in Example I, we made a copy of the weapon that resides on the internal map. In a second case, the 'linked'
 *      item may be part of the capture. Example Motion Controller 'links to' an Effect Controller. Both are part of the capture.
 *      In this case, both the Motion Controller and Effect Controller are copied and relinked with new serial numbers.
 *  2b. The difference, and an important aspect of the system, is that in Example I, the weapon was not part of the capture rectangle 
 *          (it was on the internal map.)
 *  3.  In Example II above, both the Motion Controller and Effect Controller were part of the capture rectangle. But what if the 
 *          Effect Controller is not part of the capture? The Motion Controller link to that object will be broken. (null)
 *  HOW THE SYSTM WORKS - INTERNALS
 *      * Old System: The old system, each shard maintained a notion of 'reserved serials'. The source shard would package up items 
 *          (not the deep copy described above, but only surface items and their subitems,) with these reserved serials.
 *          The *actual* items you are targeting on the source shard would have it's items reserialized. These items would then be serialized
 *          to disk to be read back by the destination shard. The problems here are two fold. First we are modifying our source shards 
 *          serial numbers. This is booth ugly and can cause problems for any linkages between items, or macros which may know of these serials.
 *          Secondly, the destination shard would have to be using the exact starting reserved serial. This was a major stumbling block each time
 *          we wished to do a restore. As you would imagine, the items restored on the destination would all be using these reserved serials.
 *      * New System: 
 *          1. We now share the Reserved Serial Database (one integer essentially, the starting point,) across all GMN shard.
 *          2. Reserved Serials are now temporal. That is, the only exist for the save and restore.
 *          2a. DEEP COPIES are made of the items to save on the source shard, so no *actual* in-use, items ever get changed.
 *          2b. DEEP COPIES are made of the restored items on the destination shard, so all restored items will be using that shard's natural
 *                  serializing scheme.
 *      * Magical Elements: DeepCopy, CopyItem and a family of Property functions make all this possible.
 *          There are also a handful of mapping data structures that handle for instance, linking the newly created maul to the newly created
 *              Enchanted Scroll, and placing the newly created Enchanted Scroll in the newly created container.
 *      * Take Aways: 
 *          1. Items in an Item's Items are always 'duped' and relinked
 *          2. Items referenced in an Item's properties that resides on the internal map is duped, and relinked with the new item
 *          3. Items referenced in an Item's properties that are part of the capture are duped and relinked.
 *          4. Items referenced in an Item's properties that are NOT part of the capture have their links set to null.
 *      * Notes: Addons are supported and collected and reinstantiated on the destination server as a collection of static tiles.
 *  2/12/2024, Adam: Refactor III
 *      1. We no longer care *directly* about reserved serials on the receiver side, for item construction.
 *      2. we still use reserved serials on the sender's side, bt they are used here for the FDLinkPatcher()
 *      3. we simply create a new Item on the receiver's side instead of using the whole reserved serials tap dance
 *      4. FDLinkPatcher: This is the guy that resolves item PROPERTIES that link to item. Example:
 *          music motion controller, all of the different controllers, and enchanted scrolls
 *  2/7/2024, Adam
 *      Refactor: II
 *          The old (original) model would reassign the serials of the 'in-world items' to serialize. This means that if
 *          you were to capture a treasure chest to freeze dry, the system would reassign the serial of the 
 *          treasure chest and everything within, THEN serialize that as the FDFile. (thus changing the current world.)
 *          This is both unnecessary and causes visual hiccups if the number of surface level items to capture is
 *          in the hundreds or thousands. (They are removed from view (remove packet,) while the serial is updated.)
 *          In this new model, we create duplicates of the items and sub items we wish serialize. Example:
 *          1. Target a RecallRune to freeze dry
 *          2. *Make a copy* of the RecallRune. Then ReassignSerial on that.
 *          3. Serialize the dupe
 *          4. delete the dupe
 *  2/6/2023 Adam
 *      1. Recast from an area Container capture and restore to an area Item capture and restore tool
 *      2. Allows for changing maps: backup in Felucca, restore in Trammel for example
 *      3. Future enhancement: hand back an array of the top level items so that their X/Ys may be adjusted.
 *  8/18/2023
 *      Refactor: I
 *      Purpose: To copy N containers from one shard/server/backup to another. Typically, this is a recovery operation
 *      Process: 
 *          1. To ensure the same 'reserved serial range' is available on both computers.
 *              This is done with the ReservedSerialConsole. if source and destination servers have different values for 
 *              FirstAvailableSerial, set both servers to the same value (Use the greater of the two.)
 *              Note: this model creates holes in our table. We have 0x10000000, or 268,435,456 available slots to play with
 *                  At some point, we will want some sort of smart allocator / defrag.
 *          2. Dump the containers to disk with DumpContArray. You will supply a root name for the array, "adam" for instance.
 *          3. Move the N .bin, .idx files to the destination computer LocalSerialHeap.BaseDirectory (where the program runs.)
 *          4. Load the containers using LoadContArray.
 *              Note: The containers will be loaded at the same location from which they were saved.
 *      Tips and tricks: 
 *          a. Sometimes I like to gather all the containers to restore, and place them in my house. This allows me control of the 
 *              restored containers.
 *             Other times, I want them in their starting locations. (Replacing a players stolen goods.)
 *              In this case, Be aware that if there are existing containers in the location (emptied by thieves,) you will have 
 *              duplicate containers there. One restored, and one likely empty.
 *              You can manually clean this up, or simply move/delete the empty containers before restoration.
 *	02/24/06 Taran Kain
 *		Initial version.
 */


#region Historical notes from the retired implementation

                /* Okay, this is what we have to work with
                 * 1. surface items
                 * 2. referenced items that reside on the internal map
                 * 3. links to/from both surface items and those in the internal map and in the Items of an item
                 */

                    /*
                     * Because Dupe() calls the items's Dupe override, and because items stored on the internal map always have this override,
                     * Our linkMapper will have a stale link for the item linked on the internal map.
                     * The following code removes the stale link, and replaces it with a fresh one.
                     */

                /* 
                 * GetPropertyItems: patched property 'link items'
                 * GetReserializedItems: duplicates of surface items (some may be on the internal map)
                 * GetPropertyItems and GetReserializedItems may overlap, so we're careful not to 
                 *  duplicate them.
                 */

            /* 5/24/2024, Adam: 
             * 
            if (!old_item.NeedsSubItemsDuped())
                foreach (Item item in new_item.PeekItems)
                    parms.ItemDatabase.AddDupedItem(root_item: item, duped_item: item);
            */

            /*  If we have an auto fill container, we didn't dupe the items it contains since duping it will regenerate the items it needs.
             *  but things like enchanted scrolls still need their 'linked' item duped..
             */

            /* funky rules
                ** Standard ArcheryButte **
                (item is BaseAddon) ==                  false
                (item is ArcheryButte) ==               true
                (item is AddonComponent) ==             true

                ** ArcheryButte Addon **
                (item is BaseAddon) ==                  true
                (item is ArcheryButte) ==               false
                (item is AddonComponent) ==             false
             */

            /*  
             *  property of an old item that holds an item
             *  We will remap that item to a new item if possible, or make it null since that item 
             *  will not exist (or be wrong) in the new world (presupposes we are changing shards)
             */

                            /*
                                Dictionary
                                <int,               // new top-level item (serial)
                                Dictionary<string,  // property name
                                    int             // map to new item (serial)
                                    >
                                > PropertyLookup
                             */

#endregion

// Ignore Spelling: Deserialize

using Server.Diagnostics;
using Server.Engines;
using Server.Engines.ChampionSpawn;
using Server.Guilds;
using Server.Gumps;
using Server.Items;
using Server.Items.Triggers;
using Server.Mobiles;
using Server.Multis;
using Server.Multis.StaticHousing;
using Server.Network;
using Server.Regions;
using Server.Targeting;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using TextCopy;
using static Server.Item;

namespace Server.Commands
{
    public sealed class FDCapture : Item
    {
        public sealed class Area
        {
            public Map Facet { get; }
            public Rectangle2D Bounds { get; }
            public DateTime? IgnoreBefore { get; }
            public Point3D GoLocation { get; }

            public Area(Map facet, Rectangle2D bounds, DateTime? ignoreBefore = null, Point3D goLocation = default)
            {
                if (facet == null || facet == Map.Internal || bounds.X < 0 || bounds.Y < 0 ||
                    bounds.Width <= 0 || bounds.Height <= 0 ||
                    (long)bounds.X + bounds.Width > facet.Width || (long)bounds.Y + bounds.Height > facet.Height)
                    throw new ArgumentException("A capture area must be a non-empty rectangle within a world facet.");

                Facet = facet;
                Bounds = bounds;
                IgnoreBefore = ignoreBefore;
                GoLocation = goLocation;
            }
        }

        private readonly List<Area> m_Areas = new();
        public IReadOnlyList<Area> Areas { get; }
        internal FreezeDryPackage.ArchiveEntry[]? ArchiveEntries { get; set; }

        [CommandProperty(AccessLevel.GameMaster)]
        public string? CaptureName { get; set; }
        public override string DefaultName => CaptureName ?? "FreezeDry capture";

        [Constructable]
        public FDCapture() : base(0xBF6)
        {
            Areas = m_Areas.AsReadOnly();
            Hue = 53;
        }

        public FDCapture(Serial serial) : base(serial)
        {
            Areas = m_Areas.AsReadOnly();
        }

        public void AddArea(Area area) => m_Areas.Add(area ?? throw new ArgumentNullException(nameof(area)));
        internal void RemoveArea(int index) => m_Areas.RemoveAt(index);

        public Map RequireSingleFacet()
        {
            Map[] facets = m_Areas.Select(area => area.Facet).Distinct().ToArray();
            if (facets.Length != 1)
                throw new InvalidOperationException("This command requires a capture with areas on exactly one facet.");

            return facets[0];
        }

        public override void OnSingleClick(Mobile from)
        {
            base.OnSingleClick(from);
            LabelTo(from, $"{m_Areas.Count} areas on {string.Join(", ", m_Areas.Select(area => area.Facet.Name).Distinct())}");
        }

        public override Item Dupe(int amount)
        {
            FDCapture copy = new() { CaptureName = CaptureName };
            copy.m_Areas.AddRange(m_Areas);
            return base.Dupe(copy, amount);
        }

        public override void Serialize(GenericWriter writer)
        {
            base.Serialize(writer);
            // An area archive belongs to this world. Export just the capture definition.
            FreezeDryPackage.ArchiveEntry[]? archive = FreezeDryPackage.FDBackupInProgress ? null : ArchiveEntries;
            writer.Write(archive == null ? 0 : 1); // version
            writer.Write(CaptureName);
            writer.Write(m_Areas.Count);
            foreach (Area area in m_Areas)
            {
                writer.Write(area.Facet);
                writer.Write(area.Bounds);
                writer.Write(area.IgnoreBefore.HasValue);
                if (area.IgnoreBefore is DateTime cutoff)
                    writer.Write(cutoff);
                writer.Write(area.GoLocation);
            }

            if (archive != null)
                FreezeDryPackage.WriteSavedArchive(writer, archive);
        }

        public override void Deserialize(GenericReader reader)
        {
            base.Deserialize(reader);
            int version = reader.ReadInt();
            if (version is not (0 or 1))
                throw new InvalidDataException($"Unknown FDCapture version {version}.");

            CaptureName = reader.ReadString();
            int count = reader.ReadInt();
            if (count < 0)
                throw new InvalidDataException("Invalid FDCapture area count.");

            for (int i = 0; i < count; i++)
            {
                Map facet = reader.ReadMap();
                Rectangle2D bounds = reader.ReadRect2D();
                DateTime? cutoff = reader.ReadBool() ? reader.ReadDateTime() : null;
                m_Areas.Add(new Area(facet, bounds, cutoff, reader.ReadPoint3D()));
            }

            if (version >= 1)
                ArchiveEntries = FreezeDryPackage.ReadSavedArchive(reader);
        }
    }

    [TypeAlias("Server.Commands.FDFile+FDRegionMarker")]
    public class FDRegionMarker : Item
    {
        [Constructable]
        public FDRegionMarker()
            : base(0x1F14) // recall rune graphic
        {
            Movable = false;
            Hue = 33;
            Name = "FDRegionMarker";
        }
        public FDRegionMarker(Serial serial) : base(serial) { }
        public override void OnSingleClick(Mobile from)
        {
            LabelTo(from, string.Format(@"FDRegionMarker"));
            LabelTo(from, string.Format(@"{0}/{1}", this.Location, this.Map));
        }

        public override void Serialize(GenericWriter writer)
        {
            base.Serialize(writer);
            int version = 0;
            writer.Write(0);

        }

        public override void Deserialize(GenericReader reader)
        {
            base.Deserialize(reader);

            int version = reader.ReadInt();

            switch (version)
            {
                case 0:
                    break;
            }

        }
    }

    public static partial class FreezeDryPackage
    {
        private const int SingleFacetVersion = 1;
        private const int FacetAwareVersion = 2;
        private const string ManifestEntry = "manifest.json";
        private const string ObjectsEntry = "objects.bin";

        private const int AreaArchiveVersion = 1;
        private const int MultiFacetArchiveVersion = 2;

        internal static bool FDBackupInProgress { get; private set; }

#if DEBUG
        private const AccessLevel PackageAccess = AccessLevel.Administrator;
#else
        private const AccessLevel PackageAccess = AccessLevel.Owner;
#endif

        public static void Initialize()
        {
            CommandSystem.Register("FD", PackageAccess, OnFreezeDry);
            CommandSystem.Register("FreezeDry", PackageAccess, OnFreezeDry);
            CommandSystem.Register("FDCapture", PackageAccess, OnCapture);
            CommandSystem.Register("FDCaptureArea", PackageAccess, OnCaptureArea);
            CommandSystem.Register("FDBackup", PackageAccess, OnBackup);
            CommandSystem.Register("FDRestore", PackageAccess, OnRestore);
            CommandSystem.Register("FDConvert", PackageAccess, OnConvert);
            CommandSystem.Register("FDAdoptLegacy", PackageAccess, OnAdoptLegacy);
            CommandSystem.Register("FDFormat", PackageAccess, OnFormat);
            CommandSystem.Register("FDQuery", PackageAccess, OnQuery);
            CommandSystem.Register("FDSpawner", PackageAccess, OnSpawner);
            CommandSystem.Register("FDArchive", PackageAccess, OnArchive);
            CommandSystem.Register("EditEvent", EventEditorAccess, OnEditEvent);
            CommandSystem.Register("EditMirror", EventEditorAccess, OnEditMirror);
            CommandSystem.Register("FDUnArchive", PackageAccess, OnUnarchive);
            CommandSystem.Register("FDSaveMobile", AccessLevel.Administrator, OnSaveMobile);
            CommandSystem.Register("FDRestoreMobile", AccessLevel.Administrator, OnRestoreMobile);
        }

        private static void OnFreezeDry(CommandEventArgs e)
        {
            const string usage = "Usage: [FD <event name> -restore | -format | -capture";
            if (e.Length < 2)
            {
                e.Mobile.SendMessage(usage);
                return;
            }

            string name = string.Join(" ", e.Arguments[..^1]);
            CommandEventArgs command = new(e.Mobile, e.Command, name, new[] { name });
            switch (e.Arguments[^1].ToLowerInvariant())
            {
                case "-restore":
                    OnRestore(command);
                    break;
                case "-format":
                    OnFormat(command);
                    break;
                case "-capture":
                    name = PackageBaseName(name);
                    if (!IsPackageName(name))
                    {
                        e.Mobile.SendMessage(usage);
                        return;
                    }
                    RunCommand(e.Mobile, "FD", () =>
                    {
                        string key = ResolveEventPackageName(name);
                        BeginCapture(e.Mobile, key);
                        return $"FD: select the area or capture item for {EventTitle(key)}.";
                    });
                    break;
                default:
                    e.Mobile.SendMessage(usage);
                    break;
            }
        }

        private static FDCapture? FindCapture(Map map, Point3D start, Point3D end)
        {
            if (start != end)
                return null;

            IPooledEnumerable items = map.GetItemsInBounds(new Rectangle2D(start.X, start.Y, 1, 1));
            try
            {
                return items.OfType<FDCapture>().FirstOrDefault();
            }
            finally
            {
                items.Free();
            }
        }

        private static void OnCapture(CommandEventArgs e)
        {
            string name = PackageBaseName(e.GetString(0));
            bool create = e.Length == 2 && e.GetString(1).Equals("-new", StringComparison.OrdinalIgnoreCase);
            if (!IsPackageName(name) || (e.Length != 1 && !create))
            {
                e.Mobile.SendMessage("Usage: [FDCapture <package name> [-new]");
                return;
            }

            RunCommand(e.Mobile, "FDCapture", () =>
            {
                FDCapture.Area[] areas = create ? Array.Empty<FDCapture.Area>() : ReadCaptureAreas(name);
                FDCapture capture = new() { CaptureName = name };
                foreach (FDCapture.Area area in areas)
                    capture.AddArea(area);
                if (!e.Mobile.AddToBackpack(capture))
                {
                    capture.Delete();
                    throw new InvalidOperationException("Could not place the capture item in your backpack.");
                }

                return $"FDCapture: created {name} in your backpack with {areas.Length} areas.";
            });
        }

        public static FDCapture.Area[] ReadCaptureAreas(string name)
        {
            using FileStream file = File.OpenRead(ResolvePackageForRead(name));
            using ZipArchive zip = new(file, ZipArchiveMode.Read);
            CaptureAreaRecord[]? areas = ReadManifest(zip).Areas;
            return areas?.Select(area => area.ToArea()).ToArray()
                ?? throw new InvalidDataException("The package has no reusable capture definition.");
        }

        private static void OnCaptureArea(CommandEventArgs e)
        {
            string option = e.GetString(0);
            bool list = e.Length == 1 && option.Equals("-list", StringComparison.OrdinalIgnoreCase);
            int remove = 0;
            bool validRemove = e.Length == 2 && option.Equals("-remove", StringComparison.OrdinalIgnoreCase)
                && int.TryParse(e.GetString(1), out remove) && remove > 0;
            DateTime? cutoff = null;
            if (e.Length == 1 && DateTime.TryParseExact(option, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out DateTime parsed))
                cutoff = parsed;
            if (e.Length != 0 && !list && !validRemove && !cutoff.HasValue)
            {
                e.Mobile.SendMessage("Usage: [FDCaptureArea [yyyy-MM-dd | -list | -remove <area number>]");
                return;
            }

            e.Mobile.SendMessage("Target the FDCapture item.");
            e.Mobile.BeginTarget(12, false, TargetFlags.None, (from, target) =>
                RunCommand(from, "FDCaptureArea", () =>
                {
                    if (target is not FDCapture { Deleted: false } capture)
                        throw new InvalidOperationException("Select a FreezeDry capture item.");

                    if (list)
                    {
                        for (int i = 0; i < capture.Areas.Count; i++)
                        {
                            FDCapture.Area area = capture.Areas[i];
                            string date = area.IgnoreBefore is DateTime value ? $" since {value:u}" : string.Empty;
                            from.SendMessage($"{i + 1}. {area.Facet} {area.Bounds}{date}");
                        }
                        return $"FDCaptureArea: {capture.Areas.Count} areas.";
                    }

                    if (validRemove)
                    {
                        if (remove > capture.Areas.Count)
                            throw new InvalidOperationException("No area has that number.");
                        capture.RemoveArea(remove - 1);
                        return $"FDCaptureArea: removed area {remove}.";
                    }

                    BoundingBoxPicker.Begin(from, (actor, facet, start, end, _) =>
                        RunCommand(actor, "FDCaptureArea", () =>
                        {
                            if (capture.Deleted || actor.AccessLevel < PackageAccess)
                                throw new InvalidOperationException("The capture item or editing access is no longer available.");

                            capture.AddArea(new FDCapture.Area(facet, PickedRectangle(start, end), cutoff));
                            return $"FDCaptureArea: added area {capture.Areas.Count} on {facet}.";
                        }), capture);
                    return "FDCaptureArea: select both corners of the area.";
                }));
        }

        private static Rectangle2D PickedRectangle(Point3D start, Point3D end) =>
            new(start.X, start.Y, end.X - start.X + 1, end.Y - start.Y + 1);

        private static void OnSpawner(CommandEventArgs e)
        {
            string name = e.GetString(0);
            bool byRegion = name.Equals("-target", StringComparison.OrdinalIgnoreCase);
            if (e.Length < 3 || e.Length % 2 == 0 || !IsPackageName(name))
            {
                e.Mobile.SendMessage("Usage: [FDSpawner <name|restore ID| -target> <property> <value>...");
                return;
            }

            if (byRegion)
            {
                e.Mobile.SendMessage("Target the FDCapture.");
                e.Mobile.BeginTarget(12, true, TargetFlags.None, (from, target) =>
                    RunCommand(from, "FDSpawner", () => target is FDCapture control
                        ? ModifySpawners(FindRegionSpawners(control), e.Arguments)
                        : throw new InvalidOperationException("Select a FreezeDry capture item.")));
                return;
            }

            RunCommand(e.Mobile, "FDSpawner", () => ModifySpawners(FindRestoredSpawners(name, e.Mobile.Map), e.Arguments));
        }

        private static IEnumerable<Spawner> FindRegionSpawners(FDCapture control)
        {
            HashSet<Spawner> spawners = new(ReferenceEqualityComparer.Instance);
            foreach (FDCapture.Area area in control.Areas)
            {
                IPooledEnumerable items = area.Facet.GetItemsInBounds(area.Bounds);
                try
                {
                    foreach (Spawner spawner in items.OfType<Spawner>())
                        if (!spawner.Deleted && (area.IgnoreBefore == null || spawner.Created >= area.IgnoreBefore.Value) &&
                            spawner.BaseCamp is not BaseCamp && spawner.Spawner is not Spawner)
                            spawners.Add(spawner);
                }
                finally
                {
                    items.Free();
                }
            }
            return spawners;
        }

        private static IEnumerable<Spawner> FindRestoredSpawners(string name, Map map)
        {
            if (HasRestore(name))
                return GetReceipt(name, map).Members.OfType<Spawner>().Where(spawner => !spawner.Deleted &&
                    ReferenceEquals(World.FindItem(spawner.Serial), spawner));

            string stem = PackageBaseName(name);
            string path = Path.Combine(PackagePath(stem), stem + "_format.bin");
            if (!File.Exists(path))
                throw new InvalidOperationException($"No restore receipt or legacy format roster found for {name} on this shard.");

            HashSet<Spawner> spawners = new(ReferenceEqualityComparer.Instance);
            ReadLegacyFile(path, reader =>
            {
                // The legacy format file was bound to the shard name and machine that wrote it.
                int handle = Utility.GetStableHashCode(Core.Server.ToUpper() + Environment.MachineName.ToUpper());
                if (reader.ReadInt() != handle)
                    throw new InvalidOperationException("These legacy objects were instantiated on a different server.");

                int count = ReadLegacyCount(reader, sizeof(int));
                for (int i = 0; i < count; i++)
                    if (World.FindItem(reader.ReadInt()) is Spawner { Deleted: false } spawner)
                        spawners.Add(spawner);
            });
            return spawners;
        }

        private static string ModifySpawners(IEnumerable<Spawner> spawners, string[] args)
        {
            int count = 0, succeeded = 0, failed = 0;
            foreach (Spawner spawner in spawners)
            {
                count++;
                for (int i = 1; i < args.Length; i += 2)
                    if (spawner.SetObjectProp(args[i], args[i + 1], message: false))
                        succeeded++;
                    else
                        failed++;
            }
            return $"FDSpawner: Processed {count} spawners. {succeeded} succeeded, {failed} failed.";
        }

        public static void OnArchive(CommandEventArgs e) => OnArchiveCommand(e, restore: false);
        public static void OnUnarchive(CommandEventArgs e) => OnArchiveCommand(e, restore: true);

        private static void OnArchiveCommand(CommandEventArgs e, bool restore)
        {
            string command = restore ? "FDUnArchive" : "FDArchive";

            string Execute(string name, bool hasArchive, Func<int> archive, Func<(int Restored, int Skipped)> unarchive)
            {
                if (!restore)
                    return $"{command}: archived {RunWhileNetworkPaused(archive)} objects from {name}.";

                if (!hasArchive)
                    return $"{command}: No archive for {name}.";

                (int restored, int skipped) = RunWhileNetworkPaused(unarchive);
                return $"{command}: restored {restored} objects from {name}, skipped {skipped} unavailable or already restored.";
            }

            string ExecuteArea(FDCapture control) => Execute(control.CaptureName!,
                control.ArchiveEntries != null || File.Exists(AreaArchivePath(control)),
                () => Archive(control), () => Unarchive(control));

            if (e.Length == 0)
            {
                e.Mobile.SendMessage("Target the FreezeDry capture item.");
                e.Mobile.BeginTarget(12, false, TargetFlags.None, (from, target) =>
                    RunCommand(from, command, () => ExecuteArea(target as FDCapture
                        ?? throw new InvalidOperationException("Select a FreezeDry capture item."))));
                return;
            }

            if (e.Length == 1)
            {
                RunCommand(e.Mobile, command, () =>
                {
                    Receipt receipt = GetReceipt(e.GetString(0), e.Mobile.Map);
                    return Execute(receipt.PackageName, receipt.ArchiveEntries != null || File.Exists(ReceiptArchivePath(receipt)),
                        () => Archive(receipt), () => Unarchive(receipt));
                });
                return;
            }

            if (e.Length == 2 && e.GetString(0).Equals("-area", StringComparison.OrdinalIgnoreCase))
            {
                string requestedName = e.GetString(1);
                RunCommand(e.Mobile, command, () =>
                {
                    FDCapture[] matches = World.Items.Values.OfType<FDCapture>()
                        .Where(control => !control.Deleted && control.Areas.Count != 0 &&
                            control.Areas.All(area => area.Facet == e.Mobile.Map) &&
                            string.Equals(control.CaptureName, requestedName, StringComparison.OrdinalIgnoreCase)).ToArray();
                    return matches.Length switch
                    {
                        0 => throw new InvalidOperationException($"No FreezeDry region named {requestedName} on this facet."),
                        1 => ExecuteArea(matches[0]),
                        _ => throw new InvalidOperationException($"More than one FreezeDry region is named {requestedName}. Target the intended control.")
                    };
                });
                return;
            }

            e.Mobile.SendMessage($"Usage: [{command} [package name | restore ID | -area <capture name>]");
        }

        public static int Archive(FDCapture control)
        {
            Map facet = control.RequireSingleFacet();
            ArchiveEntry[]? previous = FindArchive(control.ArchiveEntries, AreaArchivePath(control), facet);
            return Archive(previous, () => CollectArchiveObjects(control), entries => control.ArchiveEntries = entries);
        }

        public static int Archive(Receipt receipt)
        {
            ArchiveEntry[]? previous = FindArchive(receipt.ArchiveEntries, ReceiptArchivePath(receipt));
            return Archive(previous, () => CollectArchiveObjects(receipt), entries => receipt.ArchiveEntries = entries, receipt);
        }

        private static int Archive(ArchiveEntry[]? previous, Func<List<IEntity>> collect, Action<ArchiveEntry[]> store, Receipt? receipt = null)
        {
            if (previous?.Any(entry => FindArchivedEntity(entry) != null) == true)
                throw new InvalidOperationException("This archive still has archived objects. Unarchive it before replacing its archive.");

            List<ArchiveState> current = collect().Select(ArchiveState.Capture).ToList();
            if (current.Count == 0)
                throw new InvalidOperationException("There are no world objects to archive.");

            ArchiveEntry[] entries = current.Select(state => new ArchiveEntry(state.Entity.Serial, state.Map,
                state.Entity.Created.Ticks, state.Location, state.Stored, state.RegionRegistered)).ToArray();
            List<ArchiveState> stored = current.Select(state => state with
            {
                Map = Map.Internal,
                Stored = true,
                RegionRegistered = false
            }).ToList();

            ChangeArchiveState(current, stored,
                receipt == null ? null : () => ChangeEventActions(receipt.AppliedActions, apply: false));
            store(entries);
            if (receipt != null)
            {
                receipt.AppliedActions = Array.Empty<AppliedEventAction>();
                SetEventSchedules(current.Select(state => state.Entity), archived: true);
            }
            return entries.Length;
        }

        public static (int Restored, int Skipped) Unarchive(FDCapture control)
        {
            Map facet = control.RequireSingleFacet();
            string path = AreaArchivePath(control);
            ArchiveEntry[] entries = FindArchive(control.ArchiveEntries, path, facet) ??
                throw new FileNotFoundException($"No archive for {control.CaptureName}.", path);
            if (entries.Any(entry => entry.Facet != facet))
                throw new InvalidDataException("This archive belongs to a different facet.");

            var result = Unarchive(entries);
            control.ArchiveEntries = entries;
            return result;
        }

        public static (int Restored, int Skipped) Unarchive(Receipt receipt)
        {
            string path = ReceiptArchivePath(receipt);
            ArchiveEntry[] entries = FindArchive(receipt.ArchiveEntries, path) ??
                throw new FileNotFoundException($"No archive for {receipt.PackageName}.", path);
            var result = Unarchive(entries, receipt);
            receipt.ArchiveEntries = entries;
            return result;
        }

        private static (int Restored, int Skipped) Unarchive(ArchiveEntry[] entries, Receipt? receipt = null)
        {
            HashSet<IEntity>? members = receipt == null ? null : new(LiveReceiptMembers(receipt), ReferenceEqualityComparer.Instance);
            List<ArchiveState> current = new();
            List<ArchiveState> restored = new();
            foreach (ArchiveEntry entry in entries)
            {
                if (FindArchivedEntity(entry) is not IEntity entity)
                    continue;

                if (members != null)
                {
                    if (!members.Contains(entity))
                        throw new InvalidDataException($"Archived object {entity.Serial} does not belong to this restore receipt.");

                    foreach (IEntity member in Utility.OwnedObjectGraph(entity))
                        ValidateArchiveMember(member, members);
                }

                ArchiveState state = ArchiveState.Capture(entity);
                current.Add(state);
                restored.Add(state with
                {
                    Map = entry.Facet,
                    Location = entry.Location ?? state.Location,
                    Stored = entry.WasStored,
                    RegionRegistered = entry.RegionRegistered ?? entity is CustomRegionControl
                });
            }

            if (receipt == null)
                ChangeArchiveState(current, restored);
            else if (restored.Count != 0)
            {
                var portals = PlacedEventPortals(members!).Concat(restored.Where(state => state.Entity is Teleporter)
                    .Select(state => EventSite.At(state.Map, state.Location)));
                ReplaceAppliedEventActions(receipt, receipt.EventActions, portals, changes =>
                    ChangeArchiveState(current, restored, () => ChangeEventActions(changes, apply: true)));

                foreach (Teleporter teleporter in members!.OfType<Teleporter>())
                    teleporter.MarkFreezeDryPlacement();
                SetEventSchedules(restored.Select(state => state.Entity), archived: false, members);
            }
            return (restored.Count, entries.Length - restored.Count);
        }

        private static List<IEntity> CollectArchiveObjects(Receipt receipt)
        {
            List<IEntity> live = LiveReceiptMembers(receipt);
            HashSet<IEntity> members = new(live, ReferenceEqualityComparer.Instance);
            List<IEntity> roots = new();
            foreach (IEntity entity in live)
            {
                ValidateArchiveMember(entity, members);

                // Templates already in Internal storage stay there. Moving a world container or mobile carries its contents.
                if (entity.Map == Map.Internal)
                    continue;

                if (entity is not Item { Parent: not null })
                {
                    CheckFacet(entity.Map);
                    roots.Add(entity);
                }
            }

            return OrderArchiveObjects(roots);
        }

        private static void ValidateArchiveMember(IEntity entity, HashSet<IEntity> members)
        {
            if (entity is Item item && (item.HeldBy != null ||
                (item.Parent is object parent && (parent is not IEntity owner || !members.Contains(owner))) ||
                !members.Contains(OwnerOrSelf(item))))
                throw new InvalidOperationException($"Archived item {item.Serial} is held or owned by an object outside the restore receipt.");

            ValidateMembers(entity, members);
        }

        private static List<IEntity> CollectArchiveObjects(FDCapture control)
        {
            Map map = control.RequireSingleFacet();
            HashSet<Serial> seen = new();
            List<IEntity> entities = new();

            void Add(IEntity entity)
            {
                if (!entity.Deleted && entity.Map == map && seen.Add(entity.Serial))
                    entities.Add(entity);
            }

            foreach (FDCapture.Area area in control.Areas)
            {
                IPooledEnumerable<IEntity> objects = map.GetObjectsInBounds(area.Bounds);
                try
                {
                    foreach (IEntity entity in objects)
                    {
                        if (entity is Mobile { Player: false } && entity is not PlayerMobile)
                            Add(entity);
                        else if (entity is Item { Parent: null } item && item is not FDCapture)
                            Add(OwnerOrSelf(item));
                    }
                }
                finally
                {
                    objects.Free();
                }
            }

            for (int i = 0; i < entities.Count; i++)
                if (entities[i] is Item item)
                    foreach (Utility.OwnedItemAttachment attachment in Utility.OwnedItemAttachments(item))
                        if (attachment.Item.Parent == null)
                            Add(attachment.Item);

            return OrderArchiveObjects(entities);
        }

        private static List<IEntity> OrderArchiveObjects(List<IEntity> entities)
        {
            // Move owners before their attachments, which may already be moved by the owner's map change.
            HashSet<Item> owned = new(entities.OfType<Item>()
                .SelectMany(Utility.OwnedItemAttachments).Select(attachment => attachment.Item), ReferenceEqualityComparer.Instance);
            return entities.OrderBy(entity => entity is Item item && owned.Contains(item)).ToList();
        }

        private static string AreaArchivePath(FDCapture control)
        {
            if (control.Deleted || !IsPackageName(control.CaptureName))
                throw new InvalidOperationException("The region control needs a valid archive name.");

            string name = control.CaptureName!;
            return Path.Combine(name + "_IntMap", name + ".arc");
        }

        private static string ReceiptArchivePath(Receipt receipt)
        {
            if (!Guid.TryParseExact(receipt.RestoreId, "N", out Guid id))
                throw new InvalidDataException("The restore receipt has an invalid ID.");

            return Path.Combine("FreezeDryArchives", id.ToString("N") + ".arc");
        }

        private static ArchiveEntry[]? FindArchive(ArchiveEntry[]? saved, string legacyPath, Map? areaFacet = null) =>
            saved ?? (File.Exists(legacyPath) ? ReadLegacyArchive(legacyPath, areaFacet) : null);

        internal static void WriteSavedArchive(GenericWriter writer, ArchiveEntry[] entries)
        {
            writer.Write(entries.Length);
            foreach (ArchiveEntry entry in entries)
            {
                writer.Write(entry.Serial.Value);
                writer.Write(entry.Facet);
                writer.Write(entry.CreatedTicks.HasValue);
                if (entry.CreatedTicks is long ticks)
                    writer.Write(ticks);
                writer.Write(entry.Location.HasValue);
                if (entry.Location is Point3D location)
                    writer.Write(location);
                writer.Write(entry.WasStored);
                writer.Write(entry.RegionRegistered.HasValue);
                if (entry.RegionRegistered is bool registered)
                    writer.Write(registered);
            }
        }

        internal static ArchiveEntry[] ReadSavedArchive(GenericReader reader)
        {
            int count = reader.ReadInt();
            if (count < 0)
                throw new InvalidDataException("Invalid saved FreezeDry archive count.");

            List<ArchiveEntry> entries = new();
            HashSet<Serial> seen = new();
            for (int i = 0; i < count; i++)
            {
                Serial serial = reader.ReadInt();
                Map facet = reader.ReadMap();
                if ((!serial.IsItem && !serial.IsMobile) || !seen.Add(serial) || facet == null || facet == Map.Internal)
                    throw new InvalidDataException("Invalid saved FreezeDry archive entry.");

                long? ticks = reader.ReadBool() ? reader.ReadLong() : null;
                Point3D? location = reader.ReadBool() ? reader.ReadPoint3D() : null;
                bool stored = reader.ReadBool();
                bool? registered = reader.ReadBool() ? reader.ReadBool() : null;
                entries.Add(new ArchiveEntry(serial, facet, ticks, location, stored, registered));
            }
            return entries.ToArray();
        }

        private static ArchiveEntry[] ReadLegacyArchive(string path, Map? areaFacet)
        {
            using BinaryReader reader = new(File.OpenRead(path));
            Stream stream = reader.BaseStream;
            int count = reader.ReadInt32();
            if (count < 0 || count > (stream.Length - stream.Position) / sizeof(int))
                throw new InvalidDataException("The archive has an invalid object count.");

            Serial[] serials = new Serial[count];
            HashSet<Serial> seen = new();
            for (int i = 0; i < count; i++)
            {
                Serial serial = reader.ReadInt32();
                if ((!serial.IsItem && !serial.IsMobile) || !seen.Add(serial))
                    throw new InvalidDataException($"Invalid or repeated serial {serial} in the archive.");
                serials[i] = serial;
            }

            if (stream.Position == stream.Length && areaFacet != null)
                return serials.Select(serial => new ArchiveEntry(serial, areaFacet, null, null, false, null)).ToArray();

            int expectedVersion = areaFacet == null ? MultiFacetArchiveVersion : AreaArchiveVersion;
            if (stream.Length - stream.Position < sizeof(int) || reader.ReadInt32() != expectedVersion)
                throw new InvalidDataException("The archive metadata is invalid or unsupported.");

            bool perObjectFacet = areaFacet == null;
            const int stateSize = sizeof(long) + 3 * sizeof(int) + 2 * sizeof(bool);
            long expectedSize = perObjectFacet ? (long)count * (sizeof(int) + stateSize) : sizeof(int) + (long)count * stateSize;
            if (stream.Length - stream.Position != expectedSize)
                throw new InvalidDataException("The archive metadata length is invalid.");

            if (areaFacet != null && reader.ReadInt32() != areaFacet.MapIndex)
                throw new InvalidDataException("This archive belongs to a different facet.");

            ArchiveEntry[] entries = new ArchiveEntry[count];
            for (int i = 0; i < count; i++)
            {
                Serial serial = serials[i];
                Map facet = perObjectFacet ? ReadFacet(reader.ReadInt32()) : areaFacet!;
                long createdTicks = reader.ReadInt64();
                Point3D location = new(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
                if (location.X < 0 || location.X >= facet.Width || location.Y < 0 || location.Y >= facet.Height)
                    throw new InvalidDataException($"Archive object {serial} is outside the saved facet.");
                entries[i] = new ArchiveEntry(serial, facet, createdTicks, location, reader.ReadBoolean(), reader.ReadBoolean());
            }

            return entries;
        }


        private static IEntity? FindArchivedEntity(ArchiveEntry entry)
        {
            IEntity? entity = World.FindEntity(entry.Serial);
            if (entity == null || entity.Deleted || entity.Map != Map.Internal ||
                (entry.CreatedTicks.HasValue && entity.Created.Ticks != entry.CreatedTicks.Value))
                return null;

            return entity switch
            {
                Item { Parent: null, IsIntMapStorage: true } item => item,
                Mobile { Player: false, IsIntMapStorage: true } mobile when mobile is not PlayerMobile => mobile,
                _ => null
            };
        }

        internal readonly record struct ArchiveEntry(Serial Serial, Map Facet, long? CreatedTicks, Point3D? Location, bool WasStored, bool? RegionRegistered);

        private readonly record struct ArchiveState(IEntity Entity, Map Map, Point3D Location, bool Stored, bool RegionRegistered)
        {
            public static ArchiveState Capture(IEntity entity) => new(entity, entity.Map, entity.Location,
                entity is Item item ? item.IsIntMapStorage : ((Mobile)entity).IsIntMapStorage,
                entity is CustomRegionControl { Registered: true });

            public void Move()
            {
                if (Entity is Item item)
                {
                    item.IsIntMapStorage = Stored;
                    if (item.Map != Map || item.Location != Location)
                        item.MoveToWorld(Location, Map);
                }
                else if (Entity is Mobile mobile)
                {
                    mobile.IsIntMapStorage = Stored;
                    if (mobile.Map != Map || mobile.Location != Location)
                        mobile.MoveToWorld(Location, Map);
                }

                if (Entity.Deleted || Entity.Map != Map || Entity.Location != Location)
                    throw new InvalidOperationException($"Could not move {Entity.Serial} to {Location} on {Map}.");
            }

            public void UpdateRegion(bool registered)
            {
                if (Entity is CustomRegionControl control)
                    control.Registered = registered;
            }
        }

        private static void ChangeArchiveState(List<ArchiveState> current, List<ArchiveState> destination, Action? afterMove = null)
        {
            try
            {
                foreach (ArchiveState state in current)
                    state.UpdateRegion(false);
                foreach (ArchiveState state in destination)
                    state.Move();
                foreach (ArchiveState state in destination)
                    state.UpdateRegion(state.RegionRegistered);
                afterMove?.Invoke();
            }
            catch (Exception failure)
            {
                List<Exception> errors = new() { failure };
                foreach (ArchiveState state in current)
                    TryRollback(() => state.UpdateRegion(false), errors);
                foreach (ArchiveState state in current)
                    TryRollback(state.Move, errors);
                foreach (ArchiveState state in current)
                    TryRollback(() => state.UpdateRegion(state.RegionRegistered), errors);
                if (errors.Count > 1)
                    throw new AggregateException("The archive operation failed and some world objects could not be rolled back.", errors);
                throw;
            }
        }

        private static void TryRollback(Action undo, List<Exception> errors)
        {
            try
            {
                undo();
            }
            catch (Exception ex)
            {
                errors.Add(ex);
            }
        }

        public static void OnSaveMobile(CommandEventArgs e) => OnMobileCommand(e, restore: false);
        public static void OnRestoreMobile(CommandEventArgs e) => OnMobileCommand(e, restore: true);

        private static void OnMobileCommand(CommandEventArgs e, bool restore)
        {
            string command = restore ? "FDRestoreMobile" : "FDSaveMobile";
            string name = e.GetString(0);
            if (e.Length is not (1 or 2) || !IsPackageName(name))
            {
                e.Mobile.SendMessage($"Usage: [{command} <filename> [mobile serial]");
                return;
            }

            string Execute(Mobile? mobile)
            {
                if (mobile == null || mobile.Deleted)
                    throw new InvalidOperationException("Select a live mobile.");
                if (!restore)
                {
                    SaveMobile(name, mobile);
                    return $"{command}: saved {mobile} to {MobileDefinitionPath(name)}.";
                }

                (int properties, int skills, int skipped) = RestoreMobile(name, mobile);
                return $"{command}: applied {properties} properties and {skills} skills to {mobile}, skipped {skipped} unsupported fields.";
            }

            if (e.Length == 2)
                RunCommand(e.Mobile, command, () => Execute(World.FindMobile(e.GetInt32(1))));
            else
            {
                e.Mobile.SendMessage("Target the mobile.");
                e.Mobile.BeginTarget(-1, false, TargetFlags.None, (from, target) =>
                    RunCommand(from, command, () => Execute(target as Mobile)));
            }
        }

        private const string StructuredProperties = "property_values";

        public static void SaveMobile(string name, Mobile mobile)
        {
            if (mobile.Deleted)
                throw new InvalidOperationException("Select a live mobile.");

            string path = MobileDefinitionPath(name);
            Dictionary<string, string?> properties = GetMobileDefinitionProperties(mobile)
                .ToDictionary(prop => prop.Name, prop => FormatPropertyValue(prop.GetValue(mobile)), StringComparer.OrdinalIgnoreCase);
            Dictionary<string, string> definition = new()
            {
                ["code"] = "0",
                ["type_name"] = mobile.GetType().FullName!,
                ["compiled_mobile_props"] = string.Concat(properties.Where(pair => pair.Value == null || !pair.Value.Contains(';'))
                    .Select(pair => $"{pair.Key} {pair.Value ?? Properties.PropNull};")),
                ["compiled_mobile_skills"] = string.Concat(Enumerable.Range(0, mobile.Skills.Length).Select(i =>
                    $"{mobile.Skills[i].SkillName} {mobile.Skills[i].Base.ToString(CultureInfo.InvariantCulture)};")),
                [StructuredProperties] = JsonSerializer.Serialize(properties)
            };

            string temporaryPath = TemporaryPath(path);
            try
            {
                using (BinaryFileWriter writer = new(new FileStream(temporaryPath, FileMode.CreateNew), true))
                {
                    writer.Write(0);
                    writer.Write(definition.Count);
                    foreach ((string key, string value) in definition)
                    {
                        writer.Write(key);
                        writer.Write(value);
                    }
                }

                File.Move(temporaryPath, path, overwrite: true);
            }
            finally
            {
                File.Delete(temporaryPath);
            }
        }

        public static (int Properties, int Skills, int Skipped) RestoreMobile(string name, Mobile mobile)
        {
            if (mobile.Deleted)
                throw new InvalidOperationException("Select a live mobile.");

            return ApplyMobileDefinition(ReadMobileDefinition(MobileDefinitionPath(name)), mobile, expectedCode: 0);
        }

        private static (int Properties, int Skills, int Skipped) ApplyMobileDefinition(
            Dictionary<string, string> definition, Mobile mobile, int expectedCode)
        {
            if (!definition.TryGetValue("code", out string? code) || !int.TryParse(code, out int parsedCode) || parsedCode != expectedCode ||
                !definition.TryGetValue("type_name", out string? typeName) || string.IsNullOrWhiteSpace(typeName) ||
                !definition.TryGetValue("compiled_mobile_props", out string? legacyProperties) ||
                !definition.TryGetValue("compiled_mobile_skills", out string? rawSkills))
                throw new InvalidDataException("The file is missing part of its mobile definition.");

            bool structured = definition.TryGetValue(StructuredProperties, out string? json);
            Dictionary<string, string?> properties = structured
                ? ParseStructuredProperties(json!)
                : ParseDefinitionFields(legacyProperties, "properties").ToDictionary(pair => pair.Key, pair => (string?)pair.Value);
            Dictionary<string, PropertyInfo> allowed = GetMobileDefinitionProperties(mobile)
                .ToDictionary(prop => prop.Name, StringComparer.OrdinalIgnoreCase);
            List<(PropertyInfo Property, object? OldValue, object? Value)> changes = new();
            int skipped = 0;
            foreach ((string property, string? value) in properties)
            {
                if (!allowed.TryGetValue(property, out PropertyInfo? info))
                {
                    skipped++;
                    continue;
                }

                object? parsed = ParseMobileValue(info, mobile, value, structured);
                changes.Add((info, info.GetValue(mobile), parsed));
            }

            Dictionary<string, Skill> targetSkills = Enumerable.Range(0, mobile.Skills.Length).Select(i => mobile.Skills[i])
                .ToDictionary(skill => skill.SkillName.ToString(), StringComparer.OrdinalIgnoreCase);
            List<(Skill Skill, int OldValue, int Value)> skills = new();
            foreach ((string skillName, string value) in ParseDefinitionFields(rawSkills, "skills"))
            {
                if ((!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double level) &&
                    !double.TryParse(value, NumberStyles.Float, CultureInfo.CurrentCulture, out level)) ||
                    !double.IsFinite(level) || level < 0 || level > ushort.MaxValue / 10.0)
                    throw new InvalidDataException($"Invalid skill value '{value}' for {skillName}.");

                if (targetSkills.TryGetValue(skillName, out Skill? skill))
                    skills.Add((skill, skill.BaseFixedPoint, (int)Math.Round(level * 10)));
                else
                    skipped++;
            }

            if (changes.Count == 0 && skills.Count == 0)
                throw new InvalidDataException("The definition has no fields applicable to this mobile.");

            List<Action> undo = new();
            try
            {
                foreach ((PropertyInfo property, object? oldValue, object? value) in changes)
                    if (!Equals(property.GetValue(mobile), value))
                    {
                        undo.Add(() => property.SetValue(mobile, oldValue));
                        property.SetValue(mobile, value);
                    }
                foreach ((Skill skill, int oldValue, int value) in skills)
                    if (skill.BaseFixedPoint != value)
                    {
                        undo.Add(() => skill.BaseFixedPoint = oldValue);
                        skill.BaseFixedPoint = value;
                    }
            }
            catch (Exception failure)
            {
                List<Exception> errors = new() { failure };
                for (int i = undo.Count - 1; i >= 0; i--)
                    TryRollback(undo[i], errors);
                if (errors.Count > 1)
                    throw new AggregateException("The mobile restore failed and some fields could not be rolled back.", errors);
                throw;
            }

            return (changes.Count, skills.Count, skipped);
        }

        private static IEnumerable<PropertyInfo> GetMobileDefinitionProperties(Mobile mobile)
        {
            return Utility.MobileRWProperties(mobile).Where(property =>
            {
                Type type = property.PropertyType;
                return property.GetIndexParameters().Length == 0 && property.GetMethod is { IsStatic: false, IsPublic: true } &&
                    property.SetMethod is { IsPublic: true } && Properties.GetCPA(property) is { ReadOnly: false } command &&
                    command.ReadLevel <= AccessLevel.Administrator && command.WriteLevel <= AccessLevel.Administrator &&
                    type != typeof(AccessLevel) && property.Name is not ("X" or "Y" or "Z" or "Player" or "IsIntMapStorage") &&
                    (type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(decimal) ||
                        type == typeof(DateTime) || type == typeof(TimeSpan));
            });
        }

        private static string? FormatPropertyValue(object? value) => value switch
        {
            DateTime date => date.ToString("O", CultureInfo.InvariantCulture),
            IFormattable scalar => scalar.ToString(null, CultureInfo.InvariantCulture),
            _ => value?.ToString()
        };

        private static object? ParseMobileValue(PropertyInfo property, Mobile mobile, string? value, bool structured)
        {
            Type type = property.PropertyType;
            if (!structured)
            {
                object? converted = null;
                string? error = Properties.ConstructFromString(type, mobile, value!, ref converted);
                return error == null ? converted : throw new InvalidDataException($"Invalid mobile property {property.Name}. {error}");
            }

            if (type == typeof(string))
                return value;
            if (value == null)
                throw new InvalidDataException($"Missing value for mobile property {property.Name}.");
            if (type.IsEnum)
                return Enum.Parse(type, value, ignoreCase: true);
            if (type == typeof(DateTime))
                return DateTime.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
            if (type == typeof(TimeSpan))
                return TimeSpan.Parse(value, CultureInfo.InvariantCulture);
            return Convert.ChangeType(value, type, CultureInfo.InvariantCulture);
        }

        private static Dictionary<string, string?> ParseStructuredProperties(string json)
        {
            using JsonDocument document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                throw new InvalidDataException("Invalid mobile property data.");

            Dictionary<string, string?> properties = new(StringComparer.OrdinalIgnoreCase);
            foreach (JsonProperty property in document.RootElement.EnumerateObject())
            {
                if (property.Value.ValueKind is not (JsonValueKind.String or JsonValueKind.Null) ||
                    !properties.TryAdd(property.Name, property.Value.GetString()))
                    throw new InvalidDataException($"Invalid or duplicate mobile property {property.Name}.");
            }

            return properties;
        }

        private static Dictionary<string, string> ParseDefinitionFields(string data, string kind)
        {
            Dictionary<string, string> fields = new(StringComparer.OrdinalIgnoreCase);
            foreach (string field in data.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                int separator = field.IndexOf(' ');
                if (separator <= 0 || !fields.TryAdd(field[..separator], field[(separator + 1)..]))
                    throw new InvalidDataException($"Malformed or duplicate field in mobile {kind}.");
            }

            return fields;
        }

        private static Dictionary<string, string> ReadMobileDefinition(string path)
        {
            using BinaryReader input = new(File.OpenRead(path));
            BinaryFileReader reader = new(input);
            if (reader.ReadInt() != 0)
                throw new InvalidDataException("Unsupported mobile definition version.");

            int count = reader.ReadInt();
            if (count <= 0 || count > (input.BaseStream.Length - reader.Position) / 2)
                throw new InvalidDataException("The mobile definition has an invalid field count.");

            Dictionary<string, string> definition = new(StringComparer.Ordinal);
            for (int i = 0; i < count; i++)
            {
                string? key = reader.ReadString();
                string? value = reader.ReadString();
                if (string.IsNullOrWhiteSpace(key) || value == null || !definition.TryAdd(key, value))
                    throw new InvalidDataException("The mobile definition has an invalid or duplicate field.");
            }

            if (reader.Position != input.BaseStream.Length)
                throw new InvalidDataException("Unexpected data follows the mobile definition.");
            return definition;
        }

        private static string MobileDefinitionPath(string name)
        {
            if (!IsPackageName(name))
                throw new ArgumentException("Use a mobile definition name without a path.", nameof(name));
            return name.EndsWith(".mdf", StringComparison.OrdinalIgnoreCase) ? name : name + ".mdf";
        }

        private static string TemporaryPath(string path) => path + "." + Guid.NewGuid().ToString("N") + ".tmp";

        public static void OnConvert(CommandEventArgs e)
        {
            if (e.Length is not (1 or 2))
            {
                e.Mobile.SendMessage("Usage: [FDConvert <legacy name> [package name]");
                return;
            }

            string input = e.GetString(0);
            string output = e.Length == 2 ? e.GetString(1) : PackageBaseName(input) + "-converted";
            RunCommand(e.Mobile, "FDConvert", () =>
            {
                Map map = e.Mobile.Map;
                (string directory, string package) = CheckConversionPaths(input, output, map);
                (int items, int external) = RunWhileNetworkPaused(() => ConvertLegacyDirectory(directory, package, map));
                return $"FDConvert: wrote {items} objects to {package}. {external} referenced serials had no capture record.";
            });
        }

        public static (int Objects, int ExternalReferences) ConvertLegacy(string source, string destination, Map fallbackFacet)
        {
            (string directory, string package) = CheckConversionPaths(source, destination, fallbackFacet);
            return ConvertLegacyDirectory(directory, package, fallbackFacet);
        }

        private static (string Directory, string Package) CheckConversionPaths(string source, string destination, Map fallbackFacet)
        {
            CheckFacet(fallbackFacet);
            string directory = PackagePath(PackageBaseName(source));
            string package = PackagePath(PackageBaseName(destination));
            if (!Directory.Exists(directory))
                throw new DirectoryNotFoundException($"Legacy capture directory {directory} was not found.");
            if (File.Exists(package) || Directory.Exists(package))
                throw new IOException($"{package} already exists. Choose a different output name.");
            return (directory, package);
        }

        private static (int Objects, int ExternalReferences) ConvertLegacyDirectory(string directory, string package, Map fallbackFacet)
        {
            string temporaryPath = TemporaryPath(package);
            LegacyCaptureConverter conversion = new(fallbackFacet);
            bool previousBackupState = FDBackupInProgress;
            FDBackupInProgress = true;
            try
            {
                Manifest manifest = new() { Version = SingleFacetVersion };
                try
                {
                    conversion.Load(directory);
                    Map sourceFacet = conversion.SourceFacet;
                    manifest.SourceFacet = sourceFacet.Name;
                    manifest.SourceMapIndex = sourceFacet.MapIndex;
                    Capture capture = new(includeInternalReferences: false);
                    manifest.LegacyRoster = conversion.LegacyRoster;
                    foreach (IEntity entity in conversion.Entities)
                        capture.Add(entity);
                    WritePackage(temporaryPath, capture, manifest, conversion.IsStored);
                }
                finally
                {
                    conversion.Dispose();
                }

                File.Move(temporaryPath, package);
                return (manifest.Count, conversion.ExternalReferences);
            }
            finally
            {
                FDBackupInProgress = previousBackupState;
                File.Delete(temporaryPath);
            }
        }

        private static string PackageBaseName(string name) => name.EndsWith(".fddb", StringComparison.OrdinalIgnoreCase)
            ? name[..^5] : name;

        private sealed class LegacyCaptureConverter : IDisposable
        {
            private readonly Map m_FallbackFacet;
            private readonly HashSet<int> m_SourceMapIndices = new();
            private readonly Dictionary<Serial, IEntity> m_Items = new();
            private readonly List<IEntity> m_Staged = new();
            private readonly HashSet<Serial> m_ExternalReferences = new();

            public LegacyCaptureConverter(Map fallbackFacet) => m_FallbackFacet = fallbackFacet;
            public IEnumerable<IEntity> Entities => m_Staged;
            public int ExternalReferences => m_ExternalReferences.Count;
            public LegacyItemIdentity[]? LegacyRoster { get; private set; }
            public Map SourceFacet => m_SourceMapIndices.Count switch
            {
                0 => m_FallbackFacet,
                1 => ReadFacet(m_SourceMapIndices.Single()),
                _ => throw new InvalidDataException("This legacy capture spans multiple facets. Convert its facet captures individually.")
            };

            public void Load(string directory)
            {
                (string stem, List<LegacyItemRecord> records) = ReadItemIndex(directory);
                string prefix = Path.Combine(directory, stem);
                HashSet<Serial> rollbackKeys = new();
                ReadLegacyFile(prefix + "_rollback.bin", reader =>
                {
                    reader.ReadInt(); // Obsolete reserved-serial offset.
                    int count = ReadLegacyCount(reader, sizeof(int));
                    for (int i = 0; i < count; i++)
                        if (!rollbackKeys.Add(reader.ReadInt()))
                            throw new InvalidDataException("Repeated serial in the rollback list.");
                    if (rollbackKeys.Count == 0 || !rollbackKeys.IsSubsetOf(records.Select(record => record.Key)))
                        throw new InvalidDataException("The item index is missing objects from the rollback list.");
                });

                AllocateItems(records);
                ReadItemState(records);
                List<LegacyItemRecord> rollbackRecords = records;
                if (rollbackKeys.Count != records.Count)
                {
                    ValidateIndexedContents(rollbackKeys);
                    rollbackRecords = records.Where(record => rollbackKeys.Contains(record.Key)).ToList();
                }
                LegacyRoster = ReadFormatRoster(prefix + "_format.bin", rollbackRecords);
                ApplyLinks(prefix + "_property_lookup.bin");
                RebuildAddons(prefix + "_addons.bin");
                RebuildTemplates(directory);
                LegacySpawnerTemplates.UpgradeImport(m_Staged, IsStored);
                HashSet<IEntity> members = new(m_Staged.Where(entity => !entity.Deleted), ReferenceEqualityComparer.Instance);
                foreach (IEntity entity in members)
                    ValidateMembers(entity, members);
            }

            private void ValidateIndexedContents(HashSet<Serial> rollbackKeys)
            {
                // Older indexes also stored container contents whose serials were never reassigned.
                HashSet<Item> owned = new(rollbackKeys.Select(key => (Item)m_Items[key]), ReferenceEqualityComparer.Instance);
                Queue<Item> queue = new(owned);
                while (queue.TryDequeue(out Item item))
                    foreach (Item child in item.PeekItems)
                        if (ReferenceEquals(child.Parent, item) && owned.Add(child))
                            queue.Enqueue(child);

                foreach ((Serial key, IEntity entity) in m_Items)
                    if (!owned.Contains((Item)entity))
                        throw new InvalidDataException($"Indexed legacy item {key} has no ownership path to the rollback list.");
            }

            private static (string Stem, List<LegacyItemRecord> Records) ReadItemIndex(string directory)
            {
                Dictionary<Serial, LegacyItemRecord> records = new();
                List<(string Path, string Stem, int Ordinal)> indices = new();
                foreach (string path in Directory.EnumerateFiles(directory, "*.idx"))
                {
                    string name = Path.GetFileNameWithoutExtension(path);
                    int separator = name.LastIndexOf("_Item", StringComparison.OrdinalIgnoreCase);
                    if (separator > 0 && int.TryParse(name.AsSpan(separator + 5), NumberStyles.None, CultureInfo.InvariantCulture, out int ordinal))
                        indices.Add((path, name[..separator], ordinal));
                }

                string[] stems = indices.Select(index => index.Stem).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                if (stems.Length != 1)
                    throw new InvalidDataException("The legacy directory must contain one capture's item index files.");

                foreach (var index in indices.OrderBy(index => index.Ordinal))
                {
                    string data = Path.ChangeExtension(index.Path, ".bin");
                    long size = new FileInfo(data).Length;
                    ReadLegacyFile(index.Path, reader =>
                    {
                        int count = ReadLegacyCount(reader, 17);
                        for (int i = 0; i < count; i++)
                        {
                            string? type = reader.ReadString();
                            Serial key = reader.ReadInt();
                            long offset = reader.ReadLong();
                            int length = reader.ReadInt();
                            if (string.IsNullOrWhiteSpace(type) || !key.IsItem || offset < 0 || length <= 0 || offset > size - length)
                                throw new InvalidDataException($"Invalid index record for item {key}.");

                            // Contained items can appear in their container's index and in their own index.
                            if (!records.TryAdd(key, new LegacyItemRecord(key, type, data, offset, length)) && records[key].Type != type)
                                throw new InvalidDataException($"Conflicting types for item {key}.");
                        }
                    }, versioned: false);
                }

                if (records.Count == 0)
                    throw new InvalidDataException("The legacy capture has no item records.");
                return (stems[0], records.Values.OrderBy(record => record.Key).ToList());
            }

            private void AllocateItems(List<LegacyItemRecord> records)
            {
                Dictionary<string, ConstructorInfo> constructors = new(StringComparer.Ordinal);
                foreach (LegacyItemRecord record in records)
                {
                    if (!constructors.TryGetValue(record.Type, out ConstructorInfo? constructor))
                    {
                        constructor = RequireSavedType(record.Type);
                        if (!typeof(Item).IsAssignableFrom(constructor.DeclaringType))
                            throw new InvalidDataException($"Invalid legacy item type {record.Type}.");
                        constructors.Add(record.Type, constructor);
                    }

                    Item item = (Item)constructor.Invoke(new object[] { Serial.NewItem });
                    m_Staged.Add(item);
                    m_Items.Add(record.Key, item);
                    World.AddItem(item);
                }
            }

            private void ReadItemState(List<LegacyItemRecord> records)
            {
                foreach (LegacyItemRecord record in records)
                {
                    try
                    {
                        byte[] bytes = new byte[record.Length];
                        using (FileStream stream = File.OpenRead(record.Data))
                        {
                            stream.Position = record.Offset;
                            stream.ReadExactly(bytes);
                        }

                        using BinaryReader input = new(new MemoryStream(bytes, writable: false));
                        PackageReader reader = new(input, m_Items, m_ExternalReferences, -1, m_FallbackFacet);
                        Item item = (Item)m_Items[record.Key];
                        item.Deserialize(reader);
                        if (item.Deleted || reader.Position != record.Length)
                            throw new InvalidDataException("Deserialization did not produce a complete live object.");
                        if (item.Parent == null && !item.IsIntMapStorage && reader.SavedEntityMap is Map map && map != Map.Internal)
                            m_SourceMapIndices.Add(map.MapIndex);
                    }
                    catch (Exception ex)
                    {
                        throw new InvalidDataException($"Could not read legacy {record.Type} {record.Key}: {ex.Message}", ex);
                    }
                }
            }

            private LegacyItemIdentity[]? ReadFormatRoster(string path, List<LegacyItemRecord> records)
            {
                if (!File.Exists(path))
                    return null;

                LegacyItemIdentity[] roster = new LegacyItemIdentity[records.Count];
                ReadLegacyFile(path, reader =>
                {
                    reader.ReadInt(); // The legacy machine handle cannot identify a cloned world.
                    if (ReadLegacyCount(reader, sizeof(int)) != records.Count)
                        throw new InvalidDataException("The legacy format roster and item index have different counts.");

                    HashSet<Serial> seen = new();
                    // The old restore wrote local serials in ascending order of the capture keys.
                    for (int i = 0; i < records.Count; i++)
                    {
                        Serial serial = reader.ReadInt();
                        if (!serial.IsItem || !seen.Add(serial))
                            throw new InvalidDataException($"Invalid or repeated serial {serial} in the legacy format roster.");

                        Item item = (Item)m_Items[records[i].Key];
                        roster[i] = new(serial.Value, item.GetType().FullName!, item.Created.Ticks);
                    }
                });

                return roster;
            }

            private void ApplyLinks(string path)
            {
                ReadLegacyFile(path, reader =>
                {
                    int count = ReadLegacyCount(reader, 8);
                    for (int i = 0; i < count; i++)
                    {
                        Serial source = reader.ReadInt();
                        Item item = (Item)m_Items[source];
                        Dictionary<string, PropertyInfo> properties = Utility.ItemRWPropertyProperties(item, IsAssignableTo: typeof(Item))
                            .ToDictionary(property => property.Name, StringComparer.Ordinal);
                        int links = ReadLegacyCount(reader, 6);
                        HashSet<string> seen = new(StringComparer.Ordinal);
                        for (int j = 0; j < links; j++)
                        {
                            string? property = reader.ReadString();
                            // The multi-container spawner migrated the original target to its first slot.
                            if (item is ChestItemSpawner && property == "SpawnContainer")
                                property = nameof(ChestItemSpawner.Container1);

                            Serial target = reader.ReadInt();
                            if (property == null || !seen.Add(property) || !m_Items.TryGetValue(target, out IEntity? linked))
                                throw new InvalidDataException($"Invalid legacy link {source}.{property} to {target}.");
                            if (ApplyLegacyTemplateLink(item, property, linked))
                                continue;
                            if (!properties.TryGetValue(property, out PropertyInfo? info) || !info.PropertyType.IsInstanceOfType(linked))
                                throw new InvalidDataException($"Invalid legacy link {source}.{property} to {target}.");
                            info.SetValue(item, linked);
                        }
                    }
                });
            }

            private static bool ApplyLegacyTemplateLink(Item item, string property, IEntity linked)
            {
                if (item is Spawner spawner && linked is Item template)
                {
                    Spawner.DefinitionSlot? slot = property switch
                    {
                        "TemplateItem" => Spawner.DefinitionSlot.Item,
                        "LootPack" => Spawner.DefinitionSlot.Loot,
                        "CarvePack" => Spawner.DefinitionSlot.Carve,
                        "ArtifactPack" => Spawner.DefinitionSlot.Artifact,
                        _ => null
                    };
                    if (slot is Spawner.DefinitionSlot definition)
                    {
                        spawner.ReadLegacyTemplate(definition, template);
                        return true;
                    }
                }
                else if (item is ChestItemSpawner chest && property == "LootPack" && linked is Container pack)
                {
                    chest.LegacyLootPack = pack;
                    return true;
                }

                return false;
            }

            private void RebuildAddons(string path)
            {
                ReadLegacyFile(path, reader =>
                {
                    int count = ReadLegacyCount(reader, 8);
                    HashSet<Serial> seen = new();
                    for (int i = 0; i < count; i++)
                    {
                        Serial serial = reader.ReadInt();
                        int parts = ReadLegacyCount(reader, 29);
                        if (!seen.Add(serial) || !m_Items.TryGetValue(serial, out IEntity? entity) || entity is not BaseAddon addon)
                            throw new InvalidDataException($"Invalid addon entry for {serial}.");
                        bool hasComponents = addon.Components.Count != 0;
                        if (hasComponents && addon.Components.Count != parts)
                            throw new InvalidDataException($"Addon {serial} has conflicting component layouts.");

                        for (int j = 0; j < parts; j++)
                        {
                            ItemBoolTable flags = (ItemBoolTable)reader.ReadInt();
                            int hue = reader.ReadInt();
                            string? name = reader.ReadString();
                            LightType light = (LightType)reader.ReadInt();
                            int art = reader.ReadInt();
                            Point3D offset = new(reader.ReadInt(), reader.ReadInt(), reader.ReadInt());
                            AddonComponent part;
                            if (hasComponents)
                            {
                                part = (AddonComponent)addon.Components[j];
                                if (part.Offset != offset)
                                    throw new InvalidDataException($"Addon {serial} has conflicting component offsets.");
                                part.ItemID = art;
                            }
                            else
                            {
                                part = new AddonComponent(art);
                                m_Staged.Add(part);
                                addon.AddComponent(part, offset.X, offset.Y, offset.Z);
                            }

                            part.BoolTable = flags;
                            part.Hue = hue;
                            part.Name = name;
                            part.Light = light;
                        }
                    }
                });
            }

            private void RebuildTemplates(string directory)
            {
                Dictionary<int, Dictionary<string, string>> definitions = new();
                foreach (string path in Directory.EnumerateFiles(directory, "*_mobile_definition.*"))
                {
                    Dictionary<string, string> definition = ReadMobileDefinition(path);
                    if (!definition.TryGetValue("code", out string? text) || !int.TryParse(text, out int code) ||
                        code == 0 || !definitions.TryAdd(code, definition))
                        throw new InvalidDataException($"Invalid template code in {Path.GetFileName(path)}.");
                }

                Dictionary<int, LinkPack> packs = m_Items.Values.OfType<LinkPack>().ToDictionary(pack => pack.Link);
                Dictionary<int, Mobile> templates = new();
                foreach (Spawner spawner in m_Items.Values.OfType<Spawner>())
                {
                    int code = spawner.LegacyMobileDefinition;
                    if (code == 0)
                        continue;
                    if (!templates.TryGetValue(code, out Mobile? mobile))
                    {
                        if (!definitions.TryGetValue(code, out var definition) || !packs.TryGetValue(code, out LinkPack? pack) ||
                            !definition.TryGetValue("type_name", out string? typeName))
                            throw new InvalidDataException($"Incomplete mobile template {code}.");

                        Type type = ScriptCompiler.FindTypeByFullName(typeName);
                        if (type == null || !typeof(Mobile).IsAssignableFrom(type) || typeof(PlayerMobile).IsAssignableFrom(type))
                            throw new InvalidDataException($"Unknown legacy mobile type {typeName}.");
                        RequireSerialConstructor(type);
                        mobile = (Mobile)Activator.CreateInstance(type)!;
                        m_Staged.Add(mobile);
                        foreach (Item item in mobile.Items)
                        {
                            m_Staged.Add(item);
                            m_Staged.AddRange(item.GetDeepItems().Cast<Item>());
                        }
                        if (mobile.Player)
                            throw new InvalidDataException($"Legacy template {code} is a player mobile.");
                        ApplyMobileDefinition(definition, mobile, code);
                        UnpackTemplate(mobile, pack);
                        mobile.MoveToIntStorage(PreserveLocation: true);
                        templates.Add(code, mobile);
                    }

                    spawner.ReadLegacyTemplate(Spawner.DefinitionSlot.Mobile, mobile);
                    spawner.LegacyMobileDefinition = 0;
                }

                if (definitions.Count != templates.Count || packs.Count != templates.Count)
                    throw new InvalidDataException("The legacy capture contains unused template definitions or link packs.");
            }

            private static void UnpackTemplate(Mobile mobile, LinkPack pack)
            {
                Backpack? backpack = pack.PeekItems.SingleOrDefault(item => item.GetType() == typeof(Backpack)) as Backpack;
                EquipmentPack? equipment = pack.PeekItems.OfType<EquipmentPack>().SingleOrDefault();
                if (pack.PeekItems.Count != (backpack != null ? 1 : 0) + (equipment != null ? 1 : 0))
                    throw new InvalidDataException($"Unexpected contents in template link pack {pack.Link}.");

                if (backpack != null)
                {
                    mobile.Backpack?.Delete();
                    mobile.AddItem(backpack);
                }
                if (equipment != null)
                {
                    Utility.WipeLayers(mobile);
                    foreach (Item item in equipment.PeekItems)
                        mobile.AddItem(item);
                }

                pack.Delete();
            }

            public bool IsStored(IEntity entity)
            {
                if (entity is Mobile)
                    return true;
                Item item = (Item)entity;
                return item.RootParent is Mobile || OwnerOrSelf(item.RootParent as Item ?? item).IsIntMapStorage;
            }

            public void Dispose()
            {
                List<Exception> errors = new();
                for (int i = m_Staged.Count - 1; i >= 0; i--)
                {
                    IEntity entity = m_Staged[i];
                    if (!entity.Deleted)
                        TryRollback(entity.Delete, errors);
                }

                if (errors.Count != 0)
                    throw new AggregateException("Could not clean up the objects staged by FDConvert.", errors);
            }

            private readonly record struct LegacyItemRecord(Serial Key, string Type, string Data, long Offset, int Length);
        }

        private static void ReadLegacyFile(string path, Action<LegacyReader> read, bool versioned = true)
        {
            try
            {
                using BinaryReader input = new(File.OpenRead(path));
                LegacyReader reader = new(input);
                if (versioned && reader.ReadInt() != 0)
                    throw new InvalidDataException("Unsupported legacy file version.");
                read(reader);
                if (reader.Remaining != 0)
                    throw new InvalidDataException("Unexpected data after the last record.");
            }
            catch (Exception ex)
            {
                throw new InvalidDataException($"{Path.GetFileName(path)}: {ex.Message}", ex);
            }
        }

        private static int ReadLegacyCount(LegacyReader reader, int minimumBytes)
        {
            int count = reader.ReadInt();
            if (count < 0 || count > reader.Remaining / minimumBytes)
                throw new InvalidDataException("Invalid legacy record count.");
            return count;
        }

        private sealed class LegacyReader : BinaryFileReader
        {
            private readonly Stream m_Stream;

            public LegacyReader(BinaryReader input) : base(input) => m_Stream = input.BaseStream;

            public long Remaining => m_Stream.Length - Position;
        }

        public static void OnBackup(CommandEventArgs e)
        {
            if (e.Arguments.Length is not (1 or 2) || !IsPackageName(e.GetString(0)))
            {
                e.Mobile.SendMessage("Usage: [FDBackup <name> [radius | -capture]");
                return;
            }

            string name = e.GetString(0);
            if (e.Arguments.Length == 1)
            {
                e.Mobile.SendMessage("Select the area or FreezeDry capture item to capture.");
                BeginCapture(e.Mobile, name);
            }
            else if (e.GetString(1).Equals("-capture", StringComparison.OrdinalIgnoreCase))
            {
                e.Mobile.SendMessage("Target the FDCapture item.");
                e.Mobile.BeginTarget(12, false, TargetFlags.None, (from, target) =>
                    RunCommand(from, "FDBackup", () =>
                    {
                        if (target is not FDCapture { Deleted: false } capture || capture.Areas.Count == 0)
                            throw new InvalidOperationException("Select a FreezeDry capture item with at least one area.");

                        CheckBackupPath(name, from.Map);
                        int count = RunWhileNetworkPaused(() => Backup(name, capture.Areas));
                        return $"FDBackup: wrote {count} objects to {PackagePath(name)}.";
                    }));
            }
            else if (int.TryParse(e.GetString(1), out int radius) && radius >= 0 && e.Mobile.Map is Map map)
            {
                Point3D p = e.Mobile.Location;
                Point3D start = new((int)Math.Max(0L, p.X - (long)radius), (int)Math.Max(0L, p.Y - (long)radius), p.Z);
                Point3D end = new((int)Math.Min(map.Width - 1L, p.X + (long)radius), (int)Math.Min(map.Height - 1L, p.Y + (long)radius), p.Z);
                CaptureArea(e.Mobile, map, start, end, name);
            }
            else
                e.Mobile.SendMessage("Usage: [FDBackup <name> [radius | -capture]");
        }

        private static void BeginCapture(Mobile from, string name) =>
            BoundingBoxPicker.Begin(from, CaptureArea, name);

        private static void CaptureArea(Mobile from, Map map, Point3D start, Point3D end, object state)
        {
            string name = (string)state;
            RunCommand(from, "FDBackup", () =>
            {
                FDCapture? capture = FindCapture(map, start, end);
                string path = CheckBackupPath(name, map);
                if (capture != null && capture.Areas.Count == 0)
                    throw new InvalidOperationException("The capture item has no areas. Use [FDCaptureArea first.");
                int count = RunWhileNetworkPaused(() => capture != null
                    ? Backup(name, capture.Areas)
                    : BackupToPath(path, map, new[] { PickedRectangle(start, end) }, null));
                return $"FDBackup: wrote {count} objects to {path}.";
            });
        }

        public static void OnRestore(CommandEventArgs e)
        {
            string name = PackageBaseName(string.Join(" ", e.Arguments));
            if (!IsPackageName(name))
            {
                e.Mobile.SendMessage("Usage: [FDRestore <event name>");
                return;
            }

            Mobile from = e.Mobile;
            from.CloseGump(typeof(RestoreFacetGump));
            RunCommand(from, "FDRestore", () => RestoreFromCommand(from, ResolveEventPackageName(name), from.Map));
        }

        private static string RestoreFromCommand(Mobile from, string name, Map map, int[]? confirmedFacets = null)
        {
            if (from.AccessLevel < PackageAccess)
                return "FDRestore: cancelled because you no longer have access.";
            if (from.Map != map)
                return "FDRestore: cancelled because your facet changed. Run the command again from the destination facet.";

            if (GetRestoreConflict(name) is string conflict)
                return $"FDRestore: {conflict}";
            if (FindLegacyCaptureName(name) is string legacyName)
                return LegacyCaptureMessage("FDRestore", legacyName);

            CheckFacet(map);
            string path = ResolvePackageForRead(name);
            string title = EventTitle(name);
            if (!File.Exists(path))
                throw new FileNotFoundException($"No package found for {title}.", path);

            using FileStream file = File.OpenRead(path);
            using ZipArchive zip = new(file, ZipArchiveMode.Read);
            Manifest manifest = ReadManifest(zip);
            if (GetRestoreConflict(name, manifest.LegacyPackageNames) is string legacyConflict)
                return $"FDRestore: {legacyConflict}";

            int[] facets = manifest.FacetIndexes ?? new[] { manifest.SourceMapIndex };
            if (confirmedFacets != null && !confirmedFacets.SequenceEqual(facets))
                return "FDRestore: cancelled because the package's recorded facets changed. Run the command again.";

            if (confirmedFacets == null && (facets.Length > 1 || facets[0] != map.MapIndex))
            {
                string intended = FacetNames(facets.Select(ReadFacet));
                bool multiFacet = facets.Length > 1;
                string detail = $"{title} is intended for {intended}.";
                if (!multiFacet)
                    detail += " The event may depend on that facet's layout or existing objects.";
                string question = $"Install the event on {(multiFacet ? intended : map.Name)}?";
                string acceptLabel = multiFacet ? "Restore on these facets" : $"Restore on {map.Name}";

                from.SendGump(new RestoreFacetGump(detail, question, acceptLabel, (actor, accepted) =>
                {
                    if (accepted)
                        RunCommand(actor, "FDRestore", () => RestoreFromCommand(actor, name, map, facets));
                    else
                        actor.SendMessage("FDRestore: cancelled.");
                }), throwOnOffline: true);
                return $"FDRestore: {detail} {question} Confirm in the game window to proceed.";
            }

            return RunWhileNetworkPaused(() =>
            {
                Receipt receipt = Restore(name, map, zip, manifest, out int missingReferences);
                return $"FDRestore: restored {receipt.Members.Count} objects for {title} {DescribeRestoreFacet(receipt)}, " +
                    $"cleared {missingReferences} external references. Restore ID: {receipt.RestoreId}.";
            });
        }

        private sealed class RestoreFacetGump : Gump
        {
            private readonly Action<Mobile, bool> m_Respond;

            public RestoreFacetGump(string detail, string question, string acceptLabel, Action<Mobile, bool> respond) : base(110, 140)
            {
                m_Respond = respond;
                AddPage(0);
                AddBackground(0, 0, 420, 190, 5054);
                AddHtml(20, 20, 380, 22, "Confirm FreezeDry Restore", false, false);
                AddHtml(20, 52, 380, 94, WebUtility.HtmlEncode(detail) + "<BR><BR>" + WebUtility.HtmlEncode(question), false, true);
                AddButton(20, 156, 4005, 4007, 0, GumpButtonType.Reply, 0);
                AddHtml(55, 156, 140, 22, "Cancel", false, false);
                AddButton(215, 156, 4005, 4007, 1, GumpButtonType.Reply, 0);
                AddHtml(250, 156, 150, 22, WebUtility.HtmlEncode(acceptLabel), false, false);
            }

            public override void OnResponse(NetState sender, RelayInfo info) =>
                m_Respond(sender.Mobile, info.ButtonID == 1);
        }

        public static void OnAdoptLegacy(CommandEventArgs e)
        {
            string name = PackageBaseName(e.GetString(0));
            bool apply = e.Length == 2 && e.GetString(1).Equals("-apply", StringComparison.OrdinalIgnoreCase);
            if (!IsPackageName(name) || (e.Length != 1 && !apply))
            {
                e.Mobile.SendMessage("Usage: [FDAdoptLegacy <package name> [-apply]");
                return;
            }

            if (FindLegacyCaptureName(name) is string legacyName)
            {
                ReportLegacyCapture(e.Mobile, "FDAdoptLegacy", legacyName);
                return;
            }

            RunCommand(e.Mobile, "FDAdoptLegacy", () =>
            {
                LegacyAdoption result = AdoptLegacy(name, apply);
                string counts = $"{result.Matched} matched, {result.Missing} missing, {result.Mismatched} identity mismatches, " +
                    $"{result.Unverifiable} without a recorded creation time";
                string outcome = result.Receipt is Receipt receipt
                    ? $"{(result.AlreadyAdopted ? "Existing" : "Created")} restore receipt {receipt.RestoreId}."
                    : result.Blocker ?? "Preview only. Use -apply to record these items.";
                if (apply && result.Receipt is Receipt adopted)
                {
                    try
                    {
                        ClipboardService.SetText(adopted.RestoreId);
                        outcome += " The key has been copied to your clipboard.";
                    }
                    catch (Exception ex)
                    {
                        EventSink.InvokeLogException(new LogExceptionEventArgs(ex));
                        outcome += " Could not copy the key to the clipboard.";
                    }
                }
                return $"FDAdoptLegacy: {name}, {counts}. {outcome}";
            });
        }

        public readonly record struct LegacyAdoption(int Matched, int Missing, int Mismatched, int Unverifiable,
            Receipt? Receipt, bool AlreadyAdopted, string? Blocker);

        public static LegacyAdoption AdoptLegacy(string name, bool apply)
        {
            name = PackageBaseName(name);
            using FileStream file = File.OpenRead(ResolvePackageForRead(name));
            using ZipArchive zip = new(file, ZipArchiveMode.Read);
            Manifest manifest = ReadManifest(zip);
            LegacyItemIdentity[] roster = manifest.LegacyRoster
                ?? throw new InvalidOperationException("This package has no legacy format roster. Convert the original capture with its format file.");
            if (roster.Length > manifest.Count)
                throw new InvalidDataException("The package contains an invalid legacy format roster.");

            return AdoptLegacy(name, roster, apply, reviewed: false);
        }

        // The startup patch supplies a roster verified against both saved worlds.
        // Keep existing staff previews and adoption behavior for ordinary packages.
        public static LegacyAdoption AdoptReviewedLegacy(string name, LegacyItemIdentity[] roster, bool apply) =>
            AdoptLegacy(name, roster, apply, reviewed: true);

        private static LegacyAdoption AdoptLegacy(string name, LegacyItemIdentity[] roster, bool apply, bool reviewed)
        {
            if (!IsPackageName(name) || roster.Length == 0 ||
                roster.Any(entry => !((Serial)entry.Serial).IsItem || string.IsNullOrWhiteSpace(entry.Type) ||
                    entry.CreatedTicks < 0 || entry.CreatedTicks > DateTime.MaxValue.Ticks) ||
                roster.Select(entry => entry.Serial).Distinct().Count() != roster.Length)
                throw new InvalidDataException("The package contains an invalid legacy format roster.");

            string rosterId = Convert.ToHexString(SHA256.HashData(
                JsonSerializer.SerializeToUtf8Bytes(roster.OrderBy(entry => entry.Serial))));
            HashSet<IEntity> members = new(ReferenceEqualityComparer.Instance);
            int missing = 0, mismatched = 0, unverifiable = 0;
            foreach (LegacyItemIdentity entry in roster)
            {
                if (entry.CreatedTicks == 0)
                    unverifiable++;
                else if (World.FindItem(entry.Serial) is not Item { Deleted: false } item)
                    missing++;
                else if (item.GetType().FullName != entry.Type || item.Created.Ticks != entry.CreatedTicks)
                    mismatched++;
                else
                    members.Add(item);
            }

            Receipt[] receipts = ActiveReceipts().ToArray();
            Receipt? existing = receipts.FirstOrDefault(receipt => receipt.LegacyRosterId == rosterId);
            LegacyAdoption result = new(members.Count, missing, mismatched, unverifiable, existing, existing != null, null);
            if (existing != null)
                return reviewed && !existing.PackageName.Equals(name, StringComparison.OrdinalIgnoreCase)
                    ? result with { Blocker = "The reviewed roster already has a receipt under another package name." }
                    : result;
            if (members.Count == 0)
                return result with { Blocker = "No matching legacy items to adopt." };
            if (reviewed)
            {
                if (missing != 0 || mismatched != 0 || unverifiable != 0)
                    return result with { Blocker = "The reviewed roster does not match this saved installation." };
                if (receipts.Any(receipt => receipt.PackageName.Equals(name, StringComparison.OrdinalIgnoreCase)))
                    return result with { Blocker = "This package already has a different restore receipt." };
                if (members.OfType<Item>().Any(item => HasUnreviewedOwner(item, members)))
                    return result with { Blocker = "A reviewed item moved into a player, mobile or unreviewed container." };
            }
            if (receipts.Any(receipt => members.Overlaps(receipt.Members)))
                return result with { Blocker = "Some matched items already belong to another restore receipt." };

            try
            {
                foreach (IEntity entity in members)
                    ValidateMembers(entity, members);
            }
            catch (InvalidOperationException ex)
            {
                return result with { Blocker = ex.Message };
            }

            return apply ? result with { Receipt = new Receipt(name, members, rosterId) } : result;
        }

        private static bool HasUnreviewedOwner(Item item, HashSet<IEntity> members)
        {
            while (item.HeldBy == null && item.Parent is Item parent)
            {
                if (!members.Contains(parent))
                    return true;
                item = parent;
            }

            return item.HeldBy != null || item.Parent != null;
        }

        public static void OnFormat(CommandEventArgs e)
        {
            string nameOrId = PackageBaseName(string.Join(" ", e.Arguments));
            if (!IsPackageName(nameOrId))
            {
                e.Mobile.SendMessage("Usage: [FDFormat <event name or restore ID>");
                return;
            }

            RunCommand(e.Mobile, "FDFormat", () =>
            {
                Receipt[] receipts = FindReceipts(nameOrId, matchTitle: true);
                if (receipts.Length == 0)
                {
                    // The legacy Format command accepted -force. Old captures still get conversion guidance.
                    string captureName = e.Length == 2 && e.GetString(1).Equals("-force", StringComparison.OrdinalIgnoreCase)
                        ? PackageBaseName(e.GetString(0)) : nameOrId;
                    if (IsPackageName(captureName) && FindLegacyCaptureName(ResolveEventPackageName(captureName)) is string legacyName)
                        return LegacyCaptureMessage("FDFormat", legacyName);
                }

                Receipt receipt = SelectReceipt(receipts, EventTitle(nameOrId), e.Mobile.Map);
                int count = RunWhileNetworkPaused(() => Format(receipt));
                return $"FDFormat: removed {count} objects from {EventTitle(receipt.PackageName)}. Restore ID: {receipt.RestoreId}.";
            });
        }

        public static void OnQuery(CommandEventArgs e)
        {
            if (e.Length == 0)
            {
                e.Mobile.SendMessage("Target an item to check its super addon membership.");
                e.Mobile.BeginTarget(12, false, TargetFlags.None, (from, target) =>
                {
                    if (!from.Deleted && from.AccessLevel >= PackageAccess)
                        RunCommand(from, "FDQuery", () => DescribeQueryItem(target as Item));
                });
                return;
            }

            if (e.Length == 1)
            {
                RunCommand(e.Mobile, "FDQuery", () => DescribeQueryItem(World.FindItem(e.GetInt32(0))));
                return;
            }

            e.Mobile.SendMessage("Usage: [FDQuery [item serial]");
        }

        private static string DescribeQueryItem(Item? item)
        {
            if (item == null || item.Deleted || World.FindItem(item.Serial) != item)
                return "FDQuery: Select a live item or enter its serial.";

            DateTime now = DateTime.UtcNow;
            string created = item.Created == DateTime.MinValue ? "Creation date unknown." :
                $"Created {DescribeQueryTime(item.Created, now)}.";
            string details = $"FDQuery: {item.Serial} ({item.GetType().Name}). {created}";
            Receipt[] receipts = ActiveRosters().ToArray();

            if (item is Receipt ownReceipt)
                return $"{details} {DescribeQueryReceipt(ownReceipt, now)} Restore receipt.";

            Receipt? receipt = receipts.FirstOrDefault(candidate => candidate.Members.Contains(item));
            if (receipt != null)
                return $"{details} {DescribeQueryReceipt(receipt, now)} Member. Format removes it.";

            for (Item? parent = item.Parent as Item; parent != null; parent = parent.Parent as Item)
            {
                if (parent is Container && receipts.FirstOrDefault(candidate => candidate.Members.Contains(parent)) is Receipt owner)
                    return $"{details} {DescribeQueryReceipt(owner, now)} Inside member container {parent.Serial}. " +
                        "Format removes it with the container.";
            }

            foreach (Receipt candidate in receipts)
            {
                AppliedEventAction? change = candidate.AppliedActions.FirstOrDefault(action =>
                    action.Item == item || action.Attachments.Any(attachment => attachment.Item == item));
                if (change != null)
                    return $"{details} Base-world item. {EditorCommand(candidate)} {change.Kind} at {change.Site}. " +
                        $"{DescribeQueryReceipt(candidate, now)} Format reverses this change.";
            }

            return $"{details} No super addon membership.";
        }

        private static string DescribeQueryReceipt(Receipt receipt, DateTime now)
        {
            string facet = receipt.DestinationFacets.Count == 0 && receipt.ArchiveEntries is { Length: > 0 } archive
                ? $"on {FacetNames(archive.Select(entry => entry.Facet).Distinct().OrderBy(map => map.MapIndex))}"
                : DescribeRestoreFacet(receipt);
            string label = receipt.LegacyRosterId == null ? "Installed" : "Adopted";
            string time = receipt.Created == DateTime.MinValue ? "date unknown" : DescribeQueryTime(receipt.Created, now);
            string title = receipt is MirrorFelucca.MirrorRoster ? "Felucca mirror" : $"Super addon {receipt.PackageName}";
            return $"{title} {facet}, receipt {receipt.RestoreId}. {label} {time}.";
        }

        private static string DescribeQueryTime(DateTime utc, DateTime now)
        {
            string date = ShardClock.ToShard(utc).ToString("MM/dd/yy HH:mm", CultureInfo.InvariantCulture);
            TimeSpan age = (now - utc).Duration();
            string duration = DescribeQueryAge(age);
            return utc > now ? $"{date} server time (in {duration})" : $"{date} server time ({duration} ago)";
        }

        private static string DescribeQueryAge(TimeSpan age)
        {
            static string Unit(int count, string unit) => $"{count} {unit}{(count == 1 ? "" : "s")}";

            if (age.Days > 0)
                return Unit(age.Days, "day") + (age.Hours > 0 ? $", {Unit(age.Hours, "hour")}" : "");
            if (age.Hours > 0)
                return Unit(age.Hours, "hour") + (age.Minutes > 0 ? $", {Unit(age.Minutes, "minute")}" : "");

            return age.Minutes > 0 ? Unit(age.Minutes, "minute") : "under a minute";
        }

        private static string? FindLegacyCaptureName(string name)
        {
            string path = PackagePath(name);
            if (Directory.Exists(path))
                return name;

            string stem = PackageBaseName(name);
            if (stem != name && !File.Exists(path) && IsPackageName(stem) && Directory.Exists(PackagePath(stem)))
                return stem;

            return null;
        }

        private static void ReportLegacyCapture(Mobile from, string command, string name)
        {
            string message = LegacyCaptureMessage(command, name);
            from.SendMessage(message);
            Utility.Monitor.WriteLine(message);
        }

        private static string QuotePackageName(string name) => name.Any(char.IsWhiteSpace) ? $"\"{name}\"" : name;

        private static string LegacyCaptureMessage(string command, string name) =>
            $"{command}: {EventTitle(name)} is a legacy capture folder. Run [FDConvert {QuotePackageName(name)} first.";

        internal static void RunCommand(Mobile from, string command, Func<string> run)
        {
            string message;
            try
            {
                if (World.Saving || World.Loading)
                    throw new InvalidOperationException("Wait for the world save or load to finish.");

                message = run();
            }
            catch (Exception ex)
            {
                EventSink.InvokeLogException(new LogExceptionEventArgs(ex));
                message = $"{command}: {ex.Message}";
            }

            from.SendMessage(message);
            Utility.Monitor.WriteLine(message);
        }

        internal static T RunWhileNetworkPaused<T>(Func<T> run)
        {
            // Broadcast flushes the notice to the sockets before pausing receives.
            World.Broadcast(0x35, true, "World maintenance in progress, please wait...");
            if (NetState.IsPaused)
                return run();

            try
            {
                NetState.Pause();
                return run();
            }
            finally
            {
                NetState.Resume();
            }
        }

        private static bool IsPackageName([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] string? name)
        {
            return !string.IsNullOrEmpty(name) && name == name.Trim() && name is not ("." or "..")
                && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
        }

        private static string PackagePath(string name)
        {
            if (!IsPackageName(name))
                throw new ArgumentException("Use a package name without a path.", nameof(name));

            return name + ".fddb";
        }

        // Curated events live under Data/FreezeDry; transient recovery captures land in the working
        // directory (the drop zone). PackagePath stays the working-directory/drop-zone path for writes,
        // legacy capture directories, and FDConvert. Reads prefer the curated copy, then fall back to a
        // package dropped in the working directory. On a name collision the curated copy wins.
        private static string CuratedPackagePath(string name) =>
            Path.Combine(Core.DataDirectory, "FreezeDry", PackagePath(name));

        private static string ResolvePackageForRead(string name)
        {
            string curated = CuratedPackagePath(name);
            return File.Exists(curated) ? curated : PackagePath(name);
        }

        private static string EventTitle(string name)
        {
            string stem = PackageBaseName(name);
            string[] words = stem.Split(new[] { '_', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < words.Length; i++)
            {
                string word = words[i].ToLowerInvariant();
                bool minorWord = word is "a" or "an" or "and" or "at" or "by" or "for" or "in" or "of" or "on" or "or" or "the" or "to" or "with";
                words[i] = i > 0 && i < words.Length - 1 && minorWord ? word : CultureInfo.InvariantCulture.TextInfo.ToTitleCase(word);
            }

            return words.Length == 0 ? stem : string.Join(" ", words);
        }

        private static string MatchEventTitle(string name, IEnumerable<string> packageNames)
        {
            string title = EventTitle(name);
            string[] matches = packageNames.Where(candidate => EventTitle(candidate).Equals(title, StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            return matches.FirstOrDefault(candidate => candidate.Equals(name, StringComparison.OrdinalIgnoreCase)) ?? (matches.Length switch
            {
                0 => name,
                1 => matches[0],
                _ => throw new InvalidOperationException($"{title} matches multiple events. Use one of these exact package names. " +
                    $"{string.Join(", ", matches.Select(QuotePackageName))}.")
            });
        }

        private static string ResolveEventPackageName(string name)
        {
            if (File.Exists(ResolvePackageForRead(name)) || FindLegacyCaptureName(name) != null)
                return name;

            string library = Path.Combine(Core.DataDirectory, "FreezeDry");
            IEnumerable<string> curated = Directory.Exists(library) ? Directory.EnumerateFiles(library, "*.fddb") : Array.Empty<string>();
            IEnumerable<string> names = curated.Concat(Directory.EnumerateFileSystemEntries(".", "*.fddb"))
                .Select(path => Path.GetFileNameWithoutExtension(path));
            return MatchEventTitle(name, names.Concat(ActiveReceipts().Select(receipt => receipt.PackageName)));
        }

        public static int Backup(string name, Map map, IReadOnlyList<Rectangle2D> bounds, DateTime? ignoreBefore = null) =>
            BackupToPath(CheckBackupPath(name, map), map, bounds, ignoreBefore);

        public static int Backup(string name, IReadOnlyList<FDCapture.Area> areas)
        {
            if (areas.Count == 0)
                throw new ArgumentException("At least one capture area is required.", nameof(areas));

            int[] facets = areas.Select(area => area.Facet.MapIndex).Distinct().OrderBy(index => index).ToArray();
            return BackupToPath(CheckBackupPath(name, areas[0].Facet), new Manifest
            {
                Version = FacetAwareVersion,
                SourceMapIndex = facets[0],
                SourceFacet = ReadFacet(facets[0]).Name,
                FacetIndexes = facets,
                Areas = areas.Select(CaptureAreaRecord.FromArea).ToArray()
            }, capture =>
            {
                foreach (FDCapture.Area area in areas)
                    capture.AddArea(area.Facet, area.Bounds, area.IgnoreBefore);
            });
        }

        private static string CheckBackupPath(string name, Map map)
        {
            CheckFacet(map);
            string path = PackagePath(name);
            if (Directory.Exists(path))
                throw new IOException($"{path} is a legacy capture. Choose a different name.");
            return path;
        }

        private static int BackupToPath(string path, Map map, IReadOnlyList<Rectangle2D> bounds, DateTime? ignoreBefore) =>
            BackupToPath(path, new Manifest
            {
                Version = SingleFacetVersion,
                SourceFacet = map.Name,
                SourceMapIndex = map.MapIndex,
                Bounds = bounds.Select(rect => new[] { rect.X, rect.Y, rect.Width, rect.Height }).ToArray()
            }, capture =>
            {
                foreach (Rectangle2D rectangle in bounds)
                    capture.AddArea(map, rectangle, ignoreBefore);
            });

        private static int BackupToPath(string path, Manifest manifest, Action<Capture> collect)
        {
            string temporaryPath = TemporaryPath(path);
            bool previousBackupState = FDBackupInProgress;
            FDBackupInProgress = true;
            try
            {
                Capture capture = new(includeInternalReferences: true, EventBackupExclusions(path, manifest));
                collect(capture);
                if (capture.Objects.Count == 0)
                    throw new InvalidOperationException("The selected areas have no eligible items.");

                WritePackage(temporaryPath, capture, manifest);

                File.Move(temporaryPath, path, overwrite: true);
                return manifest.Count;
            }
            finally
            {
                FDBackupInProgress = previousBackupState;
                File.Delete(temporaryPath);
            }
        }

        private static void WritePackage(string path, Capture capture, Manifest manifest, Func<IEntity, bool>? isStored = null)
        {
            using FileStream file = new(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            using ZipArchive zip = new(file, ZipArchiveMode.Create);
            WriteObjects(zip, capture, manifest, isStored);
            using Stream manifestStream = zip.CreateEntry(ManifestEntry).Open();
            JsonSerializer.Serialize(manifestStream, manifest, new JsonSerializerOptions { WriteIndented = true });
        }

        private static void WriteObjects(ZipArchive zip, Capture capture, Manifest manifest, Func<IEntity, bool>? isStored)
        {
            using Stream stream = zip.CreateEntry(ObjectsEntry, CompressionLevel.Optimal).Open();
            using BinaryWriter output = new(stream);
            Dictionary<Type, int> types = new();

            // Serial values are opaque keys within this package. The destination allocates its own serials.
            // The queue can grow as serializers disclose references to Internal-map objects.
            for (int i = 0; i < capture.Objects.Count; i++)
            {
                IEntity entity = capture.Objects[i];
                capture.DiscoverDependencies(entity);
                Type type = entity.GetType();
                if (!types.TryGetValue(type, out int typeId))
                {
                    RequireSerialConstructor(type);
                    typeId = types.Count;
                    types.Add(type, typeId);
                    manifest.Types.Add(type.FullName!);
                }

                using MemoryStream payload = new();
                using (PackageWriter writer = new(payload, capture))
                {
                    if (entity is Item item)
                        item.Serialize(writer);
                    else
                        ((Mobile)entity).Serialize(writer);

                    writer.Flush();
                    int length = checked((int)payload.Length);
                    output.Write(entity.Serial.Value);
                    output.Write(typeId);
                    bool stored = isStored?.Invoke(entity) ??
                        (entity.Map == Map.Internal || entity is Mobile || entity is Item { RootParent: Mobile });
                    output.Write(stored);
                    if (manifest.Version == FacetAwareVersion)
                    {
                        int facetIndex = stored ? Map.Internal.MapIndex : capture.PackageMap(entity.Map).MapIndex;
                        if (!stored && !manifest.FacetIndexes!.Contains(facetIndex))
                            throw new InvalidDataException($"{type.Name} {entity.Serial} is on an uncaptured facet {entity.Map}.");
                        output.Write(facetIndex);
                    }
                    output.Write(entity.X);
                    output.Write(entity.Y);
                    output.Write(entity.Z);
                    output.Write(length);
                    output.Write(payload.GetBuffer(), 0, length);
                }
            }

            manifest.Count = capture.Objects.Count;
        }

        public static Receipt Restore(string name, Map map, out int missingReferences)
        {
            if (GetRestoreConflict(name) is string conflict)
                throw new InvalidOperationException(conflict);

            CheckFacet(map);
            using FileStream file = File.OpenRead(ResolvePackageForRead(name));
            using ZipArchive zip = new(file, ZipArchiveMode.Read);
            return Restore(name, map, zip, ReadManifest(zip), out missingReferences);
        }

        private static Receipt Restore(string name, Map map, ZipArchive zip, Manifest manifest, out int missingReferences,
            Receipt? feluccaSource = null)
        {
            if (GetRestoreConflict(name, manifest.LegacyPackageNames, feluccaSource) is string conflict)
                throw new InvalidOperationException(conflict);

            ConstructorInfo[] constructors = manifest.Types.Select(RequireSavedType).ToArray();
            ZipArchiveEntry objectsEntry = RequireEntry(zip, ObjectsEntry);
            List<ObjectRecord> records = ReadRecords(objectsEntry, manifest, constructors, out var mobilePayloads);
            Dictionary<Serial, IEntity> imported = new(records.Count);
            HashSet<Serial> externalReferences = new();
            Receipt? receipt = null;
            bool useRecordedFacets = manifest.FacetIndexes?.Length > 1;
            int remapFrom = useRecordedFacets ? -1 : manifest.SourceMapIndex;

            Map Destination(ObjectRecord record) => record.Internal ? Map.Internal :
                useRecordedFacets ? ReadFacet(record.FacetIndex) : map;

            void Hydrate(ObjectRecord record, byte[] payload)
            {
                using BinaryReader data = new(new MemoryStream(payload, writable: false));
                PackageReader reader = new(data, imported, externalReferences, remapFrom, map);
                IEntity entity = imported[record.Key];
                try
                {
                    if (entity is Item item)
                        item.Deserialize(reader);
                    else
                        ((Mobile)entity).Deserialize(reader);

                    if (entity.Deleted || reader.Position != record.Length)
                        throw new InvalidDataException("Deserialization did not produce a complete live object.");
                }
                catch (Exception ex)
                {
                    throw new InvalidDataException($"Could not restore {entity.GetType().Name} {record.Key}: {ex.Message}", ex);
                }
            }

            try
            {
                foreach (ObjectRecord record in records)
                {
                    Serial local = record.Key.IsItem ? Serial.NewItem : Serial.NewMobile;
                    IEntity entity = (IEntity)constructors[record.TypeId].Invoke(new object[] { local });
                    imported.Add(record.Key, entity);
                    if (entity is Item item)
                        World.AddItem(item);
                    else
                        World.AddMobile((Mobile)entity);
                }

                // Equipment deserializers can apply stat bonuses to their parent mobile.
                foreach (ObjectRecord record in records)
                    if (record.Key.IsMobile)
                        Hydrate(record, mobilePayloads[record.Key]);

                byte[] buffer = new byte[8192];
                using (BinaryReader input = new(objectsEntry.Open()))
                    foreach (ObjectRecord record in records)
                    {
                        if (ReadRecord(input, manifest.Version) != record)
                            throw new InvalidDataException("An object header changed during restore.");

                        if (record.Key.IsMobile)
                            SkipPayload(input, buffer, record.Length);
                        else
                            Hydrate(record, ReadPayload(input, record.Length));
                    }

                HashSet<IEntity> stored = new(records.Where(record => record.Internal).Select(record => imported[record.Key]),
                    ReferenceEqualityComparer.Instance);
                LegacySpawnerTemplates.UpgradeImport(imported.Values, stored.Contains);
                records.RemoveAll(record =>
                {
                    if (!imported[record.Key].Deleted)
                        return false;
                    imported.Remove(record.Key);
                    return true;
                });

                EventAction[] actions = EventActionsOn(manifest, map);
                var portals = records.Where(record => !record.Internal && imported[record.Key] is Teleporter { Parent: null })
                    .Select(record => EventSite.At(Destination(record), record.Location));
                AppliedEventAction[] changes = ResolveEventActions(actions, portals, imported.Values, null, out int absent);
                foreach (Teleporter teleporter in imported.Values.OfType<Teleporter>())
                    teleporter.MarkFreezeDryPlacement();

                ValidateAndPlace(records, imported, Destination);
                receipt = new Receipt(name, imported.Values, destinationFacets: useRecordedFacets
                    ? manifest.FacetIndexes!.Select(ReadFacet).ToArray() : new[] { map })
                {
                    EventActions = actions,
                    AppliedActions = changes
                };
                ChangeEventActions(changes, apply: true);
                SetEventSchedules(imported.Values, archived: false);
                ReportEventActions(receipt, absent);
                missingReferences = externalReferences.Count;
                return receipt;
            }
            catch (Exception failure)
            {
                if (receipt != null)
                {
                    try { ChangeEventActions(receipt.AppliedActions, apply: false); }
                    catch (Exception rollback)
                    {
                        throw new AggregateException($"Restore {receipt.RestoreId} was retained for cleanup.", failure, rollback);
                    }
                    receipt.Delete();
                }
                foreach (IEntity entity in imported.Values.Reverse())
                    try
                    {
                        if (!entity.Deleted)
                            entity.Delete();
                    }
                    catch (Exception ex)
                    {
                        EventSink.InvokeLogException(new LogExceptionEventArgs(ex));
                    }

                throw;
            }
        }

        private static void SetEventSchedules(IEnumerable<IEntity> placed, bool archived, IEnumerable<IEntity>? members = null)
        {
            HashSet<Item> triggered = new(ReferenceEqualityComparer.Instance);
            if (!archived)
                foreach (TriggerRelay relay in (members ?? placed).OfType<TriggerRelay>())
                    triggered.UnionWith(relay.Links);

            DateTime now = DateTime.UtcNow;
            foreach (Item item in placed.OfType<Item>())
            {
                // Internal templates and contained objects are not part of the live event.
                if (item.Parent != null || (!archived && item.Map == Map.Internal))
                    continue;

                bool active = !archived && !triggered.Contains(item);
                switch (item)
                {
                    case EventSpawner spawner:
                        spawner.SetFreezeDrySchedule(now, active, archived);
                        break;
                    case EventTeleporter teleporter:
                        teleporter.SetFreezeDrySchedule(now, active);
                        break;
                    case EventSungate gate:
                        gate.SetFreezeDrySchedule(now, active);
                        break;
                    case EventConfirmationSungate confirmationGate:
                        confirmationGate.SetFreezeDrySchedule(now, active);
                        break;
                    case FishController fishing:
                        fishing.Event.SetFreezeDrySchedule(now, active);
                        break;
                }
            }
        }

        private static void ValidateAndPlace(List<ObjectRecord> records, Dictionary<Serial, IEntity> imported, Func<ObjectRecord, Map> destination)
        {
            HashSet<IEntity> members = new(imported.Values, ReferenceEqualityComparer.Instance);
            HashSet<Item> owned = new(ReferenceEqualityComparer.Instance);
            foreach (IEntity entity in imported.Values)
            {
                ValidateMembers(entity, members);
                if (entity is Item item)
                    foreach (Utility.OwnedItemAttachment attachment in Utility.OwnedItemAttachments(item))
                        owned.Add(attachment.Item);
            }

            // Match the world loader's fixup for totals omitted from serialized entity state.
            foreach (IEntity entity in imported.Values)
            {
                if (entity is Item { Parent: null } item)
                    item.UpdateTotals();
                else if (entity is Mobile mobile)
                    mobile.UpdateTotals();
            }

            foreach (ObjectRecord record in records)
            {
                IEntity entity = imported[record.Key];
                if (entity is Item item && item.Parent == null && !owned.Contains(item))
                {
                    if (record.Internal)
                        item.IsIntMapStorage = true;
                    item.MoveToWorld(record.Location, destination(record));
                }
                else if (entity is Mobile mobile)
                {
                    if (!record.Internal || mobile.Player)
                        throw new InvalidDataException("Only Internal-map mobile templates can be restored.");

                    mobile.IsIntMapStorage = true;
                    mobile.MoveToWorld(record.Location, Map.Internal);
                }
            }

            foreach (ObjectRecord record in records)
            {
                IEntity entity = imported[record.Key];
                if (entity.Deleted || entity.Map != destination(record))
                    throw new InvalidDataException($"Could not place {entity.GetType().Name} {record.Key} on its expected map.");

                if (entity is CustomRegionControl { Parent: null } control && !record.Internal)
                    control.Registered = control.CustomRegion.WasRegistered;
            }
        }

        private static void ValidateMembers(IEntity entity, HashSet<IEntity> members)
        {
            foreach (Item child in Utility.DirectlyOwnedItems(entity))
                if (!members.Contains(child))
                    throw new InvalidOperationException($"{entity.GetType().Name} {entity.Serial} contains or owns an unrelated item ({child.Serial}).");
        }

        private static Item OwnerOrSelf(Item item)
        {
            return item switch
            {
                AddonComponent { Addon: Item addon } => addon,
                Plank { Boat: BaseBoat boat } => boat,
                Hold { Boat: BaseBoat boat } => boat,
                TillerMan { Boat: BaseBoat boat } => boat,
                _ => item
            };
        }

        private static Manifest ReadManifest(ZipArchive zip)
        {
            using Stream stream = RequireEntry(zip, ManifestEntry).Open();
            Manifest manifest = JsonSerializer.Deserialize<Manifest>(stream)
                ?? throw new InvalidDataException("Missing package manifest.");
            if (manifest.Version is not (SingleFacetVersion or FacetAwareVersion))
                throw new InvalidDataException($"Unsupported FreezeDry package version {manifest.Version}.");
            if (manifest.Count <= 0 || manifest.Types == null || manifest.Types.Count == 0)
                throw new InvalidDataException("The package has no object or type records.");

            ReadFacet(manifest.SourceMapIndex);
            if (manifest.Version == FacetAwareVersion)
            {
                int[]? facets = manifest.FacetIndexes;
                if (facets == null || facets.Length == 0 || facets.Distinct().Count() != facets.Length ||
                    !facets.Contains(manifest.SourceMapIndex))
                    throw new InvalidDataException("The package has an invalid facet list.");
                foreach (int index in facets)
                    ReadFacet(index);
            }
            else if (manifest.FacetIndexes != null || manifest.Areas != null)
                throw new InvalidDataException("A version 1 package cannot contain facet-aware metadata.");

            if (manifest.Areas is CaptureAreaRecord[] areas)
                foreach (CaptureAreaRecord area in areas)
                    if (area == null || !manifest.FacetIndexes!.Contains(area.ToArea().Facet.MapIndex))
                        throw new InvalidDataException("A capture area names a facet outside the package.");

            if (manifest.LegacyPackageNames is string[] previous && previous.Any(name => !IsPackageName(name)))
                throw new InvalidDataException("The package contains an invalid previous installation name.");

            ValidateEventActions(manifest);
            return manifest;
        }

        private static ZipArchiveEntry RequireEntry(ZipArchive zip, string name)
        {
            return zip.Entries.SingleOrDefault(entry => entry.FullName == name)
                ?? throw new InvalidDataException($"The FreezeDry package lacks {name}.");
        }

        private static ConstructorInfo RequireSavedType(string name)
        {
            if (name is "Server.Commands.FDRegionControl" or "Server.Commands.FDFile+FDRegionControl")
                throw new InvalidDataException("This package contains a retired FDRegionControl. Use the FreezeDry capture upgrade.");

            return RequireSerialConstructor(ScriptCompiler.FindTypeByFullName(name));
        }

        internal static ConstructorInfo RequireSerialConstructor(Type? type)
        {
            if (type != null && !type.IsAbstract && type != typeof(Receipt) && !typeof(PlayerMobile).IsAssignableFrom(type)
                && !typeof(Corpse).IsAssignableFrom(type) && (typeof(Item).IsAssignableFrom(type) || typeof(Mobile).IsAssignableFrom(type))
                && type.GetConstructor(new[] { typeof(Serial) }) is ConstructorInfo constructor)
                return constructor;

            throw new InvalidDataException($"Unsupported FreezeDry object type {type?.FullName ?? "(unknown)"}.");
        }

        private static void CheckFacet(Map map)
        {
            if (map == null || map == Map.Internal)
                throw new InvalidOperationException("Select a world facet for FreezeDry.");
        }

        private static Map ReadFacet(int index)
        {
            if ((uint)index >= Map.Maps.Length || Map.Maps[index] == null || Map.Maps[index] == Map.Internal)
                throw new InvalidDataException($"Unknown FreezeDry world facet {index}.");

            return Map.Maps[index];
        }

        private static string FacetNames(IEnumerable<Map> facets) => string.Join(" and ", facets.Select(facet => facet.Name));

        private static List<ObjectRecord> ReadRecords(ZipArchiveEntry entry, Manifest manifest, ConstructorInfo[] constructors,
            out Dictionary<Serial, byte[]> mobilePayloads)
        {
            mobilePayloads = new();
            int count = manifest.Count;
            int headerBytes = manifest.Version == FacetAwareVersion ? 29 : 25;
            if (count > entry.Length / headerBytes)
                throw new InvalidDataException("The manifest's count exceeds the object stream size.");

            List<ObjectRecord> records = new();
            HashSet<Serial> seen = new();
            byte[] buffer = new byte[8192];
            long remaining = entry.Length;
            using BinaryReader input = new(entry.Open());
            for (int i = 0; i < count; i++)
            {
                ObjectRecord record = ReadRecord(input, manifest.Version);
                remaining -= headerBytes;
                if (record.TypeId < 0 || record.TypeId >= constructors.Length || record.Length <= 0 || record.Length > remaining
                    || !seen.Add(record.Key) || (!record.Key.IsItem && !record.Key.IsMobile))
                    throw new InvalidDataException($"Invalid FreezeDry object record {i + 1}.");

                Type type = constructors[record.TypeId].DeclaringType!;
                if (record.Key.IsItem != typeof(Item).IsAssignableFrom(type) || (!record.Internal && record.Key.IsMobile))
                    throw new InvalidDataException($"Invalid type or placement in object record {i + 1}.");

                if (manifest.Version == FacetAwareVersion && (record.Internal
                    ? record.FacetIndex != Map.Internal.MapIndex
                    : !manifest.FacetIndexes!.Contains(record.FacetIndex)))
                    throw new InvalidDataException($"Invalid facet in object record {i + 1}.");

                records.Add(record);
                remaining -= record.Length;
                if (record.Key.IsMobile)
                    mobilePayloads.Add(record.Key, ReadPayload(input, record.Length));
                else
                    SkipPayload(input, buffer, record.Length);
            }

            if (remaining != 0 || input.BaseStream.ReadByte() != -1)
                throw new InvalidDataException("Unexpected data follows the FreezeDry object records.");

            return records;
        }

        private static byte[] ReadPayload(BinaryReader input, int length)
        {
            byte[] payload = input.ReadBytes(length);
            if (payload.Length != length)
                throw new EndOfStreamException("Incomplete FreezeDry object payload.");
            return payload;
        }

        private static void SkipPayload(BinaryReader input, byte[] buffer, int length)
        {
            while (length > 0)
            {
                int read = input.Read(buffer, 0, Math.Min(length, buffer.Length));
                if (read == 0)
                    throw new EndOfStreamException("Incomplete FreezeDry object payload.");
                length -= read;
            }
        }

        private static ObjectRecord ReadRecord(BinaryReader input, int version)
        {
            Serial key = input.ReadInt32();
            int typeId = input.ReadInt32();
            bool stored = input.ReadBoolean();
            int facet = version == FacetAwareVersion ? input.ReadInt32() : -1;
            return new(key, typeId, stored, facet,
                new Point3D(input.ReadInt32(), input.ReadInt32(), input.ReadInt32()), input.ReadInt32());
        }

        private readonly record struct ObjectRecord(Serial Key, int TypeId, bool Internal, int FacetIndex, Point3D Location, int Length);

        private sealed record CaptureAreaRecord(int FacetIndex, int X, int Y, int Width, int Height,
            DateTime? IgnoreBefore, int GoX, int GoY, int GoZ)
        {
            public FDCapture.Area ToArea() => new(ReadFacet(FacetIndex), new Rectangle2D(X, Y, Width, Height),
                IgnoreBefore, new Point3D(GoX, GoY, GoZ));

            public static CaptureAreaRecord FromArea(FDCapture.Area area) => new(area.Facet.MapIndex,
                area.Bounds.X, area.Bounds.Y, area.Bounds.Width, area.Bounds.Height, area.IgnoreBefore,
                area.GoLocation.X, area.GoLocation.Y, area.GoLocation.Z);
        }

        public readonly record struct LegacyItemIdentity(int Serial, string Type, long CreatedTicks);

        private sealed class Manifest
        {
            public int Version { get; set; }
            public string SourceFacet { get; set; } = string.Empty;
            public int SourceMapIndex { get; set; }
            public int[][] Bounds { get; set; } = Array.Empty<int[]>();
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public int[]? FacetIndexes { get; set; }
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public CaptureAreaRecord[]? Areas { get; set; }
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public string[]? LegacyPackageNames { get; set; }
            public int Count { get; set; }
            public List<string> Types { get; set; } = new();
                [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public LegacyItemIdentity[]? LegacyRoster { get; set; }
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            public EventAction[]? EventActions { get; set; }
        }

        private sealed class Capture
        {
            private readonly HashSet<Serial> m_Seen = new();
            private readonly bool m_IncludeInternalReferences;
            private readonly HashSet<Item>? m_WorldActionTargets;
            private readonly IReadOnlySet<Serial>? m_Roster;
            private readonly Map? m_InstalledFacet;
            private readonly Map? m_SourceFacet;
            public bool IsStaged => !m_IncludeInternalReferences && m_Roster == null;
            public List<IEntity> Objects { get; } = new();

            public Capture(bool includeInternalReferences, HashSet<Item>? worldActionTargets = null,
                IReadOnlySet<Serial>? roster = null, Map? installedFacet = null, Map? sourceFacet = null)
            {
                m_IncludeInternalReferences = includeInternalReferences;
                m_WorldActionTargets = worldActionTargets;
                m_Roster = roster;
                m_InstalledFacet = installedFacet;
                m_SourceFacet = sourceFacet;
            }

            public Map PackageMap(Map map) => m_SourceFacet != null && map == m_InstalledFacet ? m_SourceFacet : map;

            public bool Includes(Serial serial) => m_Roster == null || m_Roster.Contains(serial);

            public void AddArea(Map map, Rectangle2D bounds, DateTime? ignoreBefore)
            {
                IPooledEnumerable items = map.GetItemsInBounds(bounds);
                try
                {
                    foreach (Item item in items)
                    {
                        Item root = OwnerOrSelf(item);
                        if (root.Map == map && root.Parent == null && IsEligible(root)
                            && (ignoreBefore == null || root.Created >= ignoreBefore.Value)
                            && root.BaseCamp is not BaseCamp && root.Spawner is not Spawner)
                            Add(root);
                    }
                }
                finally
                {
                    items.Free();
                }
            }

            public void Add(IEntity entity)
            {
                if (entity.Deleted || !Includes(entity.Serial) || entity is Item item &&
                    m_WorldActionTargets?.Contains(OwnerOrSelf(item.RootParent as Item ?? item)) == true ||
                    !m_Seen.Add(entity.Serial))
                    return;

                Objects.Add(entity);
            }

            public void DiscoverDependencies(IEntity entity)
            {
                // A publish starts with the complete roster. Runtime chest contents and
                // spawn references do not become package members.
                if (m_Roster != null)
                    return;

                foreach (Item child in Utility.DirectlyOwnedItems(entity))
                    Add(child);

                if (entity is Item item)
                    foreach (PropertyInfo property in Utility.ItemReferenceProperties(item))
                        IncludeInternalReference(property.GetValue(item) as Item);
            }

            public void IncludeInternalReference(Item? item)
            {
                if (!m_IncludeInternalReferences || item == null || m_Seen.Contains(item.Serial) ||
                    item.Map != Map.Internal || !IsEligible(item))
                    return;

                if (item.RootParent is Mobile)
                    return;

                Item root = OwnerOrSelf(item.RootParent as Item ?? item);
                if (root.Map == Map.Internal && IsEligible(root))
                    Add(root);
            }

            private static bool IsEligible(Item item)
            {
                return !item.Deleted && item is not (Receipt or FDCapture or FDRegionMarker or Corpse);
            }
        }

        private sealed class PackageWriter : BinaryFileWriter
        {
            private readonly Capture m_Capture;

            public PackageWriter(Stream stream, Capture capture) : base(stream, true)
            {
                m_Capture = capture;
            }

            public override bool PreserveLoadedRegionRegistration => m_Capture.IsStaged;

            public override void Write(Item? value)
            {
                m_Capture.IncludeInternalReference(value);
                base.Write(value);
            }

            public override void Write(Map value) => base.Write(m_Capture.PackageMap(value));

            public override void Write(Serial value) => base.Write(m_Capture.Includes(value) ? value : Serial.MinusOne);

            public override void Write(BaseGuild? value) => base.Write(0);
        }

        private sealed class PackageReader : BinaryFileReader
        {
            private readonly Dictionary<Serial, IEntity> m_Objects;
            private readonly HashSet<Serial> m_ExternalReferences;
            private readonly int m_SourceMapIndex;
            private readonly Map m_Destination;

            public PackageReader(BinaryReader reader, Dictionary<Serial, IEntity> objects, HashSet<Serial> externalReferences,
                int sourceMapIndex, Map destination) : base(reader)
            {
                m_Objects = objects;
                m_ExternalReferences = externalReferences;
                m_SourceMapIndex = sourceMapIndex;
                m_Destination = destination;
            }

            public override bool DeferWorldRegistration => true;

            public override IEntity? ResolveEntity(Serial key)
            {
                if (m_Objects.TryGetValue(key, out IEntity? entity))
                    return entity;

                if (key.IsItem || key.IsMobile)
                    m_ExternalReferences.Add(key);
                return null;
            }

            public override Serial ReadItemSerial() => ReadItem()?.Serial ?? Serial.MinusOne;
            public override Item? ReadItem() => ReadEntity() as Item;
            public override Mobile? ReadMobile() => ReadEntity() as Mobile;

            public Map? SavedEntityMap { get; private set; }

            public override Map ReadEntityMap()
            {
                SavedEntityMap = Map.Maps[ReadByte()];
                return Map.Internal;
            }

            public override Map ReadMap()
            {
                byte index = ReadByte();
                return index == m_SourceMapIndex ? m_Destination : Map.Maps[index];
            }
        }

        private static IEnumerable<Receipt> ActiveRosters() =>
            World.Items.Values.OfType<Receipt>().Where(receipt => !receipt.Deleted);

        internal static IEnumerable<Receipt> ActiveReceipts() =>
            ActiveRosters().Where(receipt => receipt is not MirrorFelucca.MirrorRoster);

        private static IEnumerable<Receipt> RestoreConflicts(string name, string[]? previousNames, Receipt? allowedSource) =>
            ActiveReceipts().Where(receipt => receipt != allowedSource &&
                (receipt.PackageName.Equals(name, StringComparison.OrdinalIgnoreCase) ||
                 (previousNames?.Contains(receipt.PackageName, StringComparer.OrdinalIgnoreCase) ?? false)));

        private static string? GetRestoreConflict(string name, string[]? previousNames = null, Receipt? allowedSource = null)
        {
            Receipt[] active = ActiveReceipts().ToArray();
            return string.Join(" ", RestoreConflicts(name, previousNames, allowedSource)
                .Select(receipt =>
                {
                    string title = EventTitle(receipt.PackageName);
                    bool canUseTitle = !active.Any(other => other.RestoreId.Equals(title, StringComparison.OrdinalIgnoreCase)) &&
                        active.Count(other => EventTitle(other.PackageName).Equals(title, StringComparison.OrdinalIgnoreCase)) == 1;
                    string argument = canUseTitle ? title : receipt.RestoreId;
                    return $"Run [FD {argument} -format to remove the active restore of {title} " +
                        $"{DescribeRestoreFacet(receipt)} before restoring it again.";
                })) is { Length: > 0 } conflict ? conflict : null;
        }

        private static string DescribeRestoreFacet(Receipt receipt)
        {
            if (receipt.DestinationFacets.Count != 0)
                return $"on {FacetNames(receipt.DestinationFacets)}";

            // Older receipts and adopted legacy installs have no recorded destination.
            Map[] facets = receipt.Members.Where(entity => !entity.Deleted)
                .Select(entity => entity.Map).OfType<Map>().Where(map => map != Map.Internal)
                .Distinct().OrderBy(map => map.MapIndex).ToArray();
            return facets.Length == 0 ? "on this shard" : $"on {FacetNames(facets)}";
        }

        private static Receipt[] FindReceipts(string nameOrId, bool matchTitle = false)
        {
            Receipt[] receipts = ActiveReceipts().ToArray();
            Receipt[] ids = receipts.Where(receipt => receipt.RestoreId.Equals(nameOrId, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (ids.Length != 0)
                return ids;
            string name = matchTitle ? MatchEventTitle(nameOrId, receipts.Select(receipt => receipt.PackageName)) : nameOrId;
            return receipts.Where(receipt => receipt.PackageName.Equals(name, StringComparison.OrdinalIgnoreCase)).ToArray();
        }

        internal static bool HasRestore(string nameOrId) => FindReceipts(nameOrId).Length != 0;

        internal static Receipt GetReceipt(string nameOrId, Map? preferredFacet = null) =>
            SelectReceipt(FindReceipts(nameOrId), nameOrId, preferredFacet);

        private static Receipt SelectReceipt(Receipt[] found, string nameOrId, Map? preferredFacet)
        {
            if (found.Length == 1)
                return found[0];

            if (preferredFacet != null)
            {
                var onFacet = found.Where(receipt => receipt.DestinationFacets.Contains(preferredFacet) ||
                    LiveEventFacets(receipt).Contains(preferredFacet)).ToArray();
                if (onFacet.Length == 1)
                    return onFacet[0];
            }

            if (found.Length == 0)
                throw new InvalidOperationException($"No restore receipt found for {nameOrId} on this shard.");

            throw new InvalidOperationException($"Multiple restores of {nameOrId}. Specify a restore ID: {string.Join(", ", found.Select(r => r.RestoreId))}.");
        }

        private static List<IEntity> LiveReceiptMembers(Receipt receipt)
        {
            if (receipt.Deleted || !ReferenceEquals(World.FindItem(receipt.Serial), receipt))
                throw new InvalidOperationException("The restore receipt is no longer in this world.");

            return receipt.Members.Where(entity => !entity.Deleted &&
                ReferenceEquals(World.FindEntity(entity.Serial), entity)).ToList();
        }

        internal static List<IEntity> ValidateFormat(Receipt receipt)
        {
            List<IEntity> live = LiveReceiptMembers(receipt);
            HashSet<IEntity> members = new(live, ReferenceEqualityComparer.Instance);
            foreach (IEntity entity in live)
                if (entity is not Container)
                    ValidateMembers(entity, members);
            return live;
        }

        public static int Format(Receipt receipt)
        {
            List<IEntity> live = ValidateFormat(receipt);
            foreach (IEntity entity in live.AsEnumerable().Reverse())
                if (!entity.Deleted)
                    entity.Delete();

            if (live.Any(entity => !entity.Deleted))
                throw new InvalidOperationException("Some imported objects could not be deleted. The restore receipt was retained.");

            ChangeEventActions(receipt.AppliedActions, apply: false);
            receipt.AppliedActions = Array.Empty<AppliedEventAction>();
            receipt.Delete();
            return live.Count;
        }

        public class Receipt : Item
        {
            private List<IEntity> m_Members = new();

            public string PackageName { get; private set; } = string.Empty;
            public string RestoreId { get; private set; } = string.Empty;
            public string? LegacyRosterId { get; private set; }
            public IReadOnlyList<Map> DestinationFacets { get; private set; } = Array.Empty<Map>();
            public Map? DestinationFacet => DestinationFacets.Count == 1 ? DestinationFacets[0] : null;
            public IReadOnlyList<IEntity> Members => m_Members;
            internal EventAction[] EventActions { get; set; } = Array.Empty<EventAction>();
            internal AppliedEventAction[] AppliedActions { get; set; } = Array.Empty<AppliedEventAction>();
            internal ArchiveEntry[]? ArchiveEntries { get; set; }
            internal List<EventItemEdit> ItemEdits { get; } = new();
            internal bool ItemEditsPending { get; set; }

            internal void AddMembers(IEnumerable<IEntity> members) => m_Members.AddRange(members);

            internal void RemoveMembers(HashSet<IEntity> members) => m_Members.RemoveAll(members.Contains);

            internal Receipt(string packageName, IEnumerable<IEntity> members, string? legacyRosterId = null,
                IReadOnlyList<Map>? destinationFacets = null) : base(1)
            {
                PackageName = packageName;
                RestoreId = Guid.NewGuid().ToString("N");
                LegacyRosterId = legacyRosterId;
                DestinationFacets = destinationFacets ?? Array.Empty<Map>();
                m_Members.AddRange(members);
                Name = $"FreezeDry receipt for {packageName}";
                Movable = false;
                Visible = false;
                IsIntMapStorage = true;
            }

            public Receipt(Serial serial) : base(serial)
            {
            }

            public override void Serialize(GenericWriter writer)
            {
                base.Serialize(writer);
                bool editData = ItemEdits.Count != 0 || ItemEditsPending ||
                    AppliedActions.Any(action => action.Kind == EventActionKind.Move) ||
                    EventActions.Any(action => action.Kind == EventActionKind.Move);
                bool savedRunning = AppliedActions.Any(action =>
                    action.Kind == EventActionKind.Internalize && action.OriginalRunning.HasValue);
                int version = savedRunning ? 8 : ItemEdits.Any(edit => edit.Included) ? 7 : editData ? 6 : ArchiveEntries != null ? 5 :
                    EventActions.Length != 0 || AppliedActions.Length != 0 ? 4 :
                    DestinationFacets.Count > 1 ? 3 : DestinationFacets.Count == 1 ? 2 : LegacyRosterId != null ? 1 : 0;
                writer.Write(version);
                if (version >= 3)
                    writer.Write(DestinationFacets.Count);
                foreach (Map destination in DestinationFacets)
                    writer.Write(destination);
                if (version >= 1)
                    writer.Write(LegacyRosterId);
                writer.Write(PackageName);
                writer.Write(RestoreId);
                writer.Write(m_Members.Count);
                foreach (IEntity entity in m_Members)
                    writer.Write(entity.Deleted ? Serial.MinusOne : entity.Serial);
                if (version >= 4)
                {
                    writer.Write(JsonSerializer.Serialize(EventActions));
                    writer.Write(AppliedActions.Length);
                    foreach (AppliedEventAction change in AppliedActions)
                        change.Write(writer, version);
                }
                if (version >= 6)
                    writer.Write(ArchiveEntries != null);
                if (ArchiveEntries != null)
                    WriteSavedArchive(writer, ArchiveEntries);
                if (version >= 6)
                {
                    writer.Write(ItemEditsPending);
                    writer.Write(ItemEdits.Count);
                    foreach (EventItemEdit edit in ItemEdits)
                        edit.Write(writer, version);
                }
            }

            public override void Deserialize(GenericReader reader)
            {
                base.Deserialize(reader);
                int version = reader.ReadInt();
                if (version is < 0 or > 8)
                    throw new InvalidDataException($"Unknown FreezeDry receipt version {version}.");

                if (version >= 2)
                {
                    int facetCount = version >= 3 ? reader.ReadInt() : 1;
                    if (facetCount < (version >= 4 ? 0 : 1) || facetCount > Map.Maps.Length)
                        throw new InvalidDataException("Invalid FreezeDry receipt facet count.");

                    Map[] facets = new Map[facetCount];
                    for (int i = 0; i < facetCount; i++)
                        facets[i] = reader.ReadMap();
                    DestinationFacets = facets;
                }
                if (version >= 1)
                    LegacyRosterId = reader.ReadString();
                PackageName = reader.ReadString() ?? string.Empty;
                RestoreId = reader.ReadString() ?? string.Empty;
                int count = reader.ReadInt();
                for (int i = 0; i < count; i++)
                    if (reader.ReadEntity() is IEntity entity)
                        m_Members.Add(entity);
                if (version >= 4)
                {
                    EventActions = JsonSerializer.Deserialize<EventAction[]>(reader.ReadString()!) ?? Array.Empty<EventAction>();
                    int actions = reader.ReadInt();
                    var applied = new List<AppliedEventAction>();
                    for (int i = 0; i < actions; i++)
                        if (AppliedEventAction.Read(reader, version) is AppliedEventAction change)
                            applied.Add(change);
                    AppliedActions = applied.ToArray();
                }
                if (version == 5 || version >= 6 && reader.ReadBool())
                    ArchiveEntries = ReadSavedArchive(reader);
                if (version >= 6)
                {
                    ItemEditsPending = reader.ReadBool();
                    int edits = reader.ReadInt();
                    for (int i = 0; i < edits; i++)
                        if (EventItemEdit.Read(reader, version) is EventItemEdit edit)
                            ItemEdits.Add(edit);
                }
            }
        }
    }
}