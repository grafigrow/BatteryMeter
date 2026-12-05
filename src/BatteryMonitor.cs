using System;
using System.Management;
using System.Windows.Forms;

namespace BatteryMeter
{
    /// <summary>
    /// One live reading of the system battery. Every field that the
    /// hardware/firmware does not report stays at its "unknown" sentinel
    /// (-1 for numbers, null for strings) — callers must display
    /// "Not reported" rather than inventing a value.
    /// </summary>
    public class BatterySnapshot
    {
        public bool HasBattery { get; set; }
        public int Percent { get; set; }              // 0-100, -1 = unknown
        public bool IsAcPower { get; set; }
        public bool IsCharging { get; set; }
        public int TimeLeftSeconds { get; set; }      // discharging, -1 = unknown
        public int TimeToFullSeconds { get; set; }    // charging, -1 = unknown
        public long DesignCapacityMWh { get; set; }   // -1 = unknown
        public long FullChargeCapacityMWh { get; set; } // -1 = unknown
        public int HealthPercent { get; set; }        // -1 = unknown
        public int CycleCount { get; set; }           // -1 = not reported by firmware
        public int VoltageMillivolts { get; set; }    // -1 = unknown
        public double? ChargeRateMilliwatts { get; set; } // null = unknown; + = charging, - = discharging
        public string Manufacturer { get; set; }
        public string DeviceName { get; set; }
        public string Chemistry { get; set; }
        public DateTime SampledAt { get; set; }

        public BatterySnapshot()
        {
            Percent = -1;
            TimeLeftSeconds = -1;
            TimeToFullSeconds = -1;
            DesignCapacityMWh = -1;
            FullChargeCapacityMWh = -1;
            HealthPercent = -1;
            CycleCount = -1;
            VoltageMillivolts = -1;
            ChargeRateMilliwatts = null;
            SampledAt = DateTime.Now;
        }

        public bool IsHealthy
        {
            get { return HealthPercent >= 80; }
        }

        public string StatusText
        {
            get
            {
                if (!HasBattery) return "No battery detected";
                if (IsCharging) return "Charging";
                if (IsAcPower) return "Plugged in (not charging)";
                return "Discharging";
            }
        }
    }

    public class BatteryAlertEventArgs : EventArgs
    {
        public string Title { get; set; }
        public string Message { get; set; }
        public bool IsHighCharge { get; set; }
    }

    public class BatteryMonitor
    {
        private const int WmiPollSeconds = 60;   // WMI is slow; capacities barely change
        private const int LivePollSeconds = 1;   // GetSystemPowerStatus is cheap

        private Timer liveTimer;
        private Timer wmiTimer;
        private bool isRunning;
        private AppSettings settings;

        private BatterySnapshot lastSnapshot;

        // Charge-rate fallback: percent delta over time, when WMI gives no Rate.
        private int lastRatePercent = -1;
        private DateTime lastRateTime = DateTime.MinValue;

        // Alert state: fired once per charge/discharge cycle, never spammed.
        private bool highAlertFired;
        private bool lowAlertFired;

        public event Action<BatterySnapshot> StatsUpdated;
        public event EventHandler<BatteryAlertEventArgs> ChargeAlert;

        public BatterySnapshot CurrentSnapshot { get; private set; }
        public bool IsPaused { get; set; }

        public BatteryMonitor(AppSettings appSettings)
        {
            settings = appSettings;
            IsPaused = false;
            CurrentSnapshot = new BatterySnapshot();
        }

        public void Start()
        {
            if (isRunning) return;
            isRunning = true;

            PollWmi();   // slow capacities first so the first live tick has health
            PollLive();

            liveTimer = new Timer();
            liveTimer.Interval = LivePollSeconds * 1000;
            liveTimer.Tick += (s, e) => PollLive();
            liveTimer.Start();

            wmiTimer = new Timer();
            wmiTimer.Interval = WmiPollSeconds * 1000;
            wmiTimer.Tick += (s, e) => PollWmi();
            wmiTimer.Start();
        }

        public void Stop()
        {
            if (!isRunning) return;
            isRunning = false;

            if (liveTimer != null) { liveTimer.Stop(); liveTimer.Dispose(); liveTimer = null; }
            if (wmiTimer != null) { wmiTimer.Stop(); wmiTimer.Dispose(); wmiTimer = null; }

            SaveDailySnapshot();
        }

        /// <summary>Re-read everything after sleep/wake or session unlock.</summary>
        public void ResetBaseline()
        {
            lastRatePercent = -1;
            PollWmi();
            PollLive();
        }

        // ---------------- live polling (GetSystemPowerStatus) ----------------

        public void PollLive()
        {
            try
            {
                BatterySnapshot snap = (lastSnapshot != null) ? Clone(lastSnapshot) : new BatterySnapshot();
                snap.SampledAt = DateTime.Now;

                NativeMethods.SYSTEM_POWER_STATUS ps = new NativeMethods.SYSTEM_POWER_STATUS();
                bool ok = false;
                try { ok = NativeMethods.GetSystemPowerStatus(out ps); } catch { ok = false; }

                if (ok)
                {
                    // BatteryFlag bit 128 (0x80) = no system battery.
                    snap.HasBattery = (ps.BatteryFlag & 128) == 0 && ps.BatteryLifePercent != 255;
                    snap.IsAcPower = ps.ACLineStatus == 1;
                    snap.Percent = ps.BatteryLifePercent == 255 ? -1 : ps.BatteryLifePercent;
                    snap.TimeLeftSeconds = ps.BatteryLifeTime < 0 ? -1 : ps.BatteryLifeTime;
                    snap.TimeToFullSeconds = ps.BatteryFullLifeTime < 0 ? -1 : ps.BatteryFullLifeTime;
                    // Charging = on AC power and not already full.
                    snap.IsCharging = snap.IsAcPower && snap.HasBattery && snap.Percent >= 0 && snap.Percent < 100;
                }
                else
                {
                    snap.HasBattery = false;
                }

                // Charge/discharge rate: prefer WMI BatteryStatus.Rate; fall back
                // to the percent delta over time when the firmware hides it.
                if (snap.ChargeRateMilliwatts == null)
                {
                    snap.ChargeRateMilliwatts = EstimateRateFromPercentDelta(snap);
                }

                lastSnapshot = snap;
                CurrentSnapshot = snap;

                CheckAlerts(snap);
                SaveDailySnapshotIfDue();

                if (StatsUpdated != null)
                {
                    StatsUpdated(snap);
                }
            }
            catch { }
        }

        private double? EstimateRateFromPercentDelta(BatterySnapshot snap)
        {
            try
            {
                if (!snap.HasBattery || snap.Percent < 0 || snap.FullChargeCapacityMWh <= 0)
                {
                    return null;
                }

                DateTime now = DateTime.Now;
                if (lastRatePercent >= 0 && lastRateTime != DateTime.MinValue)
                {
                    double dtHours = (now - lastRateTime).TotalHours;
                    int dPercent = snap.Percent - lastRatePercent;
                    if (dtHours > 0.001 && dPercent != 0)
                    {
                        // Energy change (mWh) over elapsed hours = average power (mW).
                        double energyMWh = (dPercent / 100.0) * snap.FullChargeCapacityMWh;
                        double rateMw = energyMWh / dtHours;
                        lastRatePercent = snap.Percent;
                        lastRateTime = now;
                        if (Math.Abs(rateMw) > 0.5 && Math.Abs(rateMw) < 200000)
                        {
                            return rateMw;
                        }
                        return null;
                    }
                }

                lastRatePercent = snap.Percent;
                lastRateTime = now;
                return null;
            }
            catch { return null; }
        }

        // ---------------- slow polling (WMI capacities) ----------------

        public void PollWmi()
        {
            try
            {
                BatterySnapshot snap = (lastSnapshot != null) ? Clone(lastSnapshot) : new BatterySnapshot();

                bool gotAny = false;

                // Primary source: root\WMI BatteryStaticData — the only WMI
                // class that reports CycleCount, plus capacities and identity.
                try
                {
                    using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                        @"root\WMI", "SELECT * FROM BatteryStaticData"))
                    {
                        foreach (ManagementObject mo in searcher.Get())
                        {
                            using (mo)
                            {
                                long designed = GetWmiLong(mo, "DesignedCapacity");
                                long full = GetWmiLong(mo, "FullChargeCapacity");
                                if (designed > 0) snap.DesignCapacityMWh = designed;
                                if (full > 0) snap.FullChargeCapacityMWh = full;

                                int cycles = GetWmiInt(mo, "CycleCount");
                                if (cycles >= 0) snap.CycleCount = cycles;

                                string chem = GetWmiString(mo, "Chemistry");
                                if (!string.IsNullOrEmpty(chem)) snap.Chemistry = chem;
                                string dev = GetWmiString(mo, "DeviceName");
                                if (!string.IsNullOrEmpty(dev)) snap.DeviceName = dev;
                                string mfr = GetWmiString(mo, "ManufacturerName");
                                if (!string.IsNullOrEmpty(mfr)) snap.Manufacturer = mfr;

                                gotAny = true;
                                break; // first battery only; multi-battery laptops are rare
                            }
                        }
                    }
                }
                catch { }

                // Live voltage + charge rate from root\WMI BatteryStatus.
                try
                {
                    using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                        @"root\WMI", "SELECT * FROM BatteryStatus"))
                    {
                        foreach (ManagementObject mo in searcher.Get())
                        {
                            using (mo)
                            {
                                int volts = GetWmiInt(mo, "Voltage");
                                if (volts > 0) snap.VoltageMillivolts = volts;

                                // Rate is signed mW: + charging, - discharging.
                                object rateObj = null;
                                try { rateObj = mo["Rate"]; } catch { }
                                if (rateObj != null)
                                {
                                    try
                                    {
                                        int rate = Convert.ToInt32(rateObj);
                                        if (rate != 0) snap.ChargeRateMilliwatts = rate;
                                    }
                                    catch { }
                                }

                                gotAny = true;
                                break;
                            }
                        }
                    }
                }
                catch { }

                // Fallback: Win32_Battery (root\cimv2) for capacities when
                // root\WMI is unavailable. It has no CycleCount — that stays
                // "Not reported" rather than guessed.
                if (snap.DesignCapacityMWh <= 0 || snap.FullChargeCapacityMWh <= 0)
                {
                    try
                    {
                        using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                            "SELECT DesignCapacity, FullChargeCapacity, DesignVoltage, Chemistry, Name FROM Win32_Battery"))
                        {
                            foreach (ManagementObject mo in searcher.Get())
                            {
                                using (mo)
                                {
                                    long designed = GetWmiLong(mo, "DesignCapacity");
                                    long full = GetWmiLong(mo, "FullChargeCapacity");
                                    if (designed > 0 && snap.DesignCapacityMWh <= 0) snap.DesignCapacityMWh = designed;
                                    if (full > 0 && snap.FullChargeCapacityMWh <= 0) snap.FullChargeCapacityMWh = full;
                                    if (snap.VoltageMillivolts <= 0)
                                    {
                                        int dv = GetWmiInt(mo, "DesignVoltage");
                                        if (dv > 0) snap.VoltageMillivolts = dv;
                                    }
                                    if (string.IsNullOrEmpty(snap.Chemistry))
                                    {
                                        string chem = GetWmiString(mo, "Chemistry");
                                        if (!string.IsNullOrEmpty(chem)) snap.Chemistry = chem;
                                    }
                                    if (string.IsNullOrEmpty(snap.DeviceName))
                                    {
                                        string name = GetWmiString(mo, "Name");
                                        if (!string.IsNullOrEmpty(name)) snap.DeviceName = name;
                                    }
                                    gotAny = true;
                                    break;
                                }
                            }
                        }
                    }
                    catch { }
                }

                if (gotAny)
                {
                    snap.HasBattery = true;
                }

                snap.HealthPercent = ComputeHealthPercent(snap.DesignCapacityMWh, snap.FullChargeCapacityMWh);
                snap.SampledAt = DateTime.Now;
                lastSnapshot = snap;
                CurrentSnapshot = snap;

                SaveDailySnapshotIfDue();

                if (StatsUpdated != null)
                {
                    StatsUpdated(snap);
                }
            }
            catch { }
        }

        private static long GetWmiLong(ManagementObject mo, string property)
        {
            try
            {
                object v = mo[property];
                if (v == null) return -1;
                return Convert.ToInt64(v);
            }
            catch { return -1; }
        }

        private static int GetWmiInt(ManagementObject mo, string property)
        {
            try
            {
                object v = mo[property];
                if (v == null) return -1;
                return Convert.ToInt32(v);
            }
            catch { return -1; }
        }

        private static string GetWmiString(ManagementObject mo, string property)
        {
            try
            {
                object v = mo[property];
                if (v == null) return null;
                string s = v.ToString().Trim();
                return s.Length == 0 ? null : s;
            }
            catch { return null; }
        }

        private static BatterySnapshot Clone(BatterySnapshot src)
        {
            return new BatterySnapshot
            {
                HasBattery = src.HasBattery,
                Percent = src.Percent,
                IsAcPower = src.IsAcPower,
                IsCharging = src.IsCharging,
                TimeLeftSeconds = src.TimeLeftSeconds,
                TimeToFullSeconds = src.TimeToFullSeconds,
                DesignCapacityMWh = src.DesignCapacityMWh,
                FullChargeCapacityMWh = src.FullChargeCapacityMWh,
                HealthPercent = src.HealthPercent,
                CycleCount = src.CycleCount,
                VoltageMillivolts = src.VoltageMillivolts,
                ChargeRateMilliwatts = src.ChargeRateMilliwatts,
                Manufacturer = src.Manufacturer,
                DeviceName = src.DeviceName,
                Chemistry = src.Chemistry,
                SampledAt = src.SampledAt
            };
        }

        // ---------------- charge alerts (once per cycle) ----------------

        private void CheckAlerts(BatterySnapshot snap)
        {
            if (settings == null || !settings.ShowChargeAlerts) return;
            if (!snap.HasBattery || snap.Percent < 0) return;

            // Reset the high alert once the battery drops back below the
            // reset line or stops charging — next charge cycle can alert again.
            if (!snap.IsCharging || snap.Percent < settings.AlertHighPercent - 5)
            {
                highAlertFired = false;
            }
            // Reset the low alert once the battery recovers above the reset
            // line or starts charging.
            if (snap.IsCharging || snap.Percent > settings.AlertLowPercent + 5)
            {
                lowAlertFired = false;
            }

            if (ChargeAlert == null) return;

            if (snap.IsCharging && !highAlertFired && snap.Percent >= settings.AlertHighPercent)
            {
                highAlertFired = true;
                ChargeAlert(this, new BatteryAlertEventArgs
                {
                    Title = "Battery at " + settings.AlertHighPercent + "% — time to unplug",
                    Message = "Your battery is at " + snap.Percent + "%. Unplugging now helps it last longer.",
                    IsHighCharge = true
                });
            }
            else if (!snap.IsCharging && !snap.IsAcPower && !lowAlertFired && snap.Percent <= settings.AlertLowPercent)
            {
                lowAlertFired = true;
                ChargeAlert(this, new BatteryAlertEventArgs
                {
                    Title = "Battery at " + settings.AlertLowPercent + "% — plug in",
                    Message = "Your battery is at " + snap.Percent + "%" +
                              (snap.TimeLeftSeconds > 0 ? " (" + FormatTimeLeft(snap.TimeLeftSeconds) + " left)." : ".") +
                              " Plug in your charger.",
                    IsHighCharge = false
                });
            }
        }

        // ---------------- daily wear-history snapshot ----------------

        private void SaveDailySnapshotIfDue()
        {
            try
            {
                if (CurrentSnapshot == null || !CurrentSnapshot.HasBattery) return;
                if (CurrentSnapshot.HealthPercent < 0) return;

                string today = DateTime.Now.ToString("yyyy-MM-dd");
                BatteryRecord existing = DataManager.LoadHistory().Find(r => r.DateString == today);
                if (existing != null && existing.HealthPercent == CurrentSnapshot.HealthPercent &&
                    existing.CycleCount == CurrentSnapshot.CycleCount)
                {
                    return; // nothing new today
                }

                BatteryRecord rec = new BatteryRecord
                {
                    DateString = today,
                    HealthPercent = CurrentSnapshot.HealthPercent,
                    DesignCapacityMWh = CurrentSnapshot.DesignCapacityMWh,
                    FullChargeCapacityMWh = CurrentSnapshot.FullChargeCapacityMWh,
                    CycleCount = CurrentSnapshot.CycleCount,
                    LastUpdatedTime = DateTime.Now
                };
                DataManager.AppendOrUpdateHistory(rec);
            }
            catch { }
        }

        private void SaveDailySnapshot()
        {
            SaveDailySnapshotIfDue();
        }

        // ---------------- pure helpers (unit-tested) ----------------

        /// <summary>Health % = full-charge capacity / design capacity. -1 if either is unknown.</summary>
        public static int ComputeHealthPercent(long designCapacityMWh, long fullChargeCapacityMWh)
        {
            if (designCapacityMWh <= 0 || fullChargeCapacityMWh <= 0) return -1;
            double pct = (fullChargeCapacityMWh * 100.0) / designCapacityMWh;
            if (pct < 0) return -1;
            if (pct > 100) return 100; // firmware sometimes reports full > design on a fresh pack
            return (int)Math.Round(pct);
        }

        public static int ComputeWearPercent(long designCapacityMWh, long fullChargeCapacityMWh)
        {
            int health = ComputeHealthPercent(designCapacityMWh, fullChargeCapacityMWh);
            if (health < 0) return -1;
            return 100 - health;
        }

        /// <summary>Seconds -> "3h 12m", "45m", "1h 05m". Empty string when unknown.</summary>
        public static string FormatTimeLeft(int totalSeconds)
        {
            if (totalSeconds < 0) return "";
            int hours = totalSeconds / 3600;
            int minutes = (totalSeconds % 3600) / 60;
            if (hours > 0)
            {
                return hours + "h " + minutes.ToString("00") + "m";
            }
            return minutes + "m";
        }

        /// <summary>mW -> "12.4 W" (charging) / "8.2 W" (discharging). Empty when unknown.</summary>
        public static string FormatRate(double? milliwatts)
        {
            if (milliwatts == null) return "";
            double watts = Math.Abs(milliwatts.Value) / 1000.0;
            if (watts < 0.05) return "";
            return watts.ToString("0.0") + " W";
        }

        public static string FormatCapacity(long milliWattHours)
        {
            if (milliWattHours <= 0) return "Not reported";
            double wh = milliWattHours / 1000.0;
            return wh.ToString("0.0") + " Wh (" + milliWattHours.ToString("N0") + " mWh)";
        }

        public static double ClampPercent(double val)
        {
            if (double.IsNaN(val) || double.IsInfinity(val) || val < 0) return 0;
            if (val > 100) return 100;
            return val;
        }
    }
}
