using System;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

[assembly: AssemblyTitle("Zodiark Launcher")]
[assembly: AssemblyDescription("Launcher for FINAL FANTASY XIV 1.23b private servers")]
[assembly: AssemblyProduct("Zodiark Launcher")]
[assembly: AssemblyVersion("1.2.0.0")]
[assembly: AssemblyFileVersion("1.2.0.0")]

namespace ZodiarkLauncher
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length >= 1 && args[0] == "--selftest")
            {
                return SelfTest(args.Length >= 2 ? args[1] : null);
            }

            if (args.Length >= 2 && args[0] == "--makeart")
            {
                // Used by build.bat: the icon and the installer's pictures are drawn by the launcher itself,
                // so these images are not kept in the repository.
                Art.WriteBuildArt(args[1]);
                return 0;
            }

            if (args.Length >= 2 && args[0] == "--makebanner")
            {
                // Draws the README banners (docs\banner-light.png and banner-dark.png), the only images kept in the repository.
                Art.WriteReadmeBanners(args[1]);
                return 0;
            }

            if (args.Length >= 2 && args[0] == "--checkgame")
            {
                return CheckGame(args[1], args.Length >= 3 ? args[2] : null);
            }

            if (args.Length >= 2 && args[0] == "--checkpatches")
            {
                return RunPatches(null, args[1], args.Length >= 3 ? args[2] : null);
            }

            if (args.Length >= 3 && args[0] == "--patch")
            {
                return RunPatches(args[1], args[2], args.Length >= 4 ? args[3] : null);
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm(Settings.Load()));
            return 0;
        }

        /// <summary>
        /// Checks the parts that can be checked without a game or a server. Exit code 0 = all passed.
        /// With a file name, the results are also written to that file.
        /// </summary>
        private static int SelfTest(string reportPath)
        {
            StringBuilder report = new StringBuilder();
            bool ok = true;

            ok &= Check(report, "Blowfish test vector", Blowfish.SelfTest());

            // The launch argument must decrypt back to the expected text with the key the client derives.
            const string session = "0123456789abcdef0123456789abcdef0123456789abcdef01234567";
            const uint tick = 0x12345678;
            string argument = GameLauncher.BuildArgument(session, tick);
            bool framed = argument.StartsWith("sqex0002") && argument.EndsWith("!////");
            string decoded = "";
            if (framed)
            {
                string body = argument.Substring(8, argument.Length - 13).Replace('-', '+').Replace('_', '/');
                byte[] data = Convert.FromBase64String(body);
                new Blowfish(Encoding.ASCII.GetBytes("12340000")).DecipherLittleEndian(data);
                decoded = Encoding.ASCII.GetString(data).TrimEnd('\0');
            }
            ok &= Check(report, "Launch argument round trip",
                decoded == " T =305419896 /LANG =en-us /REGION =2 /SERVER_UTC =1356916742 /SESSION_ID =" + session);

            ok &= Check(report, "Session id from redirect script",
                LoginClient.ExtractSessionId("<script>window.location=\"ffxiv://login_success?sessionId=" + session + "\";</script>") == session);
            ok &= Check(report, "Session id from x-sqexauth tag",
                LoginClient.ExtractSessionId("<x-sqexauth sid=\"" + session + "\" lang=\"en-us\" region=\"2\" utc=\"1\" />") == session);
            ok &= Check(report, "No session id on a failed login",
                LoginClient.ExtractSessionId("<p class=\"errorMessage\">Incorrect password.</p>") == null);
            ok &= Check(report, "Error text (quoted class)",
                LoginClient.ExtractError("<p class=\"errorMessage\">Incorrect password.</p>") == "Incorrect password.");
            ok &= Check(report, "Error text (unquoted class)",
                LoginClient.ExtractError("<p class=errorText>Incorrect username.</p>") == "Incorrect username.");
            ok &= Check(report, "No error text on an empty error element",
                LoginClient.ExtractError("<p class=\"errorMessage\"></p>") == null);

            ok &= Check(report, "Core limit keeps the lowest cores", GameLauncher.LowestBits(0xFFFFFFFF, 8) == 0xFF);
            ok &= Check(report, "Core limit respects an existing mask", GameLauncher.LowestBits(0xF0F0, 6) == 0x30F0);

            ok &= Check(report, "Patch paths stay inside the game folder", PatchPathRefused("..\\outside.txt") && PatchPathRefused("C:\\outside.txt")
                && ZiPatch.Resolve("C:\\Game", "client/script/a.lpb") == "C:\\Game\\client\\script\\a.lpb");
            ok &= Check(report, "Version numbers are recognised",
                GameUpdater.LooksLikeVersion("2012.09.19.0001") && !GameUpdater.LooksLikeVersion("1.23b") && GameUpdater.GameVersions.Length == 51
                && GameUpdater.GameVersions[50] == GameUpdater.LatestGameVersion);

            bool sizesComplete = GameUpdater.PatchSizes.Count == 52;
            foreach (GameUpdater.Step step in GameUpdater.FullPlan()) sizesComplete &= GameUpdater.PatchSizes.ContainsKey(step.FileName);
            ok &= Check(report, "Every patch has a known size", sizesComplete && GameUpdater.PatchSizes["D2012.09.19.0001.patch"] > 0);

            ok &= Check(report, "Plain http login is noticed only for other computers",
                LoginClient.PlainHttpServer("http://192.168.1.20/login.php") == "192.168.1.20"
                && LoginClient.PlainHttpServer("http://Example.org:8080/login.php") == "example.org:8080"
                && LoginClient.PlainHttpServer("http://127.0.0.1/login.php") == null
                && LoginClient.PlainHttpServer("http://localhost/login.php") == null
                && LoginClient.PlainHttpServer("http://[::1]/login.php") == null
                && LoginClient.PlainHttpServer("http://[FE80::1]:8080/login.php") == "[fe80::1]:8080"
                && LoginClient.PlainHttpServer("https://example.org/login.php") == null
                && LoginClient.PlainHttpServer("not an address") == null);

            ok &= Check(report, "Settings of the old name are taken over once, and the old files stay", TakeOverWorks());

            if (reportPath != null) File.WriteAllText(reportPath, report.ToString());
            return ok ? 0 : 1;
        }

        /// <summary>
        /// Prepares the game in the given folder exactly as for a real start, but ends the process
        /// before it runs. Exit code 0 = this client can be started by the launcher.
        /// </summary>
        private static int CheckGame(string gameFolder, string reportPath)
        {
            string result;
            int code = 0;
            try
            {
                GameLauncher.Launch(gameFolder, "127.0.0.1", new string('0', 56), GameLauncher.CoreLimitThreshold - 1, true);
                result = "PASS  The game client was prepared and checked, including the core-limit fix (it was not run).";
            }
            catch (LaunchException e)
            {
                result = "FAIL  " + e.Message;
                code = 1;
            }
            if (reportPath != null) File.WriteAllText(reportPath, result + Environment.NewLine);
            return code;
        }

        /// <summary>
        /// Without a game folder: reads all 52 patches from the location and verifies every file in
        /// them, writing nothing. With a game folder: applies the patches that folder still needs.
        /// </summary>
        private static int RunPatches(string gameFolder, string location, string reportPath)
        {
            string result;
            int code = 0;
            try
            {
                using (PatchSource source = new PatchSource(location))
                {
                    bool checkOnly = gameFolder == null;
                    System.Collections.Generic.List<GameUpdater.Step> steps = checkOnly ? GameUpdater.FullPlan() : GameUpdater.Plan(gameFolder);
                    int files = GameUpdater.Run(gameFolder ?? "C:\\zodiark-check-only", source, steps, checkOnly, null, null);
                    result = "PASS  " + steps.Count + " patches " + (checkOnly ? "verified" : "applied") + ", " + files + " files " + (checkOnly ? "checked." : "written.");
                }
            }
            catch (Exception e)
            {
                result = "FAIL  " + e.Message;
                code = 1;
            }
            if (reportPath != null) File.WriteAllText(reportPath, result + Environment.NewLine);
            return code;
        }

        /// <summary>Tries Settings.TakeOver in a temporary folder; the real settings are not touched.</summary>
        private static bool TakeOverWorks()
        {
            string root = Path.Combine(Path.GetTempPath(), "zodiark-selftest-" + Guid.NewGuid().ToString("N"));
            string oldFolder = Path.Combine(root, "old"), newFolder = Path.Combine(root, "new");
            string oldFile = Path.Combine(oldFolder, "settings.xml"), newFile = Path.Combine(newFolder, "settings.xml");
            try
            {
                Settings.TakeOver(oldFolder, newFolder);
                bool nothingToTake = !Directory.Exists(newFolder);

                Directory.CreateDirectory(oldFolder);
                File.WriteAllText(oldFile, "first");
                File.WriteAllText(Path.Combine(oldFolder, "banner.png"), "picture");
                Settings.TakeOver(oldFolder, newFolder);
                bool taken = File.ReadAllText(newFile) == "first" && File.ReadAllText(Path.Combine(newFolder, "banner.png")) == "picture"
                    && File.ReadAllText(oldFile) == "first";

                // Once there are settings under the new name, the old ones are never looked at again.
                File.WriteAllText(oldFile, "second");
                File.Delete(Path.Combine(newFolder, "banner.png"));
                Settings.TakeOver(oldFolder, newFolder);
                return nothingToTake && taken && File.ReadAllText(newFile) == "first" && !File.Exists(Path.Combine(newFolder, "banner.png"));
            }
            catch (Exception)
            {
                return false;
            }
            finally
            {
                try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch (Exception) { }
            }
        }

        private static bool PatchPathRefused(string path)
        {
            try { ZiPatch.Resolve("C:\\Game", path); return false; }
            catch (PatchException) { return true; }
        }

        private static bool Check(StringBuilder report, string name, bool passed)
        {
            report.AppendLine((passed ? "PASS  " : "FAIL  ") + name);
            return passed;
        }
    }
}
