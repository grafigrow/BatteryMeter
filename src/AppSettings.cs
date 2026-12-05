namespace BatteryMeter
{
    public class AppSettings
    {
        public bool IsLocked { get; set; }
        public bool IsTopMost { get; set; }
        public bool StartWithWindows { get; set; }
        public bool IsHorizontalLayout { get; set; }
        public bool IsWidgetVisible { get; set; }
        public int WidgetX { get; set; }
        public int WidgetY { get; set; }
        public double WidgetOpacity { get; set; }
        public bool AutoHideInFullscreen { get; set; }
        public bool SnapToTaskbar { get; set; }

        // Charge alerts: balloon at 80% while charging (unplug) and at 20%
        // while discharging (plug in), once per charge cycle.
        public bool ShowChargeAlerts { get; set; }
        public int AlertHighPercent { get; set; }
        public int AlertLowPercent { get; set; }

        public AppSettings()
        {
            IsLocked = false;
            IsTopMost = true;
            StartWithWindows = true;
            IsHorizontalLayout = false;
            IsWidgetVisible = true;
            WidgetX = -1;
            WidgetY = -1;
            WidgetOpacity = 0.95;
            AutoHideInFullscreen = false;
            SnapToTaskbar = true;
            ShowChargeAlerts = true;
            AlertHighPercent = 80;
            AlertLowPercent = 20;
        }

        public void Normalize()
        {
            if (WidgetOpacity < 0.25 || WidgetOpacity > 1.0)
            {
                WidgetOpacity = 0.95;
            }
            if (AlertHighPercent < 50 || AlertHighPercent > 100)
            {
                AlertHighPercent = 80;
            }
            if (AlertLowPercent < 5 || AlertLowPercent > 50)
            {
                AlertLowPercent = 20;
            }
            if (AlertLowPercent >= AlertHighPercent)
            {
                AlertLowPercent = 20;
                AlertHighPercent = 80;
            }
        }
    }
}
