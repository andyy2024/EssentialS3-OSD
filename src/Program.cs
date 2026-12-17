using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace EssentialS3Osd
{
    static class Program
    {
        /// <summary>Signaled by a second copy of the app to make the running one open its panel.</summary>
        public const string ShowPanelEvent = @"Local\EssentialS3-OSD.ShowPanel";

        [DllImport("user32.dll")]
        static extern bool AllowSetForegroundWindow(int processId);

        // --panel      open the controls right away (the Start menu shortcut uses it)
        // --startup    started by Windows
        // --installed  started by the installer
        [STAThread]
        static void Main(string[] args)
        {
            Predicate<string> has = name => Array.Exists(args, a => a.Equals(name, StringComparison.OrdinalIgnoreCase));
            bool startup = has(Startup.Argument), installed = has("--installed");
            Startup.CleanUp();

            bool firstInstance;
            using (new Mutex(true, @"Local\EssentialS3-OSD.SingleInstance", out firstInstance))
            {
                if (!firstInstance)
                {
                    if (!startup && !installed) ShowRunningPanel();
                    return;
                }
                var settings = Settings.Load();
                if (startup && Startup.ForAllUsers && !settings.StartWithWindows) return; // turned off in this profile
                if (installed) settings.UseInstallerChoices();
                Lang.Use(settings.Language);

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new TrayApp(settings, has("--panel")));
            }
        }

        static void ShowRunningPanel()
        {
            EventWaitHandle show;
            if (!EventWaitHandle.TryOpenExisting(ShowPanelEvent, out show)) return;
            AllowSetForegroundWindow(-1); // any process: lets the running copy bring its panel to the front
            using (show) show.Set();
        }
    }
}
