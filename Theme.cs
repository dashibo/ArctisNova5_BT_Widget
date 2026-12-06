using Microsoft.Win32;

namespace SteelSeriesIndicator;

/// <summary>Colors: taskbar/app theme and battery color schemes.</summary>
internal static class Theme
{
    const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    static bool ReadDark(string value)
    {
        try { using var k = Registry.CurrentUser.OpenSubKey(PersonalizeKey); return k?.GetValue(value) is int i ? i == 0 : true; }
        catch { return true; }
    }

    public static bool DarkTaskbar => ReadDark("SystemUsesLightTheme");
    public static bool DarkApps => ReadDark("AppsUseLightTheme");

    static Color C(int rgb) => Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);

    // Palette (Tailwind-inspired), one variant each for dark and light backgrounds
    public static Color Green(bool dark) => dark ? C(0x4ADE80) : C(0x16A34A);
    public static Color Yellow(bool dark) => dark ? C(0xFACC15) : C(0xCA8A04);
    public static Color Orange(bool dark) => dark ? C(0xFB923C) : C(0xEA580C);
    public static Color Red(bool dark) => dark ? C(0xF87171) : C(0xDC2626);
    public static Color Cyan(bool dark) => dark ? C(0x38BDF8) : C(0x0284C7);
    public static Color Text(bool dark) => dark ? C(0xF3F3F3) : C(0x1A1A1A);
    public static Color SubText(bool dark) => dark ? Color.FromArgb(185, 255, 255, 255) : Color.FromArgb(175, 0, 0, 0);
    public static Color TaskbarBack(bool dark) => dark ? C(0x1C1C1C) : C(0xEEEEEE);

    public static Color Level(int pct, bool charging, Settings s, bool dark)
    {
        if (charging) return Cyan(dark);
        switch (s.Scheme)
        {
            case ColorScheme.Gradient:
                double t = Math.Clamp((pct - 5) / 85.0, 0, 1);          // ≤5 % red … ≥90 % green
                return Hsl(t * 135, dark ? 0.82 : 0.78, dark ? 0.62 : 0.40);
            default: // TrafficLight; Subtle = TrafficLight, but neutral instead of green
                if (pct < s.RedBelow) return Red(dark);
                if (s.OrangeAt > 0 && pct <= s.OrangeAt) return Orange(dark);
                if (pct <= s.YellowAt) return Yellow(dark);
                return s.Scheme == ColorScheme.Subtle ? Text(dark) : Green(dark);
        }
    }

    /// <summary>Below the warning thresholds (yellow/orange/red) – green or neutral means "ok".</summary>
    public static bool Warning(int pct, Settings s) => pct < s.RedBelow || pct <= s.YellowAt || (s.OrangeAt > 0 && pct <= s.OrangeAt);

    public static bool Critical(HeadsetStatus st, Settings s) => st.HasBattery && !st.Charging && st.Battery < s.RedBelow;

    static Color Hsl(double h, double s, double l)
    {
        double c = (1 - Math.Abs(2 * l - 1)) * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), m = l - c / 2;
        (double r, double g, double b) = h switch
        {
            < 60 => (c, x, 0d), < 120 => (x, c, 0d), < 180 => (0d, c, x),
            < 240 => (0d, x, c), < 300 => (x, 0d, c), _ => (c, 0d, x)
        };
        return Color.FromArgb((int)((r + m) * 255), (int)((g + m) * 255), (int)((b + m) * 255));
    }
}
