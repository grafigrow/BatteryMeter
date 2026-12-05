using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Win32;

namespace BatteryMeter
{
    public class BatteryWidgetForm : Form
    {
        private const string GitHubUrl = "https://github.com/grafigrow/BatteryMeter";

        // Dark visual language shared with NetSpeedMeter / SysMeter.
        private static readonly Color BgColor = Color.FromArgb(24, 28, 36);       // #181C24
        private static readonly Color CyanColor = Color.FromArgb(56, 189, 248);    // #38BDF8
        private static readonly Color GreenColor = Color.FromArgb(52, 211, 153);   // #34D399
        private static readonly Color AmberColor = Color.FromArgb(245, 158, 11);   // #F59E0B
        private static readonly Color RedColor = Color.FromArgb(239, 68, 68);      // #EF4444
        private static readonly Color MutedColor = Color.FromArgb(199, 208, 216);
        private static readonly Color DimColor = Color.FromArgb(148, 163, 184);

        private BatteryMonitor monitor;
        private AppSettings settings;
        private NotifyIcon notifyIcon;
        private ContextMenuStrip contextMenu;
        private ToolTip toolTip;

        private BatterySnapshot currentSnapshot;

        private Point dragStartCursor;
        private Point dragStartLocation;
        private bool isDragging;

        private DetailsForm detailsFormInstance;
        private uint taskbarCreatedMessage;
        private Timer fullscreenCheckTimer;
        private bool isHiddenByFullscreen;

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_TOPMOST | NativeMethods.WS_EX_TOOLWINDOW;
                return cp;
            }
        }

        public BatteryWidgetForm(BatteryMonitor batteryMonitor, AppSettings appSettings)
        {
            monitor = batteryMonitor;
            settings = appSettings;
            currentSnapshot = monitor.CurrentSnapshot ?? new BatterySnapshot();

            InitializeWidget();
            SetupTrayIcon();

            monitor.StatsUpdated += OnStatsUpdated;
            monitor.ChargeAlert += OnChargeAlert;

            taskbarCreatedMessage = NativeMethods.RegisterWindowMessage("TaskbarCreated");

            fullscreenCheckTimer = new Timer();
            fullscreenCheckTimer.Interval = 1000;
            fullscreenCheckTimer.Tick += (s, e) => CheckFullscreen();
            fullscreenCheckTimer.Start();

            try
            {
                SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
                SystemEvents.SessionSwitch += OnSessionSwitch;
                SystemEvents.PowerModeChanged += OnPowerModeChanged;
            }
            catch { }
        }

        public static Icon LoadAppIcon()
        {
            try
            {
                string iconPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "app.ico");
                if (File.Exists(iconPath))
                {
                    return new Icon(iconPath);
                }
            }
            catch { }

            try
            {
                Icon embedded = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (embedded != null) return embedded;
            }
            catch { }

            return SystemIcons.Application;
        }

        private float GetDpiScale()
        {
            IntPtr hwnd = IsHandleCreated ? Handle : IntPtr.Zero;
            return Math.Max(1.0f, NativeMethods.GetWindowDpiScale(hwnd));
        }

        private int S(float basePx, float scale)
        {
            return (int)Math.Round(basePx * scale);
        }

        private void InitializeWidget()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            ShowInTaskbar = false;
            BackColor = BgColor;
            Opacity = settings.WidgetOpacity >= 0.25 ? settings.WidgetOpacity : 0.95;
            DoubleBuffered = true;

            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

            // Force handle creation so DPI scale reflects actual monitor
            IntPtr unused = Handle;
            UpdateDimensions();

            if (settings.WidgetX >= 0 && settings.WidgetY >= 0)
            {
                Location = new Point(settings.WidgetX, settings.WidgetY);
            }
            else
            {
                ResetTaskbarPosition();
            }

            EnsureVisibleOnScreen();

            toolTip = new ToolTip();
            toolTip.AutoPopDelay = 5000;
            toolTip.InitialDelay = 500;
            toolTip.ReshowDelay = 200;
            toolTip.BackColor = Color.FromArgb(28, 28, 34);
            toolTip.ForeColor = Color.White;
            toolTip.SetToolTip(this, "BatteryMeter (Taskbar Battery Health Monitor)\n• Drag: Move anywhere or snap to taskbar\n• Right-Click: Options & Settings\n• Double-Click: Battery Details & Wear History");

            MouseDown += BatteryWidget_MouseDown;
            MouseMove += BatteryWidget_MouseMove;
            MouseUp += BatteryWidget_MouseUp;
            MouseEnter += (s, e) => EnsureTopmostZOrder();
            MouseDoubleClick += (s, e) =>
            {
                if (e.Button == MouseButtons.Left) OpenDetails();
            };

            BuildContextMenu();
        }

        // Width is measured from the widest possible strings ("100%",
        // "Health 100%", "9h 59m left") so the strip never resizes as the
        // battery drains — only the numbers inside change.
        private void UpdateDimensions()
        {
            float scale = GetDpiScale();

            int width;
            int height;
            using (Graphics g = CreateGraphics())
            {
                using (Font lineFont = new Font("Segoe UI", 9f, FontStyle.Bold))
                using (Font smallFont = new Font("Segoe UI", 8.25f, FontStyle.Bold))
                {
                    float iconW = S(30, scale);
                    float pad = S(10, scale);

                    if (!HasBatteryToShow())
                    {
                        float noBatW = g.MeasureString("No battery detected", lineFont).Width;
                        width = (int)Math.Ceiling(iconW + noBatW + pad * 2);
                        height = S(30, scale);
                    }
                    else if (settings.IsHorizontalLayout)
                    {
                        float lineW = MeasureSegments(g, HorizontalSegments(MaxSnapshot()), lineFont);
                        width = (int)Math.Ceiling(iconW + lineW + pad * 2);
                        height = S(30, scale);
                    }
                    else
                    {
                        float line1W = MeasureSegments(g, StackedLine1Segments(MaxSnapshot()), lineFont);
                        float line2W = MeasureSegments(g, StackedLine2Segments(MaxSnapshot()), smallFont);
                        width = (int)Math.Ceiling(iconW + Math.Max(line1W, line2W) + pad * 2);
                        height = S(44, scale);
                    }
                }
            }

            Size = new Size(width, height);
            Cursor = settings.IsLocked ? Cursors.Default : Cursors.SizeAll;
            Invalidate();
        }

        private static BatterySnapshot MaxSnapshot()
        {
            return new BatterySnapshot
            {
                HasBattery = true,
                Percent = 100,
                IsCharging = false,
                TimeLeftSeconds = 9 * 3600 + 59 * 60,
                HealthPercent = 100
            };
        }

        private bool HasBatteryToShow()
        {
            return currentSnapshot != null && currentSnapshot.HasBattery;
        }

        private struct TextSegment
        {
            public string Text;
            public Color Color;
            public TextSegment(string text, Color color) { Text = text; Color = color; }
        }

        private static string PercentText(BatterySnapshot snap)
        {
            return snap.Percent >= 0 ? snap.Percent + "%" : "—%";
        }

        private static string HealthText(BatterySnapshot snap)
        {
            return snap.HealthPercent >= 0 ? snap.HealthPercent + "%" : "—";
        }

        private static Color HealthColor(int healthPercent)
        {
            if (healthPercent < 0) return DimColor;
            if (healthPercent >= 80) return GreenColor;
            if (healthPercent >= 60) return AmberColor;
            return RedColor;
        }

        private static string TimeText(BatterySnapshot snap)
        {
            if (snap.IsCharging && snap.TimeToFullSeconds >= 0)
            {
                return "Full in " + BatteryMonitor.FormatTimeLeft(snap.TimeToFullSeconds);
            }
            if (!snap.IsCharging && snap.TimeLeftSeconds >= 0)
            {
                return BatteryMonitor.FormatTimeLeft(snap.TimeLeftSeconds) + " left";
            }
            return "";
        }

        private TextSegment[] StackedLine1Segments(BatterySnapshot snap)
        {
            string time = TimeText(snap);
            if (time.Length == 0)
            {
                return new TextSegment[]
                {
                    new TextSegment(PercentText(snap), CyanColor)
                };
            }
            return new TextSegment[]
            {
                new TextSegment(PercentText(snap), CyanColor),
                new TextSegment("  ·  " + time, MutedColor)
            };
        }

        private TextSegment[] StackedLine2Segments(BatterySnapshot snap)
        {
            return new TextSegment[]
            {
                new TextSegment("Health ", DimColor),
                new TextSegment(HealthText(snap), HealthColor(snap.HealthPercent))
            };
        }

        private TextSegment[] HorizontalSegments(BatterySnapshot snap)
        {
            string time = TimeText(snap);
            if (time.Length == 0)
            {
                return new TextSegment[]
                {
                    new TextSegment(PercentText(snap), CyanColor),
                    new TextSegment("  ·  Health ", DimColor),
                    new TextSegment(HealthText(snap), HealthColor(snap.HealthPercent))
                };
            }
            return new TextSegment[]
            {
                new TextSegment(PercentText(snap), CyanColor),
                new TextSegment("  ·  Health ", DimColor),
                new TextSegment(HealthText(snap), HealthColor(snap.HealthPercent)),
                new TextSegment("  ·  " + time, MutedColor)
            };
        }

        private static float MeasureSegments(Graphics g, TextSegment[] segments, Font font)
        {
            float w = 0;
            foreach (TextSegment seg in segments)
            {
                w += g.MeasureString(seg.Text, font).Width;
            }
            return w;
        }

        private static float DrawSegments(Graphics g, TextSegment[] segments, Font font, float x, float y)
        {
            float cx = x;
            foreach (TextSegment seg in segments)
            {
                using (SolidBrush brush = new SolidBrush(seg.Color))
                {
                    g.DrawString(seg.Text, font, brush, new PointF(cx, y));
                }
                cx += g.MeasureString(seg.Text, font).Width;
            }
            return cx;
        }

        private void EnsureVisibleOnScreen()
        {
            Screen screen = Screen.FromPoint(Location);
            Rectangle bounds = screen.Bounds;

            int x = Math.Max(bounds.Left, Math.Min(Location.X, bounds.Right - Width));
            int y = Math.Max(bounds.Top, Math.Min(Location.Y, bounds.Bottom - Height));
            Location = new Point(x, y);
        }

        public void ResetTaskbarPosition()
        {
            float scale = GetDpiScale();
            NativeMethods.RECT tbRect;
            uint edge;
            if (NativeMethods.GetTaskbarPosition(out tbRect, out edge))
            {
                int x = tbRect.Right - Width - S(240, scale);
                int y = tbRect.Top + Math.Max(2, (tbRect.Height - Height) / 2);

                if (edge == NativeMethods.ABE_TOP)
                {
                    y = tbRect.Top + Math.Max(2, (tbRect.Height - Height) / 2);
                }
                else if (edge == NativeMethods.ABE_LEFT || edge == NativeMethods.ABE_RIGHT)
                {
                    x = tbRect.Left + Math.Max(2, (tbRect.Width - Width) / 2);
                    y = tbRect.Bottom - Height - S(120, scale);
                }

                Location = new Point(x, y);
            }
            else
            {
                Rectangle wa = Screen.PrimaryScreen.WorkingArea;
                Location = new Point(wa.Right - Width - S(140, scale), wa.Bottom - Height - S(6, scale));
            }

            EnsureVisibleOnScreen();
            SaveWidgetPosition();
            EnsureTopmostZOrder();
            Invalidate();
        }

        private void SaveWidgetPosition()
        {
            settings.WidgetX = Location.X;
            settings.WidgetY = Location.Y;
            DataManager.SaveSettings(settings);
        }

        public void EnsureTopmostZOrder()
        {
            if (!IsHandleCreated || IsDisposed) return;
            if (settings.IsWidgetVisible && !isHiddenByFullscreen)
            {
                if (!NativeMethods.IsWindowVisible(Handle))
                {
                    NativeMethods.ShowWindow(Handle, 4); // SW_SHOWNOACTIVATE
                }
                NativeMethods.SetWindowPos(Handle, NativeMethods.HWND_TOPMOST, 0, 0, 0, 0,
                    NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
            }
        }

        private void CheckFullscreen()
        {
            if (settings.AutoHideInFullscreen && settings.IsWidgetVisible)
            {
                bool isFs = NativeMethods.IsForegroundWindowFullscreen();
                if (isFs && !isHiddenByFullscreen)
                {
                    isHiddenByFullscreen = true;
                    NativeMethods.ShowWindow(Handle, 0); // SW_HIDE
                    return;
                }
                else if (!isFs && isHiddenByFullscreen)
                {
                    isHiddenByFullscreen = false;
                    NativeMethods.ShowWindow(Handle, 4); // SW_SHOWNOACTIVATE
                }
            }
            else if (isHiddenByFullscreen)
            {
                isHiddenByFullscreen = false;
                NativeMethods.ShowWindow(Handle, 4); // SW_SHOWNOACTIVATE
            }

            EnsureTopmostZOrder();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (!Visible && settings.IsWidgetVisible && !isHiddenByFullscreen)
            {
                BeginInvoke(new Action(() =>
                {
                    if (settings.IsWidgetVisible && !isHiddenByFullscreen)
                    {
                        Show();
                        EnsureTopmostZOrder();
                    }
                }));
            }
        }

        protected override void WndProc(ref Message m)
        {
            const int WM_SHOWWINDOW = 0x0018;
            const int WM_SYSCOMMAND = 0x0112;
            const int SC_MINIMIZE = 0xF020;

            if (m.Msg == (int)taskbarCreatedMessage && taskbarCreatedMessage != 0)
            {
                SetupTrayIcon();
                ResetTaskbarPosition();
                EnsureTopmostZOrder();
            }
            else if (m.Msg == NativeMethods.WM_DPICHANGED)
            {
                BeginInvoke(new Action(() =>
                {
                    UpdateDimensions();
                    EnsureVisibleOnScreen();
                    EnsureTopmostZOrder();
                }));
            }
            else if (m.Msg == WM_SHOWWINDOW)
            {
                if (m.WParam == IntPtr.Zero && settings.IsWidgetVisible && !isHiddenByFullscreen)
                {
                    m.Result = IntPtr.Zero;
                    BeginInvoke(new Action(() => EnsureTopmostZOrder()));
                    return;
                }
            }
            else if (m.Msg == WM_SYSCOMMAND && (m.WParam.ToInt32() & 0xFFF0) == SC_MINIMIZE)
            {
                m.Result = IntPtr.Zero;
                return;
            }

            base.WndProc(ref m);
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            BeginInvoke(new Action(() =>
            {
                UpdateDimensions();
                EnsureVisibleOnScreen();
                EnsureTopmostZOrder();
            }));
        }

        private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            if (e.Reason == SessionSwitchReason.SessionUnlock)
            {
                BeginInvoke(new Action(() =>
                {
                    monitor.ResetBaseline();
                    EnsureTopmostZOrder();
                }));
            }
        }

        private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Resume)
            {
                BeginInvoke(new Action(() =>
                {
                    monitor.ResetBaseline();
                    EnsureVisibleOnScreen();
                    EnsureTopmostZOrder();
                }));
            }
        }

        private void SetupTrayIcon()
        {
            if (notifyIcon == null)
            {
                notifyIcon = new NotifyIcon();
                notifyIcon.MouseClick += (s, e) =>
                {
                    if (e.Button == MouseButtons.Left)
                    {
                        ToggleVisibility();
                    }
                };
                notifyIcon.MouseDoubleClick += (s, e) =>
                {
                    if (e.Button == MouseButtons.Left)
                    {
                        OpenDetails();
                    }
                };
            }

            notifyIcon.Icon = LoadAppIcon();
            notifyIcon.Text = "BatteryMeter - Battery Health Monitor";
            notifyIcon.Visible = true;
            notifyIcon.ContextMenuStrip = contextMenu;
        }

        public void ToggleVisibility()
        {
            SetWidgetVisible(!settings.IsWidgetVisible);
        }

        public void SetWidgetVisible(bool visible)
        {
            settings.IsWidgetVisible = visible;
            DataManager.SaveSettings(settings);

            if (visible)
            {
                Show();
                EnsureTopmostZOrder();
                BringToFront();
            }
            else
            {
                Hide();
            }

            BuildContextMenu();
        }

        private void BuildContextMenu()
        {
            if (contextMenu != null)
            {
                contextMenu.Dispose();
            }

            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Font = new Font("Segoe UI", 9.25f);
            menu.BackColor = Color.FromArgb(32, 32, 38);
            menu.ForeColor = Color.FromArgb(235, 235, 245);
            menu.ShowImageMargin = false;

            ToolStripMenuItem itemToggle = new ToolStripMenuItem(
                settings.IsWidgetVisible ? "Turn OFF Battery Meter (Hide)" : "Turn ON Battery Meter (Show)");
            itemToggle.Click += (s, e) => ToggleVisibility();
            menu.Items.Add(itemToggle);

            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem itemLayout = new ToolStripMenuItem("Layout Style");
            ToolStripMenuItem subStacked = new ToolStripMenuItem("Two-Line Stacked (Compact)", null, (s, e) =>
            {
                settings.IsHorizontalLayout = false;
                DataManager.SaveSettings(settings);
                UpdateDimensions();
                EnsureVisibleOnScreen();
                BuildContextMenu();
            });
            subStacked.Checked = !settings.IsHorizontalLayout;

            ToolStripMenuItem subHoriz = new ToolStripMenuItem("Single-Line Horizontal", null, (s, e) =>
            {
                settings.IsHorizontalLayout = true;
                DataManager.SaveSettings(settings);
                UpdateDimensions();
                EnsureVisibleOnScreen();
                BuildContextMenu();
            });
            subHoriz.Checked = settings.IsHorizontalLayout;

            itemLayout.DropDownItems.Add(subStacked);
            itemLayout.DropDownItems.Add(subHoriz);
            menu.Items.Add(itemLayout);

            ToolStripMenuItem itemSnap = new ToolStripMenuItem("Snap to Taskbar", null, (s, e) => ResetTaskbarPosition());
            menu.Items.Add(itemSnap);

            ToolStripMenuItem itemLock = new ToolStripMenuItem(settings.IsLocked ? "Unlock Widget Position" : "Lock Widget Position");
            itemLock.Click += (s, e) =>
            {
                settings.IsLocked = !settings.IsLocked;
                DataManager.SaveSettings(settings);
                UpdateDimensions();
                BuildContextMenu();
            };
            menu.Items.Add(itemLock);

            ToolStripMenuItem itemOpacity = new ToolStripMenuItem("Opacity");
            double[] opacities = new double[] { 1.0, 0.95, 0.85, 0.70, 0.50 };
            foreach (double op in opacities)
            {
                string label = string.Format("{0}%", (int)(op * 100));
                ToolStripMenuItem opItem = new ToolStripMenuItem(label, null, (s, e) =>
                {
                    settings.WidgetOpacity = op;
                    Opacity = op;
                    DataManager.SaveSettings(settings);
                    BuildContextMenu();
                });
                opItem.Checked = Math.Abs(settings.WidgetOpacity - op) < 0.02;
                itemOpacity.DropDownItems.Add(opItem);
            }
            menu.Items.Add(itemOpacity);

            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem itemDetails = new ToolStripMenuItem("Battery Details & Wear History...", null, (s, e) => OpenDetails());
            itemDetails.Font = new Font(menu.Font, FontStyle.Bold);
            menu.Items.Add(itemDetails);

            ToolStripMenuItem itemAlerts = new ToolStripMenuItem("Charge Alerts (80% unplug / 20% plug in)");
            itemAlerts.Checked = settings.ShowChargeAlerts;
            itemAlerts.Click += (s, e) =>
            {
                settings.ShowChargeAlerts = !settings.ShowChargeAlerts;
                DataManager.SaveSettings(settings);
                BuildContextMenu();
            };
            menu.Items.Add(itemAlerts);

            ToolStripMenuItem itemStartup = new ToolStripMenuItem("Start with Windows");
            itemStartup.Checked = settings.StartWithWindows;
            itemStartup.Click += (s, e) =>
            {
                settings.StartWithWindows = !settings.StartWithWindows;
                StartupHelper.SetStartup(settings.StartWithWindows, Application.ExecutablePath);
                DataManager.SaveSettings(settings);
                BuildContextMenu();
            };
            menu.Items.Add(itemStartup);

            ToolStripMenuItem itemFs = new ToolStripMenuItem("Auto-Hide during Fullscreen Games/Videos");
            itemFs.Checked = settings.AutoHideInFullscreen;
            itemFs.Click += (s, e) =>
            {
                settings.AutoHideInFullscreen = !settings.AutoHideInFullscreen;
                if (!settings.AutoHideInFullscreen && isHiddenByFullscreen)
                {
                    isHiddenByFullscreen = false;
                    NativeMethods.ShowWindow(Handle, 4);
                    EnsureTopmostZOrder();
                }
                DataManager.SaveSettings(settings);
                BuildContextMenu();
            };
            menu.Items.Add(itemFs);

            ToolStripMenuItem itemFolder = new ToolStripMenuItem("Open Data Folder", null, (s, e) =>
            {
                try { Process.Start(DataManager.GetDataDirectory()); } catch { }
            });
            menu.Items.Add(itemFolder);

            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem itemAbout = new ToolStripMenuItem("About BatteryMeter...", null, (s, e) => ShowAboutDialog());
            menu.Items.Add(itemAbout);

            ToolStripMenuItem itemExit = new ToolStripMenuItem("Exit BatteryMeter", null, (s, e) =>
            {
                if (notifyIcon != null) notifyIcon.Visible = false;
                monitor.Stop();
                Application.Exit();
            });
            menu.Items.Add(itemExit);

            contextMenu = menu;
            ContextMenuStrip = menu;
            if (notifyIcon != null) notifyIcon.ContextMenuStrip = menu;
        }

        private void ShowAboutDialog()
        {
            string version = Assembly.GetExecutingAssembly().GetName().Version.ToString(3);
            DialogResult res = MessageBox.Show(
                string.Format(
                    "BatteryMeter v{0}\n" +
                    "Lightweight Windows 10/11 Taskbar Battery-Health Monitor\n\n" +
                    "• Zero-dependency native .NET Framework 4.x app\n" +
                    "• Per-Monitor High-DPI aware\n" +
                    "• Data folder: {1}\n\n" +
                    "Click OK to visit the GitHub repository & check for updates:\n{2}",
                    version, DataManager.GetDataDirectory(), GitHubUrl),
                "About BatteryMeter",
                MessageBoxButtons.OKCancel,
                MessageBoxIcon.Information);

            if (res == DialogResult.OK)
            {
                try { Process.Start(GitHubUrl); } catch { }
            }
        }

        private void BatteryWidget_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && !settings.IsLocked)
            {
                isDragging = true;
                dragStartCursor = Cursor.Position;
                dragStartLocation = Location;
            }
        }

        private void BatteryWidget_MouseMove(object sender, MouseEventArgs e)
        {
            if (isDragging)
            {
                float scale = GetDpiScale();
                Point currentCursor = Cursor.Position;
                int deltaX = currentCursor.X - dragStartCursor.X;
                int deltaY = currentCursor.Y - dragStartCursor.Y;

                int targetX = dragStartLocation.X + deltaX;
                int targetY = dragStartLocation.Y + deltaY;

                NativeMethods.RECT tbRect;
                uint edge;
                if (settings.SnapToTaskbar && NativeMethods.GetTaskbarPosition(out tbRect, out edge))
                {
                    if (Math.Abs(targetY - tbRect.Top) < S(25, scale))
                    {
                        targetY = tbRect.Top + Math.Max(2, (tbRect.Height - Height) / 2);
                    }
                }

                Location = new Point(targetX, targetY);
            }
        }

        private void BatteryWidget_MouseUp(object sender, MouseEventArgs e)
        {
            if (isDragging)
            {
                isDragging = false;
                UpdateDimensions();
                EnsureVisibleOnScreen();
                SaveWidgetPosition();
                EnsureTopmostZOrder();
            }
        }

        private void OnStatsUpdated(BatterySnapshot snap)
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action(() => OnStatsUpdated(snap)));
                return;
            }

            bool hadBattery = HasBatteryToShow();
            currentSnapshot = snap;
            bool hasBattery = HasBatteryToShow();

            if (hadBattery != hasBattery)
            {
                UpdateDimensions();
                EnsureVisibleOnScreen();
            }

            if (notifyIcon != null)
            {
                string trayTip;
                if (!snap.HasBattery)
                {
                    trayTip = "BatteryMeter\nNo battery detected on this PC";
                }
                else
                {
                    string time = TimeText(snap);
                    trayTip = string.Format("BatteryMeter\n{0} · Health {1}{2}\n{3}",
                        PercentText(snap),
                        HealthText(snap),
                        time.Length > 0 ? " · " + time : "",
                        snap.StatusText);
                }

                if (trayTip.Length >= 128) trayTip = trayTip.Substring(0, 127);
                try { notifyIcon.Text = trayTip; } catch { }
            }

            EnsureTopmostZOrder();
            Invalidate();
        }

        private void OnChargeAlert(object sender, BatteryAlertEventArgs e)
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action(() => OnChargeAlert(sender, e)));
                return;
            }

            try
            {
                if (notifyIcon != null)
                {
                    notifyIcon.ShowBalloonTip(10000, e.Title, e.Message, ToolTipIcon.Warning);
                }
            }
            catch { }
        }

        public void OpenDetails()
        {
            if (detailsFormInstance == null || detailsFormInstance.IsDisposed)
            {
                detailsFormInstance = new DetailsForm(monitor);
            }
            detailsFormInstance.Show();
            detailsFormInstance.BringToFront();
            detailsFormInstance.Activate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            float scale = Math.Max(1.0f, g.DpiX / 96f);
            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);

            using (GraphicsPath path = CreateRoundedRectangle(rect, S(6, scale)))
            {
                using (SolidBrush bgBrush = new SolidBrush(BgColor))
                {
                    g.FillPath(bgBrush, path);
                }
                using (Pen borderPen = new Pen(Color.FromArgb(50, 60, 72), Math.Max(1f, scale)))
                {
                    g.DrawPath(borderPen, path);
                }
            }

            BatterySnapshot snap = currentSnapshot ?? new BatterySnapshot();

            float pad = S(8, scale);
            float iconW = S(22, scale);
            float iconH = S(12, scale);

            if (!snap.HasBattery)
            {
                // Clean "no battery" state — desktops never crash, never guess.
                float iconY = (Height - iconH) / 2f;
                DrawBatteryIcon(g, pad, iconY, iconW, iconH, -1, false, scale);
                using (Font font = new Font("Segoe UI", 9f, FontStyle.Bold))
                {
                    float textY = (Height - font.GetHeight(g)) / 2f;
                    using (SolidBrush brush = new SolidBrush(DimColor))
                    {
                        g.DrawString("No battery detected", font, brush, new PointF(pad + iconW + S(6, scale), textY));
                    }
                }
                return;
            }

            float iconY2 = (Height - iconH) / 2f;
            DrawBatteryIcon(g, pad, iconY2, iconW, iconH, snap.Percent, snap.IsCharging, scale);
            float textX = pad + iconW + S(7, scale);

            if (settings.IsHorizontalLayout)
            {
                using (Font font = new Font("Segoe UI", 9f, FontStyle.Bold))
                {
                    float textY = (Height - font.GetHeight(g)) / 2f;
                    DrawSegments(g, HorizontalSegments(snap), font, textX, textY);
                }
            }
            else
            {
                using (Font lineFont = new Font("Segoe UI", 9f, FontStyle.Bold))
                using (Font smallFont = new Font("Segoe UI", 8.25f, FontStyle.Bold))
                {
                    float rowH = Height / 2f;
                    float line1Y = (rowH - lineFont.GetHeight(g)) / 2f + 1f * scale;
                    float line2Y = rowH + (rowH - smallFont.GetHeight(g)) / 2f - 1f * scale;
                    DrawSegments(g, StackedLine1Segments(snap), lineFont, textX, line1Y);
                    DrawSegments(g, StackedLine2Segments(snap), smallFont, textX, line2Y);
                }
            }
        }

        private void DrawBatteryIcon(Graphics g, float x, float y, float w, float h, int percent, bool isCharging, float scale)
        {
            float nubW = Math.Max(2f, 3f * scale);
            float bodyW = w - nubW - 1f * scale;

            Color fillColor;
            if (percent < 0) fillColor = DimColor;
            else if (isCharging) fillColor = CyanColor;
            else if (percent >= 50) fillColor = GreenColor;
            else if (percent >= 20) fillColor = AmberColor;
            else fillColor = RedColor;

            using (Pen outlinePen = new Pen(Color.FromArgb(180, 190, 205), Math.Max(1f, scale)))
            {
                g.DrawRectangle(outlinePen, x, y, bodyW, h);
            }
            // Terminal nub
            using (SolidBrush nubBrush = new SolidBrush(Color.FromArgb(180, 190, 205)))
            {
                g.FillRectangle(nubBrush, x + bodyW + 1f * scale, y + h * 0.28f, nubW, h * 0.44f);
            }

            if (percent > 0)
            {
                float innerPad = Math.Max(1f, 1.5f * scale);
                float fillW = (bodyW - innerPad * 2) * Math.Max(0, Math.Min(100, percent)) / 100f;
                if (fillW > 0)
                {
                    using (SolidBrush fillBrush = new SolidBrush(fillColor))
                    {
                        g.FillRectangle(fillBrush, x + innerPad, y + innerPad, fillW, h - innerPad * 2);
                    }
                }
            }
        }

        private GraphicsPath CreateRoundedRectangle(Rectangle rect, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int d = Math.Max(2, radius * 2);
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                try
                {
                    SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
                    SystemEvents.SessionSwitch -= OnSessionSwitch;
                    SystemEvents.PowerModeChanged -= OnPowerModeChanged;
                }
                catch { }

                if (notifyIcon != null)
                {
                    notifyIcon.Visible = false;
                    notifyIcon.Dispose();
                    notifyIcon = null;
                }
                if (contextMenu != null)
                {
                    contextMenu.Dispose();
                    contextMenu = null;
                }
                if (toolTip != null)
                {
                    toolTip.Dispose();
                    toolTip = null;
                }
                if (fullscreenCheckTimer != null)
                {
                    fullscreenCheckTimer.Stop();
                    fullscreenCheckTimer.Dispose();
                    fullscreenCheckTimer = null;
                }
            }
            base.Dispose(disposing);
        }
    }
}
