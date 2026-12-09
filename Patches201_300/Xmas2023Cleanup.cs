/*
 * CHANGELOG:
 *  12/9/26, Adam (Console output)
 *      Route console output through Utility.Monitor.
 *  12/6/26, Adam (PatchV280)
 *      Verify the expanded Dagger Isle Christmas package alongside the original.
 *  11/28/26, Adam (PatchV280)
 *      Remove the reviewed 2023 Dagger Isle Christmas installation after verifying its portable package.
 *      Read the verified package from Data/FreezeDry (the curated library's new home), after the working directory.
 */

using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using Server;
using Server.Commands;
using Server.Items;
using Server.Items.Triggers;
using Server.Mobiles;

namespace Patches201_300;

internal static class Xmas2023Cleanup
{
    private const string PackageName = "dagger_isle_Xmas_2023";

    private sealed record Entry(int Serial, string Type, long CreatedTicks, int FacetIndex,
        int X, int Y, int Z, bool Stored, bool Optional);
    private sealed record Roster(string[] PackageHashes, Entry[] Items);

    internal static int? Run()
    {
        if (!World.Loaded || World.Loading || World.Saving)
            throw new InvalidOperationException("PatchV280 requires a loaded world before players connect.");

        using Stream asset = typeof(Xmas2023Cleanup).Assembly
            .GetManifestResourceStream("Patches201_300.Xmas2023CleanupRoster.json.gz")
            ?? throw new InvalidDataException("The reviewed Xmas roster is missing.");
        using GZipStream data = new(asset, CompressionMode.Decompress);
        Roster roster = JsonSerializer.Deserialize<Roster>(data)
            ?? throw new InvalidDataException("The reviewed Xmas roster is empty.");

        var matches = new List<FreezeDryPackage.LegacyItemIdentity>();
        var members = new HashSet<IEntity>(ReferenceEqualityComparer.Instance);
        var discrepancies = new List<string>();
        int requiredMatches = 0;

        foreach (Entry entry in roster.Items)
        {
            Item? item = World.FindItem((Serial)entry.Serial);
            if (item == null || item.Deleted || item.GetType().FullName != entry.Type || item.Created.Ticks != entry.CreatedTicks)
            {
                // Ordinary crate stock has already decayed in some copies of Siege. Reused IDs are left alone.
                if (!entry.Optional)
                    discrepancies.Add($"0x{entry.Serial:X8} is missing or has a different identity.");
                continue;
            }

            if (item.Map?.MapIndex != entry.FacetIndex || item.Location != new Point3D(entry.X, entry.Y, entry.Z) ||
                item.IsIntMapStorage != entry.Stored)
            {
                discrepancies.Add($"0x{entry.Serial:X8} moved or changed storage state.");
                continue;
            }

            if (!entry.Optional)
                requiredMatches++;
            matches.Add(new(entry.Serial, entry.Type, entry.CreatedTicks));
            members.Add(item);
        }

        if (requiredMatches == 0)
            return null;
        if (discrepancies.Count > 0)
            return Defer($"{discrepancies.Count} reviewed items differ. {string.Join(" ", discrepancies.Take(3))}");

        string package = Path.Combine(Core.RootDirectory, PackageName + ".fddb");
        if (!File.Exists(package))
            package = Path.Combine(Core.DataDirectory, "FreezeDry", PackageName + ".fddb");
        if (!File.Exists(package))
            return Defer($"The verified {PackageName}.fddb is missing.");

        using (FileStream file = File.OpenRead(package))
            if (!roster.PackageHashes.Contains(Convert.ToHexString(SHA256.HashData(file))))
                return Defer($"{package} differs from the verified replacement package.");

        foreach (Spawner spawner in members.OfType<Spawner>())
            foreach (IEntity spawn in spawner.Objects.OfType<IEntity>())
                if (!spawn.Deleted && !members.Contains(spawn))
                    return Defer($"{spawner.Serial} still manages {spawn.Serial} outside the reviewed installation.");

        if (CheckExternalControls(members) is string dependency)
            return Defer(dependency);

        FreezeDryPackage.LegacyItemIdentity[] identities = matches.ToArray();
        FreezeDryPackage.LegacyAdoption preview = FreezeDryPackage.AdoptReviewedLegacy(PackageName, identities, apply: false);
        if (preview.Blocker is string blocker)
            return Defer(blocker);

        FreezeDryPackage.LegacyAdoption adoption = FreezeDryPackage.AdoptReviewedLegacy(PackageName, identities, apply: true);
        if (adoption.Receipt is not { } receipt || adoption.Blocker != null)
            return Defer(adoption.Blocker ?? "Could not adopt the reviewed Xmas installation.");
        if (receipt.Members.Count != members.Count || receipt.Members.Any(entity => !members.Contains(entity)))
        {
            if (!adoption.AlreadyAdopted)
                receipt.Delete();
            return Defer("The adoption receipt has different members from the reviewed installation.");
        }

        try
        {
            int removed = FreezeDryPackage.Format(receipt);
            if (removed != members.Count)
                throw new InvalidOperationException($"Removed {removed}/{members.Count} reviewed objects.");
            Utility.Monitor.WriteLine($"PatchV280 removed {removed} reviewed Xmas items. The portable package is ready to restore.");
            return removed;
        }
        catch (Exception ex)
        {
            // An OnDelete failure can leave a partially modified world in memory.
            Core.Halt($"PatchV280 could not finish Xmas cleanup. Restart from the unchanged saved world. {ex.Message}");
            throw;
        }
    }

    private static string? CheckExternalControls(HashSet<IEntity> members)
    {
        foreach (Item item in World.Items.Values)
        {
            if (item.Deleted || item is not (ITrigger or ITriggerable or CollectionBox or Spawner) || members.Contains(item))
                continue;

            IEnumerable<Item> targets = Utility.ItemReferenceProperties(item)
                .Select(property => property.GetValue(item)).OfType<Item>();
            if (item is TriggerRelay relay)
                targets = targets.Concat(relay.Links);
            foreach (Item target in targets)
                if (target != null && members.Contains(target) && !IsReviewedMirrorLink(item, target))
                    return $"Outside controller {item.Serial} still uses Xmas item {target.Serial}.";
        }

        foreach (CollectionNPC npc in World.Mobiles.Values.OfType<CollectionNPC>())
            if (!npc.Deleted && npc.Map != Map.Internal &&
                npc.Box is { } box && members.Contains(box))
                return $"Live collection NPC {npc.Serial} still uses Xmas box {box.Serial}.";

        return null;
    }

    private static bool IsReviewedMirrorLink(Item source, Item target)
    {
        // The two Trammel copies of these Green Acres controllers still reference the same old Xmas installation.
        return source.Map == Map.TestCenter &&
            ((source is TriggerRelay && source.Location == new Point3D(5424, 1227, 0) && target.Serial == (Serial)0x4003932B) ||
             (source is TriggerLock && source.Location == new Point3D(5414, 1252, 0) && target.Serial == (Serial)0x400B4784));
    }

    private static int? Defer(string reason)
    {
        Utility.Monitor.WriteLine($"PatchV280 skipped Xmas cleanup. {reason}");
        return null;
    }
}
