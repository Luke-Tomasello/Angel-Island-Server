/* Changelog
 *  12/4/2026, Adam (Legacy mount templates)
 *      Omit the original backing item from an unridden mount definition.
 *  12/2/2026, Adam (Spawner definitions)
 *      Omit a template creature's outside waypoint. New spawns use the spawner's route.
 *      Clear a stored legacy template's abandoned pet order on the portable copy.
 *      Leave live mount attachments with the original creature.
 *      Omit the former handler from a recovered legacy template.
 *  12/1/2026, Adam (Spawner definitions)
 *      Recover the composer account identity from older sheets that only saved the owner link.
 *  11/27/2026, Adam (Spawner definitions)
 *      Capture template objects and their owned items as portable definitions.
 *      Share ownership traversal with the legacy template migration.
 *      Preserve composer identity on music sheets in portable templates.
 *      Discover owned items through the shared object ownership walk.
 */

using Server.Commands;
using Server.Diagnostics;
using Server.Guilds;
using Server.Items;
using Server.Misc;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Server.Mobiles;

internal sealed class SpawnObjectDefinition
{
    private const int Version = 1;
    private sealed record ComposerIdentity(int SourceSerial, uint AccountGuid, string CharacterName);
    private sealed record DefinitionRecord(int Key, string Type, byte[] State, ComposerIdentity? Composer = null);
    private sealed record DefinitionData(int Version, DefinitionRecord[] Objects);

    private readonly DefinitionRecord[] m_Objects;

    private SpawnObjectDefinition(string text, DefinitionRecord[] objects)
    {
        Text = text;
        m_Objects = objects;
    }

    internal string Text { get; }
    internal string TypeName => m_Objects[0].Type;

    internal static SpawnObjectDefinition? Read(string? text, bool mobile)
    {
        if (string.IsNullOrEmpty(text))
            return null;

        DefinitionData data = JsonSerializer.Deserialize<DefinitionData>(text)
            ?? throw new InvalidDataException("The spawner definition is empty.");
        if (data.Version != Version || data.Objects is not { Length: > 0 } ||
            data.Objects.Any(record => record == null || string.IsNullOrEmpty(record.Type) || record.State is not { Length: > 0 }) ||
            data.Objects.Select(record => record.Key).Distinct().Count() != data.Objects.Length ||
            data.Objects.Skip(mobile ? 1 : 0).Any(record => !((Serial)record.Key).IsItem) ||
            (mobile && !((Serial)data.Objects[0].Key).IsMobile))
            throw new InvalidDataException("The spawner definition has invalid object records.");

        return new SpawnObjectDefinition(text, data.Objects);
    }

    internal static SpawnObjectDefinition Capture(IEntity root)
    {
        if (root.Deleted || root is Mobile and not BaseCreature ||
            root is BaseCreature { Controlled: true } or BaseCreature { Summoned: true } or Mobile { Player: true })
            throw new InvalidOperationException("Use an uncontrolled creature or an item as the template.");

        return CaptureGraph(root);
    }

    internal static SpawnObjectDefinition CaptureLegacy(IEntity root, bool storedTemplate)
    {
        if (!storedTemplate || root is not BaseCreature
            { Deleted: false, Player: false, Controlled: true, Summoned: false, ControlMaster: null,
              ControlTarget: null, SummonMaster: null } creature || creature.Owners.Count != 0)
            return Capture(root);

        // The old template has a pet order with no creature or player directing it.
        // Normalize the definition on a private copy. The source may still record an owner.
        using Instance instance = CaptureGraph(creature, omitLastControlMaster: true).Create();
        var copy = (BaseCreature)instance.Root;
        copy.Controlled = false;
        copy.ControlOrder = OrderType.None;
        copy.ControlDest = Point3D.Zero;
        copy.OwnerGUID = 0;
        return Capture(copy);
    }

    private static SpawnObjectDefinition CaptureGraph(IEntity root, bool omitLastControlMaster = false)
    {
        List<IEntity> objects = Utility.OwnedObjectGraph(root);
        objects.RemoveAll(entity => IsMountAttachment(root, entity));
        HashSet<Serial> keys = objects.Select(entity => entity.Serial).ToHashSet();
        if (root is CollectionNPC { Box: { Deleted: false } box } && keys.Contains(box.Serial))
            throw new InvalidOperationException("A Collection NPC needs a live collection box outside its own inventory.");
        DefinitionRecord[] records = new DefinitionRecord[objects.Count];
        for (int i = 0; i < objects.Count; i++)
        {
            IEntity entity = objects[i];
            Type type = entity.GetType();
            FreezeDryPackage.RequireSerialConstructor(type);
            using MemoryStream state = new();
            ComposerIdentity? composer = GetComposerIdentity(entity);
            using (DefinitionWriter writer = new(state, keys, root, entity, composer, omitLastControlMaster && entity == root))
            {
                if (entity is Item item)
                    item.Serialize(writer);
                else
                    ((Mobile)entity).Serialize(writer);
                writer.Flush();
            }
            records[i] = new DefinitionRecord(entity.Serial, type.FullName!, state.ToArray(), composer);
        }

        return new SpawnObjectDefinition(JsonSerializer.Serialize(new DefinitionData(Version, records)), records);
    }

    // Spawns keep equipment and recreate rider graphics when the mount is ridden.
    private static bool IsMountAttachment(IEntity owner, IEntity entity) =>
        owner is BaseCreature && entity is MountItem item &&
        (item.Layer == Layer.Mount && item.Parent == owner ||
         owner is BaseMount mount && mount.UnriddenMountItem == item);

    private static ComposerIdentity? GetComposerIdentity(IEntity entity)
    {
        if (entity is not RolledUpSheetMusic { Owner: PlayerMobile { Deleted: false, AcctGUID: > 0 } owner } sheet ||
            (sheet.OwnerGUID != 0 && sheet.OwnerGUID != owner.AcctGUID))
            return null;

        // Older sheets stored the owner link before they stored an account GUID on the item.
        return new ComposerIdentity(owner.Serial, owner.AcctGUID, owner.Name);
    }

    private static void RestoreComposer(IEntity entity, ComposerIdentity composer)
    {
        if (entity is not RolledUpSheetMusic sheet || composer.AccountGuid == 0 ||
            (sheet.OwnerGUID != 0 && sheet.OwnerGUID != composer.AccountGuid))
            throw new InvalidDataException("A spawner definition has an invalid sheet music composer.");

        // A source serial is a lookup hint. An unrelated character on the destination shard may reuse it.
        // Keep the account identity for the music library to reconnect when the composer is unavailable.
        if (World.FindMobile(composer.SourceSerial) is PlayerMobile { Deleted: false } owner &&
            owner.AcctGUID == composer.AccountGuid && owner.Name == composer.CharacterName)
            sheet.Owner = owner;
        sheet.OwnerGUID = composer.AccountGuid;
    }

    internal Instance Create()
    {
        Dictionary<Serial, IEntity> objects = new(m_Objects.Length);
        try
        {
            foreach (DefinitionRecord record in m_Objects)
            {
                Type type = ScriptCompiler.FindTypeByFullName(record.Type);
                Serial key = record.Key;
                if (type == null || (key.IsMobile ? !typeof(BaseCreature).IsAssignableFrom(type) : !typeof(Item).IsAssignableFrom(type)))
                    throw new InvalidDataException($"Unsupported spawner definition type {record.Type}.");
                Serial serial = key.IsMobile ? Serial.NewMobile : Serial.NewItem;
                IEntity entity = (IEntity)FreezeDryPackage.RequireSerialConstructor(type).Invoke(new object[] { serial });
                objects.Add(key, entity);
                if (entity is Item item)
                    World.AddItem(item);
                else
                    World.AddMobile((Mobile)entity);
            }

            foreach (DefinitionRecord record in m_Objects)
            {
                using BinaryReader data = new(new MemoryStream(record.State, writable: false));
                DefinitionReader reader = new(data, objects);
                IEntity entity = objects[record.Key];
                if (entity is Item item)
                    item.Deserialize(reader);
                else
                    ((Mobile)entity).Deserialize(reader);
                if (entity.Deleted || reader.Position != record.State.Length)
                    throw new InvalidDataException($"Could not reconstruct {record.Type} from the spawner definition.");
                if (record.Composer is ComposerIdentity composer)
                    RestoreComposer(entity, composer);
            }

            IEntity root = objects[m_Objects[0].Key];
            if (root is BaseCreature creature)
            {
                creature.SpawnerTempRefCount = 0;
                creature.UpdateTotals();
            }
            else if (root is Item item)
            {
                item.SpawnerTempRefCount = 0;
                item.UpdateTotals();
            }
            return new Instance(root, objects.Values.ToArray());
        }
        catch
        {
            Delete(objects.Values.Reverse());
            throw;
        }
    }

    private static void Delete(IEnumerable<IEntity> entities)
    {
        foreach (IEntity entity in entities)
            try
            {
                if (!entity.Deleted)
                    entity.Delete();
            }
            catch (Exception ex)
            {
                LogHelper.LogException(ex);
            }
    }

    internal sealed class Instance(IEntity root, IEntity[] objects) : IDisposable
    {
        private bool m_Released;
        internal IEntity Root { get; } = root;
        internal IReadOnlyList<IEntity> Objects => objects;
        internal void Release()
        {
            foreach (Item item in objects.OfType<Item>())
                item.RefreshCreationTime();
            m_Released = true;
        }
        public void Dispose()
        {
            if (!m_Released)
            {
                m_Released = true;
                Delete(objects.Reverse());
            }
        }
    }

    private sealed class DefinitionWriter(Stream output, HashSet<Serial> keys, IEntity root, IEntity owner,
        ComposerIdentity? composer, bool omitLastControlMaster)
        : BinaryFileWriter(output, true)
    {
        public override Serial GetSavedParent(Item item, Serial parent) => item == root ? Serial.MinusOne : parent;
        internal override void WriteLastControlMaster(Mobile? value) => Write(omitLastControlMaster ? null : value);

        private Serial Key(IEntity? value)
        {
            if (value == null || value.Deleted || IsMountAttachment(owner, value))
                return Serial.MinusOne;
            if (keys.Contains(value.Serial))
                return value.Serial;
            if (owner is Item item && value == item.Spawner || owner is Mobile mobile && value == mobile.SpawnerHandle)
                return Serial.MinusOne;
            // A new spawn takes its starting waypoint from the spawner.
            if (owner is BaseCreature creature && value == creature.CurrentWayPoint)
                return Serial.MinusOne;
            // The spawner carries this live event link separately from the template graph.
            if (owner is CollectionNPC collector && value == collector.Box)
                return Serial.MinusOne;
            if (composer != null && owner is RolledUpSheetMusic sheet && value == sheet.Owner)
                return Serial.MinusOne;
            throw new InvalidOperationException($"{owner.GetType().Name} {owner.Serial} links to an outside object ({value.Serial}).");
        }

        public override void Write(Item? value) => Write(Key(value));
        public override void Write(Mobile? value) => Write(Key(value));
        public override void Write(BaseGuild? value) => Write(0);
    }

    private sealed class DefinitionReader(BinaryReader input, Dictionary<Serial, IEntity> objects) : BinaryFileReader(input)
    {
        public override bool DeferWorldRegistration => true;

        public override Map ReadEntityMap()
        {
            ReadByte();
            return Map.Internal;
        }

        public override IEntity? ResolveEntity(Serial key)
        {
            if (objects.TryGetValue(key, out IEntity? entity))
                return entity;
            if (key.IsItem || key.IsMobile)
                throw new InvalidDataException($"Unknown object {key} in the spawner definition.");
            return null;
        }
        public override Serial ReadItemSerial() => ReadItem()?.Serial ?? Serial.MinusOne;
        public override Item? ReadItem() => ReadEntity() as Item;
        public override Mobile? ReadMobile() => ReadEntity() as Mobile;
    }
}
