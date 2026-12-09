using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace CalamityLauncher
{
    /// <summary>
    /// Brings an installed client up to version 1.23b with the official patch files the user
    /// already has. The patch files are read from a folder or straight from a zip archive; they
    /// are never downloaded and never part of this program.
    ///
    /// The client records its version in two small text files in the game folder:
    ///   boot.ver  version of the boot programs (ffxivboot.exe and friends)
    ///   game.ver  version of the game itself
    /// A version looks like 2012.09.19.0001, and the patch that leads to it is named
    /// D2012.09.19.0001.patch. Patches are applied in order; after each one the version file
    /// is updated, so an interrupted update continues where it stopped.
    /// </summary>
    internal sealed class GameUpdater
    {
        public const string BaseVersion = "2010.07.10.0000";       // a fresh install from the disc
        public const string LatestBootVersion = "2010.09.18.0000";
        public const string LatestGameVersion = "2012.09.19.0001";  // 1.23b

        /// <summary>Every game version after the disc version, oldest first.</summary>
        public static readonly string[] GameVersions =
        {
            "2010.09.19.0000", "2010.09.23.0000", "2010.09.28.0000", "2010.10.07.0001", "2010.10.14.0000",
            "2010.10.22.0000", "2010.10.26.0000", "2010.11.25.0002", "2010.11.30.0000", "2010.12.06.0000",
            "2010.12.13.0000", "2010.12.21.0000", "2011.01.18.0000", "2011.02.01.0000", "2011.02.10.0000",
            "2011.03.01.0000", "2011.03.24.0000", "2011.03.30.0000", "2011.04.13.0000", "2011.04.21.0000",
            "2011.05.19.0000", "2011.06.10.0000", "2011.07.20.0000", "2011.07.26.0000", "2011.08.05.0000",
            "2011.08.09.0000", "2011.08.16.0000", "2011.10.04.0000", "2011.10.12.0001", "2011.10.27.0000",
            "2011.12.14.0000", "2011.12.23.0000", "2012.01.18.0000", "2012.01.24.0000", "2012.01.31.0000",
            "2012.03.07.0000", "2012.03.09.0000", "2012.03.22.0000", "2012.03.29.0000", "2012.04.04.0000",
            "2012.04.23.0001", "2012.05.08.0000", "2012.05.15.0000", "2012.05.22.0000", "2012.06.06.0000",
            "2012.06.19.0000", "2012.06.26.0000", "2012.07.21.0000", "2012.08.10.0000", "2012.09.06.0000",
            "2012.09.19.0001"
        };

        public sealed class Step
        {
            public bool IsBoot;
            public string Version;
            public string FileName { get { return "D" + Version + ".patch"; } }
        }

        /// <summary>Reads boot.ver or game.ver. Returns null when the file does not exist.</summary>
        public static string ReadVersion(string gameFolder, string fileName)
        {
            try
            {
                string path = Path.Combine(gameFolder, fileName);
                if (!File.Exists(path)) return null;
                string text = File.ReadAllText(path, Encoding.ASCII).Trim('\0', ' ', '\r', '\n', '\t');
                return text.Length == 0 ? null : text;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static void WriteVersion(string gameFolder, string fileName, string version)
        {
            string path = Path.Combine(gameFolder, fileName);
            if (File.Exists(path)) File.SetAttributes(path, FileAttributes.Normal);
            File.WriteAllText(path, version, Encoding.ASCII);
        }

        public static bool IsUpToDate(string gameFolder)
        {
            return ReadVersion(gameFolder, "game.ver") == LatestGameVersion && GameLauncher.FindGameExe(gameFolder) != null;
        }

        /// <summary>
        /// The patches this game folder still needs, in the order they must be applied.
        /// A folder without version files is treated as a fresh install.
        /// </summary>
        public static List<Step> Plan(string gameFolder)
        {
            List<Step> steps = new List<Step>();

            // Versions are dates, so they sort as text. Any version older than a patch needs it;
            // this also covers a disc pressing with a base version other than the usual one.
            string boot = ReadVersion(gameFolder, "boot.ver") ?? BaseVersion;
            if (string.CompareOrdinal(boot, LatestBootVersion) < 0)
                steps.Add(new Step { IsBoot = true, Version = LatestBootVersion });

            string game = ReadVersion(gameFolder, "game.ver") ?? BaseVersion;
            if (!LooksLikeVersion(game))
                throw new PatchException("game.ver contains \"" + game + "\", which is not a version number.");
            foreach (string version in GameVersions)
            {
                if (string.CompareOrdinal(game, version) < 0) steps.Add(new Step { IsBoot = false, Version = version });
            }
            return steps;
        }

        internal static bool LooksLikeVersion(string text)
        {
            if (text == null || text.Length != 15) return false;
            for (int i = 0; i < text.Length; i++)
            {
                bool dot = i == 4 || i == 7 || i == 10;
                if (dot ? text[i] != '.' : !char.IsDigit(text[i])) return false;
            }
            return true;
        }

        /// <summary>All 52 patches, for checking a set of patch files without a game folder.</summary>
        public static List<Step> FullPlan()
        {
            List<Step> steps = new List<Step>();
            steps.Add(new Step { IsBoot = true, Version = LatestBootVersion });
            foreach (string version in GameVersions) steps.Add(new Step { IsBoot = false, Version = version });
            return steps;
        }

        public sealed class Progress
        {
            public int StepIndex, StepCount;
            public string FileName;
            public long BytesDone, BytesTotal;
        }

        /// <summary>
        /// Applies the steps. With checkOnly the patch files are read and verified completely and
        /// the game folder is not touched. Returns the number of files written.
        /// </summary>
        public static int Run(string gameFolder, PatchSource source, List<Step> steps, bool checkOnly, Action<Progress> report, Func<bool> cancelled)
        {
            // Everything must be there before the first game file is changed.
            List<string> missing = new List<string>();
            long total = 0;
            foreach (Step step in steps)
            {
                long size = source.GetSize(step.FileName);
                if (size < 0) missing.Add(step.FileName); else total += size;
            }
            if (missing.Count > 0)
            {
                string list = string.Join(", ", missing.GetRange(0, Math.Min(4, missing.Count)).ToArray());
                if (missing.Count > 4) list += " and " + (missing.Count - 4) + " more";
                throw new PatchException("Patch files are missing from the patch location: " + list + ". Nothing was changed.");
            }

            if (!checkOnly) CheckWritable(gameFolder);

            Progress progress = new Progress();
            progress.StepCount = steps.Count;
            progress.BytesTotal = total;
            int files = 0;

            for (int i = 0; i < steps.Count; i++)
            {
                Step step = steps[i];
                progress.StepIndex = i;
                progress.FileName = step.FileName;
                if (report != null) report(progress);

                using (Stream stream = source.Open(step.FileName))
                {
                    ZiPatch.Result result = ZiPatch.Apply(stream, gameFolder, checkOnly, delegate(long bytes)
                    {
                        progress.BytesDone += bytes;
                        if (report != null) report(progress);
                    }, cancelled);
                    files += result.FilesWritten;
                }

                if (!checkOnly) WriteVersion(gameFolder, step.IsBoot ? "boot.ver" : "game.ver", step.Version);
            }

            progress.StepIndex = steps.Count;
            progress.FileName = null;
            if (report != null) report(progress);
            return files;
        }

        private static void CheckWritable(string gameFolder)
        {
            string probe = Path.Combine(gameFolder, "calamity-write-test.tmp");
            try
            {
                File.WriteAllText(probe, "");
                File.Delete(probe);
            }
            catch (UnauthorizedAccessException)
            {
                throw new PatchException("Windows does not allow changes in the game folder. Close the launcher, right-click it and choose \"Run as administrator\", then update again.");
            }
            catch (IOException e)
            {
                throw new PatchException("The game folder cannot be written to: " + e.Message);
            }
        }
    }

    /// <summary>
    /// Where the patch files are: a folder (searched with its subfolders) or a zip archive.
    /// Files are found by name, D&lt;version&gt;.patch, wherever they sit inside.
    /// </summary>
    internal sealed class PatchSource : IDisposable
    {
        private readonly Dictionary<string, string> files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, ZipArchiveEntry> entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
        private readonly ZipArchive archive;

        public int Count { get { return files.Count + entries.Count; } }

        public PatchSource(string location)
        {
            location = (location ?? "").Trim().Trim('"');
            try
            {
                if (Directory.Exists(location))
                {
                    foreach (string path in Directory.GetFiles(location, "D*.patch", SearchOption.AllDirectories))
                    {
                        files[Path.GetFileName(path)] = path;
                    }
                }
                else if (File.Exists(location))
                {
                    archive = ZipFile.OpenRead(location);
                    foreach (ZipArchiveEntry entry in archive.Entries)
                    {
                        if (entry.Name.StartsWith("D", StringComparison.OrdinalIgnoreCase) && entry.Name.EndsWith(".patch", StringComparison.OrdinalIgnoreCase))
                            entries[entry.Name] = entry;
                    }
                }
                else
                {
                    throw new PatchException("The patch location does not exist. Choose the folder or the zip file that holds your patch files.");
                }
            }
            catch (InvalidDataException e)
            {
                throw new PatchException("The file is not a zip archive the launcher can read. Unpack it and choose the folder instead.", e);
            }
            catch (UnauthorizedAccessException e)
            {
                throw new PatchException("The patch location cannot be read: " + e.Message, e);
            }
            catch (IOException e)
            {
                throw new PatchException("The patch location cannot be read: " + e.Message, e);
            }

            if (Count == 0)
                throw new PatchException("No patch files (D....patch) were found there.");
        }

        /// <summary>Size of a patch file in bytes, or -1 when it is not there.</summary>
        public long GetSize(string fileName)
        {
            string path;
            if (files.TryGetValue(fileName, out path)) return new FileInfo(path).Length;
            ZipArchiveEntry entry;
            if (entries.TryGetValue(fileName, out entry)) return entry.Length;
            return -1;
        }

        public Stream Open(string fileName)
        {
            string path;
            if (files.TryGetValue(fileName, out path)) return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16, FileOptions.SequentialScan);
            return entries[fileName].Open();
        }

        public void Dispose()
        {
            if (archive != null) archive.Dispose();
        }
    }
}
