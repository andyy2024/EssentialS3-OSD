using System;
using System.Threading;
using System.Windows.Forms;

namespace EssentialS3Osd
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            bool firstInstance;
            using (new Mutex(true, @"Local\EssentialS3-OSD.SingleInstance", out firstInstance))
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
