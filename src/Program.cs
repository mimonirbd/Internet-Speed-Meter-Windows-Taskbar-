using System;
using System.Threading;
using System.Windows.Forms;

namespace InternetSpeedMeter
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            bool createdNew;
            using (Mutex mutex = new Mutex(true, "Local\\InternetSpeedMeter_SingleInstance_Mutex", out createdNew))
            {
                if (!createdNew)
                {
                    MessageBox.Show(
                        "Internet Speed Meter is already running.\nCheck your taskbar or system tray.",
                        "Internet Speed Meter",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                    return;
                }

                try
                {
                    TaskbarHelper.SetProcessDPIAware();
                }
                catch
                {
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                AppSettings settings = AppSettings.Load();
                settings.SyncRunAtStartup(Application.ExecutablePath);
                using (SpeedOverlayForm overlay = new SpeedOverlayForm(settings))
                {
                    Application.Run(overlay);
                }
            }
        }
    }
}
