using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace InternetSpeedMeter
{
    public class SettingsForm : Form
    {
        private AppSettings _savedSettings;
        private AppSettings _working;
        private readonly NetworkMonitor _monitor;
        private readonly SpeedOverlayForm _overlay;
        private bool _suppressEvents;

        // General tab controls
        private ComboBox _cmbAdapter;
        private ComboBox _cmbUnitMode;
        private ComboBox _cmbUnitCase;
        private ComboBox _cmbDecimals;
        private ComboBox _cmbInterval;
        private CheckBox _chkStartup;
        private CheckBox _chkTrayIcon;
        private Label _lblLiveAdapter;
        private Label _lblLiveSpeed;
        private Label _lblLiveSession;

        // Appearance tab controls
        private ComboBox _cmbLayout;
        private ComboBox _cmbPrefix;
        private CheckBox _chkUploadFirst;
        private ComboBox _cmbFont;
        private NumericUpDown _numFontSize;
        private CheckBox _chkFontBold;
        private Button _btnDlColor;
        private Button _btnUlColor;
        private Button _btnBgColor;
        private TrackBar _trkOpacity;
        private Label _lblOpacityVal;
        private NumericUpDown _numRadius;
        private NumericUpDown _numPadX;
        private NumericUpDown _numPadY;
        private CheckBox _chkBorder;

        // Position tab controls
        private ComboBox _cmbPosPreset;
        private NumericUpDown _numPosX;
        private NumericUpDown _numPosY;
        private CheckBox _chkRememberPos;
        private CheckBox _chkLockPos;
        private CheckBox _chkKeepAboveTaskbar;
        private CheckBox _chkHideFullscreen;

        public SettingsForm(AppSettings settings, NetworkMonitor monitor, SpeedOverlayForm overlay)
        {
            _savedSettings = settings;
            _working = settings.Clone();
            _monitor = monitor;
            _overlay = overlay;

            Text = "Internet Speed Meter - Settings";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = true;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Font;
            Font = new Font("Segoe UI", 9f);
            ClientSize = new Size(490, 470);
            Icon = overlay.Icon;

            BuildUi();
            LoadControlsFromSettings(_working);
            UpdateLiveStats(_overlay.CurrentSample);

            FormClosing += OnSettingsFormClosing;
        }

        public void RefreshFromSettings(AppSettings updated)
        {
            _savedSettings = updated;
            _working = updated.Clone();
            LoadControlsFromSettings(_working);
        }

        public void UpdateLiveStats(SpeedSample sample)
        {
            if (IsDisposed) return;

            string dl = NetworkMonitor.FormatSpeed(sample.DownloadBytesPerSec, _working.UnitMode, _working.UnitCase, _working.DecimalPlaces);
            string ul = NetworkMonitor.FormatSpeed(sample.UploadBytesPerSec, _working.UnitMode, _working.UnitCase, _working.DecimalPlaces);

            _lblLiveAdapter.Text = "Active: " + (string.IsNullOrEmpty(sample.ActiveAdapterSummary) ? "None" : sample.ActiveAdapterSummary);
            _lblLiveSpeed.Text = "Speed:  ↓ " + dl + "    ↑ " + ul;
            _lblLiveSession.Text = "Session:  ↓ " + NetworkMonitor.FormatBytesTotal(sample.SessionDownloadBytes) +
                                   "    ↑ " + NetworkMonitor.FormatBytesTotal(sample.SessionUploadBytes);
        }

        private void BuildUi()
        {
            TabControl tabs = new TabControl
            {
                Location = new Point(12, 12),
                Size = new Size(466, 405)
            };

            TabPage tabGeneral = new TabPage("General & Units") { Padding = new Padding(10), UseVisualStyleBackColor = true };
            TabPage tabAppearance = new TabPage("Appearance") { Padding = new Padding(10), UseVisualStyleBackColor = true };
            TabPage tabPosition = new TabPage("Position & Behavior") { Padding = new Padding(10), UseVisualStyleBackColor = true };

            BuildGeneralTab(tabGeneral);
            BuildAppearanceTab(tabAppearance);
            BuildPositionTab(tabPosition);

            tabs.TabPages.Add(tabGeneral);
            tabs.TabPages.Add(tabAppearance);
            tabs.TabPages.Add(tabPosition);
            Controls.Add(tabs);

            Button btnReset = new Button
            {
                Text = "Reset Defaults",
                Location = new Point(12, 429),
                Size = new Size(105, 28)
            };
            btnReset.Click += OnResetDefaults;

            Button btnApply = new Button
            {
                Text = "Apply",
                Location = new Point(228, 429),
                Size = new Size(78, 28)
            };
            btnApply.Click += (s, e) => CommitSettings(false);

            Button btnOk = new Button
            {
                Text = "Save && Close",
                Location = new Point(312, 429),
                Size = new Size(88, 28)
            };
            btnOk.Click += (s, e) => CommitSettings(true);

            Button btnCancel = new Button
            {
                Text = "Cancel",
                Location = new Point(406, 429),
                Size = new Size(72, 28)
            };
            btnCancel.Click += (s, e) => Close();

            Controls.AddRange(new Control[] { btnReset, btnApply, btnOk, btnCancel });
            AcceptButton = btnOk;
            CancelButton = btnCancel;
        }

        private void BuildGeneralTab(TabPage page)
        {
            int y = 14;
            int lblX = 14;
            int ctrlX = 155;
            int ctrlW = 280;

            AddLabel(page, "Network Adapter:", lblX, y + 3);
            _cmbAdapter = new ComboBox
            {
                Location = new Point(ctrlX, y),
                Size = new Size(218, 23),
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            _cmbAdapter.SelectedIndexChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                AdapterInfo info = _cmbAdapter.SelectedItem as AdapterInfo;
                if (info != null)
                {
                    _working.AdapterId = info.Id;
                    PreviewChanges(false);
                }
            };

            Button btnRefreshNic = new Button
            {
                Text = "Refresh",
                Location = new Point(ctrlX + 224, y - 1),
                Size = new Size(56, 25)
            };
            btnRefreshNic.Click += (s, e) => PopulateAdapters();
            page.Controls.Add(_cmbAdapter);
            page.Controls.Add(btnRefreshNic);

            y += 34;
            AddLabel(page, "Speed Unit:", lblX, y + 3);
            _cmbUnitMode = new ComboBox
            {
                Location = new Point(ctrlX, y),
                Size = new Size(ctrlW, 23),
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            _cmbUnitMode.Items.AddRange(new object[]
            {
                "Auto Bytes (B/s, KB/s, MB/s, GB/s)",
                "Auto Bits (bps, Kbps, Mbps, Gbps)",
                "Fixed MB/s (Megabytes per sec)",
                "Fixed Mbps (Megabits per sec)"
            });
            _cmbUnitMode.SelectedIndexChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                _working.UnitMode = (SpeedUnitMode)_cmbUnitMode.SelectedIndex;
                PreviewChanges(false);
            };
            page.Controls.Add(_cmbUnitMode);

            y += 34;
            AddLabel(page, "Unit Label Format:", lblX, y + 3);
            _cmbUnitCase = new ComboBox
            {
                Location = new Point(ctrlX, y),
                Size = new Size(ctrlW, 23),
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            _cmbUnitCase.Items.AddRange(new object[]
            {
                "Standard (MB/s · Mbps)",
                "Uppercase (MBPS · KBPS)",
                "Lowercase (mbps · kbps)"
            });
            _cmbUnitCase.SelectedIndexChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                _working.UnitCase = (UnitCaseStyle)_cmbUnitCase.SelectedIndex;
                PreviewChanges(false);
            };
            page.Controls.Add(_cmbUnitCase);

            y += 34;
            AddLabel(page, "Decimal Places:", lblX, y + 3);
            _cmbDecimals = new ComboBox
            {
                Location = new Point(ctrlX, y),
                Size = new Size(100, 23),
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            _cmbDecimals.Items.AddRange(new object[] { "0", "1", "2" });
            _cmbDecimals.SelectedIndexChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                _working.DecimalPlaces = _cmbDecimals.SelectedIndex;
                PreviewChanges(false);
            };
            page.Controls.Add(_cmbDecimals);

            y += 34;
            AddLabel(page, "Update Interval:", lblX, y + 3);
            _cmbInterval = new ComboBox
            {
                Location = new Point(ctrlX, y),
                Size = new Size(130, 23),
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            _cmbInterval.Items.AddRange(new object[] { "500 ms (Fast)", "1000 ms (Normal)", "1500 ms", "2000 ms (Low CPU)", "3000 ms" });
            _cmbInterval.SelectedIndexChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                int[] intervals = { 500, 1000, 1500, 2000, 3000 };
                int idx = _cmbInterval.SelectedIndex;
                if (idx >= 0 && idx < intervals.Length)
                {
                    _working.UpdateIntervalMs = intervals[idx];
                    PreviewChanges(false);
                }
            };
            page.Controls.Add(_cmbInterval);

            y += 38;
            _chkStartup = new CheckBox
            {
                Text = "Start automatically with Windows",
                Location = new Point(ctrlX, y),
                Size = new Size(260, 22)
            };
            _chkStartup.CheckedChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                _working.RunAtStartup = _chkStartup.Checked;
            };
            page.Controls.Add(_chkStartup);

            y += 26;
            _chkTrayIcon = new CheckBox
            {
                Text = "Show icon in system tray",
                Location = new Point(ctrlX, y),
                Size = new Size(260, 22)
            };
            _chkTrayIcon.CheckedChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                _working.ShowTrayIcon = _chkTrayIcon.Checked;
                PreviewChanges(false);
            };
            page.Controls.Add(_chkTrayIcon);

            // Live Stats GroupBox
            GroupBox grpLive = new GroupBox
            {
                Text = "Live Network Info",
                Location = new Point(14, 255),
                Size = new Size(428, 108)
            };

            _lblLiveAdapter = new Label { Location = new Point(12, 22), Size = new Size(404, 18), AutoEllipsis = true };
            _lblLiveSpeed = new Label { Location = new Point(12, 44), Size = new Size(404, 18), Font = new Font(Font, FontStyle.Bold) };
            _lblLiveSession = new Label { Location = new Point(12, 66), Size = new Size(300, 18) };

            Button btnResetSession = new Button
            {
                Text = "Reset Session",
                Location = new Point(320, 62),
                Size = new Size(96, 25)
            };
            btnResetSession.Click += (s, e) =>
            {
                _monitor.ResetSession();
                UpdateLiveStats(_monitor.Sample(_working.AdapterId));
            };

            grpLive.Controls.AddRange(new Control[] { _lblLiveAdapter, _lblLiveSpeed, _lblLiveSession, btnResetSession });
            page.Controls.Add(grpLive);
        }

        private void BuildAppearanceTab(TabPage page)
        {
            int y = 12;
            AddLabel(page, "Theme Presets:", 14, y + 4);

            Button btnDark = new Button { Text = "Dark Pill", Location = new Point(135, y), Size = new Size(74, 25) };
            Button btnLight = new Button { Text = "Light Pill", Location = new Point(213, y), Size = new Size(74, 25) };
            Button btnTransLight = new Button { Text = "Clear (Light)", Location = new Point(291, y), Size = new Size(78, 25) };
            Button btnTransDark = new Button { Text = "Clear (Dark)", Location = new Point(373, y), Size = new Size(74, 25) };

            btnDark.Click += (s, e) => ApplyThemePreset(Color.FromArgb(24, 24, 27), 215, Color.FromArgb(74, 222, 128), Color.FromArgb(56, 189, 248), true);
            btnLight.Click += (s, e) => ApplyThemePreset(Color.FromArgb(244, 244, 245), 230, Color.FromArgb(21, 128, 61), Color.FromArgb(3, 105, 161), true);
            btnTransLight.Click += (s, e) => ApplyThemePreset(Color.FromArgb(0, 0, 0), 0, Color.FromArgb(134, 239, 172), Color.FromArgb(125, 211, 252), false);
            btnTransDark.Click += (s, e) => ApplyThemePreset(Color.FromArgb(255, 255, 255), 0, Color.FromArgb(22, 101, 52), Color.FromArgb(30, 64, 175), false);

            page.Controls.AddRange(new Control[] { btnDark, btnLight, btnTransLight, btnTransDark });

            y += 36;
            AddLabel(page, "Layout:", 14, y + 3);
            _cmbLayout = new ComboBox
            {
                Location = new Point(135, y),
                Size = new Size(155, 23),
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            _cmbLayout.Items.AddRange(new object[] { "Two Lines (Stacked)", "Single Line (Side by Side)" });
            _cmbLayout.SelectedIndexChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                _working.Layout = (LayoutStyle)_cmbLayout.SelectedIndex;
                PreviewChanges(true);
            };
            page.Controls.Add(_cmbLayout);

            _chkUploadFirst = new CheckBox
            {
                Text = "Upload First",
                Location = new Point(305, y + 2),
                Size = new Size(120, 22)
            };
            _chkUploadFirst.CheckedChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                _working.UploadFirst = _chkUploadFirst.Checked;
                PreviewChanges(false);
            };
            page.Controls.Add(_chkUploadFirst);

            y += 32;
            AddLabel(page, "Indicators:", 14, y + 3);
            _cmbPrefix = new ComboBox
            {
                Location = new Point(135, y),
                Size = new Size(200, 23),
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            _cmbPrefix.Items.AddRange(new object[] { "Arrows (↓ / ↑)", "Text Labels (D: / U:)", "Download Only", "Upload Only" });
            _cmbPrefix.SelectedIndexChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                _working.Prefix = (PrefixStyle)_cmbPrefix.SelectedIndex;
                PreviewChanges(true);
            };
            page.Controls.Add(_cmbPrefix);

            y += 32;
            AddLabel(page, "Font:", 14, y + 3);
            _cmbFont = new ComboBox
            {
                Location = new Point(135, y),
                Size = new Size(165, 23),
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            PopulateFonts();
            _cmbFont.SelectedIndexChanged += (s, e) =>
            {
                if (_suppressEvents || _cmbFont.SelectedItem == null) return;
                _working.FontName = _cmbFont.SelectedItem.ToString();
                PreviewChanges(true);
            };

            _numFontSize = new NumericUpDown
            {
                Location = new Point(308, y),
                Size = new Size(58, 23),
                DecimalPlaces = 1,
                Increment = 0.5m,
                Minimum = 7.0m,
                Maximum = 18.0m
            };
            _numFontSize.ValueChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                _working.FontSize = (float)_numFontSize.Value;
                PreviewChanges(true);
            };

            _chkFontBold = new CheckBox
            {
                Text = "Bold",
                Location = new Point(375, y + 2),
                Size = new Size(65, 22)
            };
            _chkFontBold.CheckedChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                _working.FontBold = _chkFontBold.Checked;
                PreviewChanges(true);
            };
            page.Controls.AddRange(new Control[] { _cmbFont, _numFontSize, _chkFontBold });

            y += 36;
            AddLabel(page, "Colors:", 14, y + 4);
            _btnDlColor = new Button { Text = "Download", Location = new Point(135, y), Size = new Size(92, 26), FlatStyle = FlatStyle.Flat };
            _btnUlColor = new Button { Text = "Upload", Location = new Point(235, y), Size = new Size(92, 26), FlatStyle = FlatStyle.Flat };
            _btnBgColor = new Button { Text = "Background", Location = new Point(335, y), Size = new Size(98, 26), FlatStyle = FlatStyle.Flat };

            _btnDlColor.Click += (s, e) => PickColor(_working.DownloadColor, c => { _working.DownloadColor = c; RefreshColorButtons(); PreviewChanges(false); });
            _btnUlColor.Click += (s, e) => PickColor(_working.UploadColor, c => { _working.UploadColor = c; RefreshColorButtons(); PreviewChanges(false); });
            _btnBgColor.Click += (s, e) => PickColor(_working.BackgroundColor, c => { _working.BackgroundColor = c; RefreshColorButtons(); PreviewChanges(false); });
            page.Controls.AddRange(new Control[] { _btnDlColor, _btnUlColor, _btnBgColor });

            y += 38;
            AddLabel(page, "Bg Opacity:", 14, y + 6);
            _trkOpacity = new TrackBar
            {
                Location = new Point(130, y),
                Size = new Size(245, 32),
                Minimum = 0,
                Maximum = 255,
                TickFrequency = 25,
                AutoSize = false
            };
            _lblOpacityVal = new Label { Location = new Point(382, y + 6), Size = new Size(55, 20) };
            _trkOpacity.ValueChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                _working.BackgroundOpacity = _trkOpacity.Value;
                _lblOpacityVal.Text = Math.Round(_trkOpacity.Value * 100.0 / 255.0) + "%";
                PreviewChanges(false);
            };
            page.Controls.AddRange(new Control[] { _trkOpacity, _lblOpacityVal });

            y += 40;
            AddLabel(page, "Corner Radius:", 14, y + 3);
            _numRadius = new NumericUpDown { Location = new Point(135, y), Size = new Size(58, 23), Minimum = 0, Maximum = 16 };
            _numRadius.ValueChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                _working.CornerRadius = (int)_numRadius.Value;
                PreviewChanges(false);
            };

            _chkBorder = new CheckBox { Text = "Subtle Border", Location = new Point(210, y + 2), Size = new Size(120, 22) };
            _chkBorder.CheckedChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                _working.ShowBorder = _chkBorder.Checked;
                PreviewChanges(false);
            };
            page.Controls.AddRange(new Control[] { _numRadius, _chkBorder });

            y += 34;
            AddLabel(page, "Padding (X / Y):", 14, y + 3);
            _numPadX = new NumericUpDown { Location = new Point(135, y), Size = new Size(58, 23), Minimum = 2, Maximum = 24 };
            _numPadY = new NumericUpDown { Location = new Point(202, y), Size = new Size(58, 23), Minimum = 1, Maximum = 16 };
            _numPadX.ValueChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                _working.PaddingX = (int)_numPadX.Value;
                PreviewChanges(true);
            };
            _numPadY.ValueChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                _working.PaddingY = (int)_numPadY.Value;
                PreviewChanges(true);
            };
            page.Controls.AddRange(new Control[] { _numPadX, _numPadY });
        }

        private void BuildPositionTab(TabPage page)
        {
            int y = 16;
            AddLabel(page, "Position Preset:", 14, y + 3);
            _cmbPosPreset = new ComboBox
            {
                Location = new Point(145, y),
                Size = new Size(280, 23),
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            _cmbPosPreset.Items.AddRange(new object[]
            {
                "Custom (Drag or Manual X/Y)",
                "Taskbar - Right (Near System Tray)",
                "Taskbar - Left",
                "Screen - Top Right",
                "Screen - Top Left",
                "Screen - Bottom Right",
                "Screen - Bottom Left"
            });
            _cmbPosPreset.SelectedIndexChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                _working.PosPreset = (PositionPreset)_cmbPosPreset.SelectedIndex;
                PreviewChanges(true);
                SyncPositionInputsFromOverlay();
            };
            page.Controls.Add(_cmbPosPreset);

            y += 38;
            AddLabel(page, "Coordinates (X, Y):", 14, y + 3);
            Rectangle vs = SystemInformation.VirtualScreen;
            _numPosX = new NumericUpDown
            {
                Location = new Point(145, y),
                Size = new Size(80, 23),
                Minimum = vs.Left - 500,
                Maximum = vs.Right + 500
            };
            _numPosY = new NumericUpDown
            {
                Location = new Point(235, y),
                Size = new Size(80, 23),
                Minimum = vs.Top - 500,
                Maximum = vs.Bottom + 500
            };

            EventHandler coordChanged = (s, e) =>
            {
                if (_suppressEvents) return;
                _working.PosPreset = PositionPreset.Custom;
                _working.LastX = (int)_numPosX.Value;
                _working.LastY = (int)_numPosY.Value;
                _suppressEvents = true;
                _cmbPosPreset.SelectedIndex = 0;
                _suppressEvents = false;
                PreviewChanges(false);
            };
            _numPosX.ValueChanged += coordChanged;
            _numPosY.ValueChanged += coordChanged;

            Button btnSnapTaskbar = new Button
            {
                Text = "Snap to Taskbar",
                Location = new Point(325, y - 1),
                Size = new Size(105, 25)
            };
            btnSnapTaskbar.Click += (s, e) =>
            {
                _working.PosPreset = PositionPreset.TaskbarRight;
                _suppressEvents = true;
                _cmbPosPreset.SelectedIndex = (int)PositionPreset.TaskbarRight;
                _suppressEvents = false;
                PreviewChanges(true);
                SyncPositionInputsFromOverlay();
            };
            page.Controls.AddRange(new Control[] { _numPosX, _numPosY, btnSnapTaskbar });

            y += 44;
            _chkRememberPos = new CheckBox
            {
                Text = "Remember last position across restarts",
                Location = new Point(145, y),
                Size = new Size(290, 22)
            };
            _chkRememberPos.CheckedChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                _working.RememberPosition = _chkRememberPos.Checked;
            };
            page.Controls.Add(_chkRememberPos);

            y += 30;
            _chkLockPos = new CheckBox
            {
                Text = "Lock position (prevent accidental dragging)",
                Location = new Point(145, y),
                Size = new Size(290, 22)
            };
            _chkLockPos.CheckedChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                _working.LockPosition = _chkLockPos.Checked;
                PreviewChanges(false);
            };
            page.Controls.Add(_chkLockPos);

            y += 30;
            _chkKeepAboveTaskbar = new CheckBox
            {
                Text = "Keep meter visible above Windows taskbar",
                Location = new Point(145, y),
                Size = new Size(290, 22)
            };
            _chkKeepAboveTaskbar.CheckedChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                _working.KeepAboveTaskbar = _chkKeepAboveTaskbar.Checked;
                PreviewChanges(false);
            };
            page.Controls.Add(_chkKeepAboveTaskbar);

            y += 30;
            _chkHideFullscreen = new CheckBox
            {
                Text = "Auto-hide when a fullscreen app/game is active",
                Location = new Point(145, y),
                Size = new Size(295, 22)
            };
            _chkHideFullscreen.CheckedChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                _working.HideInFullscreen = _chkHideFullscreen.Checked;
                PreviewChanges(false);
            };
            page.Controls.Add(_chkHideFullscreen);

            Label tip = new Label
            {
                Location = new Point(14, 285),
                Size = new Size(428, 65),
                ForeColor = SystemColors.GrayText,
                Text = "Tip: You can click and drag the speed meter directly onto any part of your Windows taskbar or screen. When dragged, it automatically switches to Custom mode and remembers your exact coordinates."
            };
            page.Controls.Add(tip);
        }

        private void PopulateAdapters()
        {
            _suppressEvents = true;
            _cmbAdapter.Items.Clear();
            List<AdapterInfo> adapters = _monitor.GetAvailableAdapters();
            int selectedIdx = 0;
            for (int i = 0; i < adapters.Count; i++)
            {
                _cmbAdapter.Items.Add(adapters[i]);
                if (string.Equals(adapters[i].Id, _working.AdapterId, StringComparison.OrdinalIgnoreCase))
                {
                    selectedIdx = i;
                }
            }
            if (_cmbAdapter.Items.Count > 0)
            {
                _cmbAdapter.SelectedIndex = selectedIdx;
            }
            _suppressEvents = false;
        }

        private void PopulateFonts()
        {
            string[] preferredFonts = { "Segoe UI", "Consolas", "Cascadia Mono", "Calibri", "Arial", "Tahoma", "Verdana" };
            foreach (string f in preferredFonts)
            {
                _cmbFont.Items.Add(f);
            }
        }

        private void LoadControlsFromSettings(AppSettings s)
        {
            _suppressEvents = true;

            PopulateAdapters();
            _cmbUnitMode.SelectedIndex = ClampIdx((int)s.UnitMode, _cmbUnitMode.Items.Count);
            _cmbUnitCase.SelectedIndex = ClampIdx((int)s.UnitCase, _cmbUnitCase.Items.Count);
            _cmbDecimals.SelectedIndex = ClampIdx(s.DecimalPlaces, _cmbDecimals.Items.Count);

            int intervalIdx = 1;
            if (s.UpdateIntervalMs <= 600) intervalIdx = 0;
            else if (s.UpdateIntervalMs <= 1100) intervalIdx = 1;
            else if (s.UpdateIntervalMs <= 1600) intervalIdx = 2;
            else if (s.UpdateIntervalMs <= 2500) intervalIdx = 3;
            else intervalIdx = 4;
            _cmbInterval.SelectedIndex = intervalIdx;

            _chkStartup.Checked = s.RunAtStartup;
            _chkTrayIcon.Checked = s.ShowTrayIcon;

            _cmbLayout.SelectedIndex = ClampIdx((int)s.Layout, _cmbLayout.Items.Count);
            _cmbPrefix.SelectedIndex = ClampIdx((int)s.Prefix, _cmbPrefix.Items.Count);
            _chkUploadFirst.Checked = s.UploadFirst;

            int fontIdx = _cmbFont.Items.IndexOf(s.FontName);
            if (fontIdx < 0)
            {
                _cmbFont.Items.Add(s.FontName);
                fontIdx = _cmbFont.Items.Count - 1;
            }
            _cmbFont.SelectedIndex = fontIdx;
            _numFontSize.Value = (decimal)Math.Max(7.0f, Math.Min(18.0f, s.FontSize));
            _chkFontBold.Checked = s.FontBold;

            _trkOpacity.Value = s.BackgroundOpacity;
            _lblOpacityVal.Text = Math.Round(s.BackgroundOpacity * 100.0 / 255.0) + "%";
            _numRadius.Value = s.CornerRadius;
            _numPadX.Value = s.PaddingX;
            _numPadY.Value = s.PaddingY;
            _chkBorder.Checked = s.ShowBorder;
            RefreshColorButtons();

            _cmbPosPreset.SelectedIndex = ClampIdx((int)s.PosPreset, _cmbPosPreset.Items.Count);
            SetNumericClamped(_numPosX, s.LastX);
            SetNumericClamped(_numPosY, s.LastY);
            _chkRememberPos.Checked = s.RememberPosition;
            _chkLockPos.Checked = s.LockPosition;
            _chkKeepAboveTaskbar.Checked = s.KeepAboveTaskbar;
            _chkHideFullscreen.Checked = s.HideInFullscreen;

            _suppressEvents = false;
        }

        private void SyncPositionInputsFromOverlay()
        {
            Point loc = _overlay.CurrentWidgetLocation;
            _working.LastX = loc.X;
            _working.LastY = loc.Y;
            _suppressEvents = true;
            SetNumericClamped(_numPosX, loc.X);
            SetNumericClamped(_numPosY, loc.Y);
            _suppressEvents = false;
        }

        private void RefreshColorButtons()
        {
            SetSwatchStyle(_btnDlColor, _working.DownloadColor);
            SetSwatchStyle(_btnUlColor, _working.UploadColor);
            SetSwatchStyle(_btnBgColor, _working.BackgroundColor);
        }

        private static void SetSwatchStyle(Button btn, Color bg)
        {
            btn.BackColor = bg;
            btn.ForeColor = bg.GetBrightness() < 0.5f ? Color.White : Color.Black;
        }

        private void ApplyThemePreset(Color bg, int opacity, Color dl, Color ul, bool border)
        {
            _working.BackgroundColor = bg;
            _working.BackgroundOpacity = opacity;
            _working.DownloadColor = dl;
            _working.UploadColor = ul;
            _working.ShowBorder = border;

            _suppressEvents = true;
            _trkOpacity.Value = opacity;
            _lblOpacityVal.Text = Math.Round(opacity * 100.0 / 255.0) + "%";
            _chkBorder.Checked = border;
            RefreshColorButtons();
            _suppressEvents = false;

            PreviewChanges(false);
        }

        private void PickColor(Color initial, Action<Color> onPicked)
        {
            using (ColorDialog dlg = new ColorDialog())
            {
                dlg.FullOpen = true;
                dlg.Color = initial;
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    onPicked(dlg.Color);
                }
            }
        }

        private void PreviewChanges(bool recalcPreset)
        {
            _overlay.ApplySettings(_working, recalcPreset);
        }

        private void CommitSettings(bool closeAfter)
        {
            _working.RunAtStartup = _chkStartup.Checked;
            _working.SyncRunAtStartup(Application.ExecutablePath);
            _savedSettings = _working.Clone();
            _savedSettings.Save();
            _overlay.ApplySettings(_savedSettings, false);

            if (closeAfter)
            {
                _suppressEvents = true;
                DialogResult = DialogResult.OK;
                Close();
            }
        }

        private void OnResetDefaults(object sender, EventArgs e)
        {
            _working.ResetToDefaults();
            LoadControlsFromSettings(_working);
            PreviewChanges(true);
            SyncPositionInputsFromOverlay();
        }

        private void OnSettingsFormClosing(object sender, FormClosingEventArgs e)
        {
            if (DialogResult != DialogResult.OK)
            {
                // Revert live preview to last saved settings on Cancel / X
                _overlay.ApplySettings(_savedSettings, false);
            }
        }

        private static void AddLabel(Control parent, string text, int x, int y)
        {
            parent.Controls.Add(new Label
            {
                Text = text,
                Location = new Point(x, y),
                AutoSize = true
            });
        }

        private static int ClampIdx(int idx, int count)
        {
            if (count <= 0) return 0;
            return idx < 0 ? 0 : (idx >= count ? count - 1 : idx);
        }

        private static void SetNumericClamped(NumericUpDown num, int val)
        {
            decimal d = val;
            if (d < num.Minimum) d = num.Minimum;
            if (d > num.Maximum) d = num.Maximum;
            num.Value = d;
        }
    }
}
