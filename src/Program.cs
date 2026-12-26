using System;
using System.Threading;
using System.Windows.Forms;

namespace QuickSnap
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            bool startHiddenInTray = false;
            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    if (string.Equals(args[i], "--tray", StringComparison.OrdinalIgnoreCase))
                    {
                        startHiddenInTray = true;
                        break;
                    }
                }
            }

            bool createdNew;
            using (Mutex singleInstance = new Mutex(true, "QuickSnap_SingleInstance_Mutex_V1", out createdNew))
            {
                if (!createdNew)
                {
                    if (!startHiddenInTray)
                    {
                        MessageBox.Show(
                            "QuickSnap 已经在运行中，请查看桌面悬浮条或右下角系统托盘图标。",
                            "QuickSnap",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Information);
                    }
                    return;
                }

                NativeMethods.EnablePerMonitorDpiAwareness();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                AppConfig config = AppConfig.Load();
                Application.Run(new FloatingToolbarForm(config, startHiddenInTray));
            }
        }
    }
}
