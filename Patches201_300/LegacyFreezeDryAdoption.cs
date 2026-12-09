/*
 * CHANGELOG:
 *  12/9/26, Adam (Console output)
 *      Route console output through Utility.Monitor.
 *  11/27/26, Adam (PatchV279)
 *      Adopt reviewed legacy FreezeDry builds without replacing their world objects.
 */

using System.IO.Compression;
using System.Text.Json;
using Server;
using Server.Commands;

namespace Patches201_300;

internal static class LegacyFreezeDryAdoption
{
    private sealed record Installation(string Name, FreezeDryPackage.LegacyItemIdentity[] Items);

    internal static int? Run()
    {
        if (!World.Loaded || World.Loading || World.Saving)
            throw new InvalidOperationException("PatchV279 requires a loaded world before players connect.");

        using Stream asset = typeof(LegacyFreezeDryAdoption).Assembly
            .GetManifestResourceStream("Patches201_300.LegacyFreezeDryRosters.json.gz")
            ?? throw new InvalidDataException("The reviewed FreezeDry rosters are missing.");
        using GZipStream data = new(asset, CompressionMode.Decompress);
        Installation[] installs = JsonSerializer.Deserialize<Installation[]>(data)
            ?? throw new InvalidDataException("The reviewed FreezeDry rosters are empty.");

        bool ready = true;
        foreach (Installation install in installs)
        {
            FreezeDryPackage.LegacyAdoption preview = FreezeDryPackage.AdoptReviewedLegacy(install.Name, install.Items, apply: false);
            Utility.Monitor.WriteLine($"PatchV279 {install.Name}: {preview.Matched}/{install.Items.Length} reviewed items match. " +
                (preview.AlreadyAdopted ? "Receipt already exists." : preview.Blocker ?? "Ready to adopt."));
            ready &= preview.Blocker == null;
        }

        if (!ready)
        {
            Utility.Monitor.WriteLine("PatchV279 stopped before creating any receipts. Review the affected installations.");
            return null;
        }

        List<FreezeDryPackage.Receipt> created = new();
        try
        {
            foreach (Installation install in installs)
            {
                FreezeDryPackage.LegacyAdoption result = FreezeDryPackage.AdoptReviewedLegacy(install.Name, install.Items, apply: true);
                if (result.Receipt is not FreezeDryPackage.Receipt receipt)
                    throw new InvalidOperationException($"{install.Name}: {result.Blocker ?? "Could not create the adoption receipt."}");
                if (!result.AlreadyAdopted)
                    created.Add(receipt);
            }
        }
        catch
        {
            foreach (FreezeDryPackage.Receipt receipt in created)
                receipt.Delete();
            throw;
        }

        foreach (FreezeDryPackage.Receipt receipt in created)
            Utility.Monitor.WriteLine($"PatchV279 adopted {receipt.PackageName}: {receipt.Members.Count} items; restore ID {receipt.RestoreId}.");
        return created.Count;
    }
}
