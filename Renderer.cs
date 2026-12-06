using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace SteelSeriesIndicator;

/// <summary>Zeichnet Widget, Tray-Symbol und Akku-Grafik (GDI+, per-Pixel-Alpha).</summary>
internal static class Renderer
{
    static readonly HashSet<string> Installed =
        new(new InstalledFontCollection().Families.Select(f => f.Name), StringComparer.OrdinalIgnoreCase);

    static string Pick(params string[] names) => names.FirstOrDefault(Installed.Contains) ?? "Segoe UI";

    static readonly string NumFamily = Pick("Segoe UI Semibold", "Segoe UI");
    static readonly string TextFamily = Pick("Segoe UI Variable Text", "Segoe UI");
    static readonly string IconFamily = Pick("Segoe Fluent Icons", "Segoe MDL2 Assets");

    public static Font NumFont(float px) => new(NumFamily, px, NumFamily == "Segoe UI" ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
    public static Font TextFont(float px, FontStyle st = FontStyle.Regular) => new(TextFamily, px, st, GraphicsUnit.Pixel);
    public static Font IconFont(float px) => new(IconFamily, px, FontStyle.Regular, GraphicsUnit.Pixel);

    static readonly StringFormat Typo = CreateTypo();
    static StringFormat CreateTypo()
    {
        var f = (StringFormat)StringFormat.GenericTypographic.Clone();
        f.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap;
        return f;
    }

    public const string GlyphBluetooth = "";
    public const string GlyphHeadphone = "";

    public static string Pct(int v) => L.De ? $"{v} %" : $"{v}%";
    public static string PercentText(HeadsetStatus st) => st.HasBattery ? Pct(st.Battery) : "––";

    public static string LinkText(HeadsetStatus st)
    {
        string ghz = L.T("2,4 GHz", "2.4 GHz");
        if (st.Wireless && st.Bluetooth) return ghz + " + BT";
        if (st.Wireless) return ghz;
        if (st.Bluetooth) return "Bluetooth";
        return st.DongleFound ? L.T("Getrennt", "Disconnected") : L.T("Kein Dongle", "No dongle");
    }

    // ------------------------------------------------------------------ Widget

    /// <summary>Rendert das Taskleisten-Widget. k = DPI-Skalierung, height = Taskleistenhöhe in px.</summary>
    public static Bitmap Widget(HeadsetStatus st, Settings s, float k, int height, bool dark, bool hover, bool dim)
    {
        var fg = Theme.Text(dark);
        var sub = Theme.SubText(dark);
        var lvl = st.HasBattery ? Theme.Level(st.Battery, st.Charging, s, dark) : Color.FromArgb(dark ? 120 : 140, fg);
        string pct = PercentText(st), link = LinkText(st);

        using var fNum = NumFont(15f * k);
        using var fLbl = TextFont(11.5f * k);
        using var fIco = IconFont(10f * k);

        float pad = 9 * k, battW = 24 * k, gap = 6 * k, iconW = (st.Wireless && st.Bluetooth ? 22 : 11) * k;
        SizeF numSz, lblSz;
        using (var mb = new Bitmap(1, 1))
        using (var mg = Graphics.FromImage(mb))
        {
            mg.TextRenderingHint = TextRenderingHint.AntiAlias;
            numSz = mg.MeasureString(pct, fNum, PointF.Empty, Typo);
            lblSz = mg.MeasureString(link, fLbl, PointF.Empty, Typo);
        }
        float content = Math.Max(battW + gap + numSz.Width, iconW + 4 * k + lblSz.Width);
        int w = Math.Max((int)Math.Ceiling(pad * 2 + content), (int)(78 * k));

        var bmp = new Bitmap(w, height, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.AntiAlias;

        // fast unsichtbarer Hintergrund, damit die ganze Fläche klickbar ist
        using (var hit = new SolidBrush(Color.FromArgb(1, 0, 0, 0))) g.FillRectangle(hit, 0, 0, w, height);
        if (hover)
        {
            using var hb = new SolidBrush(dark ? Color.FromArgb(24, 255, 255, 255) : Color.FromArgb(20, 0, 0, 0));
            FillRounded(g, hb, new RectangleF(2 * k, 4 * k, w - 4 * k, height - 8 * k), 5 * k);
        }

        float blockH = 31 * k, top = (height - blockH) / 2f;
        float y1 = top + 8.5f * k;           // Mitte Zeile 1
        float y2 = top + blockH - 6.5f * k;  // Mitte Zeile 2

        // Zeile 1: Akku + Prozent
        var body = new RectangleF(pad, y1 - 5.5f * k, 21 * k, 11 * k);
        DrawBattery(g, body, k, st.HasBattery ? st.Battery : -1, lvl, Color.FromArgb(st.HasBattery ? 210 : 110, fg), st.Charging, dark);

        var numColor = dim ? Color.FromArgb(95, lvl) : lvl;
        using (var nb = new SolidBrush(numColor))
            g.DrawString(pct, fNum, nb, pad + battW + gap, y1 - numSz.Height / 2f - 0.5f * k, Typo);

        // Zeile 2: Verbindung
        float ix = pad;
        using var subBrush = new SolidBrush(sub);
        if (st.Wireless) { DrawRadio(g, new PointF(ix + 5 * k, y2 + 2.5f * k), k, sub); ix += 11 * k; }
        if (st.Bluetooth)
        {
            var gs = g.MeasureString(GlyphBluetooth, fIco, PointF.Empty, Typo);
            g.DrawString(GlyphBluetooth, fIco, subBrush, ix + 5 * k - gs.Width / 2, y2 - gs.Height / 2, Typo);
            ix += 11 * k;
        }
        if (!st.Wireless && !st.Bluetooth) DrawUnlinked(g, new PointF(ix + 5 * k, y2), k, sub);
        g.DrawString(link, fLbl, subBrush, pad + iconW + 4 * k, y2 - lblSz.Height / 2f, Typo);

        return bmp;
    }

    /// <summary>Akku-Symbol: Gehäuse + Pol, Füllstand in Levelfarbe, optional Blitz.</summary>
    public static void DrawBattery(Graphics g, RectangleF body, float k, int pct, Color fill, Color outline, bool charging, bool dark)
    {
        float stroke = 1.25f * k * Math.Max(1f, body.Height / (11 * k) * 0.8f);
        using (var pen = new Pen(outline, stroke))
            DrawRounded(g, pen, body, body.Height * 0.24f);
        var tip = new RectangleF(body.Right + stroke * 0.6f, body.Y + body.Height * 0.3f, body.Height * 0.18f, body.Height * 0.4f);
        using (var tb = new SolidBrush(outline)) FillRounded(g, tb, tip, tip.Width * 0.5f);

        if (pct >= 0)
        {
            float inset = stroke + body.Height * 0.09f;
            var inner = RectangleF.Inflate(body, -inset, -inset);
            float fw = Math.Max(pct > 0 ? inner.Height * 0.35f : 0, inner.Width * pct / 100f);
            if (fw > 0)
                using (var fb = new SolidBrush(fill)) FillRounded(g, fb, new RectangleF(inner.X, inner.Y, fw, inner.Height), inner.Height * 0.2f);
        }

        if (charging)
        {
            float cx = body.X + body.Width / 2, cy = body.Y + body.Height / 2, u = body.Height / 11f;
            PointF P(float x, float y) => new(cx + x * u, cy + y * u);
            var bolt = new[] { P(1.2f, -5.2f), P(-3.4f, 0.9f), P(-0.3f, 0.9f), P(-1.2f, 5.2f), P(3.4f, -0.9f), P(0.3f, -0.9f) };
            using var path = new GraphicsPath();
            path.AddPolygon(bolt);
            using (var op = new Pen(dark ? Color.FromArgb(200, 20, 20, 20) : Color.FromArgb(160, 255, 255, 255), 1.6f * u) { LineJoin = LineJoin.Round })
                g.DrawPath(op, path);
            using var bb = new SolidBrush(dark ? Color.White : Color.FromArgb(30, 30, 30));
            g.FillPath(bb, path);
        }
    }

    /// <summary>Funk-Symbol (2,4 GHz): Punkt mit zwei Wellen.</summary>
    static void DrawRadio(Graphics g, PointF c, float k, Color col)
    {
        using var b = new SolidBrush(col);
        using var p = new Pen(col, 1.25f * k) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.FillEllipse(b, c.X - 1.4f * k, c.Y - 1.4f * k, 2.8f * k, 2.8f * k);
        foreach (var r in new[] { 3.8f * k, 6.4f * k })
            g.DrawArc(p, c.X - r, c.Y - r, 2 * r, 2 * r, 225, 90);
    }

    static void DrawUnlinked(Graphics g, PointF c, float k, Color col)
    {
        using var p = new Pen(col, 1.25f * k) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        float r = 3.2f * k;
        g.DrawEllipse(p, c.X - r, c.Y - r, 2 * r, 2 * r);
        g.DrawLine(p, c.X - r * 0.7f, c.Y + r * 0.7f, c.X + r * 0.7f, c.Y - r * 0.7f);
    }

    // ------------------------------------------------------------------ Tray

    public static Icon TrayIcon(HeadsetStatus st, Settings s, int size, bool dark)
    {
        using var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            if (st.HasBattery)
            {
                var col = Theme.Level(st.Battery, st.Charging, s, dark);
                string t = st.Battery.ToString();
                float px = size * (t.Length >= 3 ? 0.62f : 0.86f);
                SizeF sz;
                Font f;
                while (true)
                {
                    f = NumFont(px);
                    sz = g.MeasureString(t, f, PointF.Empty, Typo);
                    if (sz.Width <= size + 1 || px < 6) break;
                    f.Dispose(); px -= 0.5f;
                }
                using (f)
                using (var b = new SolidBrush(col))
                    g.DrawString(t, f, b, (size - sz.Width) / 2f, (size - sz.Height) / 2f - size * 0.06f, Typo);
                // Füllbalken unten
                float bh = Math.Max(2, size / 9f);
                using (var bg = new SolidBrush(Color.FromArgb(70, col))) g.FillRectangle(bg, 1, size - bh, size - 2, bh);
                using (var fb = new SolidBrush(col)) g.FillRectangle(fb, 1, size - bh, (size - 2) * st.Battery / 100f, bh);
            }
            else
            {
                using var f = IconFont(size * 0.8f);
                using var b = new SolidBrush(Color.FromArgb(150, Theme.Text(dark)));
                var sz = g.MeasureString(GlyphHeadphone, f, PointF.Empty, Typo);
                g.DrawString(GlyphHeadphone, f, b, (size - sz.Width) / 2f, (size - sz.Height) / 2f, Typo);
            }
        }
        var h = bmp.GetHicon();
        var icon = (Icon)Icon.FromHandle(h).Clone();
        Native.DestroyIcon(h);
        return icon;
    }

    // ------------------------------------------------------------------ App-Icon (für die EXE)

    public static Bitmap AppIcon(int size)
    {
        var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAlias;
        float k = size / 32f;
        var r = new RectangleF(1 * k, 1 * k, 30 * k, 30 * k);
        using (var lg = new LinearGradientBrush(r, Color.FromArgb(0x2A, 0x2D, 0x34), Color.FromArgb(0x14, 0x16, 0x1A), 90f))
            FillRounded(g, lg, r, 7 * k);
        using (var f = IconFont(17 * k))
        using (var b = new SolidBrush(Color.FromArgb(0xF3, 0xF3, 0xF3)))
        {
            var sz = g.MeasureString(GlyphHeadphone, f, PointF.Empty, Typo);
            g.DrawString(GlyphHeadphone, f, b, (size - sz.Width) / 2f, 4 * k, Typo);
        }
        DrawBattery(g, new RectangleF(8.5f * k, 22 * k, 14 * k, 6.5f * k), k * 0.6f, 75, Theme.Green(true), Color.FromArgb(230, 255, 255, 255), false, true);
        return bmp;
    }

    public static void SaveIco(string path, params int[] sizes)
    {
        var pngs = sizes.Select(sz => { using var b = AppIcon(sz); using var ms = new MemoryStream(); b.Save(ms, ImageFormat.Png); return ms.ToArray(); }).ToArray();
        using var w = new BinaryWriter(File.Create(path));
        w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
        int offset = 6 + 16 * sizes.Length;
        for (int i = 0; i < sizes.Length; i++)
        {
            w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i])); w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
            w.Write((byte)0); w.Write((byte)0); w.Write((short)1); w.Write((short)32);
            w.Write(pngs[i].Length); w.Write(offset); offset += pngs[i].Length;
        }
        foreach (var p in pngs) w.Write(p);
    }

    // ------------------------------------------------------------------ Ko-fi-Logo

    /// <summary>Ko-fi-Tasse: weiße Tasse mit Henkel und rotem Herz, in das Rechteck r eingepasst.</summary>
    public static void DrawKofiCup(Graphics g, RectangleF r)
    {
        float h = r.Height, w = h * 0.95f;                 // Tassenkörper
        float x = r.X, y = r.Y + h * 0.08f, bh = h * 0.84f;
        using var white = new SolidBrush(Color.White);
        using (var hp = new Pen(Color.White, h * 0.15f))   // Henkel
            g.DrawEllipse(hp, x + w * 0.78f, y + bh * 0.16f, h * 0.42f, bh * 0.46f);
        using (var body = new GraphicsPath())
        {
            float rad = bh * 0.42f;
            body.AddLine(x, y, x + w, y);
            body.AddLine(x + w, y, x + w, y + bh - rad);
            body.AddArc(x + w - 2 * rad, y + bh - 2 * rad, 2 * rad, 2 * rad, 0, 90);
            body.AddArc(x, y + bh - 2 * rad, 2 * rad, 2 * rad, 90, 90);
            body.CloseFigure();
            g.FillPath(white, body);
        }
        float cx = x + w * 0.5f, cy = y + bh * 0.47f, s = bh * 0.62f;  // Herz
        using var heart = new GraphicsPath();
        heart.AddBezier(cx, cy + s * 0.38f, cx - s * 0.62f, cy - s * 0.02f, cx - s * 0.38f, cy - s * 0.58f, cx, cy - s * 0.24f);
        heart.AddBezier(cx, cy - s * 0.24f, cx + s * 0.38f, cy - s * 0.58f, cx + s * 0.62f, cy - s * 0.02f, cx, cy + s * 0.38f);
        heart.CloseFigure();
        using var red = new SolidBrush(Color.FromArgb(0xFF, 0x5E, 0x5B));
        g.FillPath(red, heart);
    }

    // ------------------------------------------------------------------ Helfer

    public static GraphicsPath Rounded(RectangleF r, float rad)
    {
        var p = new GraphicsPath();
        float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
        if (d <= 0) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    public static void FillRounded(Graphics g, Brush b, RectangleF r, float rad) { using var p = Rounded(r, rad); g.FillPath(b, p); }
    public static void DrawRounded(Graphics g, Pen pen, RectangleF r, float rad) { using var p = Rounded(r, rad); g.DrawPath(pen, p); }
}
