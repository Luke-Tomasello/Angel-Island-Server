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

/* Server\DupeUtility.cs
   * ChangeLog:
   *  12/9/2026, Adam (Console output)
 *      Route console output through Utility.Monitor.
   *  11/29/2026, Adam (Door duplication)
   *      Let doors supply their copies and map constructor-created attachments for deep relinking.
   *  11/28/2026, Adam (Faithful item duplication)
   *      Require a new copy of the source type and discard wrong-type copies.
   *      Copy the state of attachments supplied by a constructor using the shared ownership walk.
   *  11/24/2026, Adam
   *      Honor inherited Dupe overrides when copying concrete items.
   *      Shared flatten policy: FlattenComponentToStatic(component) and FlattenAddonToStatics(addon,
   *      origin, map). The addon-component -> Static flatten now lives in one place, used by ShallowDupe's
   *      AddonToStatic path, MirrorFelucca's world mirror, and [dupe static, instead of three near-identical copies.
   *  11/24/2026, Adam
   *      Shared reference-walk consolidation (relink/validate):
   *      - Relink now discovers item-reference properties via the single authoritative
   *        Utility.ItemReferenceProperties walk (Item/IEntity, indexers skipped, CopyableAttribute
   *        honored), shared with MirrorFelucca so the two can no longer drift.
   *      - Added map-aware ValidateDupe: a copy still pointing at the source item is a FAILED relink
   *        when that target was duplicated (in the itemMap), and only a legitimate shared reference
   *        when it was not -- the distinction the old MirrorFelucca validator missed.
   *      - Added ValidateDeepDupes (off by default) so DeepDupeTests can self-check a duped graph
   *        without changing normal dupe behavior.
   *  11/23/2026, Adam
   *      Deep dupe hardening (DeepDupe), correctness + reliability:
   *      - Single copy policy: every shallow-copy path now CopyProperties after construction,
   *        so stackables keep their amount (a Dupe(1) override was leaving them at 1).
   *      - Single ownership rule: clear any contents a Dupe override / AutoFills container
   *        generated into the shallow copy before rebuilding the source's contents, so content
   *        is never duplicated on top of generated content (no doubled gold/loot/reagents).
   *      - Transactional: a failure anywhere rolls back every item the dupe created (no orphaned
   *        world items) and is logged to Logs\DupeUtility.log, instead of silently returning null.
   *      - Relink walks the source->copy pairs directly (no World.FindItem round-trip) and logs
   *        property failures instead of swallowing them.
   *  5/11/2026, Adam
   *      Initial creation.
   *      Centralized item duplication infrastructure.
   *      Added shallow and deep recursive item duplication support.
   *      Added AddonToStatic flattening policy support.
   *      Added recursive containment reconstruction.
   *      Added logical item relinking infrastructure.
   *      Added XML-based portable item graph export/import.
   *      Added clipboard/file transfer support.
   *      Added type-specific XML extension hooks:
   *          Item.WriteDupeXml()
   *          Item.ReadDupeXml()
   */

using Server.Items;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Xml;
using TextCopy;

namespace Server
{
    public static class DupeUtility
    {
        [Flags]
        public enum DupeFlags
        {
            None = 0x00,

            // Flatten addon components into simple statics.
            // Useful for world mirroring and structural duplication where
            // full addon reconstruction is not desired.
            AddonToStatic = 0x01,

            // Recursively duplicate container contents (a deep dupe).
            Deep = 0x02,
        }

        // Optional post-dupe self-check, OFF by default so normal dupes are byte-for-byte unchanged.
        // Tests (DeepDupeTests) flip this on to assert, via the shared ValidateDupe, that every item
        // reference in a deep-duped graph relinked to its copy (or was a legitimate out-of-graph share).
        public static bool ValidateDeepDupes = false;

        public static Item? Dupe(Item source, DupeFlags flags = DupeFlags.AddonToStatic)
        {
            if (flags.HasFlag(DupeFlags.Deep))
                return DeepDupe(source, flags);

            return ShallowDupe(source, flags);
        }

        // A deep dupe is transactional: it builds the whole cloned graph, and if anything goes
        // wrong it deletes every item it created and returns null, so a failed dupe can never leave
        // orphaned items registered in the world.
        private static Item? DeepDupe(Item source, DupeFlags flags)
        {
            if (source == null || source.Deleted)
                return null;

            List<Item> created = new List<Item>();                              // everything made, for rollback
            Dictionary<Serial, Item> itemMap = new Dictionary<Serial, Item>();  // source serial -> its copy
            List<(Item Source, Item Copy)> pairs = new List<(Item, Item)>();    // walked, in creation order

            try
            {
                // Phase 1: build the containment tree and record the source -> copy mapping.
                Item? root = DeepDupeWorker(source, flags, itemMap, pairs, created);

                if (root == null)
                    throw new ApplicationException("the root shallow dupe returned null");

                // Phase 2: repair logical item-to-item references now that the whole graph exists.
                RelinkItemReferences(pairs, itemMap);

                // Optional self-check (tests only; no-op in normal use).
                if (ValidateDeepDupes)
                    foreach ((Item src, Item copy) in pairs)
                        if (!ValidateDupe(src, copy, itemMap, msg => Log("validate: {0}", msg)))
                            Log("deep dupe validation flagged 0x{0:X} ({1})", src.Serial.Value, src.GetType().Name);

                return root;
            }
            catch (Exception ex)
            {
                Log("deep dupe of {0} (0x{1:X}) failed after {2} created item(s); rolling back. {3}",
                    source.GetType().Name, source.Serial.Value, created.Count, ex);

                Rollback(created);
                return null;
            }
        }

        // Delete, newest first, everything a failed deep dupe created. Deleting a container also
        // deletes its contents, so the Deleted guard keeps the double deletes harmless.
        private static void Rollback(List<Item> created)
        {
            for (int i = created.Count - 1; i >= 0; i--)
            {
                try
                {
                    if (!created[i].Deleted)
                        created[i].Delete();
                }
                catch (Exception ex)
                {
                    Log("rollback: deleting 0x{0:X} threw. {1}", created[i].Serial.Value, ex);
                }
            }
        }

        private static Item? DeepDupeWorker(Item source, DupeFlags flags, Dictionary<Serial, Item> itemMap, List<(Item Source, Item Copy)> pairs, List<Item> created)
        {
            if (source == null || source.Deleted)
                return null;

            if (itemMap.TryGetValue(source.Serial, out Item? existing))
                return existing;

            // Shallow-copy this node first.
            Item? copy = ShallowDupe(source, flags);

            if (copy == null)
                return null;

            created.Add(copy);
            RegisterCopy(source, copy, itemMap, pairs);

            // Preserve relative/internal item position.
            copy.Location = source.Location;

            // Recursive containment duplication. Deep dupe owns containment explicitly and
            // reproduces the SOURCE's contents exactly.
            if (source is Container srcContainer && copy is Container dstContainer)
            {
                // A Dupe override or an AutoFills container may have generated its own contents into
                // the shallow copy. Clear them before rebuilding the source's contents, so content is
                // never duplicated on top of generated content (which would double gold/loot/reagents).
                if (dstContainer.Items.Count > 0)
                {
                    foreach (Item generated in new List<Item>(dstContainer.Items))
                    {
                        try { generated.Delete(); }
                        catch (Exception ex) { Log("clearing generated content 0x{0:X} threw. {1}", generated.Serial.Value, ex); }
                    }
                }

                foreach (Item child in new List<Item>(srcContainer.Items))
                {
                    if (child == null || child.Deleted)
                        continue;

                    Item? childCopy = DeepDupeWorker(child, flags, itemMap, pairs, created);

                    // A deep dupe is all-or-nothing: a child we cannot duplicate fails the whole dupe
                    // (and rolls back) rather than returning a clone that is quietly missing items.
                    if (childCopy == null)
                        throw new ApplicationException(string.Format(
                            "could not duplicate child 0x{0:X} ({1}) of 0x{2:X}",
                            child.Serial.Value, child.GetType().Name, source.Serial.Value));

                    // Some Dupe overrides auto-place the copy into the source's own container;
                    // deep dupe owns containment, so detach before inserting into the clone.
                    if (childCopy.Parent is Container parent)
                        parent.RemoveItem(childCopy);

                    dstContainer.AddItem(childCopy);
                    childCopy.Location = child.Location;
                }
            }

            return copy;
        }

        private static void RegisterCopy(Item source, Item copy, Dictionary<Serial, Item> itemMap,
            List<(Item Source, Item Copy)> pairs)
        {
            if (itemMap.TryGetValue(source.Serial, out Item? existing))
            {
                if (existing != copy)
                    throw new InvalidOperationException($"Multiple copies for owned item {source.Serial}.");
                return;
            }

            itemMap.Add(source.Serial, copy);
            pairs.Add((source, copy));

            if (source.GetType() != copy.GetType())
                return;

            foreach (Utility.OwnedItemAttachment attachment in Utility.OwnedItemAttachments(source))
                if (attachment.FindOn(copy) is Item { Deleted: false } part &&
                    part != attachment.Item && part.GetType() == attachment.Item.GetType())
                    RegisterCopy(attachment.Item, part, itemMap, pairs);
        }

        private static Item? ShallowDupe(Item source, DupeFlags flags)
        {
            if (source == null || source.Deleted)
                return null;

            Item? copy = null;
            try
            {
                if (source is AddonComponent ac && flags.HasFlag(DupeFlags.AddonToStatic))
                    return FlattenComponentToStatic(ac);

                bool hasOverride = HasDupeOverride(source);
                copy = ConstructCopy(source, hasOverride);

                if (copy == null)
                    return null;

                if (ReferenceEquals(copy, source) || copy.Deleted || copy.GetType() != source.GetType())
                    throw new InvalidOperationException($"Expected a new live {source.GetType().FullName}, got {copy.GetType().FullName}.");

                // Single copy policy: every path copies the source's properties after construction.
                // A Dupe(int) override seeds only the amount/subtype, so without this a stackable keeps
                // the constructed amount of 1 instead of the source's amount. This mirrors
                // Utility.InformedDupe (Dupe then CopyProperties); CopyProperties owns any property-order
                // quirks (e.g. a stackable's Amount setter also swapping its ItemID/Weight).
                Utility.CopyProperties(source, copy);

                if (!hasOverride)
                    foreach (Utility.OwnedItemAttachment attachment in Utility.OwnedItemAttachments(source))
                    {
                        if (attachment.FindOn(copy) is not Item { Deleted: false } copiedPart ||
                            copiedPart == attachment.Item || copiedPart.GetType() != attachment.Item.GetType())
                            throw new InvalidOperationException($"The copy needs its own {attachment.Name} attachment.");

                        Utility.CopyProperties(attachment.Item, copiedPart);
                    }

                return copy;
            }
            catch (Exception ex)
            {
                if (copy != null && !ReferenceEquals(copy, source))
                    Rollback(new List<Item> { copy });

                Log("shallow dupe of {0} (0x{1:X}) threw. {2}", source.GetType().Name, source.Serial.Value, ex);
                return null;
            }
        }

        // Flatten a single addon component to a standalone Static that mirrors its art and properties. The
        // shared flatten policy: a component is not reconstructed, it becomes static world geometry. Callers:
        // ShallowDupe's AddonToStatic path, MirrorFelucca's world mirror, and [dupe static.
        public static Static FlattenComponentToStatic(AddonComponent component) => FlattenPartToStatic(component);

        private static Static FlattenPartToStatic(Item item)
        {
            Static copy = new Static(item.ItemID);
            Utility.CopyProperties(item, copy);
            return copy;
        }

        // Flatten a whole addon to deco statics: one Static per component, laid out at 'origin' using each
        // component's Offset (the addon's own relative geometry). Returns the statics created.
        public static List<Item> FlattenAddonToStatics(BaseAddon addon, Point3D origin, Map map)
        {
            List<Item> made = new();
            if (addon != null)
                foreach ((Item item, Point3D offset) in addon.DecorationComponents())
                {
                    Static copy = FlattenPartToStatic(item);
                    copy.MoveToWorld(origin + offset, map);
                    made.Add(copy);
                }
            return made;
        }

        // Use the item's override or a constructor that creates the concrete type.
        // ShallowDupe copies the common properties after construction.
        private static Item? ConstructCopy(Item source, bool hasOverride)
        {
            if (hasOverride)
                return source.Dupe(1);

            switch (source)
            {
                case LocalizedStatic s when s.GetType() == typeof(LocalizedStatic):
                    return new LocalizedStatic(s.ItemID, s.LabelNumber);

                case Static s when s.GetType() == typeof(Static):
                    return new Static(s.ItemID);

                case LocalizedSign s when s.GetType() == typeof(LocalizedSign):
                    return new LocalizedSign(s.ItemID, s.LabelNumber);

                case Sign s when s.GetType() == typeof(Sign):
                    return new Sign(s.ItemID);

                case Item item when item.GetType().GetConstructor(Type.EmptyTypes) != null:
                    return (Item)Activator.CreateInstance(item.GetType());

                default:
                    throw new InvalidOperationException("The item needs a Dupe override or a supported constructor.");
            }
        }

        private static bool HasDupeOverride(Item item)
        {
            MethodInfo? method = item.GetType().GetMethod(nameof(Item.Dupe), new[] { typeof(int) });
            return method != null && method.DeclaringType != typeof(Item) &&
                method.GetBaseDefinition().DeclaringType == typeof(Item);
        }

        private static bool HasParameterlessConstructor(Type type)
        {
            return type.GetConstructor(
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                null,
                Type.EmptyTypes,
                null) != null;
        }

        // Phase 2 of a deep dupe: for every (source, copy) pair, repoint the copy's item-valued
        // properties from a source item to its corresponding copy. A reference that points outside
        // the duplicated graph is left alone on purpose (the clone shares that external item).
        private static int RelinkItemReferences(List<(Item Source, Item Copy)> pairs, Dictionary<Serial, Item> itemMap)
        {
            int count = 0;

            foreach ((Item source, Item dest) in pairs)
            {
                if (source == null || source.Deleted || dest == null || dest.Deleted)
                    continue;

                count += RelinkItemReferences(source, dest, itemMap);
            }

            return count;
        }
        private static int RelinkItemReferences(Item source, Item dest, Dictionary<Serial, Item> itemMap)
        {
            int count = 0;

            // Discovery of which properties hold an item reference (indexers, CopyableAttribute and
            // Item/IEntity typing) is the shared, authoritative Utility.ItemReferenceProperties walk.
            foreach (PropertyInfo prop in Utility.ItemReferenceProperties(source))
            {
                try
                {
                    object? sourceValue = prop.GetValue(source, null);

                    Item? oldTarget = sourceValue as Item ?? (sourceValue as IEntity) as Item;

                    if (oldTarget == null || oldTarget.Deleted)
                        continue;

                    // Only repoint references that fall inside the duplicated graph.
                    if (!itemMap.TryGetValue(oldTarget.Serial, out Item? newTarget) || newTarget == null || newTarget.Deleted)
                        continue;

                    if (!prop.PropertyType.IsAssignableFrom(newTarget.GetType()))
                        continue;

                    prop.SetValue(dest, newTarget, null);
                    count++;
                }
                catch (Exception ex)
                {
                    Log("relink {0}.{1} on 0x{2:X} threw. {3}", source.GetType().Name, prop.Name, dest.Serial.Value, ex);
                }
            }

            return count;
        }

        // Post-dupe validation (map-aware). Every item reference the SOURCE holds is checked on the COPY:
        //  - If the referenced item was itself duplicated (present in itemMap), the copy MUST point at the
        //    duplicate. A copy still pointing at the ORIGINAL there is a FAILED relink -- not an
        //    intentional share. (This is the blind spot in the original MirrorFelucca.ValidateDupe, which
        //    accepted any preserved source reference without consulting the map.)
        //  - If the referenced item was NOT duplicated (outside this dupe's universe), the shared original
        //    reference is the correct, expected result.
        // Diagnostic only: it reports via 'log' and returns a verdict; it never mutates the graph.
        public static bool ValidateDupe(Item source, Item dest, IDictionary<Serial, Item> itemMap, Action<string> log = null)
        {
            if (source == null || dest == null)
            {
                log?.Invoke(string.Format("ValidateDupe: source={0} dest={1}",
                    source == null ? "null" : source.ToString(), dest == null ? "null" : dest.ToString()));
                return false;
            }

            // Intentional type changes (e.g. AddonComponent -> Static) carry no comparable properties.
            if (source.GetType() != dest.GetType())
                return true;

            bool valid = true;

            foreach (PropertyInfo prop in Utility.ItemReferenceProperties(source))
            {
                try
                {
                    Item? st = prop.GetValue(source, null) as Item;

                    if (st == null)
                        continue;

                    Item? dt = prop.GetValue(dest, null) as Item;

                    Item? copy = null;
                    bool inMap = itemMap != null
                        && itemMap.TryGetValue(st.Serial, out copy)
                        && copy != null && !copy.Deleted;

                    if (inMap)
                    {
                        // the referenced item was duplicated; the copy must point at that duplicate
                        if (!ReferenceEquals(dt, copy))
                        {
                            log?.Invoke(string.Format("ValidateDupe: {0}.{1} not relinked to copy (source ref={2}, expected={3}, got={4})",
                                source, prop.Name, st, copy, dt == null ? "null" : dt.ToString()));
                            valid = false;
                        }
                    }
                    else
                    {
                        // referenced item is outside this dupe's universe: the shared original is correct
                        if (dt == null)
                        {
                            log?.Invoke(string.Format("ValidateDupe: {0}.{1} dest reference is null (source ref={2})", source, prop.Name, st));
                            valid = false;
                        }
                        else if (!ReferenceEquals(dt, st))
                        {
                            log?.Invoke(string.Format("ValidateDupe: {0}.{1} unexpectedly relinked (shared source ref={2}, got={3})", source, prop.Name, st, dt));
                            valid = false;
                        }
                    }
                }
                catch (Exception ex)
                {
                    log?.Invoke(string.Format("ValidateDupe: exception reading {0}.{1}: {2}", source, prop.Name, ex.Message));
                    valid = false;
                }
            }

            return valid;
        }

        // Dupe diagnostics: console plus Logs\DupeUtility.log. A deep dupe should be silent in
        // normal use; a line here means a dupe failed or rolled back, and that must not be lost.
        private static void Log(string format, params object[] args)
        {
            string msg = "[DupeUtility] " + string.Format(format, args);

            try { Utility.Monitor.WriteLine(msg); } catch { }

            try
            {
                string dir = Path.Combine(Core.ExeDirectory, "Logs");
                Directory.CreateDirectory(dir);
                File.AppendAllText(
                    Path.Combine(dir, "DupeUtility.log"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + msg + Environment.NewLine);
            }
            catch { }
        }
        #region XML
        public static bool DupeToClipboard(Item source, DupeFlags flags = DupeFlags.Deep)
        {
            string? xml = DupeToXml(source, flags);

            if (string.IsNullOrWhiteSpace(xml))
                return false;

            new Clipboard().SetText(xml);
            return true;
        }
        public static string? DupeToXml(Item source, DupeFlags flags = DupeFlags.Deep)
        {
            if (source == null || source.Deleted)
                return null;

            try
            {
                using (StringWriter sw = new StringWriter())
                using (XmlTextWriter xml = new XmlTextWriter(sw))
                {
                    xml.Formatting = Formatting.Indented;
                    xml.Indentation = 2;

                    xml.WriteStartDocument();

                    xml.WriteStartElement("DupeData");

                    xml.WriteAttributeString("Version", "1");
                    xml.WriteAttributeString("Flags", flags.ToString());

                    Dictionary<Serial, int> itemMap = new Dictionary<Serial, int>();

                    int nextId = 1;

                    WriteItemXml(
                        xml,
                        source,
                        flags,
                        itemMap,
                        ref nextId);

                    xml.WriteEndElement(); // </DupeData>

                    xml.WriteEndDocument();

                    xml.Flush();

                    return sw.ToString();
                }
            }
            catch
            {
                return null;
            }
        }
        public static Item? DupeFromXml(string xmlText)
        {
            if (string.IsNullOrWhiteSpace(xmlText))
                return null;

            try
            {
                XmlDocument doc = new XmlDocument();
                doc.LoadXml(xmlText);

                XmlElement? root = doc["DupeData"];

                if (root == null)
                    return null;

                XmlElement? itemNode = root["Item"];

                if (itemNode == null)
                    return null;

                Dictionary<int, Item> itemMap = new Dictionary<int, Item>();

                Item? item = ReadItemXml(itemNode, itemMap);

                // Later:
                // Relink XML-exported logical references here.

                return item;
            }
            catch
            {
                return null;
            }
        }
        private static Item? ConstructItemForXml(Type type)
        {
            try
            {
                if (HasParameterlessConstructor(type))
                    return (Item)Activator.CreateInstance(type);
            }
            catch
            {
            }

            return null;
        }
        private static void ApplyItemXmlProperties(Item item, XmlElement? propsNode)
        {
            if (item == null || propsNode == null)
                return;

            foreach (XmlElement propNode in propsNode.GetElementsByTagName("Property"))
            {
                string name = propNode.GetAttribute("Name");
                string typeName = propNode.GetAttribute("Type");
                string valueStr = propNode.GetAttribute("Value");

                if (string.IsNullOrWhiteSpace(name))
                    continue;

                PropertyInfo? pi = FindProperty(item.GetType(), name);

                if (pi == null || !pi.CanWrite)
                    continue;

                try
                {
                    object value = ConvertXmlValue(
                        valueStr,
                        pi.PropertyType,
                        typeName);

                    if (value != null)
                        pi.SetValue(item, value, null);
                }
                catch
                {
                    // Intentionally tolerate malformed or unsupported properties.
                }
            }
        }
        private static object? ConvertXmlValue(string valueStr, Type targetType, string xmlTypeName)
        {
            try
            {
                if (targetType == typeof(string))
                    return valueStr;

                if (targetType.IsEnum)
                    return Enum.Parse(targetType, valueStr);

                if (targetType == typeof(bool))
                    return Utility.ToBoolean(valueStr);

                if (targetType == typeof(byte))
                    return Convert.ToByte(valueStr);

                if (targetType == typeof(sbyte))
                    return Convert.ToSByte(valueStr);

                if (targetType == typeof(short))
                    return Convert.ToInt16(valueStr);

                if (targetType == typeof(ushort))
                    return Convert.ToUInt16(valueStr);

                if (targetType == typeof(int))
                    return Convert.ToInt32(valueStr);

                if (targetType == typeof(uint))
                    return Convert.ToUInt32(valueStr);

                if (targetType == typeof(long))
                    return Convert.ToInt64(valueStr);

                if (targetType == typeof(ulong))
                    return Convert.ToUInt64(valueStr);

                if (targetType == typeof(float))
                    return Convert.ToSingle(valueStr);

                if (targetType == typeof(double))
                    return Convert.ToDouble(valueStr);

                if (targetType == typeof(decimal))
                    return Convert.ToDecimal(valueStr);

                if (targetType == typeof(DateTime))
                    return Convert.ToDateTime(valueStr);

                if (targetType == typeof(TimeSpan))
                    return TimeSpan.Parse(valueStr);

                if (targetType == typeof(Point3D))
                {
                    string[] parts = valueStr.Split(',');

                    if (parts.Length == 3)
                    {
                        return new Point3D(
                            Utility.ToInt32(parts[0]),
                            Utility.ToInt32(parts[1]),
                            Utility.ToInt32(parts[2]));
                    }
                }

                if (targetType == typeof(Point2D))
                {
                    string[] parts = valueStr.Split(',');

                    if (parts.Length == 2)
                    {
                        return new Point2D(
                            Utility.ToInt32(parts[0]),
                            Utility.ToInt32(parts[1]));
                    }
                }

                if (targetType == typeof(Color))
                    return Color.FromArgb(Convert.ToInt32(valueStr));

                // Fallback conversion path.
                return Convert.ChangeType(valueStr, targetType);
            }
            catch
            {
                return null;
            }
        }
        private static PropertyInfo? FindProperty(Type type, string name)
        {
            return type.GetProperty(
                name,
                BindingFlags.Public |
                BindingFlags.Instance);
        }
        public static Item? DupeFromClipboard()
        {
            string? xml = new Clipboard().GetText();

            if (string.IsNullOrWhiteSpace(xml))
                return null;

            return DupeFromXml(xml);
        }
        private static Item? ReadItemXml(XmlElement node, Dictionary<int, Item> itemMap)
        {
            if (node == null)
                return null;

            int id = Utility.ToInt32(node.GetAttribute("ID"));
            string typeName = node.GetAttribute("Type");

            if (id <= 0 || string.IsNullOrWhiteSpace(typeName))
                return null;

            Type? type = ScriptCompiler.FindTypeByFullName(typeName);

            if (type == null)
                type = Type.GetType(typeName);

            if (type == null || !typeof(Item).IsAssignableFrom(type))
                return null;

            Item? item = ConstructItemForXml(type);

            if (item == null)
                return null;

            itemMap[id] = item;

            item.Location = new Point3D(
                Utility.ToInt32(node.GetAttribute("X")),
                Utility.ToInt32(node.GetAttribute("Y")),
                Utility.ToInt32(node.GetAttribute("Z")));

            ApplyItemXmlProperties(item, node["Properties"]);

            // Type-specific dupe XML.
            // Complex items can restore private/internal state here.
            try
            {
                item.ReadDupeXml(node["Custom"]);
            }
            catch
            {
                // Intentionally tolerate custom import failures.
            }

            XmlElement? contents = node["Contents"];

            if (contents != null && item is Container container)
            {
                foreach (XmlElement childNode in contents.GetElementsByTagName("Item"))
                {
                    // Only direct child Item nodes.
                    if (childNode.ParentNode != contents)
                        continue;

                    Item? child = ReadItemXml(childNode, itemMap);

                    if (child == null)
                        continue;

                    container.AddItem(child);

                    child.Location = new Point3D(
                        Utility.ToInt32(childNode.GetAttribute("X")),
                        Utility.ToInt32(childNode.GetAttribute("Y")),
                        Utility.ToInt32(childNode.GetAttribute("Z")));
                }
            }

            return item;
        }

        private static void WriteItemXml(XmlTextWriter xml, Item item, DupeFlags flags, Dictionary<Serial, int> itemMap, ref int nextId)
        {
            if (item == null || item.Deleted)
                return;

            // Assign a stable export ID for later relinking/import.
            int id = nextId++;

            itemMap[item.Serial] = id;

            xml.WriteStartElement("Item");

            xml.WriteAttributeString("ID", id.ToString());
            xml.WriteAttributeString("Type", item.GetType().FullName);

            // Preserve relative/internal placement.
            xml.WriteAttributeString("X", item.Location.X.ToString());
            xml.WriteAttributeString("Y", item.Location.Y.ToString());
            xml.WriteAttributeString("Z", item.Location.Z.ToString());

            // -----------------------------------------------------------------
            // Properties
            // -----------------------------------------------------------------

            xml.WriteStartElement("Properties");

            PropertyInfo[] props = Utility.ItemRWProperties(item);

            foreach (PropertyInfo pi in props)
            {
                // Runtime/world ownership properties are intentionally excluded.
                switch (pi.Name)
                {
                    case "Serial":
                    case "Parent":
                    case "Map":
                    case "RootParent":
                    case "Location":
                    case "X":
                    case "Y":
                    case "Z":
                        continue;
                }

                try
                {
                    object? value = pi.GetValue(item, null);

                    if (value == null)
                        continue;

                    Type valueType = value.GetType();

                    // Skip unsupported/complex runtime types for now.
                    if (!IsSimpleXmlType(valueType))
                        continue;

                    xml.WriteStartElement("Property");

                    xml.WriteAttributeString("Name", pi.Name);
                    xml.WriteAttributeString("Type", valueType.FullName);
                    xml.WriteAttributeString("Value", value.ToString());

                    xml.WriteEndElement();
                }
                catch
                {
                    // Intentionally ignore problematic properties.
                }
            }

            xml.WriteEndElement(); // </Properties>

            // -----------------------------------------------------------------
            // Type-specific dupe XML
            // -----------------------------------------------------------------

            xml.WriteStartElement("Custom");

            try
            {
                item.WriteDupeXml(xml);
            }
            catch
            {
                // Intentionally tolerate custom export failures.
            }

            xml.WriteEndElement(); // </Custom>

            // -----------------------------------------------------------------
            // Deep contents
            // -----------------------------------------------------------------

            if (flags.HasFlag(DupeFlags.Deep) &&
                item is Container container &&
                container.Items.Count > 0)
            {
                xml.WriteStartElement("Contents");

                foreach (Item child in container.Items)
                    WriteItemXml(xml, child, flags, itemMap, ref nextId);

                xml.WriteEndElement(); // </Contents>
            }

            xml.WriteEndElement(); // </Item>
        }

        private static bool IsSimpleXmlType(Type type)
        {
            if (type.IsEnum)
                return true;

            switch (Type.GetTypeCode(type))
            {
                case TypeCode.Boolean:
                case TypeCode.Byte:
                case TypeCode.Char:
                case TypeCode.DateTime:
                case TypeCode.Decimal:
                case TypeCode.Double:
                case TypeCode.Int16:
                case TypeCode.Int32:
                case TypeCode.Int64:
                case TypeCode.SByte:
                case TypeCode.Single:
                case TypeCode.String:
                case TypeCode.UInt16:
                case TypeCode.UInt32:
                case TypeCode.UInt64:
                    return true;

                default:
                    return false;
            }
        }


        #endregion XML
    }
}
