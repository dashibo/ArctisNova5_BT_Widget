using System.Diagnostics;
using System.Security;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32;

namespace SteelSeriesIndicator;

/// <summary>
/// "Start with Windows" as a per-user Task Scheduler task (at sign-in, no admin rights needed).
/// The HKCU Run key used before 1.3.0 is not started reliably on every system, so an existing
/// Run entry is migrated to the task.
/// </summary>
internal static class Autostart
{
    const string TaskName = "SteelSeriesIndicator";
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string RunName = "SteelSeriesIndicator";

    public static bool Enabled
    {
        get => TaskExists() || RunValue() != null;
        set
        {
            if (value) CreateTask();
            else if (TaskExists()) Schtasks($"/Delete /TN \"{TaskName}\" /F");
            RemoveRunValue();
        }
    }

    /// Called at startup: an old Run entry for this EXE becomes the task.
    public static void MigrateRunKey()
    {
        try
        {
            if (RunValue() is not string v) return;
            if (!v.Contains(Environment.ProcessPath!, StringComparison.OrdinalIgnoreCase)) return;
            CreateTask();
            RemoveRunValue();
        }
        catch { /* keep the Run entry if the task cannot be created */ }
    }

    static void CreateTask()
    {
        string user = WindowsIdentity.GetCurrent().Name;
        string exe = Environment.ProcessPath!;
        string xml = $"""
            <?xml version="1.0" encoding="UTF-16"?>
            <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
              <RegistrationInfo>
                <Description>Starts SteelSeries Indicator (Arctis Nova 5 taskbar widget) when you sign in.</Description>
              </RegistrationInfo>
              <Triggers>
                <LogonTrigger>
                  <Enabled>true</Enabled>
                  <UserId>{SecurityElement.Escape(user)}</UserId>
                  <Delay>PT5S</Delay>
                </LogonTrigger>
              </Triggers>
              <Principals>
                <Principal id="Author">
                  <UserId>{SecurityElement.Escape(user)}</UserId>
                  <LogonType>InteractiveToken</LogonType>
                  <RunLevel>LeastPrivilege</RunLevel>
                </Principal>
              </Principals>
              <Settings>
                <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
                <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                <AllowHardTerminate>true</AllowHardTerminate>
                <StartWhenAvailable>false</StartWhenAvailable>
                <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>
                <IdleSettings>
                  <StopOnIdleEnd>false</StopOnIdleEnd>
                  <RestartOnIdle>false</RestartOnIdle>
                </IdleSettings>
                <AllowStartOnDemand>true</AllowStartOnDemand>
                <Enabled>true</Enabled>
                <Hidden>false</Hidden>
                <RunOnlyIfIdle>false</RunOnlyIfIdle>
                <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
                <Priority>5</Priority>
              </Settings>
              <Actions Context="Author">
                <Exec>
                  <Command>"{SecurityElement.Escape(exe)}"</Command>
                </Exec>
              </Actions>
            </Task>
            """;
        string file = Path.Combine(Path.GetTempPath(), $"SteelSeriesIndicator-autostart-{Environment.ProcessId}.xml");
        try
        {
            File.WriteAllText(file, xml, Encoding.Unicode);   // schtasks expects UTF-16
            if (Schtasks($"/Create /TN \"{TaskName}\" /XML \"{file}\" /F") != 0)
                throw new InvalidOperationException(L.T("Autostart-Aufgabe konnte nicht angelegt werden.", "Could not create the autostart task."));
        }
        finally { try { File.Delete(file); } catch { } }
    }

    static bool TaskExists() => Schtasks($"/Query /TN \"{TaskName}\"") == 0;

    static int Schtasks(string args)
    {
        var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"), args)
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true,
        };
        using var p = Process.Start(psi)!;
        p.StandardOutput.ReadToEnd(); p.StandardError.ReadToEnd();
        if (!p.WaitForExit(15_000)) { try { p.Kill(); } catch { } return -1; }
        return p.ExitCode;
    }

    static string RunValue()
    {
        using var k = Registry.CurrentUser.OpenSubKey(RunKey);
        return k?.GetValue(RunName) as string;
    }

    static void RemoveRunValue()
    {
        using var k = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
        k?.DeleteValue(RunName, false);
    }
}
