using System;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace ZodiarkLauncher
{
    /// <summary>Updates the game folder to 1.23b from the user's own patch files.</summary>
    internal sealed class UpdateForm : Form
    {
        private readonly string gameFolder;
        private readonly Settings settings;

        private readonly Label versionLabel = new Label();
        private readonly TextBox sourceBox = new TextBox();
        private readonly Button folderButton = new Button();
        private readonly Button zipButton = new Button();
        private readonly ThemedProgressBar progressBar = new ThemedProgressBar();
        private readonly Label statusLabel = new Label();
        private readonly AccentButton startButton = new AccentButton();
        private readonly Button closeButton = new Button();
        private readonly BackgroundWorker worker = new BackgroundWorker();
        private int lastPercent = -1;
        private string lastFile;

        public UpdateForm(string gameFolder, Settings settings)
        {
            this.gameFolder = gameFolder;
            this.settings = settings;

            Text = "Update the game to 1.23b";
            Font = SystemFonts.MessageBoxFont;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.Font;
            Theme.ApplyToForm(this);

            TableLayoutPanel table = new TableLayoutPanel();
            table.ColumnCount = 3;
            table.AutoSize = true;
            table.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            table.Padding = Theme.Px(new Padding(18, 16, 18, 12));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Theme.Px(360)));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            Label intro = new Label();
            intro.Text = "The launcher applies the official patch files you already have, in order, until the game is at "
                + "version 1.23b. Choose the folder that holds the patch files (D....patch, subfolders are searched) "
                + "or the zip file that contains them. The launcher does not download patches.";
            intro.AutoSize = true;
            intro.MaximumSize = Theme.Px(new Size(560, 0));
            intro.Margin = new Padding(3, 0, 3, 10);
            intro.ForeColor = Theme.Caption;
            table.Controls.Add(intro, 0, 0);
            table.SetColumnSpan(intro, 3);

            versionLabel.AutoSize = true;
            versionLabel.MaximumSize = Theme.Px(new Size(560, 0));
            versionLabel.Margin = new Padding(3, 0, 3, 10);
            table.Controls.Add(versionLabel, 0, 1);
            table.SetColumnSpan(versionLabel, 3);

            Label sourceCaption = new Label();
            sourceCaption.Text = "Patch files (folder or zip)";
            sourceCaption.AutoSize = true;
            sourceCaption.ForeColor = Theme.Caption;
            table.Controls.Add(sourceCaption, 0, 2);
            table.SetColumnSpan(sourceCaption, 3);

            sourceBox.Text = settings.PatchLocation;
            Field sourceField = new Field(sourceBox);
            sourceField.Dock = DockStyle.Fill;
            sourceField.Margin = new Padding(3, 4, 3, 4);
            table.Controls.Add(sourceField, 0, 3);
            folderButton.Text = "Folder...";
            folderButton.AutoSize = true;
            Theme.StyleButton(folderButton);
            folderButton.Click += delegate { BrowseFolder(); };
            table.Controls.Add(folderButton, 1, 3);
            zipButton.Text = "Zip file...";
            zipButton.AutoSize = true;
            Theme.StyleButton(zipButton);
            zipButton.Click += delegate { BrowseZip(); };
            table.Controls.Add(zipButton, 2, 3);

            progressBar.Dock = DockStyle.Fill;
            progressBar.Maximum = 1000;
            progressBar.Height = Theme.Px(12);
            progressBar.Margin = new Padding(3, 14, 3, 6);
            table.Controls.Add(progressBar, 0, 4);
            table.SetColumnSpan(progressBar, 3);

            statusLabel.AutoSize = true;
            statusLabel.UseMnemonic = false;
            statusLabel.MaximumSize = Theme.Px(new Size(560, 0));
            statusLabel.MinimumSize = Theme.Px(new Size(560, 34));
            table.Controls.Add(statusLabel, 0, 5);
            table.SetColumnSpan(statusLabel, 3);

            FlowLayoutPanel buttons = new FlowLayoutPanel();
            buttons.FlowDirection = FlowDirection.RightToLeft;
            buttons.AutoSize = true;
            buttons.Dock = DockStyle.Fill;
            closeButton.Text = "Close";
            closeButton.AutoSize = true;
            closeButton.MinimumSize = Theme.Px(new Size(90, 32));
            Theme.StyleButton(closeButton);
            closeButton.Click += delegate { CloseOrCancel(); };
            startButton.Text = "Update";
            startButton.Font = new Font(Font.FontFamily, Font.Size + 1, FontStyle.Bold);
            startButton.Size = Theme.Px(new Size(110, 32));
            startButton.Click += delegate { Start(); };
            buttons.Controls.Add(closeButton);
            buttons.Controls.Add(startButton);
            table.Controls.Add(buttons, 0, 6);
            table.SetColumnSpan(buttons, 3);

            Controls.Add(table);
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            AcceptButton = startButton;

            worker.WorkerReportsProgress = true;
            worker.WorkerSupportsCancellation = true;
            worker.DoWork += DoUpdate;
            worker.ProgressChanged += UpdateProgress;
            worker.RunWorkerCompleted += UpdateCompleted;

            FormClosing += delegate(object sender, FormClosingEventArgs e)
            {
                if (worker.IsBusy)
                {
                    e.Cancel = true;
                    CloseOrCancel();
                }
            };

            ShowVersion();
        }

        private void ShowVersion()
        {
            string game = GameUpdater.ReadVersion(gameFolder, "game.ver");
            try
            {
                int needed = GameUpdater.Plan(gameFolder).Count;
                if (needed == 0)
                {
                    versionLabel.Text = "Installed version: " + game + " (1.23b). The game is up to date.";
                    startButton.Enabled = false;
                }
                else if (game == GameUpdater.LatestGameVersion && GameLauncher.FindGameExe(gameFolder) == null)
                {
                    versionLabel.Text = "Installed version: " + game + " (1.23b), but " + GameLauncher.GameExeName + " is missing. The last patch puts it back.";
                    startButton.Enabled = true;
                }
                else
                {
                    versionLabel.Text = "Installed version: " + (game ?? "not recorded (treated as a fresh install)")
                        + ". " + needed + (needed == 1 ? " patch is" : " patches are") + " needed to reach 1.23b (" + GameUpdater.LatestGameVersion + ").";
                    startButton.Enabled = true;
                }
            }
            catch (PatchException e)
            {
                versionLabel.Text = e.Message;
                startButton.Enabled = false;
            }
        }

        private void BrowseFolder()
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = "Choose the folder that holds the patch files (D....patch). Subfolders are searched.";
                dialog.ShowNewFolderButton = false;
                if (Directory.Exists(sourceBox.Text)) dialog.SelectedPath = sourceBox.Text;
                if (dialog.ShowDialog(this) == DialogResult.OK) sourceBox.Text = dialog.SelectedPath;
            }
        }

        private void BrowseZip()
        {
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Title = "Choose the zip file that contains the patch files";
                dialog.Filter = "Zip archives (*.zip)|*.zip|All files (*.*)|*.*";
                if (dialog.ShowDialog(this) == DialogResult.OK) sourceBox.Text = dialog.FileName;
            }
        }

        private void SetStatus(string text, bool isError)
        {
            statusLabel.ForeColor = isError ? Theme.Bad : Theme.Text;
            statusLabel.Text = text;
        }

        private void Start()
        {
            if (worker.IsBusy) return;
            string source = sourceBox.Text.Trim();
            if (source.Length == 0)
            {
                SetStatus("Choose the folder or zip file that holds your patch files.", true);
                return;
            }
            foreach (string program in new[] { "ffxivgame", "ffxivboot", "ffxivconfig", "ffxivlogin", "ffxivupdater" })
            {
                if (System.Diagnostics.Process.GetProcessesByName(program).Length == 0) continue;
                SetStatus("A program of the game is running (" + program + ".exe). Close it before updating.", true);
                return;
            }

            settings.PatchLocation = source;
            settings.Save();

            startButton.Enabled = false;
            sourceBox.Enabled = folderButton.Enabled = zipButton.Enabled = false;
            closeButton.Text = "Cancel";
            lastPercent = -1;
            lastFile = null;
            SetStatus("Looking for the patch files...", false);
            worker.RunWorkerAsync(source);
        }

        private void CloseOrCancel()
        {
            if (!worker.IsBusy)
            {
                Close();
                return;
            }
            if (worker.CancellationPending) return;
            DialogResult answer = MessageBox.Show(this,
                "Stop the update? The patches applied so far stay applied, and the update continues from there next time.",
                Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (answer == DialogResult.Yes && worker.IsBusy)
            {
                worker.CancelAsync();
                SetStatus("Stopping...", false);
            }
        }

        private void DoUpdate(object sender, DoWorkEventArgs e)
        {
            using (PatchSource source = new PatchSource((string)e.Argument, delegate { return worker.CancellationPending; }))
            {
                e.Result = GameUpdater.Update(gameFolder, source, delegate(GameUpdater.Progress p)
                {
                    int permille = p.BytesTotal == 0 ? 1000 : (int)(p.BytesDone * 1000 / p.BytesTotal);
                    // Only cross to the window when something visible changed.
                    if (permille != lastPercent || p.FileName != lastFile)
                    {
                        lastPercent = permille;
                        lastFile = p.FileName;
                        string text = p.FileName == null ? "" : (p.Checking ? "Checking " : "Applying ") + p.FileName + " (" + (p.StepIndex + 1) + " of " + p.StepCount + ")";
                        worker.ReportProgress(permille, text);
                    }
                }, delegate { return worker.CancellationPending; });
            }
        }

        private void UpdateProgress(object sender, ProgressChangedEventArgs e)
        {
            progressBar.Value = e.ProgressPercentage;
            string text = (string)e.UserState;
            if (!string.IsNullOrEmpty(text) && !worker.CancellationPending) SetStatus(text, false);
        }

        private void UpdateCompleted(object sender, RunWorkerCompletedEventArgs e)
        {
            closeButton.Text = "Close";
            sourceBox.Enabled = folderButton.Enabled = zipButton.Enabled = true;
            ShowVersion();

            if (e.Error == null)
            {
                progressBar.Value = 1000;
                SetStatus("Done. The game is at version 1.23b (" + (int)e.Result + " files written).", false);
            }
            else if (e.Error is OperationCanceledException)
            {
                SetStatus("Stopped. Press Update to continue from the last completed patch.", false);
            }
            else if (e.Error is PatchException)
            {
                SetStatus(e.Error.Message, true);
            }
            else if (e.Error is UnauthorizedAccessException)
            {
                SetStatus("Windows did not allow a game file to be changed. Close all programs of the game; if none is open, run the launcher as administrator. Then update again. (" + e.Error.Message + ")", true);
            }
            else if (e.Error is IOException)
            {
                SetStatus("A file could not be read or written: " + e.Error.Message + " Check the free disk space and that the game is closed, then press Update again.", true);
            }
            else
            {
                SetStatus("Unexpected error: " + e.Error.Message, true);
            }
        }
    }
}
