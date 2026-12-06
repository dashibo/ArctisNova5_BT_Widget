using System.Diagnostics;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using Microsoft.Win32;

namespace SteelSeriesIndicator;

/// <summary>Update check against GitHub Releases and self-update of the single-file EXE.</summary>
internal static class Updater
{
    static HttpClient http;
    static HttpClient Http
    {
        get
        {
            if (http != null) return http;
            var c = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            c.DefaultRequestHeaders.UserAgent.ParseAdd("SteelSeriesIndicator-Updater");   // fixed, nothing about the user
            c.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            return http = c;
        }
    }

    static string Meta(string key) => Assembly.GetExecutingAssembly()
        .GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == key)?.Value;

    public static string Repo { get; } = Meta("UpdateRepo") is { Length: > 0 } r && r.Contains('/') ? r.Trim() : null;

    /// The standalone build updates from the standalone asset, the small build from the small one.
    public static bool Standalone { get; } = string.Equals(Meta("SelfContained"), "true", StringComparison.OrdinalIgnoreCase);
    public static string AssetName => Standalone ? Releases.StandaloneExe : Releases.FrameworkExe;

    public static Version Current { get; } = Assembly.GetExecutingAssembly().GetName().Version ?? new(0, 0, 0);
    public static string CurrentText => $"{Current.Major}.{Current.Minor}.{Math.Max(0, Current.Build)}";

    /// A debug build is a folder of files; only the published single-file EXE can replace itself.
#pragma warning disable IL3000
    public static bool IsSingleFile => string.IsNullOrEmpty(typeof(Updater).Assembly.Location);
#pragma warning restore IL3000

    /// Latest release, or null if there is none yet (404) or it has no version.
    public static async Task<ReleaseInfo> LatestAsync()
    {
        if (Repo is null) throw new InvalidOperationException(L.T("Kein GitHub-Repository hinterlegt.", "No GitHub repository set."));
        using var res = await Http.GetAsync($"https://api.github.com/repos/{Repo}/releases/latest");
        if (res.StatusCode == System.Net.HttpStatusCode.NotFound) return null;
        res.EnsureSuccessStatusCode();
        return Releases.Parse(await res.Content.ReadAsStringAsync(), AssetName);
    }

    /// Download, verify against the checksum, swap the EXE. Returns the path of the EXE to start.
    public static async Task<string> DownloadAndReplaceAsync(ReleaseInfo rel, IProgress<int> progress = null, CancellationToken ct = default)
    {
        if (rel.ExeUrl is null) throw new InvalidOperationException(L.T($"Release {rel.Tag} enthält keine {AssetName}.", $"Release {rel.Tag} has no {AssetName}."));
        if (rel.ShaUrl is null) throw new InvalidOperationException(L.T($"Release {rel.Tag} hat keine Prüfsumme – kein Update.", $"Release {rel.Tag} has no checksum, so no update."));
        if (!IsSingleFile) throw new InvalidOperationException(L.T("Updates funktionieren nur mit der fertigen EXE.", "Updates only work with the published EXE."));

        var target = Environment.ProcessPath!;
        var expected = Releases.ParseChecksum(await Http.GetStringAsync(rel.ShaUrl, ct))
                       ?? throw new InvalidDataException(L.T("Prüfsummendatei unlesbar.", "Checksum file unreadable."));
        var temp = Path.Combine(Path.GetDirectoryName(target)!, $"SteelSeriesIndicator.{rel.Version}.download");
        try
        {
            using (var res = await Http.GetAsync(rel.ExeUrl, HttpCompletionOption.ResponseHeadersRead, ct))
            {
                res.EnsureSuccessStatusCode();
                long total = res.Content.Headers.ContentLength ?? rel.ExeSize, done = 0;
                await using var input = await res.Content.ReadAsStreamAsync(ct);
                await using var output = File.Create(temp);
                var buf = new byte[81920]; int n;
                while ((n = await input.ReadAsync(buf, ct)) > 0)
                {
                    await output.WriteAsync(buf.AsMemory(0, n), ct); done += n;
                    if (total > 0) progress?.Report((int)(done * 100 / total));
                }
            }
            string actual;
            await using (var f = File.OpenRead(temp))
                actual = Convert.ToHexString(await SHA256.HashDataAsync(f)).ToLowerInvariant();
            if (actual != expected)
                throw new InvalidDataException(L.T("Download passt nicht zur Prüfsumme – verworfen.", "Download does not match the checksum, discarded."));

            ct.ThrowIfCancellationRequested();
            var old = target + ".old";
            if (File.Exists(old)) File.Delete(old);
            File.Move(target, old);                       // the running EXE can be renamed, not overwritten
            try { File.Move(temp, target); } catch { File.Move(old, target); throw; }
            return target;
        }
        finally { try { if (File.Exists(temp)) File.Delete(temp); } catch { } }
    }

    /// Start the new EXE, which waits for this process to end.
    public static void Restart(string exe) =>
        Process.Start(new ProcessStartInfo(exe, $"--wait-pid {Environment.ProcessId}") { UseShellExecute = false });

    public static void OpenPage(string url)
    {
        if (!Releases.IsSafePage(url)) return;
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
    }

    /// Startup housekeeping: wait for the previous instance after an update, delete the old EXE.
    public static void Startup(string[] args)
    {
        int i = Array.IndexOf(args, "--wait-pid");
        if (i >= 0 && i + 1 < args.Length && int.TryParse(args[i + 1], out var pid))
        {
            try { using var p = Process.GetProcessById(pid); p.WaitForExit(30_000); }
            catch (ArgumentException) { /* already gone */ }
        }
        try { var old = Environment.ProcessPath + ".old"; if (File.Exists(old)) File.Delete(old); }
        catch { /* still in use: next start */ }
        SyncInstalledVersion();
    }

    // ---- Installed via setup: keep "Apps" in Windows settings at the current version ----
    public const string AppId = "{8F3C2A71-5B9E-4D6A-9C1E-7A2B4D6E8F10}";
    const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + AppId + "_is1";

    static void SyncInstalledVersion()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(UninstallKey, writable: true);
            if (k?.GetValue("InstallLocation") is not string loc) return;
            var dir = Path.GetDirectoryName(Environment.ProcessPath)!;
            if (!string.Equals(Path.GetFullPath(loc).TrimEnd('\\'), dir.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return;
            if (k.GetValue("DisplayVersion") as string != CurrentText) k.SetValue("DisplayVersion", CurrentText);
        }
        catch { }
    }
}
