using System;
using System.Threading;
using System.Windows.Forms;

namespace ScreenSwap
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            bool firstInstance;
            using (new Mutex(true, @"Local\ScreenSwap.SingleInstance", out firstInstance))
            {
                if (!firstInstance) return; // already running in the tray
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new TrayApp());
            }
        }
    }
}
