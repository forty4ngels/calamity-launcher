using System;
using System.Collections.Generic;
using System.IO;
using System.Xml.Serialization;

namespace CalamityLauncher
{
    /// <summary>
    /// What the launcher remembers between runs. The password is never stored.
    /// Saved to %APPDATA%\CalamityLauncher\settings.xml.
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
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CalamityLauncher", "settings.xml"); }
        }

        public static string DefaultLoginUrl(string serverAddress)
        {
            return "http://" + (serverAddress ?? "").Trim() + "/login.php";
        }

        public static Settings Load()
        {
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
                // A damaged settings file is not worth stopping for: start with the defaults.
            }
            return new Settings();
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                using (FileStream stream = File.Create(FilePath))
                {
                    new XmlSerializer(typeof(Settings)).Serialize(stream, this);
                }
            }
            catch (Exception)
            {
                // Not being able to remember the settings must not stop the game from starting.
            }
        }
    }
}
