namespace SteelSeriesIndicator;

internal static class Program
{
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool AllowSetForegroundWindow(int processId);   // -1 = ASFW_ANY: let the running instance come to the front

    [STAThread]
    static void Main(string[] args)
    {
        // Build helper: generate the app icon
        if (args.Length == 2 && args[0] == "--export-icon")
        {
            Renderer.SaveIco(args[1], 16, 20, 24, 32, 40, 48, 64, 256);
            return;
        }

        // Used by the setup / uninstaller: "--autostart on|off" sets "Start with Windows" and exits
        int ai = Array.IndexOf(args, "--autostart");
        if (ai >= 0 && ai + 1 < args.Length)
        {
            try { Autostart.Enabled = args[ai + 1] == "on"; } catch { Environment.ExitCode = 1; }
            return;
        }

        Updater.Startup(args);   // after a self-update: wait for the old process, remove the old EXE

        using var mutex = new Mutex(true, "SteelSeriesIndicator.SingleInstance", out bool first);
        // Started again (e.g. from the Start menu) while running → the running instance opens its settings
        using var showSettings = new EventWaitHandle(false, EventResetMode.AutoReset, "SteelSeriesIndicator.ShowSettings");
        if (!first) { AllowSetForegroundWindow(-1); showSettings.Set(); return; }
        // The setup and uninstaller signal this to close the app cleanly before replacing / removing it
        using var exitSignal = new EventWaitHandle(false, EventResetMode.ManualReset, "SteelSeriesIndicator.Exit");
        exitSignal.Reset();

        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        var app = new AppController();
        ThreadPool.QueueUserWorkItem(_ => Autostart.MigrateRunKey());   // Run key (before 1.3.0) → logon task
        app.ListenForSignals(showSettings, exitSignal);
        if (args.Contains("--test-popup")) app.ShowAlarm(app.Settings, test: true);
        Application.Run(app);
    }
}
