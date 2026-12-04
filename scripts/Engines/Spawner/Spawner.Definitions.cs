/* Changelog
 *  11/27/2026, Adam (Spawner definitions)
 *      Store portable mobile, item, and reward definitions on the spawner.
 *      Upgrade legacy templates during load and preserve shared collection box links.
 */

using Server.Items;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Server.Mobiles;

public partial class Spawner
{
    internal enum DefinitionSlot { Mobile, Item, Loot, Carve, Artifact }

    private Dictionary<DefinitionSlot, SpawnObjectDefinition> m_Definitions = new();

    // Item duplication copies this property just like other spawner configuration.
    public string? TemplateDefinitions
    {
        get => m_Definitions.Count == 0 ? null : JsonSerializer.Serialize(m_Definitions.ToDictionary(x => x.Key, x => x.Value.Text));
        private set
        {
            Dictionary<DefinitionSlot, SpawnObjectDefinition> definitions = new();
            if (value != null)
                foreach ((DefinitionSlot slot, string text) in JsonSerializer.Deserialize<Dictionary<DefinitionSlot, string>>(value)
                    ?? throw new InvalidOperationException("Missing spawner definitions."))
                {
                    if (!Enum.IsDefined(slot) || SpawnObjectDefinition.Read(text, slot == DefinitionSlot.Mobile) is not { } definition)
                        throw new InvalidOperationException($"Invalid spawner definition for {slot}.");
                    definitions.Add(slot, definition);
                }
            m_Definitions = definitions;
        }
    }

    private Dictionary<DefinitionSlot, IEntity>? m_LegacyTemplates;
    internal IReadOnlyDictionary<DefinitionSlot, IEntity>? LegacyTemplates => m_LegacyTemplates;
    internal int LegacyMobileDefinition { get; set; }

    internal void ReadLegacyTemplate(DefinitionSlot slot, IEntity? source)
    {
        if (source != null)
            (m_LegacyTemplates ??= new())[slot] = source;
    }

    internal void FinishLegacyTemplates()
    {
        m_LegacyTemplates = null;
        LegacyMobileDefinition = 0;
    }

    public CollectionBox? TemplateCollectionBox { get; private set; }

    internal void ApplyTemplateWorldLinks(IEntity template)
    {
        if (template is CollectionNPC collector)
            collector.Box = TemplateCollectionBox is { Deleted: false } box ? box : null;
    }

    internal SpawnObjectDefinition? GetDefinition(DefinitionSlot slot) => m_Definitions.GetValueOrDefault(slot);

    internal void CaptureDefinition(DefinitionSlot slot, IEntity source)
    {
        if (slot == DefinitionSlot.Mobile ? source is not BaseCreature : source is not Item)
            throw new InvalidOperationException($"Select a {(slot == DefinitionSlot.Mobile ? "creature" : "item")} for {slot}.");

        SpawnObjectDefinition definition = SpawnObjectDefinition.Capture(source);
        using (definition.Create()) { }
        InstallDefinition(slot, definition, source);
    }

    internal void InstallDefinition(DefinitionSlot slot, SpawnObjectDefinition definition, IEntity source)
    {
        if (slot == DefinitionSlot.Mobile)
            TemplateCollectionBox = (source as CollectionNPC)?.Box is { Deleted: false } box ? box : null;
        m_Definitions[slot] = definition;
        InvalidateProperties();
    }

    // Historical patches can still update a template on an older world after it upgrades.
    public bool EditMobileTemplate(Func<BaseCreature, bool> edit)
    {
        using SpawnObjectDefinition.Instance? instance = GetDefinition(DefinitionSlot.Mobile)?.Create();
        if (instance?.Root is not BaseCreature template)
            return false;
        ApplyTemplateWorldLinks(template);
        if (!edit(template))
            return false;
        CaptureDefinition(DefinitionSlot.Mobile, template);
        return true;
    }

    internal bool HasMobileTemplate => GetDefinition(DefinitionSlot.Mobile) != null;
    internal bool HasItemTemplate => GetDefinition(DefinitionSlot.Item) != null;

    internal void ClearDefinition(DefinitionSlot slot)
    {
        m_Definitions.Remove(slot);
        if (slot == DefinitionSlot.Mobile)
            TemplateCollectionBox = null;
        InvalidateProperties();
    }

    internal bool HasLootDefinition => GetDefinition(DefinitionSlot.Loot) != null;
    internal bool HasCarveDefinition => GetDefinition(DefinitionSlot.Carve) != null;
    internal bool HasArtifactDefinition => GetDefinition(DefinitionSlot.Artifact) != null;

    internal Item[] GenerateDefinitionLoot(DefinitionSlot slot)
    {
        using SpawnObjectDefinition.Instance? instance = GetDefinition(slot)?.Create();
        Item? pack = instance?.Root as Item;
        return pack is { Deleted: false } ? BaseCreature.GenerateTemplateLoot(pack) : Array.Empty<Item>();
    }
}
