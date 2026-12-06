using System.Drawing.Imaging;
using static SteelSeriesIndicator.Native;

namespace SteelSeriesIndicator;

/// <summary>
/// Transparentes Fenster, das als Child direkt in die Windows-Taskleiste (Shell_TrayWnd) eingebettet wird
/// – links neben dem Infobereich. Klappt das Einbetten nicht, wird es als TopMost-Overlay über der Taskleiste angezeigt.
/// </summary>
internal sealed class TaskbarWidget : NativeWindow, IDisposable
{
    const int WM_MOUSEMOVE = 0x200, WM_LBUTTONUP = 0x202, WM_RBUTTONUP = 0x205, WM_MOUSELEAVE = 0x2A3, WM_MOUSEACTIVATE = 0x21, MA_NOACTIVATE = 3;

    public event Action LeftClick;
    public event Action RightClick;

    IntPtr taskbar;
    bool embedded, hover;
    int width = 1, height = 1;
    Func<(HeadsetStatus st, Settings s, bool dim)> source;

    public TaskbarWidget(Func<(HeadsetStatus, Settings, bool)> source) => this.source = source;

    public bool IsEmbedded => embedded;

    /// <summary>Stellt sicher, dass das Widget existiert, in der aktuellen Taskleiste hängt und richtig sitzt.</summary>
    public void Ensure()
    {
        var tb = FindWindow("Shell_TrayWnd", null);
        if (tb == IntPtr.Zero) { Destroy(); return; }
        if (Handle == IntPtr.Zero || tb != taskbar || !IsWindow(Handle))
        {
            Destroy();
            Create(tb);
            Render();
        }
        Reposition();
    }

    void Create(IntPtr tb)
    {
        taskbar = tb;
        var cp = new CreateParams
        {
            Caption = "SteelSeriesIndicator",
            Parent = tb,
            Style = WS_CHILD | WS_VISIBLE | WS_CLIPSIBLINGS,
            ExStyle = WS_EX_LAYERED,
            Width = 1, Height = 1
        };
        try { CreateHandle(cp); embedded = Handle != IntPtr.Zero; }
        catch { embedded = false; }
        if (!embedded)
        {
            cp.Parent = IntPtr.Zero;
            cp.Style = WS_POPUP | WS_VISIBLE;
            cp.ExStyle = WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_TOPMOST | WS_EX_NOACTIVATE;
            CreateHandle(cp);
        }
    }

    float Scale => taskbar != IntPtr.Zero ? Math.Max(1f, GetDpiForWindow(taskbar) / 96f) : 1f;

    public void Render()
    {
        if (Handle == IntPtr.Zero) return;
        GetWindowRect(taskbar, out var tr);
        height = Math.Max(24, Math.Min(tr.Height, tr.Width));
        var (st, s, dim) = source();
        using var bmp = Renderer.Widget(st, s, Scale, height, Theme.DarkTaskbar, hover, dim);
        bool resized = bmp.Width != width;
        width = bmp.Width;
        Blit(bmp);
        if (resized) Reposition();
    }

    void Blit(Bitmap bmp)
    {
        IntPtr screen = GetDC(IntPtr.Zero), mem = CreateCompatibleDC(screen);
        IntPtr hbmp = bmp.GetHbitmap(Color.FromArgb(0)), old = SelectObject(mem, hbmp);
        try
        {
            var size = new SIZE(bmp.Width, bmp.Height);
            var src = new POINT(0, 0);
            var blend = new BLENDFUNCTION { BlendOp = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };
            UpdateLayeredWindow(Handle, screen, IntPtr.Zero, ref size, mem, ref src, 0, ref blend, ULW_ALPHA);
        }
        finally
        {
            SelectObject(mem, old); DeleteObject(hbmp); DeleteDC(mem); ReleaseDC(IntPtr.Zero, screen);
        }
    }

    void Reposition()
    {
        if (Handle == IntPtr.Zero || !GetWindowRect(taskbar, out var tr)) return;
        var s = source().s;
        float k = Scale;
        int x, y = 0;
        if (s.Side == WidgetSide.Rechts)
        {
            var tray = FindWindowEx(taskbar, IntPtr.Zero, "TrayNotifyWnd", null);
            int right = tray != IntPtr.Zero && GetWindowRect(tray, out var nr) && nr.Width > 0 ? nr.Left - tr.Left : tr.Width - (int)(220 * k);
            x = right - width - (int)(4 * k) - (int)(s.Offset * k);
        }
        else
        {
            x = (int)(4 * k) + (int)(s.Offset * k);
        }
        y = (tr.Height - height) / 2;
        if (!embedded) { x += tr.Left; y += tr.Top; }
        SetWindowPos(Handle, embedded ? IntPtr.Zero : new IntPtr(-1), x, y, 0, 0, SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
    }

    protected override void WndProc(ref Message m)
    {
        switch (m.Msg)
        {
            case WM_MOUSEACTIVATE:
                m.Result = new IntPtr(MA_NOACTIVATE);
                return;
            case WM_MOUSEMOVE:
                if (!hover)
                {
                    hover = true;
                    var tme = new TRACKMOUSEEVENT { cbSize = System.Runtime.InteropServices.Marshal.SizeOf<TRACKMOUSEEVENT>(), dwFlags = TME_LEAVE, hwndTrack = Handle };
                    TrackMouseEvent(ref tme);
                    Render();
                }
                break;
            case WM_MOUSELEAVE:
                hover = false;
                Render();
                break;
            case WM_LBUTTONUP:
                LeftClick?.Invoke();
                break;
            case WM_RBUTTONUP:
                RightClick?.Invoke();
                break;
        }
        base.WndProc(ref m);
    }

    void Destroy()
    {
        if (Handle != IntPtr.Zero) { try { DestroyHandle(); } catch { } }
        taskbar = IntPtr.Zero;
        hover = false;
    }

    public void Dispose() => Destroy();
}
