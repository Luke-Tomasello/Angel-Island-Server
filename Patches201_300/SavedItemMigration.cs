/*
 * CHANGELOG:
 *  12/1/26, Adam (PatchV284)
 *      Share the recoverable cold item replacement with the security console migration.
 *  11/27/26, Adam (PatchV278)
 *      Convert saved FreezeDry region controls before the world loader resolves item types.
 */

using System.Globalization;
using Server;

namespace Patches201_300;

internal sealed class SavedItemMigration(int patchNumber, string migrationName, string replacementType,
    Predicate<string> isLegacyType, Func<int, byte[], (string Type, byte[] Payload)> convert)
{
    private static readonly string[] ItemFiles = { "Items.bin", "Items.idx", "Items.tdb" };

    internal int Run(string savesDirectory, Action<string> log)
    {
        string source = Path.Combine(savesDirectory, "Items");
        string pending = Path.Combine(savesDirectory, migrationName + ".pending");

        if (!Directory.Exists(pending))
        {
            string working = pending + "." + Guid.NewGuid().ToString("N");
            try
            {
                int? converted = WriteUpgradedItems(source, Path.Combine(working, "Converted"));
                if (!converted.HasValue)
                    return 0;

                string originals = Path.Combine(working, "Original");
                Directory.CreateDirectory(originals);
                foreach (string file in ItemFiles)
                    CopyToDisk(Path.Combine(source, file), Path.Combine(originals, file));
                using (FileStream entry = File.Create(Path.Combine(working, "Count")))
                {
                    entry.Write(System.Text.Encoding.ASCII.GetBytes(converted.Value.ToString(CultureInfo.InvariantCulture)));
                    entry.Flush(flushToDisk: true);
                }
                Directory.Move(working, pending);
            }
            finally
            {
                TryRemoveWorkingCopy(working, log);
            }
        }

        // Reapply all three files after an interrupted install. The pending directory
        // retains a complete set of both versions until the last replacement succeeds.
        int count = int.Parse(File.ReadAllText(Path.Combine(pending, "Count")), CultureInfo.InvariantCulture);
        string convertedItems = Path.Combine(pending, "Converted");
        foreach (string file in ItemFiles)
        {
            if (!File.Exists(Path.Combine(convertedItems, file)) || !File.Exists(Path.Combine(pending, "Original", file)))
                throw new InvalidDataException($"The pending {migrationName} upgrade is missing {file}.");
        }

        foreach (string file in ItemFiles)
        {
            string destination = Path.Combine(source, file);
            string temporary = destination + $".patch{patchNumber}";
            CopyToDisk(Path.Combine(convertedItems, file), temporary);
            File.Move(temporary, destination, overwrite: true);
        }

        string backup = Path.Combine(savesDirectory, migrationName + "-" + Guid.NewGuid().ToString("N"));
        Directory.Move(pending, backup);
        TryRemoveWorkingCopy(Path.Combine(backup, "Converted"), log);
        log($"PatchV{patchNumber}: original item files backed up in {Path.Combine(backup, "Original")}.");
        return count;
    }

    private static void CopyToDisk(string source, string destination)
    {
        using FileStream input = File.OpenRead(source);
        using FileStream output = File.Create(destination);
        input.CopyTo(output);
        output.Flush(flushToDisk: true);
    }

    private void TryRemoveWorkingCopy(string directory, Action<string> log)
    {
        try
        {
            if (!Directory.Exists(directory))
                return;

            foreach (string child in new[] { "Converted", "Original" })
            {
                string childPath = Path.Combine(directory, child);
                if (Directory.Exists(childPath))
                {
                    foreach (string file in ItemFiles)
                        File.Delete(Path.Combine(childPath, file));
                    Directory.Delete(childPath);
                }
            }

            foreach (string file in ItemFiles)
                File.Delete(Path.Combine(directory, file));
            File.Delete(Path.Combine(directory, "Count"));
            Directory.Delete(directory);
        }
        catch (IOException ex)
        {
            log($"PatchV{patchNumber}: temporary files remain in {directory}. {ex.Message}");
        }
        catch (UnauthorizedAccessException ex)
        {
            log($"PatchV{patchNumber}: temporary files remain in {directory}. {ex.Message}");
        }
    }

    internal static int TypeIndex(List<string> types, string type)
    {
        int index = types.IndexOf(type);
        if (index >= 0)
            return index;

        types.Add(type);
        return types.Count - 1;
    }

    internal int? WriteUpgradedItems(string source, string destination)
    {
        destination = Path.GetFullPath(destination);
        if (Path.Exists(destination))
            throw new IOException("Choose a new destination directory. The input world is never modified.");

        string typePath = Path.Combine(source, "Items.tdb");
        if (!File.Exists(typePath))
        {
            if (ItemFiles.Any(file => File.Exists(Path.Combine(source, file))))
                throw new InvalidDataException($"The item database has no type table at {typePath}.");
            return null;
        }

        var types = new List<string>();
        var legacyIndices = new HashSet<int>();
        int typeCount;
        using (BinaryReader oldTypes = new(File.OpenRead(typePath)))
        {
            typeCount = oldTypes.ReadInt32();
            if (typeCount < 0 || typeCount > oldTypes.BaseStream.Length - sizeof(int))
                throw new InvalidDataException("Invalid item type count.");

            for (int index = 0; index < typeCount; index++)
            {
                string name = oldTypes.ReadString();
                if (isLegacyType(name))
                {
                    legacyIndices.Add(index);
                    name = replacementType;
                }
                types.Add(name);
            }
        }

        if (legacyIndices.Count == 0)
            return null;

        int converted = 0;
        string temporary = destination + "." + Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(temporary);
        try
        {
            using (BinaryReader oldIndex = new(File.OpenRead(Path.Combine(source, "Items.idx"))))
            using (FileStream oldData = File.OpenRead(Path.Combine(source, "Items.bin")))
            using (BinaryWriter newIndex = new(File.Create(Path.Combine(temporary, "Items.idx"))))
            using (BinaryWriter newData = new(File.Create(Path.Combine(temporary, "Items.bin"))))
            {
                int count = oldIndex.ReadInt32();
                const int indexRecordSize = 3 * sizeof(int) + sizeof(long);
                if (count < 0 || oldIndex.BaseStream.Length != sizeof(int) + (long)count * indexRecordSize)
                    throw new InvalidDataException("Invalid item index length.");

                newIndex.Write(count);
                byte[] buffer = new byte[81920];
                for (int index = 0; index < count; index++)
                {
                    int type = oldIndex.ReadInt32();
                    int serial = oldIndex.ReadInt32();
                    long offset = oldIndex.ReadInt64();
                    int length = oldIndex.ReadInt32();
                    if ((uint)type >= typeCount || length < 0 || offset < 0 || offset > oldData.Length - length)
                        throw new InvalidDataException($"Invalid saved item record for {serial:X8}.");

                    long start = newData.BaseStream.Position;
                    oldData.Position = offset;

                    if (legacyIndices.Contains(type))
                    {
                        byte[] bytes = new byte[length];
                        oldData.ReadExactly(bytes);
                        var (destinationType, payload) = convert(serial, bytes);
                        type = TypeIndex(types, destinationType);
                        newData.Write(payload);
                        converted++;
                    }
                    else
                    {
                        for (int left = length; left > 0;)
                        {
                            int size = Math.Min(left, buffer.Length);
                            oldData.ReadExactly(buffer.AsSpan(0, size));
                            newData.Write(buffer, 0, size);
                            left -= size;
                        }
                    }

                    newIndex.Write(type);
                    newIndex.Write(serial);
                    newIndex.Write(start);
                    newIndex.Write(checked((int)(newData.BaseStream.Position - start)));
                }

                FlushToDisk(newIndex);
                FlushToDisk(newData);
            }

            using (BinaryWriter table = new(File.Create(Path.Combine(temporary, "Items.tdb"))))
            {
                table.Write(types.Count);
                foreach (string type in types)
                    table.Write(type);
                FlushToDisk(table);
            }

            Directory.Move(temporary, destination);
            return converted;
        }
        finally
        {
            if (Directory.Exists(temporary))
            {
                foreach (string name in ItemFiles)
                    File.Delete(Path.Combine(temporary, name));
                Directory.Delete(temporary);
            }
        }
    }

    private static void FlushToDisk(BinaryWriter writer)
    {
        writer.Flush();
        ((FileStream)writer.BaseStream).Flush(flushToDisk: true);
    }

    internal sealed class InspectionReader(BinaryReader reader) : BinaryFileReader(reader)
    {
        public override bool DeferWorldRegistration => true;
        public override IEntity? ResolveEntity(Serial key) => key.IsItem ? new Item(key) : key.IsMobile ? new Mobile(key) : null;
        public override Map ReadEntityMap()
        {
            ReadByte();
            return Map.Internal;
        }
    }
}
