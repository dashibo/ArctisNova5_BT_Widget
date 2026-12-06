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
        app.ListenForSignals(showSettings, exitSignal);
        if (args.Contains("--test-popup")) app.ShowAlarm(app.Settings, test: true);
        Application.Run(app);
    }
}
