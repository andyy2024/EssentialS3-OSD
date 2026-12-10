using System;
using System.Threading;
using System.Windows.Forms;

namespace ScreenSwap
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            bool firstInstance;
            using (new Mutex(true, @"Local\ScreenSwap.SingleInstance", out firstInstance))
            {
                if (!firstInstance) return; // already running in the tray
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                bool showPanel = Array.Exists(args, a => a.Equals("--panel", StringComparison.OrdinalIgnoreCase));
                Application.Run(new TrayApp(showPanel));
            }
        }
    }
}
