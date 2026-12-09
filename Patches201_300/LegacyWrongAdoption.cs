/*
 * CHANGELOG:
 *  12/9/26, Adam (Console output)
 *      Route console output through Utility.Monitor.
 *  11/30/26, Adam (PatchV283)
 *      Adopt both reviewed versions of the legacy Felucca Wrong installation in place.
 */

using System.IO.Compression;
using System.Text.Json;
using Server;
using Server.Commands;

namespace Patches201_300;

internal static class LegacyWrongAdoption
{
    private const string PackageName = "wrong";
    private static readonly Rectangle2D WrongBounds = new(5681, 618, 43, 54);

    private sealed record Roster(FreezeDryPackage.LegacyItemIdentity[] Original, FreezeDryPackage.LegacyItemIdentity[] Later);

    internal static int? Run()
    {
        if (!World.Loaded || World.Loading || World.Saving)
            throw new InvalidOperationException("PatchV283 requires a loaded world.");

        using Stream asset = typeof(LegacyWrongAdoption).Assembly
            .GetManifestResourceStream("Patches201_300.LegacyWrongRoster.json.gz")
            ?? throw new InvalidDataException("The reviewed Wrong roster is missing.");
        using GZipStream data = new(asset, CompressionMode.Decompress);
        Roster roster = JsonSerializer.Deserialize<Roster>(data)
            ?? throw new InvalidDataException("The reviewed Wrong roster is empty.");

        var matches = new Dictionary<FreezeDryPackage.LegacyItemIdentity, Item>();
        foreach (FreezeDryPackage.LegacyItemIdentity entry in roster.Original.Concat(roster.Later))
        {
            if (World.FindItem((Serial)entry.Serial) is Item { Deleted: false } item &&
                item.GetType().FullName == entry.Type && item.Created.Ticks == entry.CreatedTicks)
                matches.Add(entry, item);
        }

        if (matches.Count == 0)
            return null;

        // A manual adoption may have used the full roster even where the later items are absent.
        HashSet<IEntity> members = new(matches.Values, ReferenceEqualityComparer.Instance);
        if (World.Items.Values.OfType<FreezeDryPackage.Receipt>().Any(receipt => !receipt.Deleted &&
            receipt.PackageName.Equals(PackageName, StringComparison.OrdinalIgnoreCase) && members.IsSubsetOf(receipt.Members)))
            return 0;

        // Siege and MC predate the later additions. Require the original build on every shard.
        int originalMatches = roster.Original.Count(matches.ContainsKey);
        if (originalMatches != roster.Original.Length)
            return Defer($"{originalMatches}/{roster.Original.Length} original items match the reviewed identities.");

        Item? misplaced = matches.Values.FirstOrDefault(item => item.Map != Map.Felucca || item.IsIntMapStorage ||
            item.Parent != null || !WrongBounds.Contains(item.Location));
        if (misplaced != null)
            return Defer($"{misplaced.Serial} is outside the reviewed Felucca installation.");

        FreezeDryPackage.LegacyAdoption result = FreezeDryPackage.AdoptReviewedLegacy(PackageName, matches.Keys.ToArray(), apply: true);
        if (result.Blocker != null || result.Receipt is not { } adopted)
            return Defer(result.Blocker ?? "Could not create the restore receipt.");
        if (result.AlreadyAdopted)
            return Defer("The existing Wrong receipt does not cover all reviewed items.");

        Utility.Monitor.WriteLine($"PatchV283 adopted Wrong on Felucca. {adopted.Members.Count} existing items, restore ID {adopted.RestoreId}.");
        return adopted.Members.Count;
    }

    private static int? Defer(string reason)
    {
        Utility.Monitor.WriteLine($"PatchV283 deferred Wrong adoption. {reason}");
        return null;
    }
}
