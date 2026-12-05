using System;
using System.Threading;
using System.Windows.Forms;

namespace BatteryMeter
{
    static class Program
    {
        private const string MutexName = "Local\\BatteryMeter_SingleInstance_Mutex_246810";

        [STAThread]
        static void Main(string[] args)
        {
            try
            {
                bool resetPos = false;
                if (args != null)
                {
                    foreach (string arg in args)
                    {
                        if (string.Equals(arg, "--reset", StringComparison.OrdinalIgnoreCase))
                        {
                            resetPos = true;
                        }
                    }
                }

                NativeMethods.EnableHighDpi();

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                bool createdNew = false;
                Mutex mutex = null;
                try
                {
                    mutex = new Mutex(true, MutexName, out createdNew);
                }
                catch
                {
                    createdNew = true;
                }

                if (!createdNew && mutex != null)
                {
                    return;
                }

                AppSettings settings = DataManager.LoadSettings();
                if (resetPos)
                {
                    settings.WidgetX = -1;
                    settings.WidgetY = -1;
                    settings.IsWidgetVisible = true;
                    DataManager.SaveSettings(settings);
                }

                if (settings.StartWithWindows)
                {
                    StartupHelper.EnsureStartupSynced(Application.ExecutablePath);
                }

                BatteryMonitor monitor = new BatteryMonitor(settings);
                BatteryWidgetForm widget = new BatteryWidgetForm(monitor, settings);

                monitor.Start();

                if (settings.IsWidgetVisible)
                {
                    widget.Show();
                }

                Application.Run();

                monitor.Stop();

                if (mutex != null)
                {
                    try { mutex.ReleaseMutex(); } catch { }
                    mutex.Dispose();
                }
            }
            catch { }
        }
    }
}
