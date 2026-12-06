using System.Runtime.InteropServices;
using System.Text;
using static SteelSeriesIndicator.Native;

namespace SteelSeriesIndicator;

/// <summary>Snapshot of the headset state.</summary>
internal sealed class HeadsetStatus
{
    public bool DongleFound;     // USB base station (2.4 GHz) plugged in
    public bool Wireless;        // headset connected to the dongle via 2.4 GHz
    public bool Bluetooth;       // headset connected to this PC via Bluetooth
    public int Battery = -1;     // 0..100, -1 = unknown
    public bool Charging;
    public string Raw = "";      // raw bytes of the status response (diagnostics)
    public DateTime Time = DateTime.Now;

    public bool HasBattery => Battery >= 0;

    public static HeadsetStatus Sample(int pct, bool charging = false, bool bt = false) =>
        new() { DongleFound = true, Wireless = !bt, Bluetooth = bt, Battery = pct, Charging = charging };
}

/// <summary>
/// Reads the battery level through the USB base station (HID interface 3, usage page 0xFFC0).
/// Protocol (cf. HeadsetControl): request 0x00 0xB0, response: [1]=0xB0, [2]=0x02 → headset offline,
/// [4]=battery in %, [5]=0x01 → charging.  (Indices include the report ID at position 0.)
/// </summary>
internal static class HeadsetReader
{
    const string Vid = "vid_1038";
    static readonly string[] Pids = { "pid_2232", "pid_2253" };   // Arctis Nova 5 / Nova 5X

    public static HeadsetStatus Query()
    {
        var s = new HeadsetStatus();
        try
        {
            var path = FindStatusInterface(out int inLen, out int outLen);
            if (path != null)
            {
                s.DongleFound = true;
                var r = Request(path, inLen, outLen);
                if (r != null)
                {
                    s.Raw = BitConverter.ToString(r, 1, Math.Min(r.Length - 1, 12)).Replace('-', ' ');
                    if (r[2] != 0x02)
                    {
                        s.Wireless = true;
                        s.Battery = Math.Clamp((int)r[4], 0, 100);
                        s.Charging = r[5] == 0x01;
                    }
                }
            }
        }
        catch { /* Gerät abgezogen o.ä. – nächster Versuch beim nächsten Intervall */ }

        try
        {
            var (connected, battery) = BluetoothProbe.Query();
            if (connected)
            {
                s.Bluetooth = true;
                if (!s.HasBattery && battery >= 0) s.Battery = battery;
            }
        }
        catch { }
        return s;
    }

    static string FindStatusInterface(out int inLen, out int outLen)
    {
        inLen = outLen = 0;
        HidD_GetHidGuid(out var hidGuid);
        var set = SetupDiGetClassDevs(ref hidGuid, IntPtr.Zero, IntPtr.Zero, DIGCF_PRESENT | DIGCF_DEVICEINTERFACE);
        if (set == IntPtr.Zero || set == new IntPtr(-1)) return null;
        try
        {
            var data = new SP_DEVICE_INTERFACE_DATA { cbSize = Marshal.SizeOf<SP_DEVICE_INTERFACE_DATA>() };
            for (int i = 0; SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref hidGuid, i, ref data); i++)
            {
                SetupDiGetDeviceInterfaceDetail(set, ref data, IntPtr.Zero, 0, out int req, IntPtr.Zero);
                if (req <= 0) continue;
                var buf = Marshal.AllocHGlobal(req);
                string path;
                try
                {
                    Marshal.WriteInt32(buf, IntPtr.Size == 8 ? 8 : 6);
                    if (!SetupDiGetDeviceInterfaceDetail(set, ref data, buf, req, out _, IntPtr.Zero)) continue;
                    path = Marshal.PtrToStringUni(buf + 4);
                }
                finally { Marshal.FreeHGlobal(buf); }

                var p = path.ToLowerInvariant();
                if (!p.Contains(Vid) || !Pids.Any(p.Contains) || !p.Contains("mi_03")) continue;

                using var h = CreateFile(path, 0, 3, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
                if (h.IsInvalid || !HidD_GetPreparsedData(h, out var pp)) continue;
                try
                {
                    HidP_GetCaps(pp, out var caps);
                    if (caps.UsagePage != 0xFFC0) continue;
                    inLen = caps.InputReportByteLength;
                    outLen = caps.OutputReportByteLength;
                    return path;
                }
                finally { HidD_FreePreparsedData(pp); }
            }
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
        return null;
    }

    static byte[] Request(string path, int inLen, int outLen)
    {
        using var h = CreateFile(path, GENERIC_READ | GENERIC_WRITE, 3, IntPtr.Zero, OPEN_EXISTING, FILE_FLAG_OVERLAPPED, IntPtr.Zero);
        if (h.IsInvalid) return null;
        using var fs = new FileStream(h, FileAccess.ReadWrite, 0, true);
        using var cts = new CancellationTokenSource(2000);
        try
        {
            var o = new byte[Math.Max(outLen, 2)];
            o[1] = 0xB0;
            fs.WriteAsync(o, 0, o.Length, cts.Token).GetAwaiter().GetResult();
            var buf = new byte[Math.Max(inLen, 8)];
            // Other programs (e.g. SteelSeries GG) may trigger reports in parallel – wait for our response.
            for (int i = 0; i < 12; i++)
            {
                int n = fs.ReadAsync(buf, 0, buf.Length, cts.Token).GetAwaiter().GetResult();
                if (n >= 8 && buf[1] == 0xB0) return buf;
            }
        }
        catch (OperationCanceledException) { }
        catch (IOException) { }
        return null;
    }
}

/// <summary>
/// Best effort: is the headset paired and connected directly to this PC via Bluetooth?
/// Reads the Windows device properties (connection state and Bluetooth battery level).
/// </summary>
internal static class BluetoothProbe
{
    static DEVPROPKEY NameKey = new("b725f130-47ef-101a-a5f1-02608c9ebac0", 10);       // DEVPKEY_NAME
    static DEVPROPKEY ConnectedKey = new("83da6326-97a6-4088-9453-a1923f573b29", 15);  // DEVPKEY_Device_IsConnected
    static DEVPROPKEY BatteryKey = new("104ea319-6ee2-4701-bd47-8ddbf425bbe5", 2);     // Bluetooth battery level

    public static (bool connected, int battery) Query()
    {
        bool connected = false; int battery = -1;
        foreach (var enumerator in new[] { "BTHENUM", "BTHLE" })
        {
            var set = SetupDiGetClassDevs(IntPtr.Zero, enumerator, IntPtr.Zero, DIGCF_ALLCLASSES | DIGCF_PRESENT);
            if (set == IntPtr.Zero || set == new IntPtr(-1)) continue;
            try
            {
                var d = new SP_DEVINFO_DATA { cbSize = Marshal.SizeOf<SP_DEVINFO_DATA>() };
                var buf = new byte[512];
                for (int i = 0; SetupDiEnumDeviceInfo(set, i, ref d); i++)
                {
                    if (!SetupDiGetDevicePropertyW(set, ref d, ref NameKey, out _, buf, buf.Length, out int n, 0)) continue;
                    var name = Encoding.Unicode.GetString(buf, 0, Math.Max(0, n - 2));
                    if (name.IndexOf("Arctis", StringComparison.OrdinalIgnoreCase) < 0) continue;

                    if (SetupDiGetDevicePropertyW(set, ref d, ref ConnectedKey, out _, buf, buf.Length, out n, 0) && n >= 1 && buf[0] != 0)
                        connected = true;
                    if (SetupDiGetDevicePropertyW(set, ref d, ref BatteryKey, out _, buf, buf.Length, out n, 0) && n >= 1 && buf[0] <= 100)
                        battery = Math.Max(battery, buf[0]);
                }
            }
            finally { SetupDiDestroyDeviceInfoList(set); }
        }
        return (connected, connected ? battery : -1);
    }
}
