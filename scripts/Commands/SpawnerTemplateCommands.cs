/* Changelog
 *  11/27/2026, Adam (Spawner definitions)
 *      Capture, inspect, and edit spawner definitions in game, including Collection NPC box links.
 *      Share the preview workflow with the legacy staff command names.
 */

using Server.Items;
using Server.Mobiles;
using Server.Targeting;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Server.Commands;

public static class SpawnerTemplateCommands
{
    private static readonly Dictionary<Mobile, Preview> m_Previews = new();

    public static void Initialize()
    {
        CommandSystem.Register("SpawnTemplate", AccessLevel.GameMaster, OnCommand);
        EventSink.Disconnected += e => Close(e.Mobile);
        World.BeforeSave += () =>
        {
            foreach (Mobile owner in m_Previews.Keys.ToArray())
                if (Close(owner))
                    owner.SendMessage("SpawnTemplate: discarded the preview before the world save.");
        };
    }

    private static void OnCommand(CommandEventArgs e)
    {
        string first = e.Length > 0 ? e.GetString(0).ToLowerInvariant() : string.Empty;
        if (e.Length == 1 && first is "apply" or "discard")
        {
            Run(e.Mobile, () => Finish(e.Mobile, first == "apply"));
            return;
        }

        string operation = e.Length >= 2 ? e.GetString(1).ToLowerInvariant() : string.Empty;
        if (!Enum.TryParse(first, true, out Spawner.DefinitionSlot slot) || !Enum.IsDefined(slot) ||
            operation is not ("report" or "capture" or "preview" or "clear") ||
            e.Length > (operation == "capture" ? 4 : 3))
        {
            e.Mobile.SendMessage("Usage: [SpawnTemplate <mobile|item|loot|carve|artifact> <report|capture|preview|clear> [spawner serial] [source serial]");
            e.Mobile.SendMessage("Use [SpawnTemplate apply or [SpawnTemplate discard to close a preview.");
            return;
        }

        if ((operation is "capture" or "clear") && !CanEdit(e.Mobile, slot))
        {
            e.Mobile.SendMessage("A Seer or higher can change a mobile or item template.");
            return;
        }

        void SelectSpawner(object? selected)
        {
            TemplateTarget? target = selected switch
            {
                Spawner { Deleted: false } spawner => ForSpawner(spawner, slot),
                ChestItemSpawner { Deleted: false } chest when slot == Spawner.DefinitionSlot.Loot =>
                    new(chest, chest.GetLootDefinition, chest.CaptureLootDefinition, chest.ClearLootDefinition, null),
                _ => null
            };
            if (target == null)
            {
                e.Mobile.SendMessage("SpawnTemplate: select a live spawner with the requested slot.");
                return;
            }

            void Capture(object? source) => Run(e.Mobile, () =>
            {
                if (target.Item.Deleted || source is not IEntity { Deleted: false } entity)
                    throw new InvalidOperationException("Select a live spawner and template source.");
                target.Capture(entity);
                return $"captured the {slot} definition from {entity.Serial} on spawner {target.Item.Serial}.";
            });

            switch (operation)
            {
                case "capture":
                    if (e.Length == 4)
                        Capture(World.FindEntity(e.GetInt32(3)));
                    else
                    {
                        e.Mobile.SendMessage("Target the object to capture.");
                        e.Mobile.BeginTarget(-1, false, TargetFlags.None, (_, source) => Capture(source));
                    }
                    break;
                case "report":
                    SpawnObjectDefinition? definition = target.Definition();
                    e.Mobile.SendMessage($"SpawnTemplate: spawner {target.Item.Serial} {slot}: " +
                        (definition != null ? $"portable {definition.TypeName}." : "empty."));
                    break;
                case "preview": Run(e.Mobile, () => Open(e.Mobile, target, slot)); break;
                case "clear":
                    target.Clear();
                    e.Mobile.SendMessage($"SpawnTemplate: cleared the portable {slot} definition on {target.Item.Serial}.");
                    break;
            }
        }

        if (e.Length >= 3)
            SelectSpawner(World.FindItem(e.GetInt32(2)));
        else
        {
            e.Mobile.SendMessage("Target the spawner.");
            e.Mobile.BeginTarget(-1, false, TargetFlags.None, (_, target) => SelectSpawner(target));
        }
    }

    private static TemplateTarget ForSpawner(Spawner spawner, Spawner.DefinitionSlot slot) =>
        new(spawner, () => spawner.GetDefinition(slot), source => spawner.CaptureDefinition(slot, source),
            () => spawner.ClearDefinition(slot), spawner.ApplyTemplateWorldLinks);

    internal static Spawner? GetPreviewSpawner(IEntity entity) =>
        m_Previews.Values.FirstOrDefault(preview => preview.Instance.Root == entity)?.Target.Item as Spawner;

    internal static void ToggleSpawnerPreview(Mobile owner, Spawner spawner, Spawner.DefinitionSlot slot)
    {
        if (owner.AccessLevel < AccessLevel.GameMaster)
            return;

        if (m_Previews.TryGetValue(owner, out Preview? preview) && preview.Target.Item == spawner && preview.Slot == slot)
            Run(owner, () => Finish(owner, apply: false));
        else
            Run(owner, () => Open(owner, ForSpawner(spawner, slot), slot));
    }

    private static bool CanEdit(Mobile owner, Spawner.DefinitionSlot slot) =>
        owner.AccessLevel >= (slot is Spawner.DefinitionSlot.Mobile or Spawner.DefinitionSlot.Item
            ? AccessLevel.Seer : AccessLevel.GameMaster);

    private static void Run(Mobile owner, Func<string> action)
    {
        try { owner.SendMessage($"SpawnTemplate: {action()}"); }
        catch (Exception ex) { owner.SendMessage($"SpawnTemplate: {ex.GetBaseException().Message}"); }
    }

    private static string Open(Mobile owner, TemplateTarget target, Spawner.DefinitionSlot slot)
    {
        if (m_Previews.ContainsKey(owner))
            throw new InvalidOperationException("Apply or discard your existing preview first.");
        SpawnObjectDefinition definition = target.Definition()
            ?? throw new InvalidOperationException($"Spawner {target.Item.Serial} has no {slot} template.");
        SpawnObjectDefinition.Instance instance = definition.Create();
        try
        {
            target.ApplyLinks?.Invoke(instance.Root);
            if (instance.Root is Mobile mobile)
                mobile.MoveToWorld(owner.Location, owner.Map);
            else
                ((Item)instance.Root).MoveToWorld(owner.Location, owner.Map);

            Timer expiry = Timer.DelayCall(TimeSpan.FromMinutes(10), () =>
            {
                if (Close(owner) && owner.NetState != null)
                    owner.SendMessage("SpawnTemplate: discarded the expired preview.");
            });
            m_Previews.Add(owner, new Preview(target, slot, definition, instance, expiry));
            return $"opened {instance.Root.Serial} for {target.Item.Serial}. Use [SpawnTemplate apply or [SpawnTemplate discard.";
        }
        catch
        {
            instance.Dispose();
            throw;
        }
    }

    private static string Finish(Mobile owner, bool apply)
    {
        if (!m_Previews.TryGetValue(owner, out Preview? preview))
            throw new InvalidOperationException("You have no template preview.");
        if (apply)
        {
            if (!CanEdit(owner, preview.Slot))
                throw new InvalidOperationException("A Seer or higher can change a mobile or item template.");
            if (preview.Target.Item.Deleted || preview.Target.Definition() != preview.Definition)
                throw new InvalidOperationException("The spawner changed. Discard this preview and open a new one.");
            preview.Target.Capture(preview.Instance.Root);
        }
        Close(owner);
        return apply ? $"saved the {preview.Slot} definition on {preview.Target.Item.Serial}." : "discarded the preview.";
    }

    private static bool Close(Mobile owner)
    {
        if (!m_Previews.Remove(owner, out Preview? preview))
            return false;

        preview.Expiry.Stop();
        // Items brought in for an edit still belong to their author. Return them before deleting the draft.
        HashSet<IEntity> draft = new(preview.Instance.Objects, ReferenceEqualityComparer.Instance);
        foreach (IEntity entity in draft)
        {
            IEnumerable<Item> children = entity is Mobile mobile ? mobile.Items : ((Item)entity).PeekItems;
            foreach (Item item in children.Where(item => !draft.Contains(item)).ToArray())
                if (!item.Deleted)
                    owner.AddToBackpack(item);
        }
        preview.Instance.Dispose();
        return true;
    }

    private sealed record TemplateTarget(Item Item, Func<SpawnObjectDefinition?> Definition,
        Action<IEntity> Capture, Action Clear, Action<IEntity>? ApplyLinks);

    private sealed record Preview(TemplateTarget Target, Spawner.DefinitionSlot Slot, SpawnObjectDefinition Definition,
        SpawnObjectDefinition.Instance Instance, Timer Expiry);
}
