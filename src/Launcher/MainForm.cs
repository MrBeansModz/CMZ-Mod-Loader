using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using CMZLoader;

namespace CMZLauncher
{
    class MainForm : Form
    {
        static readonly Color Back = Color.FromArgb(28, 30, 34);
        static readonly Color Surface = Color.FromArgb(40, 43, 49);
        static readonly Color Fore = Color.FromArgb(232, 232, 228);
        static readonly Color Muted = Color.FromArgb(165, 168, 172);
        static readonly Color Accent = Color.FromArgb(196, 72, 40);

        readonly ListView _list = new ListView();
        readonly Label _status = new Label();
        readonly Button _play;
        readonly Button _vanilla;
        List<ModInfo> _mods = new List<ModInfo>();      // with their parts, and with old copies that are not used
        string _gameDir;
        bool _filling;
        string _seen = "", _news = "";         // what was in the Mods folder, and what was added to it

        public MainForm()
        {
            Text = "CMZ Mod Launcher";
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96, 96);
            ClientSize = new Size(760, 460);
            MinimumSize = new Size(640, 380);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Back;
            ForeColor = Fore;
            Font = new Font("Segoe UI", 9.75f);

            Label title = new Label();
            title.Text = "CastleMiner Z mods";
            title.Font = new Font("Segoe UI Semibold", 16f);
            title.Dock = DockStyle.Top;
            title.Height = 52;
            title.Padding = new Padding(14, 12, 0, 0);

            _list.View = View.Details;
            _list.CheckBoxes = true;
            _list.FullRowSelect = true;
            _list.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            _list.BorderStyle = BorderStyle.None;
            _list.BackColor = Surface;
            _list.ForeColor = Fore;
            _list.ShowItemToolTips = true;
            _list.Dock = DockStyle.Fill;
            _list.Columns.Add("Mod", 180);
            _list.Columns.Add("Version", 70);
            _list.Columns.Add("Author", 110);
            _list.Columns.Add("Description", 350);
            _list.ItemChecked += OnItemChecked;

            Panel listHost = new Panel();
            listHost.Dock = DockStyle.Fill;
            listHost.Padding = new Padding(16, 0, 16, 0);
            listHost.Controls.Add(_list);

            _status.Dock = DockStyle.Bottom;
            _status.Height = 34;
            _status.Padding = new Padding(14, 9, 14, 0);
            _status.ForeColor = Muted;
            _status.AutoEllipsis = true;

            FlowLayoutPanel bar = new FlowLayoutPanel();
            bar.Dock = DockStyle.Bottom;
            bar.Height = 60;
            bar.Padding = new Padding(12, 8, 12, 8);
            bar.WrapContents = false;
            _play = AddButton(bar, "Play modded", 130, delegate { PlayModded(); });
            _play.BackColor = Accent;
            _play.ForeColor = Color.White;
            _vanilla = AddButton(bar, "Play vanilla", 110, delegate { PlayVanilla(); });
            AddButton(bar, "Mods folder", 110, delegate { Directory.CreateDirectory(Program.ModsDir); Open(Program.ModsDir); });
            AddButton(bar, "Refresh", 85, delegate { Reload(); });
            AddButton(bar, "View log", 85, delegate { if (File.Exists(Program.LogFile)) Open(Program.LogFile); else SetStatus("No log yet. It is written when you play modded."); });
            AddButton(bar, "Game folder", 110, delegate { PickGameDir(); });

            Controls.Add(listHost);
            Controls.Add(title);
            Controls.Add(bar);
            Controls.Add(_status);
            AcceptButton = _play;
            // Mods can be dropped into the folder while this window is open.
            Activated += delegate { if (!_filling && _list.Enabled && Contents() != _seen) Reload(); };

            _gameDir = Program.FindGameDir();
            Reload();
            // While the window opens, the list reports every tick as if somebody had clicked it.
            _filling = true;
            Shown += delegate { _filling = false; };
        }

        Button AddButton(Control parent, string text, int width, EventHandler click)
        {
            Button b = new Button();
            b.Text = text;
            b.Size = new Size(width, 38);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.BackColor = Surface;
            b.ForeColor = Fore;
            b.Margin = new Padding(4, 2, 4, 2);
            b.Click += click;
            parent.Controls.Add(b);
            return b;
        }

        void Reload()
        {
            bool filling = _filling;
            _filling = true;
            _list.Items.Clear();
            try
            {
                if (_list.Enabled)      // not while the game runs
                {
                    List<string> news = Incoming.Install(Program.ModsDir);
                    _news = string.Join(".  ", news.ToArray());
                }
                _seen = Contents();
                _mods = ModInfo.Scan(Program.ModsDir);
                foreach (ModInfo m in _mods)
                {
                    if (m.ReplacedBy != null) continue;
                    bool part = m.Parent != null;
                    ListViewItem item = new ListViewItem(new string[] { part ? "      " + m.Name : m.Name, part ? "" : m.Version, part ? "" : m.Author, LoaderInfo.TooOldFor(m.NeedsLoader) ? "Needs mod loader " + m.NeedsLoader + ". Yours is " + LoaderInfo.Version + ", so get the new one" : m.Description });
                    item.Checked = m.Enabled;
                    item.Tag = m;
                    item.ToolTipText = m.Description + (m.WhenOff.Length > 0 ? "\nWhen off: " + m.WhenOff : "");
                    if (part && !m.Parent.Enabled) item.ForeColor = Muted;
                    _list.Items.Add(item);
                }
            }
            catch (Exception ex) { ShowError("The mods could not be read.", ex); }
            _filling = filling;
            ShowSummary();
        }

        /// <summary>The names of the folders and zips in Mods, to notice new ones.</summary>
        static string Contents()
        {
            try { return Directory.Exists(Program.ModsDir) ? string.Join("|", Directory.GetDirectories(Program.ModsDir)) + "|" + string.Join("|", Directory.GetFiles(Program.ModsDir, "*.zip")) : ""; }
            catch (Exception) { return ""; }
        }

        void ShowSummary()
        {
            _play.Enabled = _gameDir != null;
            if (_gameDir == null) { SetStatus("CastleMiner Z was not found. Click \"Game folder\" and choose the folder that contains CastleMinerZ.exe."); return; }
            if (_mods.Count == 0) { SetStatus((_news.Length > 0 ? _news + ".  " : "") + "No mods yet. Click \"Mods folder\" and drop mods in there, as folders or zips."); return; }
            int on = 0, count = 0;
            List<string> old = new List<string>();
            foreach (ModInfo m in _mods)
            {
                if (m.ReplacedBy != null) { old.Add(m.Id); continue; }
                if (m.Parent != null) continue;
                count++;
                if (m.Enabled) on++;
            }
            string text = (_news.Length > 0 ? _news + ".  " : "") + on + " of " + count + " on.  ";
            if (old.Count > 0) text += "Old copies, not used, that you can delete: " + string.Join(", ", old.ToArray());
            else text += "Game: " + _gameDir;
            SetStatus(text);
        }

        void OnItemChecked(object sender, ItemCheckedEventArgs e)
        {
            if (_filling) return;
            ModInfo m = e.Item.Tag as ModInfo;
            if (m == null) return;
            if (!e.Item.Checked && m.Parent == null && m.WhenOff.Length > 0
                && MessageBox.Show(this, "Switch off " + m.Name + "?\n\n" + m.WhenOff, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            {
                _filling = true;
                e.Item.Checked = true;
                _filling = false;
                return;
            }
            m.Enabled = e.Item.Checked;
            foreach (ListViewItem item in _list.Items)
                if (((ModInfo)item.Tag).Parent == m) item.ForeColor = m.Enabled ? Fore : Muted;
            try { ModInfo.SaveEnabled(Program.ModsDir, _mods); }
            catch (Exception ex) { ShowError("Your change could not be saved.", ex); }
            ShowSummary();
        }

        void PlayModded()
        {
            if (Process.GetProcessesByName("steam").Length == 0) { SetStatus("Start Steam first, then click Play modded again."); return; }
            if (Process.GetProcessesByName("CastleMinerZ").Length > 0) { SetStatus("CastleMiner Z is already running. Close it first."); return; }
            try
            {
                if (Contents() != _seen) Reload();
                Process p = Program.StartModded(_gameDir);
                p.EnableRaisingEvents = true;
                p.SynchronizingObject = this;
                p.Exited += delegate { GameClosed(p); };
                _play.Enabled = _vanilla.Enabled = _list.Enabled = false;
                SetStatus("The game is running.");
                WindowState = FormWindowState.Minimized;
            }
            catch (Exception ex) { ShowError("The game could not be started.", ex); }
        }

        void GameClosed(Process p)
        {
            _play.Enabled = _vanilla.Enabled = _list.Enabled = true;
            Reload();   // mods can also be switched in the game
            if (p.ExitCode == Program.RestartCode)
            {
                PlayModded();
                if (!_play.Enabled) return;   // the game is starting again
                WindowState = FormWindowState.Normal;
                return;
            }
            WindowState = FormWindowState.Normal;
            if (p.ExitCode == 0) ShowSummary();
            else if (p.ExitCode == Program.CrashCode) SetStatus("The game crashed. Click \"View log\" to see why, before you play again.");
            else SetStatus("The game closed with an error (code " + p.ExitCode + "). Click \"View log\" for details.");
        }

        void PlayVanilla()
        {
            Open("steam://rungameid/" + Program.AppId);
        }

        void PickGameDir()
        {
            using (FolderBrowserDialog d = new FolderBrowserDialog())
            {
                d.Description = "Choose the folder that contains CastleMinerZ.exe";
                if (_gameDir != null) d.SelectedPath = _gameDir;
                if (d.ShowDialog(this) != DialogResult.OK) return;
                if (!Program.IsGameDir(d.SelectedPath)) { SetStatus("CastleMinerZ.exe is not in that folder."); return; }
                _gameDir = d.SelectedPath;
                try { Program.SaveGameDir(_gameDir); }
                catch (Exception ex) { ShowError("The folder could not be saved.", ex); }
                ShowSummary();
            }
        }

        void Open(string target)
        {
            try { Process.Start(target); }
            catch (Exception ex) { ShowError("Could not open " + target, ex); }
        }

        void SetStatus(string text) { _status.Text = text; }

        void ShowError(string what, Exception ex)
        {
            MessageBox.Show(this, what + "\n\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
