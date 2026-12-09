/* ChangeLog:
 *  12/9/26, Adam (Console output)
 *      Route console output through Utility.Monitor.
 */

/* CHANGELOG:
 *  12/4/26, Adam (Legacy mount templates)
 *      Audit the unridden backing item with its original mount.
 *  12/2/26, Adam (Spawner definitions)
 *      Recover stored templates with abandoned pet orders and retain sources that record a creature owner.
 *      Keep stored templates that still refer to a former handler.
 *  11/27/26, Adam (Spawner definitions)
 *      Upgrade legacy spawner references after the owning loader has hydrated their source objects.
 *      Hand verified world orphans to Cron and discard private import previews.
 *      Use the shared ownership walk to audit the original template graph.
 */

using Server.Engines;
using Server.Guilds;
using Server.Items;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Slot = Server.Mobiles.Spawner.DefinitionSlot;

namespace Server.Mobiles;

internal static class LegacySpawnerTemplates
{
    private sealed record Binding(Item Owner, Slot Slot, IEntity Source)
    {
        internal bool HasDefinition => Owner is Spawner spawner
            ? spawner.GetDefinition(Slot) != null
            : ((ChestItemSpawner)Owner).GetLootDefinition() != null;

        internal void Install(SpawnObjectDefinition definition)
        {
            if (Owner is Spawner spawner)
                spawner.InstallDefinition(Slot, definition, Source);
            else
                ((ChestItemSpawner)Owner).InstallLootDefinition(definition, ((Container)Source).PeekItems.Count);
        }
    }

    private sealed class Conversion
    {
        internal Conversion(IEntity source, Binding[] bindings, SpawnObjectDefinition? definition)
        {
            Source = source;
            Bindings = bindings;
            Definition = definition;
            Members = Utility.OwnedObjectGraph(source);
            if (source is BaseMount { UnriddenMountItem: MountItem mountItem } && !Members.Contains(mountItem))
                Members.Add(mountItem);
            Keys = Members.Select(member => member.Serial).ToHashSet();
        }

        internal IEntity Source { get; }
        internal Binding[] Bindings { get; }
        internal SpawnObjectDefinition? Definition { get; }
        internal List<IEntity> Members { get; }
        internal HashSet<Serial> Keys { get; }
        internal string? RetainReason { get; set; }
    }

    private static bool IsLegacyStoredRoot(IEntity source) => source switch
    {
        Item { Parent: null } item => item.SpawnerTempItem || item.IsIntMapStorage,
        BaseCreature { SpawnerTempMob: true, IsAnyStabled: false } mobile => mobile is not BaseMount { Rider: not null },
        _ => false
    };

    private static string? RetainWorldTemplate(IEntity source)
    {
        if (!IsLegacyStoredRoot(source))
            return "the source is outside Internal template storage";
        return source is BaseCreature { OwnerGUID: > 0 } or BaseCreature { LastControlMaster: not null }
            ? "it records a creature owner" : null;
    }

    internal static IEnumerable<(IEntity Source, string? RetainReason)> InspectLegacyStorage()
    {
        IEnumerable<IEntity> roots = World.Items.Values.Where(item => item.SpawnerTempItem || item.SpawnerTempRefCount != 0)
            .Cast<IEntity>().Concat(World.Mobiles.Values.Where(mobile => mobile.SpawnerTempMob));
        List<Conversion> candidates = roots.Where(source => !source.Deleted && RegisteredTemplate(source) && IsLegacyStoredRoot(source))
            .Select(source => new Conversion(source, Array.Empty<Binding>(), null)).ToList();
        AuditSources(candidates, RegisteredTemplate, World.Items.Values, World.Mobiles.Values, RetainWorldTemplate);
        return candidates.Select(candidate => (candidate.Source, candidate.RetainReason));
    }

    internal static int UpgradeWorld(IEnumerable<Item> items)
    {
        List<Conversion> conversions = ConvertBindings(items);
        if (conversions.Count == 0)
            return 0;

        AuditSources(conversions, RegisteredTemplate, World.Items.Values, World.Mobiles.Values, RetainWorldTemplate);
        int released = 0;
        foreach (Conversion conversion in conversions)
        {
            if (conversion.RetainReason is string reason)
            {
                Utility.Monitor.WriteLine($"Spawner templates kept {conversion.Source.GetType().Name} {conversion.Source.Serial}. {reason}.");
                continue;
            }

            ReleaseStorage(conversion.Source);
            released++;
        }

        int slots = conversions.Sum(conversion => conversion.Bindings.Length);
        Utility.Monitor.WriteLine($"Spawner templates upgraded {slots} slots and released {released} Internal templates for Cron.");
        return slots;
    }

    internal static void UpgradeImport(IReadOnlyCollection<IEntity> entities, Func<IEntity, bool> wasStored)
    {
        Item[] items = entities.OfType<Item>().ToArray();
        List<Conversion> conversions = ConvertBindings(items);
        if (conversions.Count == 0)
            return;

        HashSet<IEntity> scope = new(entities, ReferenceEqualityComparer.Instance);
        AuditSources(conversions, entity => scope.Contains(entity) && wasStored(entity), items, entities.OfType<Mobile>());
        foreach (Conversion conversion in conversions)
        {
            if (conversion.RetainReason != null)
                continue;

            // The loader owns these staged copies. No receipt or activation should include an orphan.
            conversion.Source.Delete();
            foreach (IEntity member in conversion.Members.AsEnumerable().Reverse())
                if (!member.Deleted)
                    member.Delete();

            if (conversion.Members.Any(member => !member.Deleted))
                throw new InvalidDataException($"Could not discard imported template {conversion.Source.Serial}.");
        }
    }

    private static List<Conversion> ConvertBindings(IEnumerable<Item> items)
    {
        List<Conversion> conversions = new();
        List<Item> owners = items.Where(item => !item.Deleted &&
            (item is Spawner { LegacyTemplates: not null } or Spawner { LegacyMobileDefinition: not 0 } ||
             item is ChestItemSpawner { LegacyLootPack: not null })).ToList();

        foreach (Spawner spawner in owners.OfType<Spawner>())
            if (spawner.LegacyMobileDefinition != 0 && !spawner.HasMobileTemplate &&
                spawner.LegacyTemplates?.ContainsKey(Slot.Mobile) != true)
                throw new InvalidDataException($"Spawner {spawner.Serial} requires the legacy mobile definition {spawner.LegacyMobileDefinition}. Convert its original FreezeDry capture first.");

        // Prepare every definition before applying any. A corrupt source leaves the old save or package usable.
        foreach (var group in owners.SelectMany(FindBindings).GroupBy(binding => binding.Source.Serial))
        {
            Binding[] bindings = group.ToArray();
            IEntity source = bindings[0].Source;
            SpawnObjectDefinition? definition = null;
            if (bindings.FirstOrDefault(binding => !binding.HasDefinition) is Binding pending)
            {
                try
                {
                    bool storedTemplate = source is BaseCreature { IsIntMapStorage: true } &&
                        RegisteredTemplate(source) && IsLegacyStoredRoot(source);
                    definition = SpawnObjectDefinition.CaptureLegacy(source, storedTemplate);
                    using (definition.Create()) { }
                }
                catch (Exception ex)
                {
                    throw new InvalidDataException($"Spawner {pending.Owner.Serial} {pending.Slot} could not upgrade {source.GetType().Name} {source.Serial}: {ex.GetBaseException().Message}", ex);
                }
            }

            conversions.Add(new Conversion(source, bindings, definition));
        }

        foreach (Conversion conversion in conversions)
            if (conversion.Definition is SpawnObjectDefinition definition)
                foreach (Binding binding in conversion.Bindings)
                    if (!binding.HasDefinition)
                        binding.Install(definition);

        foreach (Item owner in owners)
            if (owner is Spawner spawner)
                spawner.FinishLegacyTemplates();
            else
                ((ChestItemSpawner)owner).LegacyLootPack = null;

        return conversions;
    }

    private static IEnumerable<Binding> FindBindings(Item item)
    {
        if (item is Spawner { LegacyTemplates: { } sources } spawner)
        {
            foreach ((Slot slot, IEntity source) in sources)
                if (!source.Deleted)
                    yield return new Binding(spawner, slot, source);
        }
        else if (item is ChestItemSpawner { LegacyLootPack: { Deleted: false } pack } chest)
            yield return new Binding(chest, Slot.Loot, pack);
    }

    private static bool RegisteredTemplate(IEntity entity)
    {
        if (entity.Map != Map.Internal || !ReferenceEquals(World.FindEntity(entity.Serial), entity))
            return false;

        return entity is not Mobile mobile || mobile.Account == null && !mobile.Player;
    }

    internal static void ReleaseStorage(IEntity source)
    {
        if (source is Item item)
        {
            item.IsIntMapStorage = false;
            item.SpawnerTempItem = false;
            item.SpawnerTempRefCount = 0;
            item.IsStaffOwned = false;
            item.SetItemBool(Item.ItemBoolTable.IsLinked, false);
            item.ToDelete = false;
        }
        else if (source is Mobile mobile)
        {
            mobile.IsIntMapStorage = false;
            mobile.SpawnerTempMob = false;
            mobile.SpawnerTempRefCount = 0;
            mobile.IsStaffOwned = false;
            mobile.ToDelete = false;
        }
    }

    private static void AuditSources(List<Conversion> conversions, Func<IEntity, bool> belongsInStorage,
        IEnumerable<Item> items, IEnumerable<Mobile> mobiles, Func<IEntity, string?>? retainRoot = null)
    {
        Dictionary<Serial, Conversion> candidates = new();
        foreach (Conversion conversion in conversions)
        {
            IEntity source = conversion.Source;
            conversion.RetainReason = !belongsInStorage(source) || source is Item { Parent: not null }
                ? "the source is outside Internal template storage"
                : retainRoot?.Invoke(source);
            if (conversion.RetainReason != null)
                continue;

            foreach (IEntity member in conversion.Members)
            {
                if (!belongsInStorage(member))
                    conversion.RetainReason = $"member {member.Serial} is outside Internal template storage";
                if (!candidates.TryAdd(member.Serial, conversion))
                {
                    candidates[member.Serial].RetainReason = $"member {member.Serial} is shared by two template graphs";
                    conversion.RetainReason = candidates[member.Serial].RetainReason;
                }
            }
        }

        if (candidates.Count == 0)
            return;

        // Current serializers emit every remaining live link. Temporary legacy slots are read-only input
        // and are included separately if the caller selected only a subset of spawners.
        using ReferenceWriter writer = new(candidates);
        foreach (Item item in items)
        {
            if (item.Deleted)
                continue;
            writer.Owner = item;
            foreach (Binding pending in FindBindings(item))
                writer.Write(pending.Source.Serial);
            item.Serialize(writer);
        }
        foreach (Mobile mobile in mobiles)
        {
            if (mobile.Deleted)
                continue;
            writer.Owner = mobile;
            mobile.Serialize(writer);
        }
        writer.Owner = null;
        foreach (BaseGuild guild in BaseGuild.List.Values)
            guild.Serialize(writer);
        if (RareFactory.DODInst != null)
            foreach (DODInstance rare in RareFactory.DODInst)
                writer.Write(rare.RareTemplate);
        foreach (var (sheet, info) in MusicLibrary.Repository)
        {
            writer.Write(sheet);
            info.Serialize(writer);
        }
        foreach (var sheet in MusicLibrary.ReviewQueue)
            writer.Write(sheet);
    }

    private sealed class ReferenceWriter(Dictionary<Serial, Conversion> candidates) : BinaryFileWriter(Stream.Null, true)
    {
        internal IEntity? Owner { get; set; }

        public override void Write(Serial value)
        {
            base.Write(value);
            if (candidates.TryGetValue(value, out Conversion? conversion) &&
                (Owner == null || !conversion.Keys.Contains(Owner.Serial)))
                conversion.RetainReason ??= $"{(Owner == null ? "an external registry" : $"{Owner.GetType().Name} {Owner.Serial}")} still references {value}";
        }
    }
}

