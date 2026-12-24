using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace ZodiarkLauncher
{
    /// <summary>
    /// The part of the self-test that needs files or a login page: it works in a folder of its own in
    /// the temporary folder and with small web servers on 127.0.0.1. Settings and game are not touched.
    /// </summary>
    internal static class FileTests
    {
        private const string Session = "0123456789abcdef0123456789abcdef0123456789abcdef01234567";

        public static bool Run(string name, Func<string, bool> test, Func<string, bool, bool> check)
        {
            string root = Path.Combine(Path.GetTempPath(), "zodiark-selftest-" + Guid.NewGuid().ToString("N"));
            bool passed = false;
            string note = "";
            try
            {
                Directory.CreateDirectory(root);
                passed = test(root);
            }
            catch (Exception e)
            {
                note = " (" + e.GetType().Name + ": " + e.Message + ")";
            }
            finally
            {
                try { Directory.Delete(root, true); } catch (Exception) { }
            }
            return check(name + note, passed);
        }

        // ---- Patches ----------------------------------------------------------------------------

        private static byte[] Number(uint n)
        {
            return new[] { (byte)(n >> 24), (byte)(n >> 16), (byte)(n >> 8), (byte)n };
        }

        private static byte[] Join(params byte[][] parts)
        {
            using (MemoryStream all = new MemoryStream())
            {
                foreach (byte[] part in parts) all.Write(part, 0, part.Length);
                return all.ToArray();
            }
        }

        private static byte[] Name(string path)
        {
            return Join(Number((uint)path.Length), Encoding.ASCII.GetBytes(path));
        }

        private static byte[] Block(string type, byte[] payload)
        {
            byte[] content = Join(Encoding.ASCII.GetBytes(type), payload);
            uint crc = 0xFFFFFFFFu;
            foreach (byte b in content)
            {
                crc ^= b;
                for (int k = 0; k < 8; k++) crc = (crc & 1) != 0 ? 0xEDB88320u ^ (crc >> 1) : crc >> 1;
            }
            return Join(Number((uint)payload.Length), content, Number(crc ^ 0xFFFFFFFFu));
        }

        /// <summary>A block that writes a file; claimedSize is the size the patch gives for it.</summary>
        private static byte[] WriteFile(string path, byte[] data, bool packed, uint claimedSize)
        {
            byte[] stored = data;
            if (packed)
            {
                using (MemoryStream target = new MemoryStream())
                {
                    using (DeflateStream deflate = new DeflateStream(target, CompressionMode.Compress, true)) deflate.Write(data, 0, data.Length);
                    stored = Join(new byte[] { 0x78, 0x9C }, target.ToArray(), new byte[4]);
                }
            }
            using (SHA1 sha = SHA1.Create())
            {
                return Block("ETRY", Join(Name(path), Number(1), new byte[] { (byte)'M', 0, 0, 0 }, new byte[20], sha.ComputeHash(data),
                    new byte[] { packed ? (byte)'Z' : (byte)'N', 0, 0, 0 }, Number((uint)stored.Length), Number(0), Number(claimedSize), stored));
            }
        }

        private static byte[] DeleteFile(string path)
        {
            return Block("ETRY", Join(Name(path), Number(1), new byte[] { (byte)'D', 0, 0, 0 }, new byte[40], new byte[] { (byte)'N', 0, 0, 0 }, new byte[12]));
        }

        private static byte[] Patch(params byte[][] blocks)
        {
            return Join(new byte[] { 0x91, (byte)'Z', (byte)'I', (byte)'P', (byte)'A', (byte)'T', (byte)'C', (byte)'H', 13, 10, 26, 10 }, Join(blocks));
        }

        /// <summary>The message the patch is refused with, or null when it was applied.</summary>
        private static string Apply(byte[] patch, string game)
        {
            try
            {
                using (MemoryStream input = new MemoryStream(patch)) ZiPatch.Apply(input, game, false, null, null);
                return null;
            }
            catch (PatchException e)
            {
                return e.Message;
            }
        }

        private static string Contents(string folder)
        {
            List<string> all = new List<string>();
            foreach (string d in Directory.GetDirectories(folder, "*", SearchOption.AllDirectories)) all.Add(d.Substring(folder.Length));
            foreach (string f in Directory.GetFiles(folder, "*", SearchOption.AllDirectories)) all.Add(f.Substring(folder.Length) + "=" + File.ReadAllText(f));
            all.Sort(StringComparer.Ordinal);
            return string.Join("|", all.ToArray());
        }

        private static string FakeGame(string root)
        {
            string game = Path.Combine(root, "game");
            Directory.CreateDirectory(Path.Combine(game, "data", "AD"));
            File.WriteAllText(Path.Combine(game, "data", "keep.dat"), "keep");
            File.WriteAllText(Path.Combine(game, "data", "AD", "old.dat"), "old");
            return game;
        }

        public static bool SoundPatch(string root)
        {
            string game = FakeGame(root);
            new DirectoryInfo(Path.Combine(game, "data", "AD")).Attributes |= FileAttributes.ReadOnly;
            byte[] text = Encoding.ASCII.GetBytes("new content");
            string refused = Apply(Patch(Block("FHDR", new byte[8]), WriteFile("data/new/a.dat", text, true, 11), WriteFile("data/keep.dat", text, false, 11),
                DeleteFile("data/AD/old.dat"), Block("DELD", Join(Name("data/AD"), new byte[8])), Block("ADIR", Join(Name("empty"), new byte[8]))), game);
            return refused == null && Contents(game) == "\\data|\\data\\keep.dat=new content|\\data\\new|\\data\\new\\a.dat=new content|\\empty";
        }

        /// <summary>Flips every single bit of a patch in turn: none may change anything but the files the patch is about.</summary>
        public static bool DamagedPatch(string root)
        {
            string game = FakeGame(root);
            Directory.CreateDirectory(Path.Combine(game, "data", "AD", "65"));      // empty, and one bit away from "64"
            string before = Contents(game);
            byte[] text = Encoding.ASCII.GetBytes("x");
            foreach (byte[] block in new[] { Block("ADIR", Join(Name("data/new"), new byte[8])), Block("DELD", Join(Name("data/AD/64"), new byte[8])), Block("DELD", Join(Name("data/AD"), new byte[8])),
                WriteFile("data/new.dat", text, false, 1), DeleteFile("data/none.dat") })
            {
                byte[] patch = Patch(block);
                for (int bit = 12 * 8; bit < patch.Length * 8; bit++)
                {
                    byte[] damaged = (byte[])patch.Clone();
                    damaged[bit / 8] ^= (byte)(1 << (bit % 8));
                    if (Apply(damaged, game) == null || Contents(game) != before) return false;
                }
            }
            return true;
        }

        public static bool HostilePatch(string root)
        {
            string game = FakeGame(root);
            string before = Contents(game);
            byte[] big = new byte[300000];
            bool refused = true;
            foreach (string path in new[] { "./", "data/../", "../game", "..", "C:/Windows", "/x" })
                refused &= Apply(Patch(Block("DELD", Join(Name(path), new byte[8]))), game) != null;
            refused &= Apply(Patch(WriteFile("../out.dat", new byte[1], false, 1)), game) != null;
            refused &= Apply(Patch(WriteFile("data/keep.dat", big, true, 3)), game) != null;          // unpacks to more than it says
            // A full folder stays, whatever the patch says.
            return Apply(Patch(Block("DELD", Join(Name("data"), new byte[8]))), game) == null && refused && Contents(game) == before && Directory.GetFiles(root).Length == 0;
        }

        /// <summary>A damaged second patch must be found before the first one is applied.</summary>
        public static bool AllCheckedFirst(string root)
        {
            string game = FakeGame(root), patches = Path.Combine(root, "patches");
            string before = Contents(game);
            Directory.CreateDirectory(patches);
            byte[] first = Patch(WriteFile("data/one.dat", new byte[] { 65 }, false, 1)), second = Patch(WriteFile("data/two.dat", new byte[] { 66 }, false, 1));
            List<GameUpdater.Step> steps = new List<GameUpdater.Step> { new GameUpdater.Step { Version = "test1" }, new GameUpdater.Step { Version = "test2" } };
            File.WriteAllBytes(Path.Combine(patches, "Dtest1.patch"), first);
            byte[] damaged = (byte[])second.Clone();
            damaged[30] ^= 1;
            File.WriteAllBytes(Path.Combine(patches, "Dtest2.patch"), damaged);

            bool refused = false;
            using (PatchSource source = new PatchSource(patches))
            {
                try { GameUpdater.Run(game, source, steps, false, null, null); }
                catch (PatchException e) { refused = e.Message.StartsWith("Dtest2.patch: ") && Contents(game) == before; }
            }
            File.WriteAllBytes(Path.Combine(patches, "Dtest2.patch"), second);
            using (PatchSource source = new PatchSource(patches))
            {
                return refused && GameUpdater.Run(game, source, steps, false, null, null) == 2 && File.ReadAllText(Path.Combine(game, "data", "two.dat")) == "B"
                    && GameUpdater.ReadVersion(game, "game.ver") == "test2" && Directory.GetFiles(game).Length == 1;
            }
        }

        public static bool MissingGameProgram(string root)
        {
            File.WriteAllText(Path.Combine(root, "boot.ver"), GameUpdater.LatestBootVersion);
            File.WriteAllText(Path.Combine(root, "game.ver"), GameUpdater.LatestGameVersion);
            List<GameUpdater.Step> repair = GameUpdater.Plan(root);
            File.WriteAllText(Path.Combine(root, GameLauncher.GameExeName), "");
            bool nothingToDo = GameUpdater.Plan(root).Count == 0 && GameUpdater.IsUpToDate(root);
            File.WriteAllText(Path.Combine(root, "game.ver"), "2012.11.01.0000");
            try { GameUpdater.Plan(root); return false; }
            catch (PatchException) { return repair.Count == 1 && repair[0].Version == GameUpdater.LatestGameVersion && nothingToDo; }
        }

        public static bool BadNameInZip(string root)
        {
            string zip = Path.Combine(root, "a.zip");
            using (ZipArchive archive = new ZipArchive(File.Create(zip), ZipArchiveMode.Create))
                using (Stream s = archive.CreateEntry("Dgood.patch").Open()) s.WriteByte(1);
            byte[] bytes = File.ReadAllBytes(zip);
            for (int i = 0; i < bytes.Length - 5; i++)
                if (bytes[i] == 'D' && bytes[i + 1] == 'g') bytes[i + 1] = (byte)'|';
            File.WriteAllBytes(zip, bytes);
            try { new PatchSource(zip).Dispose(); return false; }
            catch (PatchException) { File.Delete(zip); return !File.Exists(zip); }       // and it is not left locked
        }

        public static bool OneUpdateAtATime(string root)
        {
            using (new FileStream(Path.Combine(root, "zodiark-update.lock"), FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            {
                File.WriteAllBytes(Path.Combine(root, "Dx.patch"), new byte[1]);
                using (PatchSource source = new PatchSource(root))
                {
                    try { GameUpdater.Update(root, source, null, null); return false; }
                    catch (PatchException e) { return e.Message.StartsWith("Another launcher"); }
                }
            }
        }

        public static bool BestCopyIsUsed(string root)
        {
            // The boot patch's real size, once right and twice wrong, wherever the search meets it first.
            const string name = "D2010.09.18.0000.patch";
            foreach (string folder in new[] { "a", "b", "c" })
            {
                Directory.CreateDirectory(Path.Combine(root, folder));
                using (FileStream f = File.Create(Path.Combine(root, folder, name))) f.SetLength(folder == "b" ? GameUpdater.PatchSizes[name] : 100);
            }
            using (PatchSource source = new PatchSource(root)) return source.GetSize(name) == GameUpdater.PatchSizes[name];
        }

        // ---- Settings ---------------------------------------------------------------------------

        public static bool SettingsAreSaved(string root)
        {
            string file = Path.Combine(root, "sub", "settings.xml");
            new Settings { Username = "one" }.SaveTo(file);
            File.SetAttributes(file, FileAttributes.ReadOnly);
            new Settings { Username = "two" }.SaveTo(file);
            return File.ReadAllText(file).Contains("<Username>two</Username>") && Directory.GetFiles(Path.Combine(root, "sub")).Length == 1;
        }

        public static bool LockedPictureCostsNoSettings(string root)
        {
            string oldFolder = Path.Combine(root, "old"), newFolder = Path.Combine(root, "new");
            Directory.CreateDirectory(oldFolder);
            File.WriteAllText(Path.Combine(oldFolder, "settings.xml"), "mine");
            using (new FileStream(Path.Combine(oldFolder, "banner.png"), FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            {
                try { Settings.TakeOver(oldFolder, newFolder); } catch (IOException) { }
            }
            return File.ReadAllText(Path.Combine(newFolder, "settings.xml")) == "mine";
        }

        // ---- Signing in -------------------------------------------------------------------------

        public static bool Redirects()
        {
            Uri http = new Uri("http://example.org/login"), https = new Uri("https://example.org/login");
            return Redirect(http, 301, "/login/") == "send http://example.org/login/"
                && Redirect(http, 302, "https://example.org/login") == "send https://example.org/login"
                && Redirect(http, 302, "done.php") == "read http://example.org/done.php"
                && Redirect(https, 303, "done.php") == "read https://example.org/done.php"
                && Redirect(https, 307, "/other.php") == "send https://example.org/other.php"
                && Redirect(https, 307, "http://example.org/login") == "refused"
                && Redirect(http, 307, "http://example.com/login") == "refused"
                && Redirect(http, 308, "https://example.com/login") == "refused"
                && Redirect(http, 301, "http://example.org:8080/login") == "refused"
                && Redirect(http, 301, "ffxiv://x") == "refused"
                && Redirect(http, 301, null) == "refused";
        }

        private static string Redirect(Uri from, int status, string location)
        {
            bool send;
            try
            {
                Uri target = LoginClient.FollowRedirect(from, status, location, out send);
                return (send ? "send " : "read ") + target.AbsoluteUri;
            }
            catch (LoginException) { return "refused"; }
        }

        /// <summary>A web server on 127.0.0.1 that gives one fixed answer and keeps what it was sent.</summary>
        private sealed class Server : IDisposable
        {
            private readonly TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
            private readonly Func<string, string> answer;
            public string Received = "";
            public int Port;

            public Server(Func<string, string> answer)
            {
                this.answer = answer;
                listener.Start();
                Port = ((IPEndPoint)listener.LocalEndpoint).Port;
                Thread thread = new Thread(Serve);
                thread.IsBackground = true;
                thread.Start();
            }

            private void Serve()
            {
                try
                {
                    while (true)
                    {
                        using (TcpClient client = listener.AcceptTcpClient())
                        using (NetworkStream stream = client.GetStream())
                        {
                            StringBuilder text = new StringBuilder();
                            byte[] buffer = new byte[4096];
                            stream.ReadTimeout = 5000;
                            bool continued = false;
                            while (true)
                            {
                                string soFar = text.ToString();
                                int end = soFar.IndexOf("\r\n\r\n", StringComparison.Ordinal);
                                if (end >= 0)
                                {
                                    int at = soFar.IndexOf("Content-Length: ", StringComparison.OrdinalIgnoreCase);
                                    int length = at < 0 ? 0 : int.Parse(soFar.Substring(at + 16, soFar.IndexOf('\r', at) - at - 16));
                                    if (soFar.Length >= end + 4 + length) break;
                                    if (!continued && soFar.IndexOf("100-continue", StringComparison.OrdinalIgnoreCase) >= 0)
                                    {
                                        byte[] go = Encoding.ASCII.GetBytes("HTTP/1.1 100 Continue\r\n\r\n");
                                        stream.Write(go, 0, go.Length);
                                        continued = true;
                                    }
                                }
                                int read = stream.Read(buffer, 0, buffer.Length);
                                if (read == 0) break;
                                text.Append(Encoding.ASCII.GetString(buffer, 0, read));
                            }
                            Received += text;
                            byte[] reply = Encoding.UTF8.GetBytes(answer(text.ToString()));
                            stream.Write(reply, 0, reply.Length);
                        }
                    }
                }
                catch (Exception) { }     // closed
            }

            public void Dispose() { listener.Stop(); }
        }

        private static string Page(string status, string headers, string body)
        {
            return "HTTP/1.1 " + status + "\r\nConnection: close\r\nContent-Length: " + Encoding.UTF8.GetByteCount(body) + "\r\n" + headers + "\r\n" + body;
        }

        /// <summary>The session id, or the message the sign-in fails with.</summary>
        private static string SignIn(Server server)
        {
            try { return LoginClient.Login("http://127.0.0.1:" + server.Port + "/login", "Tom & J\u00FCrgen", "a+b %"); }
            catch (LoginException e) { return e.Message; }
        }

        public static bool PasswordStaysWithTheServer(string root)
        {
            const string form = "username=Tom+%26+J%C3%BCrgen&password=a%2Bb+%25&login=";
            string success = Page("200 OK", "", "<x-sqexauth sid=\"" + Session + "\" />");
            using (Server other = new Server(delegate { return success; }))
            using (Server away = new Server(delegate { return Page("307 Temporary Redirect", "Location: http://localhost:" + other.Port + "/login\r\n", ""); }))
            using (Server slash = new Server(delegate(string request) { return request.StartsWith("POST /login/ ") ? success : Page("301 Moved Permanently", "Location: /login/\r\n", ""); }))
            using (Server circle = new Server(delegate { return Page("301 Moved Permanently", "Location: /login\r\n", ""); }))
            {
                return SignIn(other) == Session && other.Received.EndsWith(form) && Clear(other)
                    && SignIn(away).StartsWith("The login page has moved to http://localhost:" + other.Port + "/login.") && other.Received == ""
                    && SignIn(slash) == Session && slash.Received.EndsWith(form)
                    && SignIn(circle).StartsWith("The login page keeps redirecting");
            }
        }

        private static bool Clear(Server server) { server.Received = ""; return true; }

        public static bool ServerTroubleIsNamed(string root)
        {
            using (Server database = new Server(delegate { return Page("200 OK", "", "Error while connecting to the database"); }))
            using (Server refuses = new Server(delegate { return Page("403 Forbidden", "", "<p>no</p>"); }))
            using (Server endless = new Server(delegate { return Page("200 OK", "", new string('x', 3 << 20)); }))
            using (Server slow = new Server(delegate { return Page("200 OK", "", Repeat("<x-sqexauth ", 60000)); }))
            using (Server chatty = new Server(delegate { return Page("200 OK", "", "<p class=\"errorMessage\">" + new string('y', 5000) + "</p>"); }))
            {
                using (Server packed = new Server(delegate { return Page("200 OK", "", "\u001F\uFFFD\u0008\u0000abc"); }))
                {
                    if (!SignIn(packed).StartsWith("The page answered, but it did not return")) return false;
                }
                return SignIn(database) == "The server answered: Error while connecting to the database"
                    && SignIn(refuses).StartsWith("The login page answered with an error (HTTP 403). The web server refuses this PC")
                    && SignIn(endless).StartsWith("The page answered with far more")
                    && SignIn(slow).StartsWith("The page answered with something that is not")
                    && SignIn(chatty).Length < 320;
            }
        }

        private static string Repeat(string text, int count)
        {
            StringBuilder all = new StringBuilder(text.Length * count);
            for (int i = 0; i < count; i++) all.Append(text);
            return all.ToString();
        }
    }
}
