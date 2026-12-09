using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace CalamityLauncher
{
    internal sealed class MainForm : Form
    {
        private readonly Settings settings;

        private readonly TextBox serverBox = new TextBox();
        private readonly TextBox loginUrlBox = new TextBox();
        private readonly TextBox userBox = new TextBox();
        private readonly TextBox passwordBox = new TextBox();
        private readonly TextBox folderBox = new TextBox();
        private readonly Button browseButton = new Button();
        private readonly Label versionLabel = new Label();
        private readonly Button updateButton = new Button();
        private readonly CheckBox limitBox = new CheckBox();
        private readonly NumericUpDown coreBox = new NumericUpDown();
        private readonly LinkLabel createLink = new LinkLabel();
        private readonly Label statusLabel = new Label();
        private readonly Button playButton = new Button();
        private readonly BackgroundWorker worker = new BackgroundWorker();

        private bool loginUrlIsAutomatic;
        private bool updatingLoginUrl;

        public MainForm(Settings settings)
        {
            this.settings = settings;

            Text = "Calamity Launcher";
            Font = SystemFonts.MessageBoxFont;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Font;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }

            TableLayoutPanel table = new TableLayoutPanel();
            table.ColumnCount = 3;
            table.AutoSize = true;
            table.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            table.Padding = new Padding(12);
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 330));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            int row = 0;
            AddRow(table, row++, "Server address", serverBox, null);
            AddRow(table, row++, "Login page", loginUrlBox, null);
            AddRow(table, row++, "Username", userBox, null);
            passwordBox.UseSystemPasswordChar = true;
            AddRow(table, row++, "Password", passwordBox, null);

            createLink.Text = "Create an account on this server";
            createLink.AutoSize = true;
            createLink.Margin = new Padding(3, 0, 3, 10);
            createLink.LinkClicked += delegate { OpenCreateAccount(); };
            table.Controls.Add(createLink, 1, row++);

            browseButton.Text = "Browse...";
            browseButton.AutoSize = true;
            browseButton.Click += delegate { BrowseForGame(); };
            AddRow(table, row++, "Game folder", folderBox, browseButton);

            versionLabel.AutoSize = true;
            versionLabel.MaximumSize = new Size(330, 0);
            versionLabel.Margin = new Padding(3, 4, 3, 3);
            table.Controls.Add(versionLabel, 1, row);
            updateButton.Text = "Update...";
            updateButton.AutoSize = true;
            updateButton.Click += delegate { OpenUpdate(); };
            table.Controls.Add(updateButton, 2, row);
            row++;

            FlowLayoutPanel limitPanel = new FlowLayoutPanel();
            limitPanel.AutoSize = true;
            limitPanel.WrapContents = false;
            limitPanel.Margin = new Padding(0, 6, 0, 0);
            limitBox.Text = "Limit the game to";
            limitBox.AutoSize = true;
            limitBox.Margin = new Padding(3, 4, 0, 0);
            coreBox.Minimum = 1;
            coreBox.Maximum = GameLauncher.CoreLimitThreshold - 1;
            coreBox.Width = 48;
            Label coreLabel = new Label();
            coreLabel.Text = "CPU cores (this PC has " + Environment.ProcessorCount + ")";
            coreLabel.AutoSize = true;
            coreLabel.Margin = new Padding(3, 6, 3, 0);
            limitPanel.Controls.Add(limitBox);
            limitPanel.Controls.Add(coreBox);
            limitPanel.Controls.Add(coreLabel);
            table.Controls.Add(limitPanel, 1, row);
            table.SetColumnSpan(limitPanel, 2);
            row++;

            Label limitHelp = new Label();
            limitHelp.Text = "The 1.23b client closes itself at login when it can use 16 or more logical cores.";
            limitHelp.AutoSize = true;
            limitHelp.MaximumSize = new Size(420, 0);
            limitHelp.ForeColor = SystemColors.GrayText;
            limitHelp.Margin = new Padding(3, 0, 3, 10);
            table.Controls.Add(limitHelp, 1, row);
            table.SetColumnSpan(limitHelp, 2);
            row++;

            statusLabel.AutoSize = true;
            statusLabel.MaximumSize = new Size(330, 0);
            statusLabel.Margin = new Padding(3, 8, 3, 3);
            table.Controls.Add(statusLabel, 1, row);

            playButton.Text = "Play";
            playButton.AutoSize = true;
            playButton.MinimumSize = new Size(90, 30);
            playButton.Anchor = AnchorStyles.Right | AnchorStyles.Top;
            playButton.Click += delegate { StartLogin(); };
            table.Controls.Add(playButton, 2, row);
            row++;

            Controls.Add(table);
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            AcceptButton = playButton;

            // Fill in the remembered values.
            serverBox.Text = settings.ServerAddress;
            serverBox.MaxLength = GameLauncher.MaxLobbyHostLength;
            loginUrlIsAutomatic = string.IsNullOrWhiteSpace(settings.LoginUrl);
            SetLoginUrl(loginUrlIsAutomatic ? Settings.DefaultLoginUrl(settings.ServerAddress) : settings.LoginUrl);
            userBox.Text = settings.Username;
            folderBox.Text = string.IsNullOrWhiteSpace(settings.GameFolder) ? GuessGameFolder() : settings.GameFolder;
            limitBox.Checked = settings.LimitCores;
            coreBox.Value = Math.Max(coreBox.Minimum, Math.Min(coreBox.Maximum, settings.CoreCount));
            coreBox.Enabled = limitBox.Checked;

            serverBox.TextChanged += delegate
            {
                if (loginUrlIsAutomatic) SetLoginUrl(Settings.DefaultLoginUrl(serverBox.Text));
            };
            loginUrlBox.TextChanged += delegate
            {
                if (updatingLoginUrl) return;
                // Typing a login page of your own stops it following the server address;
                // clearing the box makes it follow again.
                loginUrlIsAutomatic = loginUrlBox.Text.Trim().Length == 0;
            };
            loginUrlBox.Leave += delegate
            {
                if (loginUrlIsAutomatic) SetLoginUrl(Settings.DefaultLoginUrl(serverBox.Text));
            };
            limitBox.CheckedChanged += delegate { coreBox.Enabled = limitBox.Checked; };
            folderBox.TextChanged += delegate { ShowGameVersion(); };
            ShowGameVersion();

            worker.DoWork += DoLoginAndLaunch;
            worker.RunWorkerCompleted += LoginAndLaunchCompleted;

            Shown += delegate
            {
                if (userBox.Text.Length == 0) userBox.Focus(); else passwordBox.Focus();
            };
        }

        private static void AddRow(TableLayoutPanel table, int row, string caption, Control control, Control extra)
        {
            Label label = new Label();
            label.Text = caption;
            label.AutoSize = true;
            label.Margin = new Padding(3, 6, 8, 3);
            table.Controls.Add(label, 0, row);
            control.Dock = DockStyle.Fill;
            table.Controls.Add(control, 1, row);
            if (extra != null) table.Controls.Add(extra, 2, row);
        }

        private void SetLoginUrl(string url)
        {
            updatingLoginUrl = true;
            loginUrlBox.Text = url;
            updatingLoginUrl = false;
        }

        private static string GuessGameFolder()
        {
            string[] candidates =
            {
                Path.GetDirectoryName(Application.ExecutablePath),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "SquareEnix", "FINAL FANTASY XIV"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "SquareEnix", "FINAL FANTASY XIV")
            };
            foreach (string candidate in candidates)
            {
                if (GameLauncher.IsGameFolder(candidate)) return candidate;
            }
            return "";
        }

        private void BrowseForGame()
        {
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Title = "Select ffxivgame.exe or ffxivboot.exe in your FINAL FANTASY XIV folder";
                dialog.Filter = "FINAL FANTASY XIV|" + GameLauncher.GameExeName + ";" + GameLauncher.BootExeName;
                if (Directory.Exists(folderBox.Text)) dialog.InitialDirectory = folderBox.Text;
                if (dialog.ShowDialog(this) == DialogResult.OK) folderBox.Text = Path.GetDirectoryName(dialog.FileName);
            }
        }

        /// <summary>Shows which version the chosen game folder holds and whether it needs patching.</summary>
        private void ShowGameVersion()
        {
            string folder = folderBox.Text.Trim();
            if (!GameLauncher.IsGameFolder(folder))
            {
                versionLabel.ForeColor = SystemColors.GrayText;
                versionLabel.Text = folder.Length == 0 ? "" : "The game is not in this folder.";
                updateButton.Visible = false;
                return;
            }
            string version = GameUpdater.ReadVersion(folder, "game.ver");
            if (GameUpdater.IsUpToDate(folder))
            {
                versionLabel.ForeColor = SystemColors.GrayText;
                versionLabel.Text = "Version " + version + " (1.23b)";
                updateButton.Visible = false;
            }
            else
            {
                versionLabel.ForeColor = Color.Firebrick;
                versionLabel.Text = "Version " + (version ?? "not recorded") + ": needs updating to 1.23b"
                    + (GameLauncher.FindGameExe(folder) == null ? " (fresh installation)" : "");
                updateButton.Visible = true;
            }
        }

        private void OpenUpdate()
        {
            string folder = folderBox.Text.Trim();
            if (!GameLauncher.IsGameFolder(folder)) return;
            using (UpdateForm form = new UpdateForm(folder, settings))
            {
                form.ShowDialog(this);
            }
            ShowGameVersion();
        }

        private void OpenCreateAccount()
        {
            Uri login;
            if (!Uri.TryCreate(loginUrlBox.Text.Trim(), UriKind.Absolute, out login) || (login.Scheme != Uri.UriSchemeHttp && login.Scheme != Uri.UriSchemeHttps))
            {
                ShowStatus("Enter the server address first.", true);
                return;
            }
            // The account page ships next to the login page in the server's web files.
            try { Process.Start(new Uri(login, "create_user.php").AbsoluteUri); }
            catch (Exception e) { ShowStatus("Could not open the browser: " + e.Message, true); }
        }

        private void ShowStatus(string text, bool isError)
        {
            statusLabel.ForeColor = isError ? Color.Firebrick : SystemColors.ControlText;
            statusLabel.Text = text;
        }

        private sealed class Request
        {
            public string Server, LoginUrl, Username, Password, GameFolder;
            public int CoreLimit;
        }

        private void StartLogin()
        {
            if (worker.IsBusy) return;

            Request request = new Request();
            request.Server = serverBox.Text.Trim();
            request.LoginUrl = loginUrlBox.Text.Trim();
            request.Username = userBox.Text.Trim();
            request.Password = passwordBox.Text;
            request.GameFolder = folderBox.Text.Trim();
            request.CoreLimit = limitBox.Checked ? (int)coreBox.Value : 0;

            if (request.Server.Length == 0) { ShowStatus("Enter the server address.", true); serverBox.Focus(); return; }
            if (request.Username.Length == 0) { ShowStatus("Enter your username.", true); userBox.Focus(); return; }
            if (request.Password.Length == 0) { ShowStatus("Enter your password.", true); passwordBox.Focus(); return; }
            if (!GameLauncher.IsGameFolder(request.GameFolder))
            {
                ShowStatus("Choose the folder the game is installed in.", true);
                browseButton.Focus();
                return;
            }

            if (!GameUpdater.IsUpToDate(request.GameFolder))
            {
                ShowStatus("The game must be updated to 1.23b first. Press Update.", true);
                updateButton.Focus();
                return;
            }

            settings.ServerAddress = request.Server;
            settings.LoginUrl = loginUrlIsAutomatic ? "" : request.LoginUrl;
            settings.Username = request.Username;
            settings.GameFolder = request.GameFolder;
            settings.LimitCores = limitBox.Checked;
            settings.CoreCount = (int)coreBox.Value;
            settings.Save();

            playButton.Enabled = false;
            ShowStatus("Signing in...", false);
            worker.RunWorkerAsync(request);
        }

        private static void DoLoginAndLaunch(object sender, DoWorkEventArgs e)
        {
            Request request = (Request)e.Argument;
            string sessionId = LoginClient.Login(request.LoginUrl, request.Username, request.Password);
            GameLauncher.Launch(request.GameFolder, request.Server, sessionId, request.CoreLimit);
        }

        private void LoginAndLaunchCompleted(object sender, RunWorkerCompletedEventArgs e)
        {
            playButton.Enabled = true;
            if (e.Error == null)
            {
                Close();
                return;
            }
            if (e.Error is LoginException || e.Error is LaunchException)
                ShowStatus(e.Error.Message, true);
            else
                ShowStatus("Unexpected error: " + e.Error.Message, true);
            if (e.Error is LoginException)
            {
                passwordBox.SelectAll();
                passwordBox.Focus();
            }
        }
    }
}
