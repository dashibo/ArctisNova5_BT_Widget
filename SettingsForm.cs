using System.Drawing.Drawing2D;

namespace SteelSeriesIndicator;

internal sealed class SettingsForm : Form
{
    readonly AppController app;
    readonly bool dark = Theme.DarkApps;
    readonly Color back, fore, sub, inputBack, accent;

    CheckBox cbWidget, cbTray, cbPulse, cbAlarm, cbSound, cbAuto, cbUpdates;
    ComboBox cmbSide, cmbScheme, cmbLang;
    const int W = 560;   // content width
    NumericUpDown numOffset, numYellow, numOrange, numRed, numAlarm, numRepeat, numPoll;
    Label lblStatus, lblRaw, lblSchemeHint, lblUpdate;
    FlowLayoutPanel rowThresholds;
    PreviewPanel preview;

    public SettingsForm(AppController app)
    {
        this.app = app;
        back = dark ? Color.FromArgb(0x20, 0x20, 0x20) : Color.FromArgb(0xF3, 0xF3, 0xF3);
        fore = Theme.Text(dark);
        sub = dark ? Color.FromArgb(0xA8, 0xA8, 0xA8) : Color.FromArgb(0x60, 0x60, 0x60);
        inputBack = dark ? Color.FromArgb(0x2D, 0x2D, 0x2D) : Color.White;
        accent = dark ? Color.FromArgb(0x60, 0xCD, 0xFF) : Color.FromArgb(0x00, 0x5F, 0xB8);

        Text = L.T("SteelSeries Indicator – Einstellungen", "SteelSeries Indicator – Settings");
        Icon = app.AppIcon;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96f, 96f);
        Font = new Font("Segoe UI", 9.75f);
        BackColor = back;
        ForeColor = fore;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(20, 16, 20, 16);

        Build();
        LoadFrom(app.Settings);
        UpdateStatus(app.Status);
    }

    // ------------------------------------------------------------------ Layout

    void Build()
    {
        var root = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = Padding.Empty };
        Controls.Add(root);

        // Header: title + live status
        var title = new Label { Text = "Arctis Nova 5", AutoSize = true, Font = new Font("Segoe UI Semibold", 15f), Margin = new Padding(0, 0, 0, 0) };
        lblStatus = new Label { AutoSize = true, ForeColor = sub, Margin = new Padding(1, 0, 0, 10) };
        root.Controls.Add(title);
        root.Controls.Add(lblStatus);

        preview = new PreviewPanel(this) { Size = new Size(W, 74), Margin = new Padding(0, 0, 0, 4) };
        root.Controls.Add(preview);
        lblSchemeHint = new Label { AutoSize = true, ForeColor = sub, MaximumSize = new Size(W, 0), Margin = new Padding(1, 2, 0, 0) };
        root.Controls.Add(lblSchemeHint);

        // Display
        root.Controls.Add(Header(L.T("Anzeige", "Display")));
        cbWidget = Check(L.T("Widget in der Taskleiste anzeigen", "Show widget in the taskbar"));
        root.Controls.Add(cbWidget);
        cmbSide = Combo(220, L.T("Rechts (neben Infobereich)", "Right (next to system tray)"), L.T("Links", "Left"));
        numOffset = Num(-2000, 2000, 60);
        root.Controls.Add(Row(Lbl("Position:"), cmbSide, Lbl(L.T("Versatz:", "Offset:"), 14), numOffset, Lbl("px")));
        cbTray = Check(L.T("Prozentanzeige im Infobereich (Tray-Symbol)", "Show percentage in the system tray (tray icon)"));
        root.Controls.Add(cbTray);

        cmbScheme = Combo(240,
            L.T("Ampel – Grün · Gelb · Rot", "Traffic light – green · yellow · red"),
            L.T("Verlauf – stufenlos rot → grün", "Gradient – smooth red → green"),
            L.T("Dezent – Farbe nur bei Warnung", "Subtle – color only when low"));
        root.Controls.Add(Row(Lbl(L.T("Farbschema:", "Color scheme:")), cmbScheme));
        numYellow = Num(1, 100, 50); numOrange = Num(0, 100, 50); numRed = Num(1, 100, 50);
        rowThresholds = Row(Swatch(Theme.Yellow(dark)), Lbl(L.T("Gelb bei ≤", "Yellow at ≤")), numYellow, Lbl("%", 0),
                            Swatch(Theme.Orange(dark), 14), Lbl(L.T("Orange bei ≤", "Orange at ≤")), numOrange, Lbl(L.T("% (0 = aus)", "% (0 = off)"), 0),
                            Swatch(Theme.Red(dark), 14), Lbl(L.T("Rot unter", "Red below")), numRed, Lbl("%", 0));
        root.Controls.Add(rowThresholds);
        cbPulse = Check(L.T("Bei kritischem Akkustand (Rot) die Anzeige pulsieren lassen", "Pulse the display when the battery is critical (red)"));
        root.Controls.Add(cbPulse);

        // Charge alert
        root.Controls.Add(Header(L.T("Ladewarnung", "Charge alert")));
        cbAlarm = Check(L.T("Popup-Warnung anzeigen, wenn der Akku", "Show a popup warning when the battery reaches"));
        numAlarm = Num(1, 99, 50);
        root.Controls.Add(Row(cbAlarm, numAlarm, Lbl(L.T("% erreicht", "%"))));
        cbSound = Check(L.T("Warnton abspielen", "Play warning sound"));
        root.Controls.Add(cbSound);
        numRepeat = Num(0, 240, 50);
        root.Controls.Add(Row(Lbl(L.T("Erneut erinnern nach", "Remind again after")), numRepeat,
            Lbl(L.T("Minuten  (0 = nur einmal pro Ladezyklus)", "minutes  (0 = once per charge cycle)"))));
        var btnTest = Button(L.T("Popup testen", "Test popup"), 130, false);
        btnTest.Click += (_, _) => app.ShowAlarm(Read(), test: true);
        root.Controls.Add(Row(btnTest));

        // General
        root.Controls.Add(Header(L.T("Allgemein", "General")));
        numPoll = Num(5, 600, 60);
        root.Controls.Add(Row(Lbl(L.T("Akkustand abfragen alle", "Check battery every")), numPoll, Lbl(L.T("Sekunden", "seconds"))));
        cmbLang = Combo(160, L.T("Automatisch", "Automatic"), "Deutsch", "English");
        root.Controls.Add(Row(Lbl("Sprache / Language:"), cmbLang));
        cbAuto = Check(L.T("Mit Windows starten", "Start with Windows"));
        root.Controls.Add(cbAuto);
        cbUpdates = Check(L.T("Einmal täglich auf GitHub nach Updates suchen", "Check GitHub for updates once a day"));
        root.Controls.Add(cbUpdates);
        var btnCheck = Button(L.T("Jetzt prüfen", "Check now"), 130, false);
        lblUpdate = new Label { AutoSize = true, ForeColor = sub, Margin = new Padding(10, 12, 0, 0) };
        btnCheck.Click += async (_, _) => await CheckNow(btnCheck);
        root.Controls.Add(Row(btnCheck, lblUpdate));
        lblRaw = new Label { AutoSize = true, ForeColor = sub, Font = new Font("Cascadia Mono", 8.25f), Margin = new Padding(1, 8, 0, 0) };
        root.Controls.Add(lblRaw);

        // Footer: Ko-fi on the left, Save/Cancel on the right
        var kofi = new KofiButton { Size = new Size(L.De ? 222 : 190, 34), Margin = new Padding(0, 3, 0, 0) };
        var btnSave = Button(L.T("Speichern", "Save"), 110, true);
        var btnCancel = Button(L.T("Abbrechen", "Cancel"), 110, false);
        btnSave.Click += (_, _) => Save();
        btnCancel.Click += (_, _) => Close();
        var footer = new TableLayoutPanel { ColumnCount = 4, RowCount = 1, AutoSize = true, Width = W, MinimumSize = new Size(W, 0), Margin = new Padding(0, 18, 0, 0) };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footer.Controls.Add(kofi, 0, 0);
        footer.Controls.Add(btnCancel, 2, 0);
        footer.Controls.Add(btnSave, 3, 0);
        root.Controls.Add(footer);

        // live preview on every change
        foreach (var c in new Control[] { cmbScheme, numYellow, numOrange, numRed, cbPulse })
        {
            if (c is ComboBox cb) cb.SelectedIndexChanged += (_, _) => OnChanged();
            if (c is NumericUpDown n) n.ValueChanged += (_, _) => OnChanged();
            if (c is CheckBox ch) ch.CheckedChanged += (_, _) => OnChanged();
        }
        cbAlarm.CheckedChanged += (_, _) => { numAlarm.Enabled = cbSound.Enabled = numRepeat.Enabled = cbAlarm.Checked; };
        cbWidget.CheckedChanged += (_, _) => { cmbSide.Enabled = numOffset.Enabled = cbWidget.Checked; };
    }

    void OnChanged()
    {
        rowThresholds.Visible = cmbScheme.SelectedIndex != (int)ColorScheme.Gradient;
        lblSchemeHint.Text = cmbScheme.SelectedIndex switch
        {
            (int)ColorScheme.Gradient => L.T("Verlauf: Die Farbe wandert stufenlos von Grün (voll) über Gelb und Orange zu Rot (leer). Blau = lädt.",
                                            "Gradient: the color shifts smoothly from green (full) through yellow and orange to red (empty). Blue = charging."),
            (int)ColorScheme.Subtle => L.T("Dezent: Neutral weiß, solange alles gut ist – Gelb/Orange/Rot erst ab den Schwellen. Blau = lädt.",
                                           "Subtle: neutral white while all is well – yellow/orange/red only past the thresholds. Blue = charging."),
            _ => L.T("Ampel: Grün, solange alles gut ist – dann Gelb und Rot (optional Orange dazwischen). Blau = lädt.",
                     "Traffic light: green while all is well – then yellow and red (optional orange in between). Blue = charging.")
        };
        preview.Invalidate();
    }

    // ------------------------------------------------------------------ Data

    void LoadFrom(Settings s)
    {
        cbWidget.Checked = s.ShowWidget;
        cmbSide.SelectedIndex = (int)s.Side;
        numOffset.Value = Math.Clamp(s.Offset, -2000, 2000);
        cbTray.Checked = s.ShowTray;
        cmbScheme.SelectedIndex = (int)s.Scheme;
        numYellow.Value = Math.Clamp(s.YellowAt, 1, 100);
        numOrange.Value = Math.Clamp(s.OrangeAt, 0, 100);
        numRed.Value = Math.Clamp(s.RedBelow, 1, 100);
        cbPulse.Checked = s.PulseCritical;
        cbAlarm.Checked = s.AlarmEnabled;
        numAlarm.Value = Math.Clamp(s.AlarmAt, 1, 99);
        cbSound.Checked = s.AlarmSound;
        numRepeat.Value = Math.Clamp(s.RepeatMinutes, 0, 240);
        numPoll.Value = Math.Clamp(s.PollSeconds, 5, 600);
        cmbLang.SelectedIndex = (int)s.Language;
        cbAuto.Checked = Autostart.Enabled;
        cbUpdates.Checked = s.CheckUpdates;
        ShowUpdateState();
        OnChanged();
    }

    internal Settings Read()
    {
        var s = app.Settings.Clone();
        s.ShowWidget = cbWidget.Checked;
        s.Side = (WidgetSide)Math.Max(0, cmbSide.SelectedIndex);
        s.Offset = (int)numOffset.Value;
        s.ShowTray = cbTray.Checked;
        s.Scheme = (ColorScheme)Math.Max(0, cmbScheme.SelectedIndex);
        s.YellowAt = (int)numYellow.Value;
        s.OrangeAt = (int)numOrange.Value;
        s.RedBelow = (int)numRed.Value;
        s.PulseCritical = cbPulse.Checked;
        s.AlarmEnabled = cbAlarm.Checked;
        s.AlarmAt = (int)numAlarm.Value;
        s.AlarmSound = cbSound.Checked;
        s.RepeatMinutes = (int)numRepeat.Value;
        s.PollSeconds = (int)numPoll.Value;
        s.Language = (UiLanguage)Math.Max(0, cmbLang.SelectedIndex);
        s.CheckUpdates = cbUpdates.Checked;
        return s;
    }

    void Save()
    {
        try { if (cbAuto.Checked != Autostart.Enabled) Autostart.Enabled = cbAuto.Checked; } catch { }
        bool langChanged = Read().Language != app.Settings.Language;
        app.ApplySettings(Read());
        Close();
        if (langChanged) app.ShowSettingsLater();   // reopen in the new language
    }

    void ShowUpdateState()
    {
        string text = $"Version {Updater.CurrentText}";
        if (app.AvailableUpdate is { } r) text += L.T($"  ·  Update {r.Version.Major}.{r.Version.Minor}.{r.Version.Build} verfügbar", $"  ·  update {r.Version.Major}.{r.Version.Minor}.{r.Version.Build} available");
        else if (app.Settings.LastUpdateCheck is { } t) text += L.T($"  ·  zuletzt geprüft {t:dd.MM. HH:mm}", $"  ·  last checked {t:MMM d, HH:mm}");
        lblUpdate.Text = text;
    }

    async Task CheckNow(Control button)
    {
        button.Enabled = false;
        lblUpdate.Text = L.T("Prüfe …", "Checking …");
        try
        {
            var rel = await app.CheckUpdatesAsync();
            if (IsDisposed) return;
            if (app.AvailableUpdate != null) { ShowUpdateState(); app.OfferUpdate(this); }
            else if (rel == null) lblUpdate.Text = L.T("Noch kein Release veröffentlicht.", "No release published yet.");
            else lblUpdate.Text = L.T($"Du hast die neueste Version ({Updater.CurrentText}).", $"You have the latest version ({Updater.CurrentText}).");
        }
        catch (Exception ex)
        {
            if (!IsDisposed) lblUpdate.Text = L.T("Prüfung fehlgeschlagen: ", "Check failed: ") + ex.Message;
        }
        finally { if (!IsDisposed) button.Enabled = true; }
    }

    public void UpdateStatus(HeadsetStatus st)
    {
        if (IsDisposed) return;
        string state = st.HasBattery
            ? $"{Renderer.Pct(st.Battery)} · {Renderer.LinkText(st)}{(st.Charging ? L.T(" · lädt", " · charging") : "")}"
            : Renderer.LinkText(st);
        lblStatus.Text = $"{state}   ·   {L.T("aktualisiert", "updated")} {st.Time:HH:mm:ss}";
        lblRaw.Text = $"{L.T("Rohdaten", "Raw data")}: {(string.IsNullOrEmpty(st.Raw) ? "–" : st.Raw)}";
        preview.Invalidate();
    }

    // ------------------------------------------------------------------ Building blocks

    Label Header(string text) => new()
    {
        Text = text, AutoSize = true, ForeColor = accent,
        Font = new Font("Segoe UI Semibold", 10.5f), Margin = new Padding(0, 16, 0, 4)
    };

    Label Lbl(string text, int left = 3) => new() { Text = text, AutoSize = true, Margin = new Padding(left, 6, 3, 0) };

    CheckBox Check(string text) => new() { Text = text, AutoSize = true, Margin = new Padding(0, 4, 3, 2), ForeColor = fore, BackColor = back };

    ComboBox Combo(int width, params string[] items)
    {
        var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = width, Margin = new Padding(3, 2, 3, 2), FlatStyle = dark ? FlatStyle.Flat : FlatStyle.Standard, BackColor = inputBack, ForeColor = fore };
        c.Items.AddRange(items);
        return c;
    }

    NumericUpDown Num(int min, int max, int width) => new()
    {
        Minimum = min, Maximum = max, Width = width, Margin = new Padding(3, 2, 3, 2), TextAlign = HorizontalAlignment.Right,
        BackColor = inputBack, ForeColor = fore, BorderStyle = BorderStyle.FixedSingle
    };

    Control Swatch(Color c, int left = 0)
    {
        var p = new Panel { Size = new Size(12, 12), Margin = new Padding(left, 8, 2, 0), BackColor = back };
        p.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var b = new SolidBrush(c);
            e.Graphics.FillEllipse(b, 0, 0, p.Width - 1, p.Height - 1);
        };
        return p;
    }

    PillButton Button(string text, int width, bool primary) => new()
    {
        Text = text, Size = new Size(width, 32), Margin = new Padding(8, 4, 0, 0),
        Fill = primary ? accent : (dark ? Color.FromArgb(0x37, 0x37, 0x37) : Color.FromArgb(0xFD, 0xFD, 0xFD)),
        HoverFill = primary ? ControlPaint.Light(accent, 0.2f) : (dark ? Color.FromArgb(0x42, 0x42, 0x42) : Color.FromArgb(0xF5, 0xF5, 0xF5)),
        TextColor = primary ? (dark ? Color.Black : Color.White) : fore,
        Border = primary ? Color.Empty : (dark ? Color.FromArgb(0x45, 0x45, 0x45) : Color.FromArgb(0xD0, 0xD0, 0xD0))
    };

    static FlowLayoutPanel Row(params Control[] items)
    {
        var r = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, WrapContents = false, AutoSize = true, Margin = new Padding(0, 2, 0, 2) };
        r.Controls.AddRange(items);
        return r;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Native.UseDarkTitleBar(Handle, dark);
    }

    // ------------------------------------------------------------------ Preview

    /// <summary>Shows the widget on a taskbar background: live + samples 100/50/18/7 % and charging.</summary>
    sealed class PreviewPanel : Panel
    {
        readonly SettingsForm owner;
        public PreviewPanel(SettingsForm owner) { this.owner = owner; DoubleBuffered = true; }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(owner.back);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float k = DeviceDpi / 96f;
            bool tbDark = Theme.DarkTaskbar;
            var s = owner.Read();

            var bar = new RectangleF(0, 0, Width - 1, Height - 1);
            using (var bb = new SolidBrush(Theme.TaskbarBack(tbDark))) Renderer.FillRounded(g, bb, bar, 8 * k);

            var samples = new (HeadsetStatus st, string cap)[]
            {
                (owner.app.Status, "Live"),
                (HeadsetStatus.Sample(100), null), (HeadsetStatus.Sample(50), null),
                (HeadsetStatus.Sample(18), null), (HeadsetStatus.Sample(7), null),
                (HeadsetStatus.Sample(70, charging: true), null),
            };
            int h = (int)(48 * k);
            float x = 6 * k, y = (Height - h) / 2f;
            using var capFont = Renderer.TextFont(9.5f * k);
            using var capBrush = new SolidBrush(Theme.SubText(tbDark));
            using var sep = new Pen(Color.FromArgb(50, Theme.Text(tbDark)), 1);
            foreach (var (st, cap) in samples)
            {
                using var bmp = Renderer.Widget(st, s, k, h, tbDark, false, false);
                g.DrawImage(bmp, x, y);
                x += bmp.Width + 2 * k;
                if (cap != null)
                {
                    g.DrawString(cap, capFont, capBrush, x - bmp.Width + 9 * k, 2 * k);
                    g.DrawLine(sep, x + 3 * k, 14 * k, x + 3 * k, Height - 14 * k);
                    x += 8 * k;
                }
            }
        }
    }
}
