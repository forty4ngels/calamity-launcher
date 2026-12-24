using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace ZodiarkLauncher
{
    internal sealed class MainForm : Form
    {
        private readonly int FieldWidth = Theme.Px(340);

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
        private readonly LinkLabel advancedLink = new LinkLabel();
        private readonly Label statusLabel = new Label();
        private readonly AccentButton playButton = new AccentButton();
        private readonly BackgroundWorker worker = new BackgroundWorker();
        private readonly Control[] advancedControls;

        private bool loginUrlIsAutomatic;
        private bool updatingLoginUrl;
        private bool advancedShown;

        public MainForm(Settings settings)
        {
            this.settings = settings;

            Text = "Zodiark Launcher";
            Font = SystemFonts.MessageBoxFont;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Font;
            Theme.ApplyToForm(this);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }

            // Three stacked parts: the banner, the fields, and a footer with the status and Play.
            TableLayoutPanel outer = new TableLayoutPanel();
            outer.ColumnCount = 1;
            outer.AutoSize = true;
            outer.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            outer.Margin = Padding.Empty;
            outer.Padding = Padding.Empty;

            Banner banner = new Banner();
            banner.Dock = DockStyle.Fill;
            banner.Margin = Padding.Empty;
            banner.Height = Theme.Px(150);
            outer.Controls.Add(banner, 0, 0);

            TableLayoutPanel table = new TableLayoutPanel();
            table.ColumnCount = 3;
            table.AutoSize = true;
            table.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            table.Margin = Padding.Empty;
            table.Padding = Theme.Px(new Padding(22, 16, 22, 8));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, FieldWidth));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            int row = 0;
            AddRow(table, row++, "Server address", serverBox, null);
            AddRow(table, row++, "Username", userBox, null);
            passwordBox.UseSystemPasswordChar = true;
            AddRow(table, row++, "Password", passwordBox, null);

            createLink.Text = "Create an account on this server";
            createLink.AutoSize = true;
            createLink.Margin = new Padding(1, 0, 3, 10);
            Theme.StyleLink(createLink);
            createLink.LinkClicked += delegate { OpenCreateAccount(); };
            table.Controls.Add(createLink, 1, row++);

            browseButton.Text = "Browse...";
            browseButton.AutoSize = true;
            browseButton.Margin = new Padding(6, 3, 0, 3);
            Theme.StyleButton(browseButton);
            browseButton.Click += delegate { BrowseForGame(); };
            AddRow(table, row++, "Game folder", folderBox, browseButton);

            versionLabel.AutoSize = true;
            versionLabel.MaximumSize = new Size(FieldWidth, 0);
            versionLabel.Margin = new Padding(1, 4, 3, 3);
            table.Controls.Add(versionLabel, 1, row);
            updateButton.Text = "Update...";
            updateButton.AutoSize = true;
            updateButton.Margin = new Padding(6, 3, 0, 3);
            Theme.StyleButton(updateButton);
            updateButton.Click += delegate { OpenUpdate(); };
            table.Controls.Add(updateButton, 2, row);
            row++;

            // Settings most people never change sit behind a link; the link says what they are set to.
            advancedLink.AutoSize = true;
            advancedLink.Margin = new Padding(1, 10, 3, 4);
            Theme.StyleLink(advancedLink);
            advancedLink.LinkClicked += delegate { ShowAdvanced(!advancedShown); };
            table.Controls.Add(advancedLink, 1, row);
            table.SetColumnSpan(advancedLink, 2);
            row++;

            Label loginCaption = AddRow(table, row++, "Login page", loginUrlBox, null);

            FlowLayoutPanel limitPanel = new FlowLayoutPanel();
            limitPanel.AutoSize = true;
            limitPanel.WrapContents = false;
            limitPanel.Margin = new Padding(0, 6, 0, 0);
            limitBox.Text = "Limit the game to";
            limitBox.AutoSize = true;
            limitBox.Margin = new Padding(1, 4, 0, 0);
            Theme.StyleCheckBox(limitBox);
            coreBox.Minimum = 1;
            coreBox.Maximum = GameLauncher.CoreLimitThreshold - 1;
            coreBox.Width = Theme.Px(48);
            Theme.StyleNumber(coreBox);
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
            limitHelp.MaximumSize = new Size(FieldWidth + Theme.Px(80), 0);
            limitHelp.ForeColor = Theme.Muted;
            limitHelp.Margin = new Padding(1, 2, 3, 6);
            table.Controls.Add(limitHelp, 1, row);
            table.SetColumnSpan(limitHelp, 2);
            row++;

            advancedControls = new Control[] { loginCaption, loginUrlBox.Parent, limitPanel, limitHelp };
            outer.Controls.Add(table, 0, 1);

            // Footer: status on the left, Play on the right.
            TableLayoutPanel footer = new TableLayoutPanel();
            footer.ColumnCount = 2;
            footer.Dock = DockStyle.Fill;
            footer.AutoSize = true;
            footer.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            footer.Margin = Padding.Empty;
            footer.Padding = Theme.Px(new Padding(22, 12, 22, 14));
            footer.BackColor = Theme.Footer;
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            footer.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen pen = new Pen(Theme.Divider)) e.Graphics.DrawLine(pen, 0, 0, footer.Width, 0);
            };

            statusLabel.AutoSize = true;
            statusLabel.UseMnemonic = false;
            statusLabel.MaximumSize = new Size(FieldWidth, 0);
            statusLabel.Anchor = AnchorStyles.Left;
            statusLabel.Margin = new Padding(0, 3, 12, 3);
            footer.Controls.Add(statusLabel, 0, 0);

            playButton.Text = "PLAY";
            playButton.ShowPlayIcon = true;
            playButton.LetterSpacing = 0.22f;
            playButton.Font = new Font(Font.FontFamily, Font.Size + 3, FontStyle.Bold);
            playButton.Size = Theme.Px(new Size(160, 44));
            playButton.Margin = Padding.Empty;
            playButton.Anchor = AnchorStyles.Right;
            playButton.Click += delegate { StartLogin(); };
            footer.Controls.Add(playButton, 1, 0);
            outer.Controls.Add(footer, 0, 2);

            Controls.Add(outer);
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            AcceptButton = playButton;

            // Fill in the remembered values.
            serverBox.Text = settings.ServerAddress;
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
                ShowAdvancedSummary();
            };
            loginUrlBox.Leave += delegate
            {
                if (loginUrlIsAutomatic) SetLoginUrl(Settings.DefaultLoginUrl(serverBox.Text));
            };
            limitBox.CheckedChanged += delegate { coreBox.Enabled = limitBox.Checked; ShowAdvancedSummary(); };
            coreBox.ValueChanged += delegate { ShowAdvancedSummary(); };
            folderBox.TextChanged += delegate { ShowGameVersion(); };
            ShowGameVersion();
            // A login page of your own is worth seeing; otherwise start folded.
            ShowAdvanced(!loginUrlIsAutomatic);

            worker.DoWork += DoLoginAndLaunch;
            worker.RunWorkerCompleted += LoginAndLaunchCompleted;

            Shown += delegate
            {
                if (userBox.Text.Length == 0) userBox.Focus(); else passwordBox.Focus();
            };
        }

        private static Label AddRow(TableLayoutPanel table, int row, string caption, TextBox box, Control extra)
        {
            Label label = Theme.MakeCaption(caption);
            label.Anchor = AnchorStyles.Left;
            label.Margin = new Padding(0, 4, 14, 4);
            table.Controls.Add(label, 0, row);
            Field field = new Field(box);
            field.Dock = DockStyle.Fill;
            field.Margin = new Padding(0, 4, 0, 4);
            table.Controls.Add(field, 1, row);
            if (extra != null) table.Controls.Add(extra, 2, row);
            return label;
        }

        private void ShowAdvanced(bool show)
        {
            advancedShown = show;
            SuspendLayout();
            foreach (Control control in advancedControls) control.Visible = show;
            ResumeLayout(true);
            ShowAdvancedSummary();
        }

        private void ShowAdvancedSummary()
        {
            string cores = limitBox.Checked ? "game limited to " + coreBox.Value + " CPU cores" : "no CPU core limit";
            string login = loginUrlIsAutomatic ? "" : ", custom login page";
            advancedLink.Text = (advancedShown ? "Hide advanced settings" : "Advanced settings") + "  (" + cores + login + ")";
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
                GameLauncher.FindRegisteredGameFolder(),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "SquareEnix", "FINAL FANTASY XIV"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "SquareEnix", "FINAL FANTASY XIV")
            };
            foreach (string candidate in candidates)
            {
                if (GameLauncher.IsGameFolder(candidate)) return candidate;
            }
            return "";
        }

        /// <summary>The chosen folder; a path copied in Explorer ("Copy as path") comes in quotes.</summary>
        private string GameFolder { get { return folderBox.Text.Trim().Trim('"').Trim(); } }

        private void BrowseForGame()
        {
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Title = "Select ffxivgame.exe or ffxivboot.exe in your FINAL FANTASY XIV folder";
                dialog.Filter = "FINAL FANTASY XIV|" + GameLauncher.GameExeName + ";" + GameLauncher.BootExeName;
                if (Directory.Exists(GameFolder)) dialog.InitialDirectory = GameFolder;
                if (dialog.ShowDialog(this) == DialogResult.OK) folderBox.Text = Path.GetDirectoryName(dialog.FileName);
            }
        }

        /// <summary>Shows which version the chosen game folder holds and whether it needs patching.</summary>
        private void ShowGameVersion()
        {
            string folder = GameFolder;
            if (!GameLauncher.IsGameFolder(folder))
            {
                versionLabel.ForeColor = Theme.Muted;
                versionLabel.Text = folder.Length == 0 ? "" : "The game is not in this folder.";
                updateButton.Visible = false;
                return;
            }
            string version = GameUpdater.ReadVersion(folder, "game.ver");
            if (GameUpdater.IsUpToDate(folder))
            {
                versionLabel.ForeColor = Theme.Good;
                versionLabel.Text = "Version " + version + " (1.23b), ready to play";
                updateButton.Visible = false;
            }
            else if (GameUpdater.IsNewer(version))
            {
                versionLabel.ForeColor = Theme.Bad;
                versionLabel.Text = "Version " + version + " is newer than 1.23b. The launcher cannot use it.";
                updateButton.Visible = false;
            }
            else if (version == GameUpdater.LatestGameVersion)
            {
                versionLabel.ForeColor = Theme.Bad;
                versionLabel.Text = GameLauncher.GameExeName + " is missing. Press Update to put it back.";
                updateButton.Visible = true;
            }
            else
            {
                versionLabel.ForeColor = Theme.Bad;
                versionLabel.Text = "Version " + (version ?? "not recorded") + ": needs updating to 1.23b"
                    + (GameLauncher.FindGameExe(folder) == null ? " (fresh installation)" : "");
                updateButton.Visible = true;
            }
        }

        private void OpenUpdate()
        {
            string folder = GameFolder;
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
            statusLabel.ForeColor = isError ? Theme.Bad : Theme.Text;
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
            request.GameFolder = GameFolder;
            request.CoreLimit = limitBox.Checked ? (int)coreBox.Value : 0;

            // Checked before the sign-in: the password must not go out for an address the game cannot use.
            string problem = GameLauncher.ServerAddressProblem(request.Server);
            if (problem != null) { ShowStatus(problem, true); serverBox.Focus(); return; }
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
                ShowStatus(updateButton.Visible ? "The game must be updated to 1.23b first. Press Update." : "This game is not version 1.23b.", true);
                updateButton.Focus();
                return;
            }

            if (!ConfirmPlainHttp(request.LoginUrl)) return;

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

        /// <summary>
        /// Before a password goes to an http:// login page on another computer, where it would cross
        /// the network unencrypted, asks once for that server. True to go ahead.
        /// </summary>
        private bool ConfirmPlainHttp(string loginUrl)
        {
            string server = LoginClient.PlainHttpServer(loginUrl);
            if (server == null) return true;
            foreach (string agreed in settings.PlainHttpServers)
            {
                if (string.Equals(agreed, server, StringComparison.OrdinalIgnoreCase)) return true;
            }

            DialogResult answer = MessageBox.Show(this,
                "The login page of " + server + " uses http://, not https://, so your password will travel to it unencrypted. "
                + "Anyone who can watch the network between this PC and the server could read it.\n\n"
                + "That is usual for a server on your own PC or home network. Use a password you use nowhere else.\n\n"
                + "Send the password to " + server + "? You will not be asked again for this server.",
                "Unencrypted login page", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (answer != DialogResult.Yes)
            {
                ShowStatus("Not signed in; the password was not sent. To send it anyway, press Play again and answer Yes.", false);
                return false;
            }
            settings.PlainHttpServers.Add(server);
            return true;
        }

        private static void DoLoginAndLaunch(object sender, DoWorkEventArgs e)
        {
            Request request = (Request)e.Argument;
            string sessionId = LoginClient.Login(request.LoginUrl, request.Username, request.Password);
            // From here on, closing the window must not end the program halfway: that would leave a suspended,
            // invisible game process behind. The thread pool takes the flag back afterwards.
            System.Threading.Thread.CurrentThread.IsBackground = false;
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
