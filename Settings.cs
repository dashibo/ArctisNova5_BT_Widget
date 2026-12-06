using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;

namespace SteelSeriesIndicator;

internal enum ColorScheme { TrafficLight, Gradient, Subtle }
internal enum WidgetSide { Right, Left }

internal sealed class Settings
{
    // Display
    public bool ShowWidget { get; set; } = true;
    public WidgetSide Side { get; set; } = WidgetSide.Right;
    public int Offset { get; set; } = 0;
    public bool ShowTray { get; set; } = true;
    public ColorScheme Scheme { get; set; } = ColorScheme.TrafficLight;
    // "Drops to" thresholds: yellow at ≤ YellowAt, optional orange at ≤ OrangeAt (0 = off), red below RedBelow
    public int YellowAt { get; set; } = 20;
    public int OrangeAt { get; set; } = 0;
    public int RedBelow { get; set; } = 10;
    public bool PulseCritical { get; set; } = true;

    // Charge alert
    public bool AlarmEnabled { get; set; } = true;
    public int AlarmAt { get; set; } = 20;
    public bool AlarmSound { get; set; } = true;
    public int RepeatMinutes { get; set; } = 15;

    // General
    public int PollSeconds { get; set; } = 30;
    public UiLanguage Language { get; set; } = UiLanguage.Auto;

    // Updates (opt-in): ask GitHub at most every ~20 h
    public bool CheckUpdates { get; set; } = false;
    public DateTime? LastUpdateCheck { get; set; }

    public Settings Clone() => (Settings)MemberwiseClone();

    static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SteelSeriesIndicator");
    static readonly string FilePath = Path.Combine(Dir, "settings.json");
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    public static Settings Load()
    {
        try { if (File.Exists(FilePath)) return JsonSerializer.Deserialize<Settings>(Migrate(File.ReadAllText(FilePath)), Json) ?? new(); }
        catch { }
        return new();
    }

    // Enum values were German in 1.0.0 – map them to the current names.
    static string Migrate(string json)
    {
        foreach (var (o, n) in new[] { ("Ampel", "TrafficLight"), ("Verlauf", "Gradient"), ("Dezent", "Subtle"),
                                       ("Rechts", "Right"), ("Links", "Left"), ("Deutsch", "German") })
            json = json.Replace($"\"{o}\"", $"\"{n}\"");
        return json;
    }

    public void Save()
    {
        try { Directory.CreateDirectory(Dir); File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Json)); }
        catch { }
    }

    // ---- Autostart (HKCU\...\Run) ----
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string RunName = "SteelSeriesIndicator";

    public static bool Autostart
    {
        get { using var k = Registry.CurrentUser.OpenSubKey(RunKey); return k?.GetValue(RunName) != null; }
        set
        {
            using var k = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) k.SetValue(RunName, $"\"{Environment.ProcessPath}\"");
            else k.DeleteValue(RunName, false);
        }
    }
}
