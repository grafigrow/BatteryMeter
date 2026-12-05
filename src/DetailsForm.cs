using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace BatteryMeter
{
    /// <summary>
    /// Double-click details window: design vs full-charge capacity, wear %,
    /// cycle count, voltage, charge/discharge rate, manufacturer, and a
    /// GDI+ wear-history graph drawn from the daily snapshots in history.json.
    /// On a desktop with no battery it shows a clean "No battery detected"
    /// state instead of empty rows.
    /// </summary>
    public class DetailsForm : Form
    {
        private BatteryMonitor monitor;
        private Timer refreshTimer;

        private Label lblStatus;
        private Label lblCharge;
        private Label lblHealth;
        private Label lblWear;
        private Label lblDesignCapacity;
        private Label lblFullCapacity;
        private Label lblCycleCount;
        private Label lblVoltage;
        private Label lblRate;
        private Label lblManufacturer;
        private Label lblDevice;
        private Label lblChemistry;
        private Label lblUpdated;
        private Label lblNoBattery;
        private Panel graphPanel;
        private Label lblGraphNote;
        private Panel detailsPanel;
        private Panel noBatteryPanel;

        private List<BatteryRecord> history = new List<BatteryRecord>();

        public DetailsForm(BatteryMonitor batteryMonitor)
        {
            monitor = batteryMonitor;
            InitializeComponent();
            LoadData();

            refreshTimer = new Timer();
            refreshTimer.Interval = 2000;
            refreshTimer.Tick += (s, e) => LoadData();
            refreshTimer.Start();
        }

        private int S(float basePx, float scale)
        {
            return (int)Math.Round(basePx * scale);
        }

        private void InitializeComponent()
        {
            IntPtr unused = Handle;
            float scale = Math.Max(1.0f, NativeMethods.GetWindowDpiScale(Handle));

            Text = "BatteryMeter - Battery Details & Wear History";
            Font = new Font("Segoe UI", 9f);
            Size = new Size(S(680, scale), S(640, scale));
            MinimumSize = new Size(S(600, scale), S(540, scale));
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(14, 20, 27);   // #0E141B
            ForeColor = Color.FromArgb(235, 235, 240);
            Icon = BatteryWidgetForm.LoadAppIcon();

            Panel topPanel = new Panel();
            topPanel.Dock = DockStyle.Top;
            topPanel.Height = S(64, scale);
            topPanel.BackColor = Color.FromArgb(24, 28, 36); // #181C24
            Controls.Add(topPanel);

            Label lblTitle = new Label();
            lblTitle.Text = "Battery Details";
            lblTitle.Font = new Font("Segoe UI", 14f, FontStyle.Bold);
            lblTitle.ForeColor = Color.White;
            lblTitle.AutoSize = true;
            lblTitle.Location = new Point(S(18, scale), S(12, scale));
            topPanel.Controls.Add(lblTitle);

            lblStatus = new Label();
            lblStatus.Text = "—";
            lblStatus.Font = new Font("Segoe UI", 9.5f);
            lblStatus.ForeColor = Color.FromArgb(56, 189, 248);
            lblStatus.AutoSize = true;
            lblStatus.Location = new Point(S(18, scale), S(38, scale));
            topPanel.Controls.Add(lblStatus);

            // ---- Middle content: details panel vs no-battery panel ----
            // Both fill the space between the top and bottom bars; only one
            // is visible at a time, so the layout can never overlap.
            // Anchored explicit bounds (not Dock Fill) so the layout does not
            // depend on control-add order.
            Panel contentPanel = new Panel();
            contentPanel.Location = new Point(0, S(64, scale));
            contentPanel.Size = new Size(ClientSize.Width, ClientSize.Height - S(120, scale));
            contentPanel.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            contentPanel.BackColor = Color.Transparent;
            Controls.Add(contentPanel);

            detailsPanel = new Panel();
            detailsPanel.Dock = DockStyle.Fill;
            detailsPanel.BackColor = Color.Transparent;
            contentPanel.Controls.Add(detailsPanel);

            noBatteryPanel = new Panel();
            noBatteryPanel.Dock = DockStyle.Fill;
            noBatteryPanel.BackColor = Color.Transparent;
            noBatteryPanel.Visible = false;
            contentPanel.Controls.Add(noBatteryPanel);

            lblNoBattery = new Label();
            lblNoBattery.Text = "No battery detected on this PC.\r\n\r\n" +
                "BatteryMeter is made for laptops. On a desktop there is no battery to " +
                "monitor, so there is nothing to show here — the taskbar strip will " +
                "keep showing \"No battery detected\" and the app will simply wait " +
                "in case a battery ever appears (for example on a docked laptop).";
            lblNoBattery.Font = new Font("Segoe UI", 10f);
            lblNoBattery.ForeColor = Color.FromArgb(199, 208, 216);
            lblNoBattery.AutoSize = false;
            lblNoBattery.Location = new Point(S(18, scale), S(16, scale));
            lblNoBattery.Size = new Size(S(620, scale), S(120, scale));
            noBatteryPanel.Controls.Add(lblNoBattery);

            // ---- Detail rows (inside detailsPanel) ----
            int rowY = S(10, scale);
            int rowH = S(24, scale);
            int labelW = S(190, scale);

            lblCharge = AddRow(detailsPanel, "Charge", "—", ref rowY, rowH, labelW, scale, true);
            lblHealth = AddRow(detailsPanel, "Battery health", "—", ref rowY, rowH, labelW, scale, true);
            lblWear = AddRow(detailsPanel, "Wear", "—", ref rowY, rowH, labelW, scale, false);
            lblDesignCapacity = AddRow(detailsPanel, "Design capacity", "—", ref rowY, rowH, labelW, scale, false);
            lblFullCapacity = AddRow(detailsPanel, "Full-charge capacity", "—", ref rowY, rowH, labelW, scale, false);
            lblCycleCount = AddRow(detailsPanel, "Cycle count", "—", ref rowY, rowH, labelW, scale, false);
            lblVoltage = AddRow(detailsPanel, "Voltage", "—", ref rowY, rowH, labelW, scale, false);
            lblRate = AddRow(detailsPanel, "Charge / discharge rate", "—", ref rowY, rowH, labelW, scale, false);
            lblManufacturer = AddRow(detailsPanel, "Manufacturer", "—", ref rowY, rowH, labelW, scale, false);
            lblDevice = AddRow(detailsPanel, "Battery", "—", ref rowY, rowH, labelW, scale, false);
            lblChemistry = AddRow(detailsPanel, "Chemistry", "—", ref rowY, rowH, labelW, scale, false);

            // ---- Wear-history graph (inside detailsPanel) ----
            Label lblGraphTitle = new Label();
            lblGraphTitle.Text = "Wear history — battery health over time (daily snapshots)";
            lblGraphTitle.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            lblGraphTitle.ForeColor = Color.White;
            lblGraphTitle.AutoSize = true;
            lblGraphTitle.Location = new Point(S(18, scale), S(288, scale));
            detailsPanel.Controls.Add(lblGraphTitle);

            graphPanel = new Panel();
            graphPanel.Location = new Point(S(18, scale), S(312, scale));
            graphPanel.Size = new Size(S(620, scale), S(150, scale));
            graphPanel.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            graphPanel.BackColor = Color.FromArgb(24, 28, 36);
            graphPanel.BorderStyle = BorderStyle.FixedSingle;
            graphPanel.Paint += GraphPanel_Paint;
            detailsPanel.Controls.Add(graphPanel);

            lblGraphNote = new Label();
            lblGraphNote.Text = "";
            lblGraphNote.Font = new Font("Segoe UI", 8.5f);
            lblGraphNote.ForeColor = Color.FromArgb(148, 163, 184);
            lblGraphNote.AutoSize = true;
            lblGraphNote.Location = new Point(S(18, scale), S(468, scale));
            detailsPanel.Controls.Add(lblGraphNote);

            lblUpdated = new Label();
            lblUpdated.Text = "";
            lblUpdated.Font = new Font("Segoe UI", 8.5f);
            lblUpdated.ForeColor = Color.FromArgb(148, 163, 184);
            lblUpdated.AutoSize = true;
            lblUpdated.Location = new Point(S(18, scale), S(488, scale));
            detailsPanel.Controls.Add(lblUpdated);

            // ---- Bottom buttons ----
            Panel bottomPanel = new Panel();
            bottomPanel.Dock = DockStyle.Bottom;
            bottomPanel.Height = S(56, scale);
            bottomPanel.BackColor = Color.FromArgb(24, 28, 36);
            Controls.Add(bottomPanel);

            Button btnExport = new Button();
            btnExport.Text = "Export to CSV...";
            btnExport.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            btnExport.BackColor = Color.FromArgb(40, 75, 160);
            btnExport.ForeColor = Color.White;
            btnExport.FlatStyle = FlatStyle.Flat;
            btnExport.Size = new Size(S(150, scale), S(34, scale));
            btnExport.Location = new Point(S(18, scale), S(11, scale));
            btnExport.Cursor = Cursors.Hand;
            btnExport.FlatAppearance.BorderSize = 0;
            btnExport.Click += (s, e) => ExportToCsv();
            bottomPanel.Controls.Add(btnExport);

            Button btnRefresh = new Button();
            btnRefresh.Text = "Refresh";
            btnRefresh.Font = new Font("Segoe UI", 9.5f);
            btnRefresh.BackColor = Color.FromArgb(42, 42, 52);
            btnRefresh.ForeColor = Color.White;
            btnRefresh.FlatStyle = FlatStyle.Flat;
            btnRefresh.Size = new Size(S(100, scale), S(34, scale));
            btnRefresh.Location = new Point(S(180, scale), S(11, scale));
            btnRefresh.Cursor = Cursors.Hand;
            btnRefresh.FlatAppearance.BorderSize = 0;
            btnRefresh.Click += (s, e) => LoadData();
            bottomPanel.Controls.Add(btnRefresh);

            Button btnClear = new Button();
            btnClear.Text = "Clear History";
            btnClear.Font = new Font("Segoe UI", 9.5f);
            btnClear.BackColor = Color.FromArgb(50, 35, 40);
            btnClear.ForeColor = Color.FromArgb(248, 113, 113);
            btnClear.FlatStyle = FlatStyle.Flat;
            btnClear.Size = new Size(S(120, scale), S(34, scale));
            btnClear.Location = new Point(S(292, scale), S(11, scale));
            btnClear.Cursor = Cursors.Hand;
            btnClear.FlatAppearance.BorderSize = 0;
            btnClear.Click += (s, e) => ClearHistory();
            bottomPanel.Controls.Add(btnClear);

            Button btnClose = new Button();
            btnClose.Text = "Close";
            btnClose.Font = new Font("Segoe UI", 9.5f);
            btnClose.BackColor = Color.FromArgb(42, 42, 52);
            btnClose.ForeColor = Color.White;
            btnClose.FlatStyle = FlatStyle.Flat;
            btnClose.Size = new Size(S(90, scale), S(34, scale));
            btnClose.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnClose.Location = new Point(bottomPanel.Width - S(108, scale), S(11, scale));
            btnClose.Cursor = Cursors.Hand;
            btnClose.FlatAppearance.BorderSize = 0;
            btnClose.Click += (s, e) => Close();
            bottomPanel.Controls.Add(btnClose);
        }

        private Label AddRow(Panel parent, string labelText, string valueText, ref int y, int rowH, int labelW, float scale, bool boldValue)
        {
            Label lbl = new Label();
            lbl.Text = labelText;
            lbl.Font = new Font("Segoe UI", 9.5f);
            lbl.ForeColor = Color.FromArgb(148, 163, 184);
            lbl.AutoSize = true;
            lbl.Location = new Point(S(18, scale), y);
            parent.Controls.Add(lbl);

            Label val = new Label();
            val.Text = valueText;
            val.Font = new Font("Segoe UI", 9.5f, boldValue ? FontStyle.Bold : FontStyle.Regular);
            val.ForeColor = Color.White;
            val.AutoSize = true;
            val.Location = new Point(S(18, scale) + labelW, y);
            parent.Controls.Add(val);

            y += rowH;
            return val;
        }

        public void LoadData()
        {
            BatterySnapshot snap = (monitor != null && monitor.CurrentSnapshot != null)
                ? monitor.CurrentSnapshot
                : new BatterySnapshot();

            history = DataManager.LoadHistory();

            bool hasBattery = snap.HasBattery;
            detailsPanel.Visible = hasBattery;
            noBatteryPanel.Visible = !hasBattery;

            if (!hasBattery)
            {
                lblStatus.Text = "No battery detected";
                lblStatus.ForeColor = Color.FromArgb(148, 163, 184);
                SetAllRows("—");
                lblGraphNote.Text = "No wear history yet — history is recorded once a day while a battery is present.";
                lblUpdated.Text = "Last checked: " + DateTime.Now.ToString("HH:mm:ss");
                graphPanel.Invalidate();
                return;
            }

            lblStatus.Text = snap.StatusText +
                (snap.IsCharging && snap.TimeToFullSeconds >= 0 ? " · full in " + BatteryMonitor.FormatTimeLeft(snap.TimeToFullSeconds) :
                 !snap.IsCharging && snap.TimeLeftSeconds >= 0 ? " · " + BatteryMonitor.FormatTimeLeft(snap.TimeLeftSeconds) + " left" : "");
            lblStatus.ForeColor = snap.IsCharging ? Color.FromArgb(56, 189, 248) : Color.FromArgb(52, 211, 153);

            lblCharge.Text = snap.Percent >= 0 ? snap.Percent + "%" : "Not reported";
            lblCharge.ForeColor = snap.Percent >= 0
                ? (snap.Percent >= 50 ? Color.FromArgb(52, 211, 153) : snap.Percent >= 20 ? Color.FromArgb(245, 158, 11) : Color.FromArgb(239, 68, 68))
                : Color.White;

            if (snap.HealthPercent >= 0)
            {
                lblHealth.Text = snap.HealthPercent + "%";
                lblHealth.ForeColor = snap.HealthPercent >= 80 ? Color.FromArgb(52, 211, 153)
                    : snap.HealthPercent >= 60 ? Color.FromArgb(245, 158, 11) : Color.FromArgb(239, 68, 68);
                lblWear.Text = (100 - snap.HealthPercent) + "% worn";
            }
            else
            {
                lblHealth.Text = "Not reported";
                lblHealth.ForeColor = Color.White;
                lblWear.Text = "Not reported";
            }

            lblDesignCapacity.Text = BatteryMonitor.FormatCapacity(snap.DesignCapacityMWh);
            lblFullCapacity.Text = BatteryMonitor.FormatCapacity(snap.FullChargeCapacityMWh);
            lblCycleCount.Text = snap.CycleCount >= 0 ? snap.CycleCount.ToString("N0") + " cycles" : "Not reported by firmware";
            lblVoltage.Text = snap.VoltageMillivolts > 0
                ? (snap.VoltageMillivolts / 1000.0).ToString("0.00") + " V (" + snap.VoltageMillivolts.ToString("N0") + " mV)"
                : "Not reported";

            string rate = BatteryMonitor.FormatRate(snap.ChargeRateMilliwatts);
            if (rate.Length == 0)
            {
                lblRate.Text = "Not reported";
            }
            else if (snap.ChargeRateMilliwatts.HasValue && snap.ChargeRateMilliwatts.Value > 0)
            {
                lblRate.Text = "Charging at " + rate;
            }
            else
            {
                lblRate.Text = "Discharging at " + rate;
            }

            lblManufacturer.Text = string.IsNullOrEmpty(snap.Manufacturer) ? "Not reported" : snap.Manufacturer;
            lblDevice.Text = string.IsNullOrEmpty(snap.DeviceName) ? "Not reported" : snap.DeviceName;
            lblChemistry.Text = string.IsNullOrEmpty(snap.Chemistry) ? "Not reported" : snap.Chemistry;

            lblUpdated.Text = "Last checked: " + snap.SampledAt.ToString("yyyy-MM-dd HH:mm:ss") +
                              "   ·   Data folder: " + DataManager.GetDataDirectory();

            if (history.Count == 0)
            {
                lblGraphNote.Text = "No wear history yet — the first daily snapshot is recorded today; the graph fills in over the coming days.";
            }
            else if (history.Count == 1)
            {
                lblGraphNote.Text = "1 daily snapshot so far (" + history[0].DateString + "). The trend line grows as more days are recorded.";
            }
            else
            {
                BatteryRecord first = history[0];
                BatteryRecord last = history[history.Count - 1];
                int delta = last.HealthPercent - first.HealthPercent;
                lblGraphNote.Text = history.Count + " daily snapshots · " + first.DateString + " → " + last.DateString +
                    " · health " + first.HealthPercent + "% → " + last.HealthPercent + "%" +
                    (delta < 0 ? " (" + delta + " points)" : delta > 0 ? " (+" + delta + " points)" : " (no change)");
            }

            graphPanel.Invalidate();
        }

        private void SetAllRows(string text)
        {
            lblCharge.Text = text;
            lblHealth.Text = text;
            lblWear.Text = text;
            lblDesignCapacity.Text = text;
            lblFullCapacity.Text = text;
            lblCycleCount.Text = text;
            lblVoltage.Text = text;
            lblRate.Text = text;
            lblManufacturer.Text = text;
            lblDevice.Text = text;
            lblChemistry.Text = text;
        }

        private void GraphPanel_Paint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            int w = graphPanel.Width;
            int h = graphPanel.Height;
            int padL = 44, padR = 12, padT = 12, padB = 24;
            int plotW = w - padL - padR;
            int plotH = h - padT - padB;

            using (Font axisFont = new Font("Segoe UI", 8f))
            using (Pen gridPen = new Pen(Color.FromArgb(40, 48, 60)))
            using (SolidBrush axisBrush = new SolidBrush(Color.FromArgb(148, 163, 184)))
            {
                // Y axis: 50% .. 100% health (wear below 50% is a failing pack;
                // the axis still shows it — the scale just starts lower then).
                int yMin = 50;
                int yMax = 100;
                if (history.Count > 0)
                {
                    int minH = 100;
                    foreach (BatteryRecord r in history)
                    {
                        if (r.HealthPercent >= 0 && r.HealthPercent < minH) minH = r.HealthPercent;
                    }
                    if (minH < 50) yMin = Math.Max(0, (minH / 10) * 10 - 10);
                }

                for (int v = yMin; v <= yMax; v += 10)
                {
                    float y = padT + plotH - (v - yMin) * plotH / (float)(yMax - yMin);
                    g.DrawLine(gridPen, padL, y, padL + plotW, y);
                    g.DrawString(v + "%", axisFont, axisBrush, new PointF(6, y - 6));
                }

                if (history.Count == 0)
                {
                    using (Font f = new Font("Segoe UI", 9.5f))
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(148, 163, 184)))
                    {
                        string msg = "No history yet — snapshots appear here one per day.";
                        SizeF sz = g.MeasureString(msg, f);
                        g.DrawString(msg, f, b, new PointF((w - sz.Width) / 2, (h - sz.Height) / 2));
                    }
                    return;
                }

                // X axis: first / middle / last date labels.
                string firstDate = history[0].DateString.Substring(5);
                string lastDate = history[history.Count - 1].DateString.Substring(5);
                g.DrawString(firstDate, axisFont, axisBrush, new PointF(padL, h - padB + 6));
                SizeF lastSz = g.MeasureString(lastDate, axisFont);
                g.DrawString(lastDate, axisFont, axisBrush, new PointF(padL + plotW - lastSz.Width, h - padB + 6));

                // Trend line + points.
                PointF[] pts = new PointF[history.Count];
                for (int i = 0; i < history.Count; i++)
                {
                    float x = history.Count == 1
                        ? padL + plotW / 2f
                        : padL + i * plotW / (float)(history.Count - 1);
                    int hv = Math.Max(yMin, Math.Min(yMax, history[i].HealthPercent));
                    float y = padT + plotH - (hv - yMin) * plotH / (float)(yMax - yMin);
                    pts[i] = new PointF(x, y);
                }

                if (pts.Length > 1)
                {
                    using (Pen linePen = new Pen(Color.FromArgb(56, 189, 248), 2f))
                    {
                        g.DrawLines(linePen, pts);
                    }
                    // Soft fill under the line.
                    PointF[] fill = new PointF[pts.Length + 2];
                    Array.Copy(pts, fill, pts.Length);
                    fill[pts.Length] = new PointF(pts[pts.Length - 1].X, padT + plotH);
                    fill[pts.Length + 1] = new PointF(pts[0].X, padT + plotH);
                    using (SolidBrush fillBrush = new SolidBrush(Color.FromArgb(28, 56, 189, 248)))
                    {
                        g.FillPolygon(fillBrush, fill);
                    }
                }

                foreach (PointF p in pts)
                {
                    Color c = HealthColorAt(p, yMin, yMax, padT, plotH);
                    using (SolidBrush b = new SolidBrush(c))
                    {
                        g.FillEllipse(b, p.X - 3, p.Y - 3, 6, 6);
                    }
                }
            }
        }

        private Color HealthColorAt(PointF p, int yMin, int yMax, int padT, int plotH)
        {
            // Recover the health value from the point's Y position.
            double frac = 1.0 - (p.Y - padT) / (double)plotH;
            int health = yMin + (int)Math.Round(frac * (yMax - yMin));
            if (health >= 80) return Color.FromArgb(52, 211, 153);
            if (health >= 60) return Color.FromArgb(245, 158, 11);
            return Color.FromArgb(239, 68, 68);
        }

        private void ExportToCsv()
        {
            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Filter = "CSV Files (*.csv)|*.csv|All Files (*.*)|*.*";
                sfd.FileName = string.Format("BatteryMeter_WearHistory_{0:yyyyMMdd}.csv", DateTime.Now);
                if (sfd.ShowDialog() == DialogResult.OK)
                {
                    try
                    {
                        List<BatteryRecord> list = DataManager.LoadHistory();
                        using (StreamWriter sw = new StreamWriter(sfd.FileName, false, Encoding.UTF8))
                        {
                            sw.WriteLine("Date,Health_Percent,Wear_Percent,Design_Capacity_mWh,Full_Charge_Capacity_mWh,Cycle_Count");
                            foreach (BatteryRecord rec in list)
                            {
                                sw.WriteLine(string.Format("\"{0}\",{1},{2},{3},{4},{5}",
                                    rec.DateString,
                                    rec.HealthPercent,
                                    rec.WearPercent,
                                    rec.DesignCapacityMWh,
                                    rec.FullChargeCapacityMWh,
                                    rec.CycleCount));
                            }
                        }
                        MessageBox.Show("Wear history exported successfully to:\n" + sfd.FileName,
                            "Export Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("Error exporting CSV: " + ex.Message, "Export Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            }
        }

        private void ClearHistory()
        {
            DialogResult dr = MessageBox.Show(
                "Are you sure you want to clear all recorded wear history?\nToday's snapshot will be recorded again on the next check.",
                "Confirm Clear History",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (dr == DialogResult.Yes)
            {
                DataManager.SaveHistory(new List<BatteryRecord>());
                LoadData();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && refreshTimer != null)
            {
                refreshTimer.Stop();
                refreshTimer.Dispose();
                refreshTimer = null;
            }
            base.Dispose(disposing);
        }
    }
}
