// Forms/MainForm.cs
// Hook Parring v2 — Main Window
//
// Architecture: COM3 (Gateway) → parse packets → MeasurementSession
//               Session รวบรวมค่าจาก Enabled slots ครบ → ส่ง API อัตโนมัติ

using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;
using HookParringApp.Models;
using HookParringApp.Services;

namespace HookParringApp.Forms
{
    public sealed class MainForm : Form
    {
        // ─── Services ─────────────────────────────────────────
        private AppConfig _cfg;
        private readonly ConfigManager _cfgMgr = new();
        private readonly GatewaySerialReader _reader = new();
        private readonly ApiClient _api = new();
        private MeasurementSession _session = null!;

        // ─── Slot card controls (0-based) ─────────────────────
        private readonly Panel[] _cards = new Panel[4];
        private readonly Label[] _lblSlotHdr = new Label[4];  // "Device 1  [A1Axis]"
        private readonly Label[] _lblDevId = new Label[4];  // ID: DT10002
        private readonly Label[] _lblStatus = new Label[4];  // ● Waiting / ✔ Ready / ○ Disabled
        private readonly Label[] _lblValue = new Label[4];  // ค่าตัวเลขใหญ่
        private readonly Label[] _lblTime = new Label[4];  // timestamp

        // ─── Port panel controls ───────────────────────────────
        private Label _lblPortStatus = null!;
        private Label _lblPortInfo = null!;

        // ─── Bottom controls ───────────────────────────────────
        private Button _btnConnect = null!;
        private Button _btnDisconnect = null!;
        private Button _btnSendBody = null!;
        private Button _btnSendGway = null!;
        private Button _btnReset = null!;
        private Button _btnSettings = null!;
        private CheckBox _chkAutoSend = null!;
        private ComboBox _cmbTargetApi = null!;
        private RichTextBox _log = null!;
        private ProgressBar _progress = null!;
        private Label _lblProgress = null!;
        private ToolStripStatusLabel _statusLbl = null!;

        // ─── Palette ──────────────────────────────────────────
        private static readonly Color BG = Color.FromArgb(20, 22, 28);
        private static readonly Color PNL = Color.FromArgb(38, 40, 50);
        private static readonly Color ACCENT = Color.FromArgb(0, 120, 215);
        private static readonly Color GREEN = Color.FromArgb(39, 174, 96);
        private static readonly Color RED = Color.FromArgb(200, 58, 50);
        private static readonly Color YELLOW = Color.FromArgb(220, 180, 30);
        private static readonly Color GRAY = Color.FromArgb(100, 102, 112);
        private static readonly Color TXT = Color.FromArgb(230, 232, 238);
        private static readonly Color SUBTLE = Color.FromArgb(140, 142, 158);
        private static readonly Color PURPLE = Color.FromArgb(130, 50, 175);
        private static readonly Color TEAL = Color.FromArgb(20, 140, 140);

        private static readonly Color[] SlotAccent =
        {
            Color.FromArgb(0,  160, 90),    // Device 1 - green
            Color.FromArgb(0,  110, 190),   // Device 2 - blue
            Color.FromArgb(200, 130, 0),    // Device 3 - amber
            Color.FromArgb(160, 40, 160)    // Device 4 - purple
        };

        private static readonly string[] AxisNames = { "A1Axis", "A2Axis", "Z1Axis", "X1Axis" };

        // ─────────────────────────────────────────────────────────────
        //  Init
        // ─────────────────────────────────────────────────────────────

        public MainForm()
        {
            _cfg = _cfgMgr.Load();
            BuildUI();
            LoadAppIcon();
            InitSession();
            HookReaderEvents();
            RefreshAllCards();
            SyncUI();
        }

        private void LoadAppIcon()
        {
            try
            {
                // โหลด icon จากโฟลเดอร์เดียวกับ exe
                string iconPath = Path.Combine(
                    AppDomain.CurrentDomain.BaseDirectory,
                    "bernina_icon.ico");

                if (File.Exists(iconPath))
                    Icon = new Icon(iconPath);
            }
            catch { /* ถ้า icon ไม่มีให้ข้ามไป ไม่ crash */ }
        }

        // ─────────────────────────────────────────────────────────────
        //  UI Construction
        // ─────────────────────────────────────────────────────────────

        private void BuildUI()
        {
            Text = "Hook Parring  —  Measurement System  (v2)";
            Size = new Size(1100, 860);
            MinimumSize = new Size(1000, 760);
            BackColor = BG;
            ForeColor = TXT;
            Font = new Font("Segoe UI", 9f);
            StartPosition = FormStartPosition.CenterScreen;
            FormClosing += OnClosing;

            // ── Root layout ──────────────────────────────────
            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                RowCount = 5,
                ColumnCount = 1,
                BackColor = BG,
                Padding = new Padding(10)
            };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));   // header
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));   // port panel
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 240));  // 4 device cards
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));   // toolbar
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));  // log

            root.Controls.Add(BuildHeader(), 0, 0);
            root.Controls.Add(BuildPortPanel(), 0, 1);
            root.Controls.Add(BuildCardRow(), 0, 2);
            root.Controls.Add(BuildToolbar(), 0, 3);
            root.Controls.Add(BuildLogPanel(), 0, 4);

            // ── Status bar ───────────────────────────────────
            var ss = new StatusStrip { BackColor = Color.FromArgb(28, 30, 38) };
            _statusLbl = new ToolStripStatusLabel("Ready") { ForeColor = SUBTLE };
            var ver = new ToolStripStatusLabel("Hook Parring v2.0  |  .NET 8  |  Single Gateway Port")
            { Alignment = ToolStripItemAlignment.Right, ForeColor = GRAY };
            ss.Items.Add(_statusLbl);
            ss.Items.Add(new ToolStripSeparator());
            ss.Items.Add(ver);

            Controls.Add(root);
            Controls.Add(ss);
        }

        // ─── Header ──────────────────────────────────────────

        private Panel BuildHeader()
        {
            var p = new Panel { Dock = DockStyle.Fill, BackColor = ACCENT, Margin = new Padding(0, 0, 0, 6) };
            p.Controls.Add(new Label
            {
                Text = "⚙  Hook Parring  —  Gateway Receiver Measurement System",
                Font = new Font("Segoe UI", 13f, FontStyle.Bold),
                ForeColor = Color.White,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(14, 0, 0, 0)
            });
            p.Controls.Add(new Label
            {
                Text = $"{DateTime.Now:yyyy-MM-dd}",
                ForeColor = Color.FromArgb(200, 225, 255),
                Font = new Font("Segoe UI", 8.5f),
                Dock = DockStyle.Right,
                Width = 110,
                TextAlign = ContentAlignment.MiddleRight,
                Padding = new Padding(0, 0, 14, 0)
            });
            return p;
        }

        // ─── Port Status Panel ────────────────────────────────

        private Panel BuildPortPanel()
        {
            var p = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(30, 34, 44),
                Margin = new Padding(0, 0, 0, 4),
                Padding = new Padding(12, 0, 12, 0)
            };

            var lbl = new Label
            {
                Text = "📡  Gateway COM Port:",
                ForeColor = SUBTLE,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(12, 16)
            };

            _lblPortInfo = new Label
            {
                Text = $"COM Port: {_cfg.Port.ComPort}  @  {_cfg.Port.BaudRate} bps  |  Flow: {_cfg.Port.FlowControl}",
                ForeColor = Color.FromArgb(180, 190, 210),
                Font = new Font("Segoe UI", 9f),
                AutoSize = true,
                Location = new Point(170, 16)
            };

            _lblPortStatus = new Label
            {
                Text = "○ Disconnected",
                ForeColor = RED,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(580, 16)
            };

            p.Controls.Add(lbl);
            p.Controls.Add(_lblPortInfo);
            p.Controls.Add(_lblPortStatus);
            return p;
        }

        // ─── 4 Device Cards ──────────────────────────────────

        private Panel BuildCardRow()
        {
            var row = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 1,
                BackColor = BG,
                Margin = new Padding(0, 0, 0, 0)
            };
            for (int i = 0; i < 4; i++) row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));

            for (int i = 0; i < 4; i++)
            {
                _cards[i] = BuildCard(i);
                row.Controls.Add(_cards[i], i, 0);
            }
            return row;
        }

        private Panel BuildCard(int idx)
        {
            var card = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = PNL,
                Margin = new Padding(4),
                Padding = new Padding(10, 8, 10, 8)
            };

            // Left-side accent bar
            var bar = new Panel
            {
                Width = 5,
                Dock = DockStyle.Left,
                BackColor = SlotAccent[idx]
            };
            card.Controls.Add(bar);

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                RowCount = 5,
                ColumnCount = 1,
                BackColor = Color.Transparent,
                Padding = new Padding(6, 0, 0, 0)
            };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 20));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));

            // R0: Slot title
            _lblSlotHdr[idx] = new Label
            {
                Text = $"Device {idx + 1}  [{AxisNames[idx]}]",
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                ForeColor = Color.White,
                Dock = DockStyle.Fill
            };

            // R1: Device ID
            _lblDevId[idx] = new Label
            {
                Font = new Font("Consolas", 8.5f),
                ForeColor = Color.FromArgb(160, 220, 160),
                Dock = DockStyle.Fill
            };

            // R2: Status badge
            _lblStatus[idx] = new Label
            {
                Font = new Font("Segoe UI", 8.5f),
                Dock = DockStyle.Fill
            };

            // R3: Value (large)
            _lblValue[idx] = new Label
            {
                Text = "—",
                Font = new Font("Consolas", 24f, FontStyle.Bold),
                ForeColor = SlotAccent[idx],
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter
            };

            // R4: Timestamp
            _lblTime[idx] = new Label
            {
                Text = "",
                ForeColor = SUBTLE,
                Font = new Font("Segoe UI", 7.5f),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.BottomLeft
            };

            layout.Controls.Add(_lblSlotHdr[idx], 0, 0);
            layout.Controls.Add(_lblDevId[idx], 0, 1);
            layout.Controls.Add(_lblStatus[idx], 0, 2);
            layout.Controls.Add(_lblValue[idx], 0, 3);
            layout.Controls.Add(_lblTime[idx], 0, 4);

            card.Controls.Add(layout);
            return card;
        }

        // ─── Toolbar ─────────────────────────────────────────

        private Panel BuildToolbar()
        {
            var bar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                BackColor = BG,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(0, 8, 0, 0)
            };

            _btnConnect = Btn("▶  Connect", GREEN, 110); _btnConnect.Click += (_, _) => DoConnect();
            _btnDisconnect = Btn("⏹  Disconnect", GRAY, 110); _btnDisconnect.Click += (_, _) => DoDisconnect();
            _btnReset = Btn("↺  Reset Session", TEAL, 120); _btnReset.Click += (_, _) => DoReset();
            _btnSendBody = Btn("📤  BODY", ACCENT, 100); _btnSendBody.Click += async (_, _) => await DoSend(_cfg.BodyUrl, "BODY");
            _btnSendGway = Btn("📤  GUIDEWAY", PURPLE, 110); _btnSendGway.Click += async (_, _) => await DoSend(_cfg.GuidewayUrl, "GUIDEWAY");
            _btnSettings = Btn("⚙  Settings", GRAY, 100); _btnSettings.Click += (_, _) => OpenSettings();

            _chkAutoSend = new CheckBox
            {
                Text = "Auto Send",
                ForeColor = Color.FromArgb(180, 220, 180),
                Font = new Font("Segoe UI", 8.5f),
                Checked = _cfg.AutoSend,
                Margin = new Padding(8, 12, 4, 0),
                AutoSize = true
            };
            _chkAutoSend.CheckedChanged += (_, _) =>
            {
                _cfg.AutoSend = _chkAutoSend.Checked;
                _cfgMgr.Save(_cfg);
            };

            _cmbTargetApi = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.FromArgb(50, 55, 70),
                ForeColor = TXT,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5f),
                Width = 100,
                Margin = new Padding(4, 10, 4, 0)
            };
            _cmbTargetApi.Items.AddRange(new object[] { "body", "guideway" });
            _cmbTargetApi.SelectedItem = _cfg.TargetApi;
            _cmbTargetApi.SelectedIndexChanged += (_, _) =>
            {
                _cfg.TargetApi = _cmbTargetApi.SelectedItem?.ToString() ?? "body";
                _cfgMgr.Save(_cfg);
            };

            bar.Controls.Add(_btnConnect);
            bar.Controls.Add(_btnDisconnect);
            bar.Controls.Add(Gap(10));
            bar.Controls.Add(_btnReset);
            bar.Controls.Add(Gap(10));
            bar.Controls.Add(_btnSendBody);
            bar.Controls.Add(_btnSendGway);
            bar.Controls.Add(Gap(10));
            bar.Controls.Add(_chkAutoSend);
            bar.Controls.Add(_cmbTargetApi);
            bar.Controls.Add(Gap(10));
            bar.Controls.Add(_btnSettings);

            return bar;
        }

        // ─── Log ─────────────────────────────────────────────

        private Panel BuildLogPanel()
        {
            var p = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = PNL,
                Margin = new Padding(0, 6, 0, 0),
                Padding = new Padding(6)
            };

            // Progress bar header
            var header = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 34,
                ColumnCount = 3,
                RowCount = 1,
                BackColor = Color.Transparent
            };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140));

            header.Controls.Add(new Label
            {
                Text = "📋  Activity Log",
                ForeColor = SUBTLE,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            }, 0, 0);

            _progress = new ProgressBar
            {
                Dock = DockStyle.Fill,
                Minimum = 0,
                Maximum = 100,
                Value = 0,
                Style = ProgressBarStyle.Continuous,
                Margin = new Padding(8, 6, 8, 6)
            };
            header.Controls.Add(_progress, 1, 0);

            _lblProgress = new Label
            {
                Text = "0 / 0 ready",
                ForeColor = SUBTLE,
                Font = new Font("Segoe UI", 8f),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };
            header.Controls.Add(_lblProgress, 2, 0);

            _log = new RichTextBox
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(14, 16, 20),
                ForeColor = Color.FromArgb(175, 215, 175),
                Font = new Font("Consolas", 9f),
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                ScrollBars = RichTextBoxScrollBars.Vertical
            };

            p.Controls.Add(_log);
            p.Controls.Add(header);
            return p;
        }

        // ─────────────────────────────────────────────────────────────
        //  Service Init
        // ─────────────────────────────────────────────────────────────

        private void InitSession()
        {
            _session = new MeasurementSession(_cfg);
            _session.SlotUpdated += OnSlotUpdated;
            _session.SessionComplete += OnSessionComplete;
        }

        private void HookReaderEvents()
        {
            _reader.PacketReceived += OnPacket;
            _reader.StatusChanged += OnPortStatus;
        }

        // ─────────────────────────────────────────────────────────────
        //  Connect / Disconnect
        // ─────────────────────────────────────────────────────────────

        private void DoConnect()
        {
            Log($"[Port]  Connecting to {_cfg.Port.ComPort} @ {_cfg.Port.BaudRate} bps …", "info");
            bool ok = _reader.Connect(_cfg.Port);
            if (ok)
            {
                DoReset();
                _session.UpdateConfig(_cfg);
                RefreshAllCards();
            }
            SyncUI();
        }

        private void DoDisconnect()
        {
            _reader.Disconnect();
            SyncUI();
        }

        private void DoReset()
        {
            _session.Reset();
            RefreshAllCards();
            UpdateProgress();
            Log("[Session]  Reset — waiting for new readings …", "warn");
        }

        // ─────────────────────────────────────────────────────────────
        //  Incoming Packet → Session
        // ─────────────────────────────────────────────────────────────

        private void OnPacket(object? sender, PacketReceivedEventArgs e)
        {
            var r = e.Reading;
            // Pass to session (session raises SlotUpdated / SessionComplete)
            bool matched = _session.ProcessReading(r);

            // Log unmatched packets briefly
            if (!matched)
                Log($"[COM3]  Unmatched: {r.RawLine}  (DeviceId={r.DeviceId} not in config)", "info");
        }

        private void OnPortStatus(object? sender, PortStatusEventArgs e)
        {
            SafeInvoke(() =>
            {
                _lblPortStatus.Text = e.Connected ? "● Connected" : "○ Disconnected";
                _lblPortStatus.ForeColor = e.Connected ? GREEN : RED;
                Log($"[Port]  {e.Message}", e.Connected ? "ok" : "warn");
                SyncUI();
            });
        }

        // ─────────────────────────────────────────────────────────────
        //  Session Events → UI
        // ─────────────────────────────────────────────────────────────

        private void OnSlotUpdated(object? sender, SlotUpdatedEventArgs e)
        {
            SafeInvoke(() =>
            {
                var st = e.State;
                int idx = e.SlotIndex;

                // Update card
                _lblValue[idx].Text = $"{st.Value:F3}";
                _lblValue[idx].ForeColor = SlotAccent[idx];
                _lblTime[idx].Text = $"@ {st.ReadTime:HH:mm:ss.fff}";

                SetSlotBadge(idx, SlotBadge.Ready);

                // Flash
                _cards[idx].BackColor = Color.FromArgb(30, 65, 30);
                Task.Delay(200).ContinueWith(_ => SafeInvoke(() =>
                    _cards[idx].BackColor = Color.FromArgb(28, 48, 28)));

                Log($"[Slot {idx + 1}] {AxisNames[idx]} = {st.Value:F3} mm  (ID: {st.DeviceId})", "ok");
                UpdateProgress();
            });
        }

        private void OnSessionComplete(object? sender, SessionCompleteEventArgs e)
        {
            SafeInvoke(async () =>
            {
                Log("[Session]  ✔ All enabled slots collected!", "ok");
                UpdateProgress();

                if (_cfg.AutoSend)
                {
                    string url = _cfg.TargetApi == "guideway" ? _cfg.GuidewayUrl : _cfg.BodyUrl;
                    string name = _cfg.TargetApi.ToUpperInvariant();
                    await DoSendPayload(url, name, e.Payload);
                }
                else
                {
                    Log("[Session]  Auto Send is OFF — press Send button manually.", "warn");
                    SetStatus("✔ Ready to send — press BODY or GUIDEWAY");
                }
            });
        }

        // ─────────────────────────────────────────────────────────────
        //  API Send
        // ─────────────────────────────────────────────────────────────

        private async Task DoSend(string url, string name)
        {
            var payload = _session.BuildPayload();
            await DoSendPayload(url, name, payload);
        }

        private async Task DoSendPayload(string url, string name, MeasurementPayload payload)
        {
            var json = ApiClient.ToPrettyJson(payload);
            Log($"[API→{name}]  POST {url}\n{json}", "info");
            SetStatus($"Sending to {name} …");

            _btnSendBody.Enabled = false;
            _btnSendGway.Enabled = false;

            var result = await _api.SendAsync(url, payload);

            _btnSendBody.Enabled = _reader.IsConnected;
            _btnSendGway.Enabled = _reader.IsConnected;

            if (result.Success)
            {
                Log($"[API→{name}]  ✔ {result.Message}", "ok");
                SetStatus($"✔ Sent to {name} [{result.HttpCode}]");
                // Reset for next measurement round
                DoReset();
            }
            else
            {
                Log($"[API→{name}]  ✘ {result.Message}", "err");
                SetStatus($"✘ {name} failed [{result.HttpCode}]");
            }
        }

        // ─────────────────────────────────────────────────────────────
        //  Settings
        // ─────────────────────────────────────────────────────────────

        private void OpenSettings()
        {
            using var dlg = new SettingsForm(_cfg);
            if (dlg.ShowDialog(this) != DialogResult.OK) return;

            bool wasConnected = _reader.IsConnected;
            _reader.Disconnect();

            _cfg = dlg.Config;
            _cfgMgr.Save(_cfg);

            InitSession();
            _lblPortInfo.Text = $"COM Port: {_cfg.Port.ComPort}  @  {_cfg.Port.BaudRate} bps  |  Flow: {_cfg.Port.FlowControl}";
            _chkAutoSend.Checked = _cfg.AutoSend;
            if (_cmbTargetApi.Items.Contains(_cfg.TargetApi))
                _cmbTargetApi.SelectedItem = _cfg.TargetApi;

            RefreshAllCards();
            SyncUI();
            Log("[Settings]  Saved. Reconnect to apply port changes.", "warn");

            if (wasConnected) DoConnect();
        }

        // ─────────────────────────────────────────────────────────────
        //  Card UI helpers
        // ─────────────────────────────────────────────────────────────

        private enum SlotBadge { Disabled, Waiting, Ready, Done }

        private void RefreshAllCards()
        {
            for (int i = 0; i < 4; i++)
            {
                var slot = _cfg.Slots[i];
                _lblDevId[i].Text = $"ID: {(string.IsNullOrEmpty(slot.DeviceId) ? "—" : slot.DeviceId)}";

                if (!slot.Enabled)
                {
                    SetSlotBadge(i, SlotBadge.Disabled);
                    _lblValue[i].Text = "—";
                    _lblValue[i].ForeColor = GRAY;
                    _cards[i].BackColor = Color.FromArgb(32, 32, 36);
                    continue;
                }

                var st = _session?.States[i];
                if (st?.HasReading == true)
                    SetSlotBadge(i, SlotBadge.Ready);
                else
                {
                    SetSlotBadge(i, SlotBadge.Waiting);
                    _lblValue[i].Text = "—";
                    _lblValue[i].ForeColor = SlotAccent[i];
                    _cards[i].BackColor = PNL;
                }
            }
        }

        private void SetSlotBadge(int idx, SlotBadge badge)
        {
            switch (badge)
            {
                case SlotBadge.Disabled:
                    _lblStatus[idx].Text = "○ Disabled (skip)";
                    _lblStatus[idx].ForeColor = GRAY;
                    _cards[idx].BackColor = Color.FromArgb(28, 28, 34);
                    break;
                case SlotBadge.Waiting:
                    _lblStatus[idx].Text = "⏳ Waiting …";
                    _lblStatus[idx].ForeColor = YELLOW;
                    _cards[idx].BackColor = PNL;
                    break;
                case SlotBadge.Ready:
                    _lblStatus[idx].Text = "✔ Ready";
                    _lblStatus[idx].ForeColor = GREEN;
                    _cards[idx].BackColor = Color.FromArgb(24, 50, 26);
                    break;
            }
        }

        private void UpdateProgress()
        {
            var states = _session.States;
            int enabled = states.Count(s => s.IsEnabled);
            int ready = states.Count(s => s.IsEnabled && s.HasReading);
            int pct = enabled == 0 ? 0 : (ready * 100 / enabled);

            _progress.Value = pct;
            _lblProgress.Text = $"{ready} / {enabled} ready";
            _lblProgress.ForeColor = ready == enabled && enabled > 0 ? GREEN : SUBTLE;
        }

        private void SyncUI()
        {
            bool connected = _reader.IsConnected;
            _btnConnect.Enabled = !connected;
            _btnDisconnect.Enabled = connected;
            _btnSendBody.Enabled = connected;
            _btnSendGway.Enabled = connected;
            _btnReset.Enabled = connected;
        }

        // ─────────────────────────────────────────────────────────────
        //  Log
        // ─────────────────────────────────────────────────────────────

        private void Log(string msg, string type = "info")
        {
            SafeInvoke(() =>
            {
                Color color = type switch
                {
                    "ok" => Color.FromArgb(100, 220, 120),
                    "err" => Color.FromArgb(230, 90, 80),
                    "warn" => Color.FromArgb(220, 175, 60),
                    _ => Color.FromArgb(170, 175, 205)
                };

                _log.SelectionStart = _log.TextLength;
                _log.SelectionLength = 0;
                _log.SelectionColor = SUBTLE;
                _log.AppendText($"[{DateTime.Now:HH:mm:ss.fff}]  ");
                _log.SelectionColor = color;
                _log.AppendText(msg + "\n");
                _log.ScrollToCaret();

                if (_log.Lines.Length > 1200) { _log.Clear(); _log.AppendText("[Log trimmed]\n"); }
            });
        }

        private void SetStatus(string msg) =>
            SafeInvoke(() => _statusLbl.Text = msg);

        private void SafeInvoke(Action a)
        {
            try { if (!IsDisposed && IsHandleCreated) Invoke(a); } catch { }
        }

        // ─────────────────────────────────────────────────────────────
        //  Factory helpers
        // ─────────────────────────────────────────────────────────────

        private static Button Btn(string text, Color back, int w = 120) => new()
        {
            Text = text,
            BackColor = back,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Height = 36,
            Width = w,
            MinimumSize = new Size(w, 36),
            Margin = new Padding(4, 0, 4, 0),
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };

        private static Panel Gap(int w) => new() { Width = w, Height = 10, BackColor = Color.Transparent };

        // ─────────────────────────────────────────────────────────────
        //  Exit Password Guard
        // ─────────────────────────────────────────────────────────────

        private void OnClosing(object? sender, FormClosingEventArgs e)
        {
            // ถามรหัสผ่านก่อนออกจากโปรแกรมทุกกรณี
            if (!ConfirmExit())
            {
                e.Cancel = true;   // ยกเลิกการปิด
                return;
            }

            // รหัสถูก → cleanup แล้วออก
            _reader.Dispose();
            _api.Dispose();
        }

        /// <summary>
        /// แสดง popup ขอรหัสผ่าน คืนค่า true ถ้าถูกต้อง
        /// </summary>
        private bool ConfirmExit()
        {
            using var dlg = new ExitPasswordDialog();
            var result = dlg.ShowDialog(this);
            if (result != DialogResult.OK) return false;
            return dlg.EnteredPassword == _cfg.ExitPassword;
        }
    }

    // ─────────────────────────────────────────────────────────────
    //  Exit Password Dialog
    // ─────────────────────────────────────────────────────────────

    internal sealed class ExitPasswordDialog : Form
    {
        public string EnteredPassword { get; private set; } = string.Empty;

        private readonly TextBox _txtPwd;

        private static readonly Color BG = Color.FromArgb(30, 30, 38);
        private static readonly Color INP = Color.FromArgb(50, 52, 65);
        private static readonly Color TXT = Color.FromArgb(230, 232, 238);
        private static readonly Color RED = Color.FromArgb(200, 58, 50);
        private static readonly Color GREEN = Color.FromArgb(39, 174, 96);
        private static readonly Color GRAY = Color.FromArgb(100, 102, 112);

        public ExitPasswordDialog()
        {
            Text = "ยืนยันการปิดโปรแกรม";
            Size = new Size(380, 220);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = BG;
            ForeColor = TXT;
            Font = new Font("Segoe UI", 10f);

            // ── Icon คำเตือน ────────────────────────────────
            var lblIcon = new Label
            {
                Text = "🔒",
                Font = new Font("Segoe UI", 22f),
                ForeColor = Color.FromArgb(220, 160, 30),
                Location = new Point(24, 24),
                Size = new Size(48, 48),
                TextAlign = ContentAlignment.MiddleCenter
            };

            // ── ข้อความ ─────────────────────────────────────
            var lblMsg = new Label
            {
                Text = "กรุณาระบุรหัสผ่านผู้ดูแลระบบ\nเพื่อยืนยันการปิดโปรแกรม",
                ForeColor = TXT,
                Font = new Font("Segoe UI", 9.5f),
                Location = new Point(80, 26),
                Size = new Size(270, 46),
                TextAlign = ContentAlignment.MiddleLeft
            };

            // ── Password Input ───────────────────────────────
            _txtPwd = new TextBox
            {
                UseSystemPasswordChar = true,
                BackColor = INP,
                ForeColor = Color.FromArgb(180, 220, 255),
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Consolas", 12f),
                Location = new Point(24, 92),
                Size = new Size(326, 30),
                TextAlign = HorizontalAlignment.Center
            };
            _txtPwd.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) TryConfirm(); };

            // ── Buttons ──────────────────────────────────────
            var btnOk = new Button
            {
                Text = "✔  ยืนยัน",
                BackColor = RED,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Location = new Point(148, 140),
                Size = new Size(100, 34),
                Cursor = Cursors.Hand
            };
            btnOk.FlatAppearance.BorderSize = 0;
            btnOk.Click += (_, _) => TryConfirm();

            var btnCancel = new Button
            {
                Text = "ยกเลิก",
                BackColor = GRAY,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f),
                Location = new Point(256, 140),
                Size = new Size(94, 34),
                Cursor = Cursors.Hand,
                DialogResult = DialogResult.Cancel
            };
            btnCancel.FlatAppearance.BorderSize = 0;

            Controls.AddRange(new Control[] { lblIcon, lblMsg, _txtPwd, btnOk, btnCancel });
            CancelButton = btnCancel;
            ActiveControl = _txtPwd;
        }

        private void TryConfirm()
        {
            EnteredPassword = _txtPwd.Text;
            DialogResult = DialogResult.OK;
        }
    }
}
