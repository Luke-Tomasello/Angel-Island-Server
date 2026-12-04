/*
 * CHANGELOG:
 *  12/1/26, Adam (PatchV284)
 *      Rewrite saved security consoles with their settings intact and scrub retired console types.
 */

using Server;
using Server.Engines.Consoles;

namespace Patches201_300;

internal static class LegacyConsoleMigration
{
    private const string LegacySecurityType = "Server.Items.SecurityManagementConsole";
    private static readonly string SecurityType = typeof(SecurityManagementConsole).FullName!;

    // The saved names before the r524 console refactor. SpellManagementConsole kept its name.
    private static readonly string[] RetiredTypes =
    {
        "Server.Crafts.CraftConsole",
        "Server.Engines.Alignment.AlignmentConsole",
        "Server.Engines.BulkOrders.BulkOrderControl",
        "Server.Engines.CropManagementConsole",
        "Server.Ethics.EthicConsole",
        "Server.Factions.FactionConsole",
        "Server.Items.ClientManagementConsole",
        "Server.Items.Consoles.DragonSpeedMCi",
        "Server.Items.Consoles.HarmMCi",
        "Server.Items.Consoles.MagicArrowMCi",
        "Server.Items.Consoles.MindBlastMCi",
        "Server.Items.Consoles.PoisonStickMCi",
        "Server.Items.Consoles.SmartSpellMCi",
        "Server.Items.Consoles.StunPunchMCi",
        "Server.Items.CoreManagementConsole",
        "Server.Items.CustomMobManagementConsole",
        "Server.Items.GameSystemsConsole",
        "Server.Items.ItemManagementConsole",
        "Server.Items.JobManagerConsole",
        "Server.Items.MagicCraftManagementConsole",
        "Server.Items.MultiBoxManagementConsole",
        "Server.Items.PassiveSkillConsole",
        "Server.Items.PeaceManagementConsole",
        "Server.Items.PetManagementConsole",
        "Server.Items.PrisonManagementConsole",
        LegacySecurityType,
        "Server.Items.SiegeManagementConsole",
        "Server.Items.SkillManagementConsole",
        "Server.Items.VendorManagementConsole",
        "Server.Township.TownshipConsole",
    };

    internal static int Run(string savesDirectory, Action<string> log)
    {
        if (World.Loaded || World.Loading || World.Saving)
            throw new InvalidOperationException("PatchV284 requires a cold world save.");

        SavedItemMigration migration = new(284, "LegacyConsoleUpgrade", SecurityType,
            type => type == LegacySecurityType, UpgradeSecurity);
        int upgraded = migration.Run(savesDirectory, log);

        ScrubReport scrub = WorldScrubber.Scrub(savesDirectory, RetiredTypes, allowResolvableTypes: false);
        int removed = scrub.Types.Sum(type => type.ItemRecordsRemoved + type.MobileRecordsRemoved);
        if (upgraded != 0 || scrub.Outcome == ScrubOutcome.Scrubbed)
            log($"PatchV284 updated {upgraded} security console record(s) and removed {removed} retired console record(s).");
        if (scrub.BackupDirectory is string backup)
            log($"PatchV284: original index and type tables backed up in {backup}.");

        return upgraded + removed;
    }

    private static (string Type, byte[] Payload) UpgradeSecurity(int serial, byte[] payload)
    {
        using BinaryReader input = new(new MemoryStream(payload, writable: false));
        var reader = new SavedItemMigration.InspectionReader(input);
        new Item((Serial)serial).Deserialize(reader);
        int baseLength = checked((int)reader.Position);

        // Legacy versions 0 and 1 have the current settings layout. Version 1 includes the foot step limit.
        const int Version0Length = 6 * sizeof(int) + 4 * sizeof(bool) + sizeof(long);
        int version = input.ReadInt32();
        int expectedLength = version switch
        {
            0 => Version0Length,
            1 => Version0Length + sizeof(int),
            _ => -1
        };
        if (payload.Length - baseLength != expectedLength)
            throw new InvalidDataException($"Unsupported security console record 0x{serial:X8} (version {version}).");

        // The current class inserts the BaseConsole version between Item and the original settings.
        using MemoryStream output = new(payload.Length + sizeof(int));
        using BinaryWriter writer = new(output);
        writer.Write(payload, 0, baseLength);
        writer.Write(0); // BaseConsole version
        writer.Write(payload, baseLength, expectedLength);
        return (SecurityType, output.ToArray());
    }
}
