using System;
using System.Collections.Generic;
using System.IO;
using System.Xml.Serialization;

namespace ZodiarkLauncher
{
    /// <summary>
    /// What the launcher remembers between runs. The password is never stored.
    /// Saved to %APPDATA%\ZodiarkLauncher\settings.xml. Up to 1.1.1 the launcher was called Calamity
    /// Launcher; what it saved under that name is copied on the first start.
    /// </summary>
    public sealed class Settings
    {
        public string ServerAddress = "127.0.0.1";
        public string LoginUrl = "";            // empty = http://<ServerAddress>/login.php
        public string Username = "";
        public string GameFolder = "";
        public string PatchLocation = "";
        public bool LimitCores = Environment.ProcessorCount >= GameLauncher.CoreLimitThreshold;
        public int CoreCount = 8;

        /// <summary>
        /// Servers (host:port) whose plain http:// login page the user agreed to send the password to.
        /// Asked once per server; see LoginClient.PlainHttpServer.
        /// </summary>
        public List<string> PlainHttpServers = new List<string>();

        public static string FilePath
        {
            get { return Path.Combine(AppDataFolder("ZodiarkLauncher"), "settings.xml"); }
        }

        private static string AppDataFolder(string name)
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), name);
        }

        /// <summary>
        /// Copies the settings, and a banner.png of the user's own, from the folder of the old name when
        /// there are no settings under the new name yet. The old folder is never changed.
        /// </summary>
        internal static void TakeOver(string oldFolder, string newFolder)
        {
            string oldFile = Path.Combine(oldFolder, "settings.xml"), newFile = Path.Combine(newFolder, "settings.xml");
            if (File.Exists(newFile) || !Directory.Exists(oldFolder)) return;

            // The settings first: a picture that cannot be copied must not cost them.
            if (File.Exists(oldFile))
            {
                Directory.CreateDirectory(newFolder);
                File.Copy(oldFile, newFile);
                File.SetAttributes(newFile, FileAttributes.Normal);
            }

            string oldBanner = Path.Combine(oldFolder, "banner.png"), newBanner = Path.Combine(newFolder, "banner.png");
            if (File.Exists(oldBanner) && !File.Exists(newBanner))
            {
                Directory.CreateDirectory(newFolder);
                File.Copy(oldBanner, newBanner);
            }
        }

        public static string DefaultLoginUrl(string serverAddress)
        {
            return "http://" + (serverAddress ?? "").Trim() + "/login.php";
        }

        public static Settings Load()
        {
            try
            {
                TakeOver(AppDataFolder("CalamityLauncher"), Path.GetDirectoryName(FilePath));
            }
            catch (Exception)
            {
                // Not being able to copy the old settings is not worth stopping for either.
            }
            try
            {
                if (File.Exists(FilePath))
                {
                    using (FileStream stream = File.OpenRead(FilePath))
                    {
                        Settings loaded = (Settings)new XmlSerializer(typeof(Settings)).Deserialize(stream);
                        if (loaded.CoreCount < 1 || loaded.CoreCount >= GameLauncher.CoreLimitThreshold) loaded.CoreCount = 8;
                        return loaded;
                    }
                }
            }
            catch (Exception)
            {
                // A damaged settings file is not worth stopping for: start with the defaults, and keep
                // the damaged one beside it, because the next save replaces it.
                try { File.Copy(FilePath, FilePath + ".bak", true); } catch (Exception) { }
            }
            return new Settings();
        }

        public void Save()
        {
            try
            {
                SaveTo(FilePath);
            }
            catch (Exception)
            {
                // Not being able to remember the settings must not stop the game from starting.
            }
        }

        /// <summary>Writes beside the old file and swaps, so an interrupted save never leaves half a file.</summary>
        internal void SaveTo(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string tempPath = path + ".tmp";
            using (FileStream stream = File.Create(tempPath))
            {
                new XmlSerializer(typeof(Settings)).Serialize(stream, this);
                stream.Flush(true);
            }
            if (File.Exists(path))
            {
                File.SetAttributes(path, FileAttributes.Normal);
                File.Replace(tempPath, path, null);
            }
            else
            {
                File.Move(tempPath, path);
            }
        }
    }
}
