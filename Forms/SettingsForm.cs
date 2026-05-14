// Forms/SettingsForm.cs
// Hook Parring v2 — Settings Dialog

using System;
using System.Drawing;
using System.IO.Ports;
using System.Windows.Forms;
using HookParringApp.Models;

namespace HookParringApp.Forms
{
    public sealed class SettingsForm : Form
    {
        public AppConfig Config { get; private set; }

        // ─── Controls ─────────────────────────────────────────
        private TextBox  _txtBodyUrl    = null!;
        private TextBox  _txtGuidewayUrl = null!;
        private ComboBox _cmbComPort    = null!;
        private ComboBox _cmbBaudRate   = null!;
        private ComboBox _cmbParity     = null!;
        private ComboBox _cmbDataBits   = null!;
        private ComboBox _cmbStopBits   = null!;
        private ComboBox _cmbFlowCtrl   = null!;
        private CheckBox _chkAutoSend   = null!;
        private ComboBox _cmbTargetApi  = null!;

        private readonly CheckBox[] _chkEnabled  = new CheckBox[4];
        private readonly TextBox[]  _txtDeviceId = new TextBox[4];

        // Theme
        private static readonly Color BG     = Color.FromArgb(30, 30, 30);
        private static readonly Color PNL    = Color.FromArgb(45, 45, 48);
        private static readonly Color INP    = Color.FromArgb(58, 58, 65);
        private static readonly Color TXT    = Color.FromArgb(235, 235, 235);
        private static readonly Color SUB    = Color.FromArgb(160, 160, 175);
        private static readonly Color GREEN  = Color.FromArgb(39, 174, 96);
        private static readonly Color GRAY   = Color.FromArgb(105, 105, 112);
        private static readonly Color BLUE   = Color.FromArgb(0, 122, 204);

        private static readonly string[] _axisNames = { "A1Axis", "A2Axis", "Z1Axis", "X1Axis" };

        public SettingsForm(AppConfig config)
        {
            Config = DeepClone(config);
            BuildUI();
            LoadValues();
        }

        // ─────────────────────────────────────────────────────────────
        //  UI
        // ─────────────────────────────────────────────────────────────

        private void BuildUI()
        {
            Text            = "⚙  Settings — Hook Parring";
            Size            = new Size(620, 640);
            MinimumSize     = new Size(620, 600);
            BackColor       = BG;
            ForeColor       = TXT;
            Font            = new Font("Segoe UI", 9f);
            StartPosition   = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox     = false;

            var tabs = new TabControl { Dock = DockStyle.Fill };
            tabs.TabPages.Add(BuildSerialTab());
            tabs.TabPages.Add(BuildDevicesTab());
            tabs.TabPages.Add(BuildApiTab());

            var footer = BuildFooter();

            Controls.Add(tabs);
            Controls.Add(footer);
        }

        // ─── Tab: Serial Port ─────────────────────────────────

        private TabPage BuildSerialTab()
        {
            var page   = Tab("Serial Port (Gateway)");
            var layout = Grid(8, 2, new Padding(20, 16, 20, 8));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < 8; i++) layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));

            // Info banner
            var banner = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(20, 60, 100), Padding = new Padding(10, 6, 10, 6) };
            var bannerLbl = new Label
            {
                Text      = "📡  Mitutoyo U-WAVE-R Gateway → COM Port เดียว  (รับสัญญาณจาก Vernier ทุกเครื่อง)",
                ForeColor = Color.FromArgb(180, 220, 255),
                Font      = new Font("Segoe UI", 8.5f, FontStyle.Italic),
                Dock      = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };
            banner.Controls.Add(bannerLbl);
            layout.Controls.Add(banner, 0, 0);
            layout.SetColumnSpan(banner, 2);

            // COM port dropdown (available ports + manual)
            _cmbComPort = Combo(Array.Empty<string>());
            RefreshComPorts();

            AddRow(layout, 1, "COM Port:",     _cmbComPort);
            AddRow(layout, 2, "Baud Rate:",    _cmbBaudRate   = Combo(new[]{"1200","2400","4800","9600","14400","19200","28800","38400","57600","115200"}));
            AddRow(layout, 3, "Parity:",       _cmbParity     = Combo(new[]{"None","Odd","Even","Mark","Space"}));
            AddRow(layout, 4, "Data Bits:",    _cmbDataBits   = Combo(new[]{"5","6","7","8"}));
            AddRow(layout, 5, "Stop Bits:",    _cmbStopBits   = Combo(new[]{"1","1.5","2"}));
            AddRow(layout, 6, "Flow Control:", _cmbFlowCtrl   = Combo(new[]{"None","RTS/CTS","XON/XOFF","Both"}));

            var btnRefresh = Btn("⟳  Refresh COM Ports", GRAY, 160, 28);
            btnRefresh.Click += (_, _) => RefreshComPorts();
            layout.Controls.Add(btnRefresh, 1, 7);

            page.Controls.Add(layout);
            return page;
        }

        private void RefreshComPorts()
        {
            var ports = SerialPort.GetPortNames();
            var prev  = _cmbComPort.Text;
            _cmbComPort.Items.Clear();
            _cmbComPort.Items.AddRange(ports);
            // Add COM3 manually if not in list (for display purposes)
            if (!_cmbComPort.Items.Contains("COM3")) _cmbComPort.Items.Insert(0, "COM3");
            _cmbComPort.Text = prev.Length > 0 ? prev : (ports.Length > 0 ? ports[0] : "COM3");
        }

        // ─── Tab: Devices ─────────────────────────────────────

        private TabPage BuildDevicesTab()
        {
            var page   = Tab("Device Slots");
            var layout = Grid(6, 1, new Padding(16, 12, 16, 8));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));  // header
            for (int i = 0; i < 4; i++) layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 68));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            // Header
            var hdr = new Label
            {
                Text      = "กำหนด Device ID ของ Vernier แต่ละเครื่องและ Axis ที่ map กัน",
                ForeColor = Color.FromArgb(160, 200, 255),
                Font      = new Font("Segoe UI", 8.5f, FontStyle.Italic),
                Dock      = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };
            layout.Controls.Add(hdr, 0, 0);

            // Device slot rows
            Color[] slotColors = {
                Color.FromArgb(28, 55, 28),
                Color.FromArgb(28, 45, 65),
                Color.FromArgb(55, 40, 20),
                Color.FromArgb(50, 25, 50)
            };

            for (int i = 0; i < 4; i++)
            {
                int cap = i;
                var card = new Panel
                {
                    Dock      = DockStyle.Fill,
                    BackColor = slotColors[i],
                    Margin    = new Padding(0, 4, 0, 4),
                    Padding   = new Padding(10, 6, 10, 6)
                };

                var row = new TableLayoutPanel
                {
                    Dock        = DockStyle.Fill,
                    ColumnCount = 4,
                    RowCount    = 1,
                    BackColor   = Color.Transparent
                };
                row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 30));   // checkbox
                row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 160));  // label
                row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));   // "Device ID:"
                row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));   // textbox

                _chkEnabled[i] = new CheckBox
                {
                    Dock      = DockStyle.Fill,
                    ForeColor = TXT,
                    Margin    = new Padding(0, 12, 0, 0)
                };

                var lblSlot = new Label
                {
                    Text      = $"Device {i + 1}  →  {_axisNames[i]}",
                    Font      = new Font("Segoe UI", 10f, FontStyle.Bold),
                    ForeColor = Color.White,
                    Dock      = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleLeft
                };

                var lblId = new Label
                {
                    Text      = "Device ID:",
                    ForeColor = SUB,
                    Dock      = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleRight,
                    Padding   = new Padding(0, 0, 8, 0)
                };

                _txtDeviceId[i] = new TextBox
                {
                    Dock        = DockStyle.Fill,
                    BackColor   = INP,
                    ForeColor   = Color.FromArgb(140, 220, 140),
                    BorderStyle = BorderStyle.FixedSingle,
                    Font        = new Font("Consolas", 10f, FontStyle.Bold),
                    Margin      = new Padding(0, 6, 0, 6)
                };
                var tip = new ToolTip();
                tip.SetToolTip(_txtDeviceId[i], "Device ID จาก Vernier เช่น DT10002 (ต้องตรงกับ ID ใน packet)");

                row.Controls.Add(_chkEnabled[i],   0, 0);
                row.Controls.Add(lblSlot,           1, 0);
                row.Controls.Add(lblId,             2, 0);
                row.Controls.Add(_txtDeviceId[i],  3, 0);

                card.Controls.Add(row);
                layout.Controls.Add(card, 0, i + 1);
            }

            page.Controls.Add(layout);
            return page;
        }

        // ─── Tab: API ─────────────────────────────────────────

        private TabPage BuildApiTab()
        {
            var page   = Tab("API & Behavior");
            var layout = Grid(7, 2, new Padding(20, 16, 20, 8));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < 7; i++) layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));

            _txtBodyUrl     = InputBox();
            _txtGuidewayUrl = InputBox();
            _chkAutoSend    = new CheckBox { ForeColor = TXT, Text = "ส่ง API อัตโนมัติเมื่อครบทุก Device ที่ Enabled" };
            _cmbTargetApi   = Combo(new[] { "body", "guideway" });

            AddRow(layout, 0, "Body URL:",     _txtBodyUrl);
            AddRow(layout, 1, "Guideway URL:", _txtGuidewayUrl);

            layout.Controls.Add(new Label { Text = "Auto Send:", ForeColor = SUB, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 2);
            layout.Controls.Add(_chkAutoSend, 1, 2);

            AddRow(layout, 3, "Default API:", _cmbTargetApi);

            var note = new Label
            {
                Text      = "ℹ  WoNo / BoxNo / OprNo ส่งเป็น \"-\" เสมอ (ระบบเว็บกำหนด)\n   MacSn สร้างอัตโนมัติจาก Device IDs เช่น \"DT10002,DT10000,-,-\"",
                ForeColor = Color.FromArgb(150, 200, 150),
                Font      = new Font("Segoe UI", 8.5f, FontStyle.Italic),
                Dock      = DockStyle.Fill,
                AutoSize  = false
            };
            layout.Controls.Add(note, 0, 5);
            layout.SetColumnSpan(note, 2);

            page.Controls.Add(layout);
            return page;
        }

        // ─── Footer ───────────────────────────────────────────

        private Panel BuildFooter()
        {
            var p = new Panel { Dock = DockStyle.Bottom, Height = 52, BackColor = Color.FromArgb(38, 38, 42) };

            var btnSave   = Btn("✔  Save & Close", GREEN, 130, 34);
            var btnCancel = Btn("Cancel",           GRAY,   90, 34);
            btnSave.DialogResult   = DialogResult.OK;
            btnCancel.DialogResult = DialogResult.Cancel;
            btnSave.Click += (_, _) => { SaveValues(); DialogResult = DialogResult.OK; };

            p.Controls.Add(btnSave);
            p.Controls.Add(btnCancel);
            p.Resize += (_, _) =>
            {
                btnSave.Location   = new Point(p.Width - 240, 9);
                btnCancel.Location = new Point(p.Width - 104, 9);
            };
            btnSave.Location   = new Point(360, 9);
            btnCancel.Location = new Point(500, 9);

            AcceptButton = btnSave;
            CancelButton = btnCancel;
            return p;
        }

        // ─────────────────────────────────────────────────────────────
        //  Load / Save
        // ─────────────────────────────────────────────────────────────

        private void LoadValues()
        {
            // API
            _txtBodyUrl.Text     = Config.BodyUrl;
            _txtGuidewayUrl.Text = Config.GuidewayUrl;
            _chkAutoSend.Checked = Config.AutoSend;
            SetCombo(_cmbTargetApi, Config.TargetApi);

            // Serial port
            _cmbComPort.Text = Config.Port.ComPort;
            SetCombo(_cmbBaudRate,  Config.Port.BaudRate.ToString());
            SetCombo(_cmbParity,    Config.Port.Parity);
            SetCombo(_cmbDataBits,  Config.Port.DataBits.ToString());
            SetCombo(_cmbStopBits,  Config.Port.StopBits);
            SetCombo(_cmbFlowCtrl,  Config.Port.FlowControl);

            // Devices
            for (int i = 0; i < 4; i++)
            {
                _chkEnabled[i].Checked  = Config.Slots[i].Enabled;
                _txtDeviceId[i].Text    = Config.Slots[i].DeviceId;
            }
        }

        private void SaveValues()
        {
            Config.BodyUrl     = _txtBodyUrl.Text.Trim();
            Config.GuidewayUrl = _txtGuidewayUrl.Text.Trim();
            Config.AutoSend    = _chkAutoSend.Checked;
            Config.TargetApi   = _cmbTargetApi.SelectedItem?.ToString() ?? "body";

            Config.Port.ComPort     = _cmbComPort.Text.Trim().ToUpperInvariant();
            Config.Port.Parity      = _cmbParity.SelectedItem?.ToString()   ?? "None";
            Config.Port.StopBits    = _cmbStopBits.SelectedItem?.ToString() ?? "1";
            Config.Port.FlowControl = _cmbFlowCtrl.SelectedItem?.ToString() ?? "RTS/CTS";
            if (int.TryParse(_cmbBaudRate.SelectedItem?.ToString(), out int baud)) Config.Port.BaudRate = baud;
            if (int.TryParse(_cmbDataBits.SelectedItem?.ToString(), out int db))   Config.Port.DataBits = db;

            for (int i = 0; i < 4; i++)
            {
                Config.Slots[i].Enabled  = _chkEnabled[i].Checked;
                Config.Slots[i].DeviceId = _txtDeviceId[i].Text.Trim().ToUpperInvariant();
            }
        }

        // ─────────────────────────────────────────────────────────────
        //  Factory helpers
        // ─────────────────────────────────────────────────────────────

        private static TabPage Tab(string title) =>
            new(title) { BackColor = Color.FromArgb(42, 42, 46), ForeColor = TXT };

        private static TableLayoutPanel Grid(int rows, int cols, Padding pad) =>
            new() { Dock = DockStyle.Fill, RowCount = rows, ColumnCount = cols, Padding = pad, BackColor = Color.Transparent };

        private static ComboBox Combo(string[] items)
        {
            var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, BackColor = INP, ForeColor = TXT, FlatStyle = FlatStyle.Flat, Dock = DockStyle.Fill };
            c.Items.AddRange(items);
            return c;
        }

        private static TextBox InputBox() =>
            new() { BackColor = INP, ForeColor = TXT, BorderStyle = BorderStyle.FixedSingle, Dock = DockStyle.Fill };

        private static Button Btn(string text, Color back, int w, int h) =>
            new() { Text = text, BackColor = back, ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Width = w, Height = h, Font = new Font("Segoe UI", 9f, FontStyle.Bold), Cursor = Cursors.Hand };

        private static void AddRow(TableLayoutPanel tl, int row, string label, Control ctrl)
        {
            tl.Controls.Add(new Label { Text = label, ForeColor = SUB, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, row);
            ctrl.Dock = DockStyle.Fill;
            tl.Controls.Add(ctrl, 1, row);
        }

        private static void SetCombo(ComboBox c, string val)
        {
            int idx = c.Items.IndexOf(val);
            c.SelectedIndex = idx >= 0 ? idx : (c.Items.Count > 0 ? 0 : -1);
        }

        // ─── Deep Clone ──────────────────────────────────────

        private static AppConfig DeepClone(AppConfig src)
        {
            var cfg = new AppConfig
            {
                BodyUrl     = src.BodyUrl,
                GuidewayUrl = src.GuidewayUrl,
                AutoSend    = src.AutoSend,
                TargetApi   = src.TargetApi,
                Port        = new SerialPortConfig
                {
                    ComPort     = src.Port.ComPort,
                    BaudRate    = src.Port.BaudRate,
                    Parity      = src.Port.Parity,
                    DataBits    = src.Port.DataBits,
                    StopBits    = src.Port.StopBits,
                    FlowControl = src.Port.FlowControl
                },
                Slots = new DeviceSlotConfig[4]
            };
            for (int i = 0; i < 4; i++)
                cfg.Slots[i] = new DeviceSlotConfig
                {
                    SlotIndex = src.Slots[i].SlotIndex,
                    Enabled   = src.Slots[i].Enabled,
                    DeviceId  = src.Slots[i].DeviceId
                };
            return cfg;
        }
    }
}
