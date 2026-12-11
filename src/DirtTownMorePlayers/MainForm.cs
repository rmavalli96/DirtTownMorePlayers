using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace DirtTownMorePlayers
{
    internal sealed class MainForm : Form
    {
        private readonly GamePatch game = new GamePatch();
        private readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer { Interval = 500 };
        private readonly Label dot = new Label();
        private readonly Label status = new Label();
        private readonly Label big = new Label();
        private readonly Label sub = new Label();
        private readonly Label lastAction = new Label();
        private readonly Label hint = new Label();
        private readonly Dictionary<int, Button> pickButtons = new Dictionary<int, Button>();
        private int wanted = 8;
        private bool snapshotMode;
        private int lastFailedPid;
        private readonly float dpiScale = 1f;

        protected override bool ShowWithoutActivation => snapshotMode;

        private static string SettingsPath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "DirtTownMorePlayers",
            "settings.txt");

        private int S(int px) => (int)Math.Round(px * dpiScale);

        public MainForm(bool snapshot = false)
        {
            snapshotMode = snapshot;
            LoadSettings();
            Text = "Dirt Town More Players";
            try
            {
                using (var g = CreateGraphics())
                    dpiScale = Math.Max(1f, g.DpiX / 96f);
            }
            catch { }

            BackColor = Theme.Back;
            ForeColor = Theme.Text;
            Font = new Font("Segoe UI", 9.75f);
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            StartPosition = FormStartPosition.CenterScreen;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            var root = new TableLayoutPanel
            {
                ColumnCount = 1,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = Padding.Empty,
                Padding = new Padding(S(18), S(14), S(22), S(16))
            };

            var title = new Label
            {
                Text = "Dirt Town More Players",
                AutoSize = true,
                Font = new Font("Segoe UI Semibold", 13f),
                Margin = new Padding(0, 0, S(16), S(2)),
                TextAlign = ContentAlignment.BottomLeft
            };

            var credit = new Label
            {
                Text = "created by PSYCHO",
                AutoSize = true,
                ForeColor = Theme.Muted,
                Font = new Font("Segoe UI Semibold", 9f),
                Margin = new Padding(0, S(4), 0, 0),
                TextAlign = ContentAlignment.BottomRight
            };

            var hdr = new TableLayoutPanel
            {
                ColumnCount = 2,
                RowCount = 1,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = Padding.Empty,
                Padding = Padding.Empty,
                Dock = DockStyle.Fill
            };
            hdr.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            hdr.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            hdr.Controls.Add(title, 0, 0);
            hdr.Controls.Add(credit, 1, 0);

            var statusRow = Row(S(2));
            dot.AutoSize = true;
            dot.Text = "●";
            dot.Margin = new Padding(0, 0, S(4), 0);
            dot.TextAlign = ContentAlignment.BottomLeft;

            status.AutoSize = true;
            status.ForeColor = Theme.Text;
            status.TextAlign = ContentAlignment.BottomLeft;
            status.Margin = Padding.Empty;
            statusRow.Controls.AddRange(new Control[] { dot, status });

            big.AutoSize = true;
            big.Font = new Font("Segoe UI Semibold", 30f);
            big.ForeColor = Theme.Muted;
            big.Margin = new Padding(0, S(10), 0, 0);
            big.Text = "—";

            sub.AutoSize = true;
            sub.ForeColor = Theme.Text;
            sub.Margin = new Padding(S(4), 0, 0, S(14));

            var pickLabel = new Label
            {
                Text = "Players allowed in session",
                AutoSize = true,
                Margin = new Padding(0, 0, 0, S(6))
            };

            var pickRow = Row(S(6));
            for (int n = 4; n <= 8; n++)
            {
                int v = n;
                var label = v == 4 ? "4 (normal)" : v.ToString();
                var b = Btn(label, (_, __) => Pick(v));
                b.MinimumSize = new Size(S(44), S(34));
                pickButtons[v] = b;
                pickRow.Controls.Add(b);
            }

            lastAction.AutoSize = true;
            lastAction.Margin = new Padding(0, 0, 0, S(6));
            lastAction.MaximumSize = new Size(S(430), 0);

            hint.AutoSize = true;
            hint.ForeColor = Theme.Text;
            hint.MaximumSize = new Size(S(430), 0);
            hint.Margin = Padding.Empty;
            hint.Font = new Font("Segoe UI", 9f);
            hint.Text = "Both the host and joining players need this running for 5-8 player games (since the Dec 10 update checks the 4-player cap on the client too). Keep this window open while playing (minimised is fine). It changes the running game, not its files, so Dirt Town is back to 4 players whenever it starts without this app. 8 is the most the game's networking can keep track of.";

            var items = new Control[] { hdr, statusRow, big, sub, pickLabel, pickRow, lastAction, hint };
            foreach (var c in items)
                root.Controls.Add(c);

            Controls.Add(root);
            ShowPick();
            Poll(!snapshotMode);
            tick.Tick += (_, __) => Poll(true);
            Shown += (_, __) =>
            {
                if (snapshotMode) return;
                Poll(true);
                tick.Start();
            };
        }

        public void SaveSnapshot(string path)
        {
            snapshotMode = true;
            StartPosition = FormStartPosition.Manual;
            Location = new Point(-32000, -32000);
            ShowInTaskbar = false;
            Show();
            for (int i = 0; i < 5; i++)
            {
                Application.DoEvents();
                Thread.Sleep(30);
            }
            Poll(false);
            Application.DoEvents();
            var sz = Size;
            using (var bmp = new Bitmap(sz.Width, sz.Height))
            {
                DrawToBitmap(bmp, new Rectangle(Point.Empty, sz));
                bmp.Save(path, ImageFormat.Png);
            }
        }

        private void Pick(int n)
        {
            wanted = n;
            lastFailedPid = 0;
            SaveSettings();
            ShowPick();
            if (game.Refresh() == PatchState.Ready)
                Report(game.Apply(n));
            else
                SetResult(Theme.Muted, string.Format("Saved: {0} players. It goes into Dirt Town as soon as the game is running.", n));
            Poll(true);
        }

        private void Poll(bool applyChanges)
        {
            var st = game.Refresh();
            if (applyChanges && st == PatchState.Ready && game.CurrentMax != wanted && game.Pid != lastFailedPid)
            {
                var r = game.Apply(wanted);
                if (!r.Item1) lastFailedPid = game.Pid;
                Report(r);
                st = game.Refresh();
            }

            switch (st)
            {
                case PatchState.Ready:
                    SetStatus(Theme.Good, string.Format("Connected to Dirt Town (PID {0})", game.Pid));
                    SetText(big, string.Format("{0} players", game.CurrentMax));
                    SetText(sub, game.CurrentMax == 4 ? "the normal limit is on" : "can be in this session");
                    break;
                case PatchState.NotRunning:
                    SetStatus(Theme.Muted, "Waiting for Dirt Town to start");
                    SetText(big, string.Format("{0} players", wanted));
                    SetText(sub, "goes into the game when it starts");
                    break;
                case PatchState.WrongVersion:
                    SetStatus(Theme.Bad, "Dirt Town was updated: this mod is off");
                    SetText(big, "—");
                    SetText(sub, "this game version isn't recognised, so the mod leaves it alone");
                    break;
                default:
                    SetStatus(Theme.Bad, "Can't reach the game");
                    SetText(big, "—");
                    SetText(sub, "if Dirt Town runs as administrator, run this app as administrator too");
                    break;
            }
        }

        private void Report(ValueTuple<bool, string> r) => SetResult(r.Item1 ? Theme.Good : Theme.Bad, r.Item2);

        private void SetResult(Color c, string text)
        {
            lastAction.ForeColor = c;
            SetText(lastAction, text);
        }

        private void ShowPick()
        {
            foreach (var kv in pickButtons)
            {
                bool on = kv.Key == wanted;
                var b = kv.Value;
                b.BackColor = on ? Theme.AccentDark : Theme.Panel;
                b.ForeColor = on ? Theme.Accent : Theme.Text;
                b.FlatAppearance.BorderColor = on ? Theme.Accent : Theme.Edge;
            }
        }

        private void SetStatus(Color c, string text)
        {
            if (dot.ForeColor != c) dot.ForeColor = c;
            SetText(status, text);
        }

        private static void SetText(Control c, string text)
        {
            if (c.Text != text) c.Text = text;
        }

        private void LoadSettings()
        {
            try
            {
                if (!File.Exists(SettingsPath)) return;
                foreach (var line in File.ReadAllLines(SettingsPath))
                {
                    var parts = line.Split(new[] { '=' }, 2);
                    if (parts.Length == 2 && parts[0].Trim() == "players" && int.TryParse(parts[1].Trim(), out int v))
                        wanted = Math.Max(4, Math.Min(8, v));
                }
            }
            catch { }
        }

        private void SaveSettings()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath));
                File.WriteAllLines(SettingsPath, new[] { "players=" + wanted.ToString() });
            }
            catch { }
        }

        private static FlowLayoutPanel Row(int bottom) => new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            Margin = new Padding(0, 0, 0, bottom)
        };

        private Button Btn(string text, EventHandler onClick)
        {
            var b = new Button
            {
                Text = text,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlatStyle = FlatStyle.Flat,
                BackColor = Theme.Panel,
                ForeColor = Theme.Text,
                UseVisualStyleBackColor = false,
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, S(8), S(8)),
                Padding = new Padding(S(8), 0, S(8), 0),
                Anchor = AnchorStyles.Left,
                Font = new Font("Segoe UI Semibold", 10.5f)
            };
            b.FlatAppearance.BorderColor = Theme.Edge;
            b.FlatAppearance.MouseOverBackColor = Theme.Hover;
            b.FlatAppearance.MouseDownBackColor = Theme.Edge;
            b.Click += onClick;
            return b;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                tick.Dispose();
                game.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}