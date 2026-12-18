using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace InternetSpeedMeter
{
    public class SpeedOverlayForm : Form
    {
        private AppSettings _settings;
        private readonly NetworkMonitor _monitor = new NetworkMonitor();
        private readonly Timer _sampleTimer = new Timer();
        private readonly Timer _topMostTimer = new Timer();

        private NotifyIcon _trayIcon;
        private ContextMenuStrip _contextMenu;
        private ToolStripMenuItem _lockMenuItem;
        private ToolStripMenuItem _unitAutoBytesItem;
        private ToolStripMenuItem _unitAutoBitsItem;
        private ToolStripMenuItem _unitFixedBytesItem;
        private ToolStripMenuItem _unitFixedBitsItem;
        private ToolStripMenuItem _caseStandardItem;
        private ToolStripMenuItem _caseUpperItem;
        private ToolStripMenuItem _caseLowerItem;

        private SettingsForm _settingsForm;
        private SpeedSample _lastSample;
        private bool _isDragging;
        private Point _dragStartCursor;
        private Point _dragStartWindow;
        private bool _hiddenByFullscreen;
        private Size _currentSize = new Size(110, 34);
        private Point _currentLocation;
        private Icon _appIcon;

        public SpeedOverlayForm(AppSettings settings)
        {
            _settings = settings;

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            DoubleBuffered = true;
            BackColor = Color.Black;

            _appIcon = CreateAppIcon();
            Icon = _appIcon;

            InitializeContextMenu();
            InitializeTrayIcon();

            // Sample immediately once to establish baseline
            _lastSample = _monitor.Sample(_settings.AdapterId);

            // Calculate initial size and position
            Size measured = MeasureWidgetSize();
            _currentSize = measured;
            _currentLocation = ResolveInitialPosition(measured);
            Bounds = new Rectangle(_currentLocation, _currentSize);

            _sampleTimer.Interval = _settings.UpdateIntervalMs;
            _sampleTimer.Tick += OnSampleTick;
            _sampleTimer.Start();

            _topMostTimer.Interval = 900;
            _topMostTimer.Tick += OnTopMostTick;
            _topMostTimer.Start();

            MouseDown += OnOverlayMouseDown;
            MouseMove += OnOverlayMouseMove;
            MouseUp += OnOverlayMouseUp;
            MouseDoubleClick += OnOverlayDoubleClick;
            FormClosing += OnOverlayFormClosing;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= TaskbarHelper.WS_EX_LAYERED
                            | TaskbarHelper.WS_EX_TOOLWINDOW
                            | TaskbarHelper.WS_EX_NOACTIVATE
                            | TaskbarHelper.WS_EX_TOPMOST;
                return cp;
            }
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            RenderOverlay();
            if (_settings.KeepAboveTaskbar)
            {
                TaskbarHelper.EnsureTopMost(Handle);
            }
            if (!System.IO.File.Exists(AppSettings.GetSettingsFilePath()))
            {
                _settings.Save();
            }
            Microsoft.Win32.SystemEvents.SessionEnding += OnSessionEnding;
        }

        private void OnSessionEnding(object sender, Microsoft.Win32.SessionEndingEventArgs e)
        {
            if (_settings.RememberPosition)
            {
                _settings.LastX = _currentLocation.X;
                _settings.LastY = _currentLocation.Y;
                _settings.Save();
            }
        }

        private Point ResolveInitialPosition(Size widgetSize)
        {
            if (_settings.RememberPosition && _settings.PosPreset == PositionPreset.Custom &&
                _settings.LastX >= -10000 && _settings.LastY >= -10000 &&
                (_settings.LastX != -1 || _settings.LastY != -1))
            {
                return TaskbarHelper.ClampToVirtualScreen(new Point(_settings.LastX, _settings.LastY), widgetSize);
            }

            if (_settings.RememberPosition && _settings.LastX != -1 && _settings.LastY != -1 &&
                _settings.PosPreset == PositionPreset.Custom)
            {
                return TaskbarHelper.ClampToVirtualScreen(new Point(_settings.LastX, _settings.LastY), widgetSize);
            }

            Point presetPos = TaskbarHelper.CalculatePresetPosition(
                _settings.PosPreset == PositionPreset.Custom ? PositionPreset.TaskbarRight : _settings.PosPreset,
                widgetSize);

            _settings.LastX = presetPos.X;
            _settings.LastY = presetPos.Y;
            return presetPos;
        }

        private void InitializeContextMenu()
        {
            _contextMenu = new ContextMenuStrip();

            ToolStripMenuItem openSettings = new ToolStripMenuItem("Settings...");
            openSettings.Font = new Font(openSettings.Font, FontStyle.Bold);
            openSettings.Click += (s, e) => OpenSettings();
            _contextMenu.Items.Add(openSettings);

            _contextMenu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem unitMenu = new ToolStripMenuItem("Speed Unit");
            _unitAutoBytesItem = new ToolStripMenuItem("Auto Bytes (KB/s, MB/s)");
            _unitAutoBitsItem = new ToolStripMenuItem("Auto Bits (Kbps, Mbps)");
            _unitFixedBytesItem = new ToolStripMenuItem("Fixed MB/s (Bytes)");
            _unitFixedBitsItem = new ToolStripMenuItem("Fixed Mbps (Bits)");

            _unitAutoBytesItem.Click += (s, e) => SetUnitMode(SpeedUnitMode.AutoBytes);
            _unitAutoBitsItem.Click += (s, e) => SetUnitMode(SpeedUnitMode.AutoBits);
            _unitFixedBytesItem.Click += (s, e) => SetUnitMode(SpeedUnitMode.FixedMBpsBytes);
            _unitFixedBitsItem.Click += (s, e) => SetUnitMode(SpeedUnitMode.FixedMbpsBits);

            unitMenu.DropDownItems.AddRange(new ToolStripItem[]
            {
                _unitAutoBytesItem, _unitAutoBitsItem, _unitFixedBytesItem, _unitFixedBitsItem
            });
            _contextMenu.Items.Add(unitMenu);

            ToolStripMenuItem caseMenu = new ToolStripMenuItem("Unit Label Format");
            _caseStandardItem = new ToolStripMenuItem("Standard (MB/s · Mbps)");
            _caseUpperItem = new ToolStripMenuItem("Uppercase (MBPS · KBPS)");
            _caseLowerItem = new ToolStripMenuItem("Lowercase (mbps · kbps)");

            _caseStandardItem.Click += (s, e) => SetUnitCase(UnitCaseStyle.Standard);
            _caseUpperItem.Click += (s, e) => SetUnitCase(UnitCaseStyle.Uppercase);
            _caseLowerItem.Click += (s, e) => SetUnitCase(UnitCaseStyle.Lowercase);

            caseMenu.DropDownItems.AddRange(new ToolStripItem[]
            {
                _caseStandardItem, _caseUpperItem, _caseLowerItem
            });
            _contextMenu.Items.Add(caseMenu);

            ToolStripMenuItem posMenu = new ToolStripMenuItem("Quick Position");
            ToolStripMenuItem snapRight = new ToolStripMenuItem("Taskbar Right (Near Tray)");
            ToolStripMenuItem snapLeft = new ToolStripMenuItem("Taskbar Left");
            ToolStripMenuItem snapTopRight = new ToolStripMenuItem("Screen Top-Right");
            ToolStripMenuItem snapBottomRight = new ToolStripMenuItem("Screen Bottom-Right");

            snapRight.Click += (s, e) => ApplyPresetPosition(PositionPreset.TaskbarRight);
            snapLeft.Click += (s, e) => ApplyPresetPosition(PositionPreset.TaskbarLeft);
            snapTopRight.Click += (s, e) => ApplyPresetPosition(PositionPreset.TopRight);
            snapBottomRight.Click += (s, e) => ApplyPresetPosition(PositionPreset.BottomRight);

            posMenu.DropDownItems.AddRange(new ToolStripItem[]
            {
                snapRight, snapLeft, snapTopRight, snapBottomRight
            });
            _contextMenu.Items.Add(posMenu);

            _lockMenuItem = new ToolStripMenuItem("Lock Position");
            _lockMenuItem.CheckOnClick = false;
            _lockMenuItem.Click += (s, e) =>
            {
                _settings.LockPosition = !_settings.LockPosition;
                _settings.Save();
                SyncMenuChecks();
                if (_settingsForm != null && !_settingsForm.IsDisposed)
                {
                    _settingsForm.RefreshFromSettings(_settings);
                }
            };
            _contextMenu.Items.Add(_lockMenuItem);

            _contextMenu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem resetSession = new ToolStripMenuItem("Reset Session Traffic");
            resetSession.Click += (s, e) =>
            {
                _monitor.ResetSession();
                _lastSample = _monitor.Sample(_settings.AdapterId);
                RenderOverlay();
            };
            _contextMenu.Items.Add(resetSession);

            ToolStripMenuItem exitItem = new ToolStripMenuItem("Exit");
            exitItem.Click += (s, e) => Close();
            _contextMenu.Items.Add(exitItem);

            ContextMenuStrip = _contextMenu;
            SyncMenuChecks();
        }

        private void SyncMenuChecks()
        {
            _lockMenuItem.Checked = _settings.LockPosition;
            _unitAutoBytesItem.Checked = _settings.UnitMode == SpeedUnitMode.AutoBytes;
            _unitAutoBitsItem.Checked = _settings.UnitMode == SpeedUnitMode.AutoBits;
            _unitFixedBytesItem.Checked = _settings.UnitMode == SpeedUnitMode.FixedMBpsBytes;
            _unitFixedBitsItem.Checked = _settings.UnitMode == SpeedUnitMode.FixedMbpsBits;

            _caseStandardItem.Checked = _settings.UnitCase == UnitCaseStyle.Standard;
            _caseUpperItem.Checked = _settings.UnitCase == UnitCaseStyle.Uppercase;
            _caseLowerItem.Checked = _settings.UnitCase == UnitCaseStyle.Lowercase;
        }

        private void SetUnitMode(SpeedUnitMode mode)
        {
            _settings.UnitMode = mode;
            _settings.Save();
            SyncMenuChecks();
            ApplySettings(_settings, false);
            if (_settingsForm != null && !_settingsForm.IsDisposed)
            {
                _settingsForm.RefreshFromSettings(_settings);
            }
        }

        private void SetUnitCase(UnitCaseStyle style)
        {
            _settings.UnitCase = style;
            _settings.Save();
            SyncMenuChecks();
            ApplySettings(_settings, false);
            if (_settingsForm != null && !_settingsForm.IsDisposed)
            {
                _settingsForm.RefreshFromSettings(_settings);
            }
        }

        private void ApplyPresetPosition(PositionPreset preset)
        {
            _settings.PosPreset = preset;
            Size size = MeasureWidgetSize();
            Point pos = TaskbarHelper.CalculatePresetPosition(preset, size);
            _settings.LastX = pos.X;
            _settings.LastY = pos.Y;
            _settings.Save();
            _currentSize = size;
            _currentLocation = pos;
            RenderOverlay();
            if (_settingsForm != null && !_settingsForm.IsDisposed)
            {
                _settingsForm.RefreshFromSettings(_settings);
            }
        }

        private void InitializeTrayIcon()
        {
            _trayIcon = new NotifyIcon
            {
                Icon = _appIcon,
                Text = "Internet Speed Meter",
                Visible = _settings.ShowTrayIcon,
                ContextMenuStrip = _contextMenu
            };
            _trayIcon.DoubleClick += (s, e) => OpenSettings();
        }

        public void OpenSettings()
        {
            if (_settingsForm != null && !_settingsForm.IsDisposed)
            {
                _settingsForm.RefreshFromSettings(_settings);
                if (_settingsForm.WindowState == FormWindowState.Minimized)
                    _settingsForm.WindowState = FormWindowState.Normal;
                _settingsForm.Activate();
                return;
            }

            _settingsForm = new SettingsForm(_settings, _monitor, this);
            _settingsForm.Show();
            _settingsForm.Activate();
        }

        public void ApplySettings(AppSettings updated, bool recalculatePresetIfNeeded)
        {
            _settings = updated;
            _sampleTimer.Interval = _settings.UpdateIntervalMs;
            _trayIcon.Visible = _settings.ShowTrayIcon;
            SyncMenuChecks();

            Size newSize = MeasureWidgetSize();
            _currentSize = newSize;

            if (recalculatePresetIfNeeded && _settings.PosPreset != PositionPreset.Custom)
            {
                _currentLocation = TaskbarHelper.CalculatePresetPosition(_settings.PosPreset, _currentSize);
                _settings.LastX = _currentLocation.X;
                _settings.LastY = _currentLocation.Y;
            }
            else
            {
                _currentLocation = TaskbarHelper.ClampToVirtualScreen(
                    new Point(_settings.LastX, _settings.LastY), _currentSize);
            }

            RenderOverlay();
            if (_settings.KeepAboveTaskbar)
            {
                TaskbarHelper.EnsureTopMost(Handle);
            }
        }

        public SpeedSample CurrentSample
        {
            get { return _lastSample; }
        }

        public Point CurrentWidgetLocation
        {
            get { return _currentLocation; }
        }

        private void OnSampleTick(object sender, EventArgs e)
        {
            _lastSample = _monitor.Sample(_settings.AdapterId);

            if (_settings.HideInFullscreen)
            {
                bool fs = TaskbarHelper.IsFullscreenAppActive(Handle);
                if (fs != _hiddenByFullscreen)
                {
                    _hiddenByFullscreen = fs;
                    Visible = !fs;
                }
            }
            else if (_hiddenByFullscreen)
            {
                _hiddenByFullscreen = false;
                Visible = true;
            }

            if (Visible)
            {
                RenderOverlay();
            }

            UpdateTrayTooltip();

            if (_settingsForm != null && !_settingsForm.IsDisposed)
            {
                _settingsForm.UpdateLiveStats(_lastSample);
            }
        }

        private void OnTopMostTick(object sender, EventArgs e)
        {
            if (_isDragging || _hiddenByFullscreen || !Visible)
                return;

            if (_settings.KeepAboveTaskbar)
            {
                TaskbarHelper.EnsureTopMost(Handle);
            }
        }

        private void UpdateTrayTooltip()
        {
            if (!_trayIcon.Visible) return;

            string dl = NetworkMonitor.FormatSpeed(_lastSample.DownloadBytesPerSec, _settings.UnitMode, _settings.UnitCase, _settings.DecimalPlaces);
            string ul = NetworkMonitor.FormatSpeed(_lastSample.UploadBytesPerSec, _settings.UnitMode, _settings.UnitCase, _settings.DecimalPlaces);
            string tip = string.Format("↓ {0} | ↑ {1}\nSession: ↓{2} ↑{3}",
                dl, ul,
                NetworkMonitor.FormatBytesTotal(_lastSample.SessionDownloadBytes),
                NetworkMonitor.FormatBytesTotal(_lastSample.SessionUploadBytes));

            // NotifyIcon.Text max length is 63 chars on Windows
            if (tip.Length > 63)
            {
                tip = string.Format("↓ {0} | ↑ {1}", dl, ul);
                if (tip.Length > 63) tip = tip.Substring(0, 63);
            }
            _trayIcon.Text = tip;
        }

        private void OnOverlayMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && !_settings.LockPosition)
            {
                _isDragging = true;
                _dragStartCursor = Cursor.Position;
                _dragStartWindow = _currentLocation;
                Cursor = Cursors.SizeAll;
            }
        }

        private void OnOverlayMouseMove(object sender, MouseEventArgs e)
        {
            if (!_isDragging) return;

            Point cur = Cursor.Position;
            int dx = cur.X - _dragStartCursor.X;
            int dy = cur.Y - _dragStartCursor.Y;

            Point next = TaskbarHelper.ClampToVirtualScreen(
                new Point(_dragStartWindow.X + dx, _dragStartWindow.Y + dy),
                _currentSize);

            if (next != _currentLocation)
            {
                _currentLocation = next;
                RenderOverlay();
            }
        }

        private void OnOverlayMouseUp(object sender, MouseEventArgs e)
        {
            if (_isDragging && e.Button == MouseButtons.Left)
            {
                _isDragging = false;
                Cursor = Cursors.Default;

                if (_currentLocation != _dragStartWindow)
                {
                    _settings.PosPreset = PositionPreset.Custom;
                    _settings.LastX = _currentLocation.X;
                    _settings.LastY = _currentLocation.Y;
                    if (_settings.RememberPosition)
                    {
                        _settings.Save();
                    }
                    if (_settingsForm != null && !_settingsForm.IsDisposed)
                    {
                        _settingsForm.RefreshFromSettings(_settings);
                    }
                }
            }
        }

        private void OnOverlayDoubleClick(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                OpenSettings();
            }
        }

        private void OnOverlayFormClosing(object sender, FormClosingEventArgs e)
        {
            Microsoft.Win32.SystemEvents.SessionEnding -= OnSessionEnding;
            _sampleTimer.Stop();
            _topMostTimer.Stop();

            if (_settings.RememberPosition)
            {
                _settings.LastX = _currentLocation.X;
                _settings.LastY = _currentLocation.Y;
                _settings.Save();
            }

            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
            }
            if (_appIcon != null)
            {
                _appIcon.Dispose();
            }
        }

        private Font CreateDisplayFont()
        {
            FontStyle style = _settings.FontBold ? FontStyle.Bold : FontStyle.Regular;
            try
            {
                return new Font(_settings.FontName, _settings.FontSize, style, GraphicsUnit.Point);
            }
            catch
            {
                return new Font("Segoe UI", _settings.FontSize, style, GraphicsUnit.Point);
            }
        }

        private void BuildDisplayLines(out string firstText, out Color firstColor, out string secondText, out Color secondColor)
        {
            string dlSpeed = NetworkMonitor.FormatSpeed(_lastSample.DownloadBytesPerSec, _settings.UnitMode, _settings.UnitCase, _settings.DecimalPlaces);
            string ulSpeed = NetworkMonitor.FormatSpeed(_lastSample.UploadBytesPerSec, _settings.UnitMode, _settings.UnitCase, _settings.DecimalPlaces);

            string dlPrefix = _settings.Prefix == PrefixStyle.Labels ? "D: " : "↓ ";
            string ulPrefix = _settings.Prefix == PrefixStyle.Labels ? "U: " : "↑ ";

            string dlLine = dlPrefix + dlSpeed;
            string ulLine = ulPrefix + ulSpeed;

            if (_settings.Prefix == PrefixStyle.DownloadOnly)
            {
                firstText = dlLine;
                firstColor = _settings.DownloadColor;
                secondText = null;
                secondColor = Color.Empty;
                return;
            }

            if (_settings.Prefix == PrefixStyle.UploadOnly)
            {
                firstText = ulLine;
                firstColor = _settings.UploadColor;
                secondText = null;
                secondColor = Color.Empty;
                return;
            }

            if (_settings.UploadFirst)
            {
                firstText = ulLine;
                firstColor = _settings.UploadColor;
                secondText = dlLine;
                secondColor = _settings.DownloadColor;
            }
            else
            {
                firstText = dlLine;
                firstColor = _settings.DownloadColor;
                secondText = ulLine;
                secondColor = _settings.UploadColor;
            }
        }

        private Size MeasureWidgetSize()
        {
            string sampleUnit = NetworkMonitor.FormatSpeed(999.9 * 1024 * 1024 / 8.0, _settings.UnitMode, _settings.UnitCase, _settings.DecimalPlaces);
            string refPrefix1 = _settings.Prefix == PrefixStyle.Labels ? "D: " : "↓ ";
            string refPrefix2 = _settings.Prefix == PrefixStyle.Labels ? "U: " : "↑ ";
            string refText1 = refPrefix1 + sampleUnit;
            string refText2 = refPrefix2 + sampleUnit;

            string cur1, cur2;
            Color c1, c2;
            BuildDisplayLines(out cur1, out c1, out cur2, out c2);

            using (Font font = CreateDisplayFont())
            using (Bitmap tmp = new Bitmap(1, 1))
            using (Graphics g = Graphics.FromImage(tmp))
            {
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

                if (_settings.Prefix == PrefixStyle.DownloadOnly || _settings.Prefix == PrefixStyle.UploadOnly)
                {
                    SizeF sRef = g.MeasureString(refText1, font, 1000, StringFormat.GenericTypographic);
                    SizeF sCur = g.MeasureString(cur1, font, 1000, StringFormat.GenericTypographic);
                    int w = (int)Math.Ceiling(Math.Max(sRef.Width, sCur.Width)) + _settings.PaddingX * 2 + 2;
                    int h = (int)Math.Ceiling(sRef.Height) + _settings.PaddingY * 2 + 2;
                    return new Size(Math.Max(40, w), Math.Max(20, h));
                }

                if (_settings.Layout == LayoutStyle.SingleLine)
                {
                    string refJoined = refText1 + "  " + refText2;
                    string curJoined = cur1 + "  " + cur2;
                    SizeF sRef = g.MeasureString(refJoined, font, 1000, StringFormat.GenericTypographic);
                    SizeF sCur = g.MeasureString(curJoined, font, 1000, StringFormat.GenericTypographic);
                    int w = (int)Math.Ceiling(Math.Max(sRef.Width, sCur.Width)) + _settings.PaddingX * 2 + 4;
                    int h = (int)Math.Ceiling(Math.Max(sRef.Height, sCur.Height)) + _settings.PaddingY * 2 + 2;
                    return new Size(Math.Max(80, w), Math.Max(22, h));
                }
                else
                {
                    SizeF sRef = g.MeasureString(refText1, font, 1000, StringFormat.GenericTypographic);
                    SizeF sCur1 = g.MeasureString(cur1, font, 1000, StringFormat.GenericTypographic);
                    SizeF sCur2 = g.MeasureString(cur2, font, 1000, StringFormat.GenericTypographic);
                    float maxW = Math.Max(sRef.Width, Math.Max(sCur1.Width, sCur2.Width));
                    int w = (int)Math.Ceiling(maxW) + _settings.PaddingX * 2 + 2;
                    int lineH = (int)Math.Ceiling(sRef.Height);
                    int h = lineH * 2 + _settings.PaddingY * 2 + 1;
                    return new Size(Math.Max(60, w), Math.Max(28, h));
                }
            }
        }

        private void RenderOverlay()
        {
            if (IsDisposed || !IsHandleCreated) return;

            Size size = MeasureWidgetSize();
            if (size != _currentSize)
            {
                _currentSize = size;
                _currentLocation = TaskbarHelper.ClampToVirtualScreen(_currentLocation, _currentSize);
            }

            string line1, line2;
            Color color1, color2;
            BuildDisplayLines(out line1, out color1, out line2, out color2);

            using (Bitmap bmp = new Bitmap(_currentSize.Width, _currentSize.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            using (Graphics g = Graphics.FromImage(bmp))
            using (Font font = CreateDisplayFont())
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.Transparent);

                // Alpha >= 1 ensures full-pill mouse hit-testing even when background is set to 0% transparent
                int bgAlpha = Math.Max(1, _settings.BackgroundOpacity);
                Color bg = Color.FromArgb(bgAlpha, _settings.BackgroundColor);
                Rectangle rect = new Rectangle(0, 0, _currentSize.Width - 1, _currentSize.Height - 1);

                using (GraphicsPath path = CreateRoundedRect(rect, _settings.CornerRadius))
                using (SolidBrush bgBrush = new SolidBrush(bg))
                {
                    g.FillPath(bgBrush, path);

                    if (_settings.ShowBorder && _settings.BackgroundOpacity > 20)
                    {
                        int borderAlpha = Math.Min(90, _settings.BackgroundOpacity / 2);
                        Color borderColor = (_settings.BackgroundColor.GetBrightness() < 0.5f)
                            ? Color.FromArgb(borderAlpha, 255, 255, 255)
                            : Color.FromArgb(borderAlpha, 0, 0, 0);
                        using (Pen borderPen = new Pen(borderColor, 1f))
                        {
                            g.DrawPath(borderPen, path);
                        }
                    }
                }

                if (line2 == null)
                {
                    SizeF sz = g.MeasureString(line1, font, 1000, StringFormat.GenericTypographic);
                    float y = (_currentSize.Height - sz.Height) / 2f;
                    DrawCrispText(g, line1, font, color1, _settings.PaddingX, y);
                }
                else if (_settings.Layout == LayoutStyle.SingleLine)
                {
                    SizeF sz1 = g.MeasureString(line1, font, 1000, StringFormat.GenericTypographic);
                    SizeF sz2 = g.MeasureString(line2, font, 1000, StringFormat.GenericTypographic);
                    float y = (_currentSize.Height - Math.Max(sz1.Height, sz2.Height)) / 2f;
                    float x1 = _settings.PaddingX;
                    float x2 = x1 + sz1.Width + 10f;
                    DrawCrispText(g, line1, font, color1, x1, y);
                    DrawCrispText(g, line2, font, color2, x2, y);
                }
                else
                {
                    SizeF sz1 = g.MeasureString(line1, font, 1000, StringFormat.GenericTypographic);
                    float totalTextH = sz1.Height * 2f;
                    float topY = (_currentSize.Height - totalTextH) / 2f;
                    DrawCrispText(g, line1, font, color1, _settings.PaddingX, topY);
                    DrawCrispText(g, line2, font, color2, _settings.PaddingX, topY + sz1.Height);
                }

                TaskbarHelper.ApplyPerPixelAlphaBitmap(Handle, bmp, _currentLocation);
            }
        }

        private void DrawCrispText(Graphics g, string text, Font font, Color color, float x, float y)
        {
            // Subtle shadow when background is mostly transparent so text remains readable on any taskbar
            if (_settings.BackgroundOpacity < 110)
            {
                Color shadow = color.GetBrightness() > 0.45f
                    ? Color.FromArgb(150, 0, 0, 0)
                    : Color.FromArgb(130, 255, 255, 255);
                using (SolidBrush sb = new SolidBrush(shadow))
                {
                    g.DrawString(text, font, sb, x + 1f, y + 1f, StringFormat.GenericTypographic);
                }
            }

            using (SolidBrush b = new SolidBrush(color))
            {
                g.DrawString(text, font, b, x, y, StringFormat.GenericTypographic);
            }
        }

        private static GraphicsPath CreateRoundedRect(Rectangle bounds, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            if (radius <= 0)
            {
                path.AddRectangle(bounds);
                return path;
            }

            int d = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
            if (d <= 0)
            {
                path.AddRectangle(bounds);
                return path;
            }

            Rectangle arc = new Rectangle(bounds.Location, new Size(d, d));
            path.AddArc(arc, 180, 90);
            arc.X = bounds.Right - d;
            path.AddArc(arc, 270, 90);
            arc.Y = bounds.Bottom - d;
            path.AddArc(arc, 0, 90);
            arc.X = bounds.Left;
            path.AddArc(arc, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static Icon CreateAppIcon()
        {
            using (Bitmap bmp = new Bitmap(32, 32))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                using (GraphicsPath bg = CreateRoundedRect(new Rectangle(1, 1, 29, 29), 7))
                using (SolidBrush b = new SolidBrush(Color.FromArgb(255, 24, 24, 27)))
                using (Pen border = new Pen(Color.FromArgb(255, 63, 63, 70), 1.5f))
                {
                    g.FillPath(b, bg);
                    g.DrawPath(border, bg);
                }

                // Down arrow (green)
                using (Pen pDown = new Pen(Color.FromArgb(255, 74, 222, 128), 3f))
                {
                    pDown.StartCap = LineCap.Round;
                    pDown.EndCap = LineCap.Round;
                    g.DrawLine(pDown, 10, 7, 10, 23);
                    g.DrawLine(pDown, 6, 18, 10, 23);
                    g.DrawLine(pDown, 14, 18, 10, 23);
                }

                // Up arrow (sky blue)
                using (Pen pUp = new Pen(Color.FromArgb(255, 56, 189, 248), 3f))
                {
                    pUp.StartCap = LineCap.Round;
                    pUp.EndCap = LineCap.Round;
                    g.DrawLine(pUp, 22, 24, 22, 8);
                    g.DrawLine(pUp, 18, 13, 22, 8);
                    g.DrawLine(pUp, 26, 13, 22, 8);
                }

                IntPtr hIcon = bmp.GetHicon();
                return Icon.FromHandle(hIcon);
            }
        }
    }
}
