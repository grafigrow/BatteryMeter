using System;

namespace BatteryMeter
{
    /// <summary>
    /// One daily wear snapshot, written to history.json. The wear-history
    /// graph in the details window is drawn from these records.
    /// A day with no battery (desktop) or no health reading is never recorded.
    /// </summary>
    public class BatteryRecord
    {
        public string DateString { get; set; }
        public int HealthPercent { get; set; }        // -1 = unknown (never saved)
        public long DesignCapacityMWh { get; set; }   // -1 = unknown
        public long FullChargeCapacityMWh { get; set; } // -1 = unknown
        public int CycleCount { get; set; }           // -1 = not reported by firmware
        public DateTime LastUpdatedTime { get; set; }

        public int WearPercent
        {
            get { return HealthPercent >= 0 ? 100 - HealthPercent : -1; }
        }

        public BatteryRecord()
        {
            DateString = DateTime.Now.ToString("yyyy-MM-dd");
            HealthPercent = -1;
            DesignCapacityMWh = -1;
            FullChargeCapacityMWh = -1;
            CycleCount = -1;
            LastUpdatedTime = DateTime.Now;
        }
    }
}
