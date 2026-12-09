/* ChangeLog:
 *  12/9/26, Adam (Console output)
 *      Route console output through Utility.Monitor.
 */

/* CHANGELOG:
 *  12/2/2026, Adam (Legacy save regression)
 *      Load and save one world in the regression runner's disposable shard.
 */

using System;
using System.IO;
using System.Linq;

namespace Server
{
    internal static class LegacySaveWorker
    {
        private const string SwitchPrefix = "-legacy-save-worker=";
        private static string? m_Attempt;
        private static FileStream? m_WorkerLock;

        internal static bool Active => m_Attempt != null;
        internal static string? DatabaseDirectory { get; private set; }

        internal static void Enter(string[] args)
        {
            string? option = args.SingleOrDefault(arg => arg.StartsWith(SwitchPrefix, StringComparison.OrdinalIgnoreCase));
            if (option == null)
                return;

            string attempt = option.Substring(SwitchPrefix.Length);
            string directory = Core.ExeDirectory;
            string? parent = Path.GetDirectoryName(directory);
            string request = Path.Combine(directory, ".worker-request");
            if (!Guid.TryParseExact(attempt, "N", out _) || parent == null ||
                !DatabaseFolder.SameFolder(Core.RootDirectory, directory) ||
                !string.Equals(Path.GetFileName(directory), "Worker", StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(Path.GetFileName(parent), ".legacy-save-regression", StringComparison.OrdinalIgnoreCase) ||
                !Console.IsInputRedirected || !File.Exists(request))
            {
                throw new InvalidOperationException("Legacy save worker requires a prepared, disposable regression shard.");
            }

            m_WorkerLock = new FileStream(Path.Combine(directory, ".worker.lock"), FileMode.OpenOrCreate,
                FileAccess.ReadWrite, FileShare.None);
            if (File.ReadAllText(request).Trim() != attempt)
                throw new InvalidOperationException("This legacy save worker's request has expired.");

            DatabaseDirectory = Path.Combine(directory, "Databases");
            Directory.CreateDirectory(DatabaseDirectory);
            Environment.SetEnvironmentVariable(DatabaseFolder.Variable, DatabaseDirectory);
            foreach (string variable in DatabaseFolder.RetiredVariables)
                Environment.SetEnvironmentVariable(variable, null);

            m_Attempt = attempt;
            Report("Loading");
        }

        internal static bool AdoptScratchIdentity(string prompt)
        {
            Utility.Monitor.WriteLine(prompt);
            Utility.Monitor.WriteLine("Legacy save worker: adopting settings in the disposable copy.");
            return true;
        }

        internal static void Finish(bool verifyOnly)
        {
            if (!World.Loaded || World.Loading)
                throw new InvalidOperationException("The legacy save worker did not finish loading a world.");

            if (!verifyOnly)
            {
                if (World.SaveType != World.SaveOption.Normal || World.Saving || AsyncWriter.ThreadCount != 0)
                    throw new InvalidOperationException("The legacy save worker could not start a synchronous world save.");

                Report("Saving");
                World.Save(false);
            }

            Report(verifyOnly ? "Verified" : "Saved");
            GC.KeepAlive(m_WorkerLock);
            Environment.Exit(0);
        }

        private static void Report(string phase)
        {
            string path = Path.Combine(Core.ExeDirectory, ".worker-phase");
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, $"{m_Attempt} {phase}");
            File.Move(temporary, path, true);
        }
    }
}
