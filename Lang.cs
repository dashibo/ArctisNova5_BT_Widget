using System.Diagnostics;
using System.Globalization;

namespace SteelSeriesIndicator;

internal enum UiLanguage { Auto, Deutsch, English }

/// <summary>Minimal-Lokalisierung: L.T("deutsch", "english").</summary>
internal static class L
{
    public static bool De { get; private set; } = true;

    public static void Init(UiLanguage lang) =>
        De = lang == UiLanguage.Deutsch ||
             (lang == UiLanguage.Auto && CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "de");

    public static string T(string de, string en) => De ? de : en;

    public const string KofiUrl = "https://ko-fi.com/devnull53891";

    public static void OpenKofi()
    {
        try { Process.Start(new ProcessStartInfo(KofiUrl) { UseShellExecute = true }); } catch { }
    }
}
