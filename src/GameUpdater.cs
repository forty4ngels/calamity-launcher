using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace ZodiarkLauncher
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

        /// <summary>
        /// The size in bytes of each official patch file. A file of another size is truncated or not the
        /// official file, so it is refused before anything is applied. Taken from a complete set of the
        /// official patches (and matching the sizes other 1.x launchers publish).
        /// </summary>
        public static readonly Dictionary<string, long> PatchSizes = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase)
        {
            { "D2010.09.18.0000.patch", 5571687 }, { "D2010.09.19.0000.patch", 444398866 }, { "D2010.09.23.0000.patch", 6907277 },
            { "D2010.09.28.0000.patch", 18803280 }, { "D2010.10.07.0001.patch", 19226330 }, { "D2010.10.14.0000.patch", 19464329 },
            { "D2010.10.22.0000.patch", 19778252 }, { "D2010.10.26.0000.patch", 19778391 }, { "D2010.11.25.0002.patch", 250718651 },
            { "D2010.11.30.0000.patch", 6921623 }, { "D2010.12.06.0000.patch", 7158904 }, { "D2010.12.13.0000.patch", 263311481 },
            { "D2010.12.21.0000.patch", 7521358 }, { "D2011.01.18.0000.patch", 9954265 }, { "D2011.02.01.0000.patch", 11632816 },
            { "D2011.02.10.0000.patch", 11714096 }, { "D2011.03.01.0000.patch", 77464101 }, { "D2011.03.24.0000.patch", 108923937 },
            { "D2011.03.30.0000.patch", 109010880 }, { "D2011.04.13.0000.patch", 341603850 }, { "D2011.04.21.0000.patch", 343579198 },
            { "D2011.05.19.0000.patch", 344239925 }, { "D2011.06.10.0000.patch", 344334860 }, { "D2011.07.20.0000.patch", 584926805 },
            { "D2011.07.26.0000.patch", 7649141 }, { "D2011.08.05.0000.patch", 152064532 }, { "D2011.08.09.0000.patch", 8573687 },
            { "D2011.08.16.0000.patch", 6118907 }, { "D2011.10.04.0000.patch", 677633296 }, { "D2011.10.12.0001.patch", 28941655 },
            { "D2011.10.27.0000.patch", 29179764 }, { "D2011.12.14.0000.patch", 374617428 }, { "D2011.12.23.0000.patch", 22363713 },
            { "D2012.01.18.0000.patch", 48998794 }, { "D2012.01.24.0000.patch", 49126606 }, { "D2012.01.31.0000.patch", 49536396 },
            { "D2012.03.07.0000.patch", 320630782 }, { "D2012.03.09.0000.patch", 8312819 }, { "D2012.03.22.0000.patch", 22027738 },
            { "D2012.03.29.0000.patch", 8322920 }, { "D2012.04.04.0000.patch", 8678570 }, { "D2012.04.23.0001.patch", 289511791 },
            { "D2012.05.08.0000.patch", 27266546 }, { "D2012.05.15.0000.patch", 27416023 }, { "D2012.05.22.0000.patch", 27742726 },
            { "D2012.06.06.0000.patch", 129984024 }, { "D2012.06.19.0000.patch", 133434217 }, { "D2012.06.26.0000.patch", 133581048 },
            { "D2012.07.21.0000.patch", 253224781 }, { "D2012.08.10.0000.patch", 42851112 }, { "D2012.09.06.0000.patch", 20566711 },
            { "D2012.09.19.0001.patch", 20874726 },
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
            string path = Path.Combine(gameFolder, fileName), tempPath = path + ".tmp";
            using (FileStream stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                byte[] text = Encoding.ASCII.GetBytes(version);
                stream.Write(text, 0, text.Length);
                stream.Flush(true);
            }
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    if (File.Exists(path))
                    {
                        File.SetAttributes(path, FileAttributes.Normal);
                        File.Replace(tempPath, path, null);
                    }
                    else
                    {
                        File.Move(tempPath, path);
                    }
                    return;
                }
                catch (IOException)
                {
                    // Another program may hold the file for a moment.
                    if (attempt == 5) throw;
                    Thread.Sleep(1000);
                }
            }
        }

        /// <summary>
        /// Makes Windows write the files of a patch to the disk before its version is recorded, so that a
        /// power cut cannot leave the new version number with files that never arrived. Done for all of
        /// them at the end and side by side, which takes seconds; file by file it would take half an hour.
        /// </summary>
        private static void FlushToDisk(List<string> paths)
        {
            Parallel.ForEach(paths, new ParallelOptions { MaxDegreeOfParallelism = 16 }, delegate(string path)
            {
                try
                {
                    using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete)) stream.Flush(true);
                }
                catch (IOException) { }                    // removed again by the same patch, or in use for a moment
                catch (UnauthorizedAccessException) { }
            });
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
            if (IsNewer(game))
                throw new PatchException("This game (version " + game + ") is newer than 1.23b. The launcher cannot use it.");
            foreach (string version in GameVersions)
            {
                if (string.CompareOrdinal(game, version) < 0) steps.Add(new Step { IsBoot = false, Version = version });
            }
            // The game program is gone, for example taken by a virus scanner: the last patch holds it whole.
            if (game == LatestGameVersion && GameLauncher.FindGameExe(gameFolder) == null)
                steps.Add(new Step { IsBoot = false, Version = LatestGameVersion });
            return steps;
        }

        /// <summary>True for a version after 1.23b, which no patch leads back from.</summary>
        public static bool IsNewer(string version)
        {
            return LooksLikeVersion(version) && string.CompareOrdinal(version, LatestGameVersion) > 0;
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
            public bool Checking;           // reading the patches through before anything is changed
            public int StepIndex, StepCount;
            public string FileName;
            public long BytesDone, BytesTotal;
        }

        /// <summary>
        /// Reads and verifies all the patch files the steps need, then applies them; with checkOnly it
        /// stops before applying. Nothing in the game folder is changed until every patch file has
        /// proved sound. Returns the number of files written (or checked).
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

            // A patch of the wrong size is truncated or not the official file: say so now, not halfway through.
            List<string> wrongSize = new List<string>();
            foreach (Step step in steps)
            {
                long expected;
                long actual = source.GetSize(step.FileName);
                if (PatchSizes.TryGetValue(step.FileName, out expected) && actual != expected)
                    wrongSize.Add(step.FileName + " (" + actual.ToString("N0") + " bytes, should be " + expected.ToString("N0") + ")");
            }
            if (wrongSize.Count > 0)
            {
                string list = string.Join(", ", wrongSize.GetRange(0, Math.Min(3, wrongSize.Count)).ToArray());
                if (wrongSize.Count > 3) list += " and " + (wrongSize.Count - 3) + " more";
                throw new PatchException("Patch files have the wrong size, so they are incomplete or not the official files: " + list
                    + ". Get them again. Nothing was changed.");
            }

            if (!checkOnly) CheckWritable(gameFolder);

            Progress progress = new Progress();
            progress.StepCount = steps.Count;
            progress.BytesTotal = checkOnly ? total : total * 2;

            progress.Checking = true;
            int files = Pass(gameFolder, source, steps, true, progress, report, cancelled);
            if (!checkOnly)
            {
                // A repair of the finished version: until it is done, the folder must not count as finished.
                if (steps.Count == 1 && steps[0].Version == LatestGameVersion && ReadVersion(gameFolder, "game.ver") == LatestGameVersion)
                    WriteVersion(gameFolder, "game.ver", GameVersions[GameVersions.Length - 2]);
                progress.Checking = false;
                files = Pass(gameFolder, source, steps, false, progress, report, cancelled);
            }

            progress.StepIndex = steps.Count;
            progress.FileName = null;
            if (report != null) report(progress);
            return files;
        }

        /// <summary>
        /// Brings the game folder up to 1.23b: works out what it needs and applies it. Only one launcher at
        /// a time may do that to a folder, or the slower one could leave older files behind a new version number.
        /// </summary>
        public static int Update(string gameFolder, PatchSource source, Action<Progress> report, Func<bool> cancelled)
        {
            CheckWritable(gameFolder);
            using (LockFolder(gameFolder))
            {
                return Run(gameFolder, source, Plan(gameFolder), false, report, cancelled);
            }
        }

        private static FileStream LockFolder(string gameFolder)
        {
            try
            {
                // Windows removes the file when it is closed, even if the launcher is ended by force.
                return new FileStream(Path.Combine(gameFolder, "zodiark-update.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
            }
            catch (IOException e)
            {
                if (Marshal.GetHRForException(e) != unchecked((int)0x80070020)) throw;   // sharing violation
                throw new PatchException("Another launcher is already updating this game folder. Wait until it has finished, then try again.", e);
            }
        }

        private static int Pass(string gameFolder, PatchSource source, List<Step> steps, bool checkOnly, Progress progress, Action<Progress> report, Func<bool> cancelled)
        {
            int files = 0;
            for (int i = 0; i < steps.Count; i++)
            {
                Step step = steps[i];
                progress.StepIndex = i;
                progress.FileName = step.FileName;
                if (report != null) report(progress);

                try
                {
                    using (Stream stream = source.Open(step.FileName))
                    {
                        ZiPatch.Result result = ZiPatch.Apply(stream, gameFolder, checkOnly, delegate(long bytes)
                        {
                            progress.BytesDone += bytes;
                            if (report != null) report(progress);
                        }, cancelled);
                        files += result.FilesWritten;
                        FlushToDisk(result.Paths);
                    }
                }
                catch (PatchException e)
                {
                    throw new PatchException(step.FileName + ": " + e.Message + (checkOnly ? " Get this file again. Nothing was changed." : ""), e);
                }
                catch (InvalidDataException e)
                {
                    throw new PatchException(step.FileName + " cannot be read from the zip file (" + e.Message + "). Unpack the zip file and choose the folder instead."
                        + (checkOnly ? " Nothing was changed." : ""), e);
                }

                if (!checkOnly) WriteVersion(gameFolder, step.IsBoot ? "boot.ver" : "game.ver", step.Version);
            }
            return files;
        }

        private static void CheckWritable(string gameFolder)
        {
            string probe = Path.Combine(gameFolder, "zodiark-write-test.tmp");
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

        private const int MaxDepth = 10;

        public PatchSource(string location) : this(location, null) { }

        public PatchSource(string location, Func<bool> cancelled)
        {
            location = (location ?? "").Trim().Trim('"');
            try
            {
                if (Directory.Exists(location))
                {
                    Search(location, 0, cancelled);
                }
                else if (File.Exists(location))
                {
                    archive = ZipFile.OpenRead(location);
                    foreach (ZipArchiveEntry entry in archive.Entries)
                    {
                        string name = entry.Name;
                        if (!name.StartsWith("D", StringComparison.OrdinalIgnoreCase) || !name.EndsWith(".patch", StringComparison.OrdinalIgnoreCase)) continue;
                        ZipArchiveEntry other;
                        if (!entries.TryGetValue(name, out other) || !HasOfficialSize(name, other.Length)) entries[name] = entry;
                    }
                }
                else
                {
                    throw new PatchException("The patch location does not exist. Choose the folder or the zip file that holds your patch files.");
                }
            }
            catch (ArgumentException e)
            {
                // .NET gives up on the whole archive when one entry has a name Windows does not allow.
                Dispose();
                throw new PatchException("The zip archive holds a file with a name Windows does not allow. Unpack it and choose the folder instead.", e);
            }
            catch (InvalidDataException e)
            {
                Dispose();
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
            {
                Dispose();
                throw new PatchException("No patch files (D....patch) were found there.");
            }
        }

        /// <summary>
        /// Looks through a folder and its subfolders. A subfolder that cannot be read is skipped (every
        /// drive and every Documents folder has one); the limit in depth ends folders that contain themselves.
        /// </summary>
        private void Search(string folder, int depth, Func<bool> cancelled)
        {
            if (cancelled != null && cancelled()) throw new OperationCanceledException();
            string[] found, folders;
            try
            {
                found = Directory.GetFiles(folder, "D*.patch");
                folders = depth < MaxDepth ? Directory.GetDirectories(folder) : new string[0];
            }
            catch (Exception e)
            {
                if (depth == 0 || !(e is UnauthorizedAccessException || e is IOException)) throw;
                return;
            }
            foreach (string path in found)
            {
                string name = Path.GetFileName(path), other;
                if (!name.EndsWith(".patch", StringComparison.OrdinalIgnoreCase)) continue;
                if (!files.TryGetValue(name, out other) || !HasOfficialSize(name, new FileInfo(other).Length)) files[name] = path;
            }
            foreach (string sub in folders) Search(sub, depth + 1, cancelled);
        }

        /// <summary>Of several copies of a patch, one of the right size is kept.</summary>
        private static bool HasOfficialSize(string name, long size)
        {
            long expected;
            return !GameUpdater.PatchSizes.TryGetValue(name, out expected) || size == expected;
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
