using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;

namespace SteelSeriesIndicator;

internal enum ColorScheme { Ampel, Verlauf, Dezent }
internal enum WidgetSide { Rechts, Links }

internal sealed class Settings
{
    // Anzeige
    public bool ShowWidget { get; set; } = true;
    public WidgetSide Side { get; set; } = WidgetSide.Rechts;
    public int Offset { get; set; } = 0;
    public bool ShowTray { get; set; } = true;
    public ColorScheme Scheme { get; set; } = ColorScheme.Ampel;
    // Schwellen „fällt auf …“: Gelb bei ≤ YellowAt, optional Orange bei ≤ OrangeAt (0 = aus), Rot unter RedBelow
    public int YellowAt { get; set; } = 20;
    public int OrangeAt { get; set; } = 0;
    public int RedBelow { get; set; } = 10;
    public bool PulseCritical { get; set; } = true;

    // Ladewarnung
    public bool AlarmEnabled { get; set; } = true;
    public int AlarmAt { get; set; } = 20;
    public bool AlarmSound { get; set; } = true;
    public int RepeatMinutes { get; set; } = 15;

    // Allgemein
    public int PollSeconds { get; set; } = 30;
    public UiLanguage Language { get; set; } = UiLanguage.Auto;

    public Settings Clone() => (Settings)MemberwiseClone();

    static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SteelSeriesIndicator");
    static readonly string FilePath = Path.Combine(Dir, "settings.json");
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    public static Settings Load()
    {
        try { if (File.Exists(FilePath)) return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath), Json) ?? new(); }
        catch { }
        return new();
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
