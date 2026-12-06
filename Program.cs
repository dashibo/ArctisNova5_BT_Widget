namespace SteelSeriesIndicator;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        // Hilfsfunktion für den Build: App-Icon erzeugen
        if (args.Length == 2 && args[0] == "--export-icon")
        {
            Renderer.SaveIco(args[1], 16, 20, 24, 32, 40, 48, 64, 256);
            return;
        }

        using var mutex = new Mutex(true, "SteelSeriesIndicator.SingleInstance", out bool first);
        if (!first) return;

        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        var app = new AppController();
        if (args.Contains("--test-popup")) app.ShowAlarm(app.Settings, test: true);
        Application.Run(app);
    }
}
