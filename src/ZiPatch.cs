using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace ZodiarkLauncher
{
    internal sealed class PatchException : Exception
    {
        public PatchException(string message) : base(message) { }
        public PatchException(string message, Exception inner) : base(message, inner) { }
    }

    /// <summary>
    /// Applies one official FINAL FANTASY XIV 1.x patch file ("ZiPatch", *.patch) to a game folder.
    ///
    /// Layout, as found in the patch files themselves (all numbers big-endian):
    ///   12-byte signature (0x91 "ZIPATCH" CR LF 0x1A LF), then blocks until the end of the file.
    ///   A block is: payload size (4), a 4-letter name, the payload, and a CRC-32 of name + payload.
    ///     FHDR  summary of the patch (not needed to apply it)
    ///     APLY  options (not needed to apply it)
    ///     ADIR / DELD  path length, path: create / remove a directory
    ///     ETRY  path length, path, item count, items: one file
    ///   An ETRY item is: mode (4), SHA-1 before (20), SHA-1 after (20), compression (4: 'N' stored,
    ///   'Z' zlib), stored size, previous size, new size, then "stored size" bytes of data. A file
    ///   is always carried whole. Items without data describe older versions of the file, except
    ///   mode 'D' with an empty new SHA-1, which removes the file.
    ///
    /// Every block is checked against its CRC-32, and every file against the SHA-1 and size the
    /// patch gives for it. A block is carried out only after its CRC-32 was right: a damaged name
    /// must not delete or overwrite something else. A file is written to one temporary file in the
    /// game folder and swapped in at that point, so a damaged patch never leaves a half-written game
    /// file or a stray folder behind.
    ///
    /// DELD removes a folder only when it is empty. The official patches always delete every file
    /// in a folder first, so nothing is left out by that, and no patch can take a full folder along.
    /// </summary>
    internal static class ZiPatch
    {
        private const string TempName = "zodiark-update.tmp";
        private const string TooLong = "A block in the patch file is longer than it says. The patch file is damaged.";

        /// <summary>Endings of the temporary files up to 1.2.0; a leftover of an interrupted update is removed when the file is written again.</summary>
        private static readonly string[] OldTempSuffixes = { ".calamity-new", ".zodiark-new" };

        public sealed class Result
        {
            public int FilesWritten;
            public int FilesDeleted;

            /// <summary>The files written in the game folder (empty with checkOnly).</summary>
            public readonly System.Collections.Generic.List<string> Paths = new System.Collections.Generic.List<string>();
        }

        /// <summary>
        /// Reads the patch from "input" and applies it under "gameFolder". With checkOnly nothing
        /// is written: the patch is read completely and every file in it is verified.
        /// "consumed" is called with the number of patch bytes read since the last call.
        /// </summary>
        public static Result Apply(Stream input, string gameFolder, bool checkOnly, Action<long> consumed, Func<bool> cancelled)
        {
            Result result = new Result();
            CountingReader reader = new CountingReader(input, consumed);

            byte[] header = reader.ReadBytes(12);
            if (header[0] != 0x91 || Encoding.ASCII.GetString(header, 1, 7) != "ZIPATCH")
                throw new PatchException("This is not a FINAL FANTASY XIV 1.x patch file.");

            uint size;
            while (reader.TryReadUInt32(out size))
            {
                if (cancelled != null && cancelled()) throw new OperationCanceledException();

                reader.BeginChecksum();
                string block = Encoding.ASCII.GetString(reader.ReadBytes(4));
                reader.Limit = reader.Position + size;

                string newFolder = null, oldFolder = null;
                FileChange file = null;
                try
                {
                    switch (block)
                    {
                        case "FHDR":
                        case "APLY":
                        case "APFS":
                            break;
                        case "ADIR":
                            newFolder = Resolve(gameFolder, reader.ReadPath());
                            break;
                        case "DELD":
                            oldFolder = Resolve(gameFolder, reader.ReadPath());
                            break;
                        case "ETRY":
                            file = new FileChange();
                            ReadFile(reader, gameFolder, checkOnly, file, result);
                            break;
                        default:
                            throw new PatchException("The patch file contains an unknown block. It may be damaged.");
                    }

                    reader.Skip(reader.Limit - reader.Position);
                    reader.Limit = long.MaxValue;
                    uint actual = reader.EndChecksum();
                    if (reader.ReadUInt32() != actual) throw new PatchException("A block in the patch file does not match its checksum. The patch file is damaged.");

                    // Only now is the block known to be sound; nothing before this line changes a game file.
                    if (!checkOnly)
                    {
                        if (newFolder != null) Directory.CreateDirectory(newFolder);
                        if (oldFolder != null) RemoveEmptyFolder(oldFolder);
                        if (file != null) CarryOut(file, result);
                    }
                }
                catch
                {
                    if (file != null) DeleteQuietly(file.TempPath);
                    throw;
                }
            }
            reader.Flush();
            return result;
        }

        /// <summary>What an ETRY block does to its file, kept until the block has been checked.</summary>
        private sealed class FileChange
        {
            public string Path;
            public string TempPath;     // the new content, already written and checked; null when there is none
            public bool Delete;
        }

        private static void CarryOut(FileChange file, Result result)
        {
            if (file.TempPath != null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file.Path));
                Replace(file.TempPath, file.Path);
                foreach (string suffix in OldTempSuffixes) DeleteQuietly(file.Path + suffix);
                result.Paths.Add(file.Path);
            }
            if (file.Delete && File.Exists(file.Path))
            {
                File.SetAttributes(file.Path, FileAttributes.Normal);
                File.Delete(file.Path);
            }
        }

        private static void RemoveEmptyFolder(string path)
        {
            if (!Directory.Exists(path)) return;
            using (System.Collections.Generic.IEnumerator<string> inside = Directory.EnumerateFileSystemEntries(path).GetEnumerator())
            {
                if (inside.MoveNext()) return;
            }
            new DirectoryInfo(path).Attributes = FileAttributes.Directory;      // a read-only folder cannot be deleted
            Directory.Delete(path);
        }

        private static void ReadFile(CountingReader reader, string gameFolder, bool checkOnly, FileChange file, Result result)
        {
            string relativePath = reader.ReadPath();
            string path = Resolve(gameFolder, relativePath);
            file.Path = path;
            uint items = reader.ReadUInt32();

            for (uint i = 0; i < items; i++)
            {
                byte mode = reader.ReadBytes(4)[0];
                reader.Skip(20);                                 // SHA-1 of the file before
                byte[] newHash = reader.ReadBytes(20);
                byte compression = reader.ReadBytes(4)[0];
                uint storedSize = reader.ReadUInt32();
                reader.Skip(4);                                  // size of the file before
                uint newSize = reader.ReadUInt32();

                if (storedSize == 0)
                {
                    // 'D' on the last item with no new content: the file is removed.
                    if (mode == (byte)'D' && i == items - 1 && IsZero(newHash))
                    {
                        file.Delete = true;
                        result.FilesDeleted++;
                    }
                    continue;
                }

                if (compression != (byte)'N' && compression != (byte)'Z')
                    throw new PatchException("Unknown compression in the patch for " + relativePath + ". The patch file may be damaged.");

                if (storedSize > reader.Limit - reader.Position) throw new PatchException(TooLong);

                string tempPath = Path.Combine(gameFolder, TempName);
                if (!checkOnly) file.TempPath = tempPath;

                byte[] actualHash;
                long actualSize;
                try
                {
                    using (Stream output = checkOnly ? Stream.Null : CreateFile(tempPath))
                    using (SHA1 sha = SHA1.Create())
                    {
                        Stream data = new BoundedStream(reader, storedSize);
                        if (compression == (byte)'Z')
                        {
                            // zlib wrapper: 2 header bytes, the deflate data, 4 checksum bytes.
                            data.ReadByte();
                            data.ReadByte();
                            using (DeflateStream inflate = new DeflateStream(data, CompressionMode.Decompress, true))
                            {
                                actualSize = Copy(inflate, output, sha, newSize);
                            }
                        }
                        else
                        {
                            actualSize = Copy(data, output, sha, newSize);
                        }
                        // Whatever the decompressor left unread still belongs to this item.
                        byte[] rest = new byte[4096];
                        while (data.Read(rest, 0, rest.Length) > 0) { }

                        sha.TransformFinalBlock(new byte[0], 0, 0);
                        actualHash = sha.Hash;
                    }

                    if (actualSize != newSize || !Same(actualHash, newHash))
                        throw new PatchException("The data for " + relativePath + " does not match its checksum. The patch file is damaged.");
                }
                catch (InvalidDataException e)
                {
                    throw new PatchException("The data for " + relativePath + " could not be unpacked. The patch file is damaged.", e);
                }
                result.FilesWritten++;
            }
        }

        /// <summary>Copies at most "expected" bytes and a little more: longer data is wrong and must not fill the disk.</summary>
        private static long Copy(Stream from, Stream to, HashAlgorithm hash, long expected)
        {
            byte[] buffer = new byte[81920];
            long total = 0;
            int read;
            while (total <= expected && (read = from.Read(buffer, 0, buffer.Length)) > 0)
            {
                hash.TransformBlock(buffer, 0, read, null, 0);
                to.Write(buffer, 0, read);
                total += read;
            }
            return total;
        }

        /// <summary>Opens a file for writing; retries briefly, because Explorer or a virus scanner may hold it.</summary>
        private static Stream CreateFile(string path)
        {
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    if (File.Exists(path)) File.SetAttributes(path, FileAttributes.Normal);
                    return new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 81920);
                }
                catch (IOException)
                {
                    if (attempt == 5) throw;
                    Thread.Sleep(1000);
                }
            }
        }

        private static void Replace(string tempPath, string path)
        {
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    if (File.Exists(path))
                    {
                        File.SetAttributes(path, FileAttributes.Normal);
                        File.Delete(path);
                    }
                    File.Move(tempPath, path);
                    return;
                }
                catch (IOException)
                {
                    if (attempt == 5) throw;
                    Thread.Sleep(1000);
                }
            }
        }

        private static void DeleteQuietly(string path)
        {
            if (path == null) return;
            try
            {
                if (!File.Exists(path)) return;
                File.SetAttributes(path, FileAttributes.Normal);
                File.Delete(path);
            }
            catch (Exception) { }
        }

        /// <summary>Turns a path from the patch into a path inside the game folder, and refuses any other.</summary>
        internal static string Resolve(string gameFolder, string relativePath)
        {
            string root = Path.GetFullPath(gameFolder).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string full;
            try
            {
                if (relativePath.Length == 0 || Path.IsPathRooted(relativePath)) throw new ArgumentException();
                full = Path.GetFullPath(Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar)));
            }
            catch (Exception)
            {
                throw new PatchException("The patch names a file path that is not valid. The patch file may be damaged.");
            }
            if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase) || full.Length == root.Length)
                throw new PatchException("The patch names a file outside the game folder. It was refused.");
            return full;
        }

        private static bool IsZero(byte[] data)
        {
            foreach (byte b in data) if (b != 0) return false;
            return true;
        }

        private static bool Same(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        /// <summary>Sequential reader over a stream that may return short reads (a zip entry).</summary>
        private sealed class CountingReader
        {
            private readonly Stream stream;
            private readonly Action<long> consumed;
            private readonly byte[] scratch = new byte[4096];
            private long pending;
            private bool checksumming;
            private uint crc;
            private static readonly uint[] CrcTable = BuildCrcTable();

            public long Position { get; private set; }

            /// <summary>The position the current block ends at; reading past it means the block is damaged.</summary>
            public long Limit = long.MaxValue;

            private static uint[] BuildCrcTable()
            {
                uint[] table = new uint[256];
                for (uint n = 0; n < 256; n++)
                {
                    uint c = n;
                    for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
                    table[n] = c;
                }
                return table;
            }

            /// <summary>Starts a CRC-32 over everything read from here on.</summary>
            public void BeginChecksum()
            {
                crc = 0xFFFFFFFFu;
                checksumming = true;
            }

            public uint EndChecksum()
            {
                checksumming = false;
                return crc ^ 0xFFFFFFFFu;
            }

            public CountingReader(Stream stream, Action<long> consumed)
            {
                this.stream = stream;
                this.consumed = consumed;
            }

            public int Read(byte[] buffer, int offset, int count)
            {
                int read = stream.Read(buffer, offset, count);
                Position += read;
                if (checksumming)
                {
                    uint c = crc;
                    for (int i = offset; i < offset + read; i++) c = CrcTable[(c ^ buffer[i]) & 0xFF] ^ (c >> 8);
                    crc = c;
                }
                pending += read;
                if (pending >= 1 << 20) Flush();
                return read;
            }

            public void Flush()
            {
                if (pending > 0 && consumed != null) consumed(pending);
                pending = 0;
            }

            private void ReadExact(byte[] buffer, int count)
            {
                if (count > Limit - Position) throw new PatchException(TooLong);
                int done = 0;
                while (done < count)
                {
                    int read = Read(buffer, done, count - done);
                    if (read == 0) throw new PatchException("The patch file ends too early. It is incomplete or damaged.");
                    done += read;
                }
            }

            /// <summary>Reads the next block size; false at a clean end of the file.</summary>
            public bool TryReadUInt32(out uint value)
            {
                value = 0;
                int done = Read(scratch, 0, 4);
                if (done == 0) return false;
                while (done < 4)
                {
                    int read = Read(scratch, done, 4 - done);
                    if (read == 0) throw new PatchException("The patch file ends too early. It is incomplete or damaged.");
                    done += read;
                }
                value = ((uint)scratch[0] << 24) | ((uint)scratch[1] << 16) | ((uint)scratch[2] << 8) | scratch[3];
                return true;
            }

            public byte[] ReadBytes(int count)
            {
                byte[] buffer = new byte[count];
                ReadExact(buffer, count);
                return buffer;
            }

            public void Skip(long count)
            {
                while (count > 0)
                {
                    int step = (int)Math.Min(count, scratch.Length);
                    ReadExact(scratch, step);
                    count -= step;
                }
            }

            public uint ReadUInt32()
            {
                ReadExact(scratch, 4);
                return ((uint)scratch[0] << 24) | ((uint)scratch[1] << 16) | ((uint)scratch[2] << 8) | scratch[3];
            }

            public string ReadPath()
            {
                uint length = ReadUInt32();
                if (length == 0 || length > 1024) throw new PatchException("The patch file contains a file name that is not valid. It may be damaged.");
                return Encoding.ASCII.GetString(ReadBytes((int)length));
            }
        }

        /// <summary>The next "length" bytes of the reader, as a read-only stream.</summary>
        private sealed class BoundedStream : Stream
        {
            private readonly CountingReader reader;
            private long remaining;

            public BoundedStream(CountingReader reader, long length)
            {
                this.reader = reader;
                remaining = length;
            }

            public override int Read(byte[] buffer, int offset, int count)
            {
                if (remaining == 0 || count == 0) return 0;
                int read = reader.Read(buffer, offset, (int)Math.Min(count, remaining));
                if (read == 0) throw new PatchException("The patch file ends too early. It is incomplete or damaged.");
                remaining -= read;
                return read;
            }

            public override bool CanRead { get { return true; } }
            public override bool CanSeek { get { return false; } }
            public override bool CanWrite { get { return false; } }
            public override long Length { get { throw new NotSupportedException(); } }
            public override long Position { get { throw new NotSupportedException(); } set { throw new NotSupportedException(); } }
            public override void Flush() { }
            public override long Seek(long offset, SeekOrigin origin) { throw new NotSupportedException(); }
            public override void SetLength(long value) { throw new NotSupportedException(); }
            public override void Write(byte[] buffer, int offset, int count) { throw new NotSupportedException(); }
        }
    }
}
