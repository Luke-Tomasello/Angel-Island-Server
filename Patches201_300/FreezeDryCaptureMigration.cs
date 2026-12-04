/*
 * CHANGELOG:
 *  12/1/26, Adam (PatchV284)
 *      Share the cold item replacement with the legacy console migration.
 *  11/27/26, Adam (PatchV278)
 *      Convert saved FreezeDry region controls before the world loader resolves item types.
 */

using Server;
using Server.Items;

namespace Patches201_300;

internal static class FreezeDryCaptureMigration
{
    private static SavedItemMigration CreateMigration(Action<string> log) =>
        new(278, "FDCaptureUpgrade", "Server.Commands.FDCapture", IsLegacyControl, (serial, bytes) =>
        {
            var (type, payload, definition) = UpgradeControl(serial, bytes);
            log(definition.Registered
                ? $"{serial:X8} {definition.Name}: kept as a registered gameplay region."
                : $"{serial:X8} {definition.Name}: converted {definition.Areas.Length} areas.");
            return (type, payload);
        });

    internal static int Run(string savesDirectory, Action<string> log) =>
        CreateMigration(log).Run(savesDirectory, log);

    internal static int? WriteUpgradedItems(string source, string destination, Action<string> log) =>
        CreateMigration(log).WriteUpgradedItems(source, destination);

    internal static (string Type, byte[] Payload, CaptureDefinition Definition) UpgradeControl(int serial, byte[] bytes)
    {
        var (baseLength, definition) = ReadControl(serial, bytes);
        if (definition.Registered)
        {
            // Preserve the gameplay region. Its only FD-specific tail is version 0 and a date.
            return ("Server.Items.CustomRegionControl", bytes[..^12], definition);
        }

        using MemoryStream stream = new();
        using BinaryWriter capture = new(stream);
        capture.Write(bytes, 0, baseLength);
        WriteCapture(capture, definition);
        return ("Server.Commands.FDCapture", stream.ToArray(), definition);
    }

    internal static bool IsLegacyControl(string type) =>
        type is "Server.Commands.FDRegionControl" or "Server.Commands.FDFile+FDRegionControl";

    static (int BaseLength, CaptureDefinition Definition) ReadControl(int serial, byte[] payload)
    {
        using BinaryReader input = new(new MemoryStream(payload, writable: false));
        var reader = new SavedItemMigration.InspectionReader(input);
        new Item((Serial)serial).Deserialize(reader);
        int baseLength = checked((int)reader.Position);
        if (reader.ReadInt() != 18)
            throw new InvalidDataException($"Unsupported FDRegionControl layout for {serial:X8}. Resave with r1473 first.");

        input.BaseStream.Position = 0;
        var control = new CustomRegionControl((Serial)serial);
        try
        {
            control.Deserialize(reader);
        }
        finally
        {
            CustomRegionControl.Instances.Remove(control);
        }

        if (reader.ReadInt() != 0)
            throw new InvalidDataException($"Unknown FDRegionControl version for {serial:X8}.");

        DateTime ignoreBefore = reader.ReadDateTime();
        if (reader.Position != payload.Length)
            throw new InvalidDataException($"Incomplete FDRegionControl record for {serial:X8}.");

        var region = control.CustomRegion;
        if (region.Coords.Count != 0 && (region.Map == null || region.Map == Map.Internal))
            throw new InvalidDataException($"FDRegionControl {serial:X8} has no world facet. Review it in the old build.");

        DateTime? cutoff = ignoreBefore.Year == 1 ? null : ignoreBefore;
        var areas = region.Coords.Select(rect =>
        {
            var bounds = new Rectangle2D(rect.Start, rect.End);
            if (bounds.X < 0 || bounds.Y < 0 || bounds.Width <= 0 || bounds.Height <= 0 ||
                bounds.End.X > region.Map.Width || bounds.End.Y > region.Map.Height)
                throw new InvalidDataException($"FDRegionControl {serial:X8} has a rectangle outside {region.Map}.");
            return new CaptureArea(region.Map.MapIndex, bounds.X, bounds.Y, bounds.Width, bounds.Height, cutoff,
                region.GoLocation.X, region.GoLocation.Y, region.GoLocation.Z);
        }).ToArray();

        return (baseLength, new CaptureDefinition(region.Name, region.WasRegistered, areas));
    }

    static void WriteCapture(BinaryWriter output, CaptureDefinition definition)
    {
        output.Write(0); // FDCapture version
        output.Write(definition.Name != null);
        if (definition.Name != null)
            output.Write(definition.Name);

        output.Write(definition.Areas.Length);
        foreach (CaptureArea area in definition.Areas)
        {
            output.Write(checked((byte)area.FacetIndex));
            output.Write(area.X);
            output.Write(area.Y);
            output.Write(area.X + area.Width);
            output.Write(area.Y + area.Height);
            output.Write(area.IgnoreBefore.HasValue);
            if (area.IgnoreBefore is DateTime cutoff)
                output.Write(cutoff.Ticks);
            output.Write(area.GoX);
            output.Write(area.GoY);
            output.Write(area.GoZ);
        }
    }

    internal sealed record CaptureDefinition(string? Name, bool Registered, CaptureArea[] Areas);
    internal sealed record CaptureArea(int FacetIndex, int X, int Y, int Width, int Height, DateTime? IgnoreBefore, int GoX, int GoY, int GoZ);
}
