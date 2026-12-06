using Microsoft.Win32;

namespace SteelSeriesIndicator;

/// <summary>Hält alles zusammen: Abfrage, Tray, Taskleisten-Widget, Ladewarnung, Einstellungen.</summary>
internal sealed class AppController : ApplicationContext
{
    public Settings Settings { get; private set; } = Settings.Load();
    public HeadsetStatus Status { get; private set; } = new() { DongleFound = true, Time = DateTime.Now };
    public Icon AppIcon { get; } = Icon.ExtractAssociatedIcon(Environment.ProcessPath) ?? SystemIcons.Application;

    readonly Control ui = new();                 // für Thread-Wechsel auf den UI-Thread
    readonly NotifyIcon tray = new();
    readonly ContextMenuStrip menu = new();
    readonly ToolStripMenuItem miHeader;
    readonly TaskbarWidget widget;
    readonly System.Windows.Forms.Timer layoutTimer = new() { Interval = 1500 };
    readonly System.Windows.Forms.Timer pulseTimer = new() { Interval = 650 };
    readonly System.Threading.Timer pollTimer;
    int polling;
    bool pulseDim;

    SettingsForm settingsForm;
    AlarmPopup popup;
    bool alarmArmed = true;
    DateTime nextReminder = DateTime.MaxValue;

    public AppController()
    {
        _ = ui.Handle;
        L.Init(Settings.Language);

        miHeader = new ToolStripMenuItem("Arctis Nova 5") { Enabled = false };
        BuildMenu();

        tray.ContextMenuStrip = menu;
        tray.Text = "Arctis Nova 5";
        tray.Icon = AppIcon;
        tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) ShowSettings(); };
        tray.Visible = Settings.ShowTray;

        widget = new TaskbarWidget(() => (Status, Settings, pulseDim));
        widget.LeftClick += ShowSettings;
        widget.RightClick += () => menu.Show(Cursor.Position);

        layoutTimer.Tick += (_, _) => UpdateWidgetVisibility();
        layoutTimer.Start();
        pulseTimer.Tick += (_, _) => { pulseDim = !pulseDim; widget.Render(); };

        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        SystemEvents.DisplaySettingsChanged += OnDisplayChanged;

        UpdateWidgetVisibility();
        RefreshVisuals();
        pollTimer = new System.Threading.Timer(_ => Poll(), null, 0, Settings.PollSeconds * 1000);
    }

    // ------------------------------------------------------------------ Abfrage

    void PollNow() => ThreadPool.QueueUserWorkItem(_ => Poll());

    void Poll()
    {
        if (Interlocked.Exchange(ref polling, 1) == 1) return;
        try
        {
            var st = HeadsetReader.Query();
            if (!ui.IsDisposed) ui.BeginInvoke(() => OnStatus(st));
        }
        catch { }
        finally { Interlocked.Exchange(ref polling, 0); }
    }

    void OnStatus(HeadsetStatus st)
    {
        Status = st;
        RefreshVisuals();
        CheckAlarm();
        settingsForm?.UpdateStatus(st);
    }

    // ------------------------------------------------------------------ Anzeige

    void RefreshVisuals()
    {
        bool critical = Settings.PulseCritical && Theme.Critical(Status, Settings);
        if (critical && !pulseTimer.Enabled) pulseTimer.Start();
        if (!critical && pulseTimer.Enabled) { pulseTimer.Stop(); pulseDim = false; }

        widget.Render();

        var st = Status;
        string line = st.HasBattery
            ? $"Arctis Nova 5 – {Renderer.Pct(st.Battery)}{(st.Charging ? L.T(" (lädt)", " (charging)") : "")} · {Renderer.LinkText(st)}"
            : $"Arctis Nova 5 – {Renderer.LinkText(st)}";
        miHeader.Text = line;
        tray.Text = line.Length > 127 ? line[..127] : line;

        if (Settings.ShowTray)
        {
            var old = tray.Icon;
            tray.Icon = Renderer.TrayIcon(st, Settings, SystemInformation.SmallIconSize.Width, Theme.DarkTaskbar);
            if (old != null && old != AppIcon) old.Dispose();
        }
    }

    void UpdateWidgetVisibility()
    {
        if (Settings.ShowWidget) widget.Ensure();
        else widget.Dispose();
    }

    void BuildMenu()
    {
        menu.Items.Clear();
        menu.Items.Add(miHeader);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(L.T("Jetzt aktualisieren", "Refresh now"), null, (_, _) => PollNow());
        menu.Items.Add(L.T("Einstellungen …", "Settings …"), null, (_, _) => ShowSettings());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem(L.T("♥  Unterstützen auf Ko-fi", "♥  Support me on Ko-fi"), null, (_, _) => L.OpenKofi())
        { ForeColor = Color.FromArgb(0xFF, 0x5E, 0x5B) });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(L.T("Beenden", "Exit"), null, (_, _) => ExitThread());
        ApplyMenuTheme();
    }

    void ApplyMenuTheme()
    {
        bool dark = Theme.DarkApps;
        menu.Renderer = dark ? new ToolStripProfessionalRenderer(new DarkMenuColors()) : new ToolStripProfessionalRenderer();
        menu.ForeColor = dark ? Color.FromArgb(0xF3, 0xF3, 0xF3) : Color.Black;
        menu.Font = new Font("Segoe UI", 9.75f);
        menu.ShowImageMargin = false;
        foreach (ToolStripItem i in menu.Items) i.Padding = new Padding(4, 3, 4, 3);
    }

    // ------------------------------------------------------------------ Ladewarnung

    void CheckAlarm()
    {
        var st = Status;
        var s = Settings;
        if (!st.HasBattery) return;

        // Laden oder wieder über der Schwelle (+ kleine Hysterese) → Alarm neu scharf schalten
        if (st.Charging || st.Battery > s.AlarmAt)
        {
            if (st.Charging || st.Battery >= s.AlarmAt + 3) { alarmArmed = true; nextReminder = DateTime.MaxValue; }
            if (st.Charging) popup?.Close();
            return;
        }
        if (!s.AlarmEnabled) return;
        if (popup is { IsDisposed: false }) { popup.SetBattery(st.Battery); return; }
        if (alarmArmed || DateTime.Now >= nextReminder)
        {
            alarmArmed = false;
            ShowAlarm(s, test: false);
        }
    }

    public void ShowAlarm(Settings s, bool test)
    {
        popup?.Close();
        int pct = test ? (Status.HasBattery ? Math.Min(Status.Battery, s.AlarmAt) : s.AlarmAt) : Status.Battery;
        popup = new AlarmPopup(pct, s);
        popup.Snoozed += () => { if (!test) nextReminder = DateTime.Now.AddMinutes(s.RepeatMinutes > 0 ? s.RepeatMinutes : 10); };
        popup.Dismissed += () => { if (!test) nextReminder = s.RepeatMinutes > 0 ? DateTime.Now.AddMinutes(s.RepeatMinutes) : DateTime.MaxValue; };
        popup.FormClosed += (_, _) => popup = null;
        if (!test) nextReminder = s.RepeatMinutes > 0 ? DateTime.Now.AddMinutes(s.RepeatMinutes) : DateTime.MaxValue;
        popup.Popup();
    }

    // ------------------------------------------------------------------ Einstellungen

    void ShowSettings()
    {
        if (settingsForm is { IsDisposed: false }) { settingsForm.Activate(); return; }
        settingsForm = new SettingsForm(this);
        settingsForm.FormClosed += (_, _) => settingsForm = null;
        settingsForm.Show();
        settingsForm.Activate();
        PollNow();
    }

    public void ShowSettingsLater() => ui.BeginInvoke(ShowSettings);

    public void ApplySettings(Settings s)
    {
        bool alarmChanged = s.AlarmAt != Settings.AlarmAt || s.AlarmEnabled != Settings.AlarmEnabled;
        bool langChanged = s.Language != Settings.Language;
        Settings = s;
        if (langChanged) { L.Init(s.Language); BuildMenu(); }
        s.Save();
        tray.Visible = s.ShowTray;
        if (alarmChanged) { alarmArmed = true; nextReminder = DateTime.MaxValue; }
        pollTimer.Change(0, s.PollSeconds * 1000);
        UpdateWidgetVisibility();
        RefreshVisuals();
    }

    // ------------------------------------------------------------------ Systemereignisse

    void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color or UserPreferenceCategory.VisualStyle)
            ui.BeginInvoke(() => { ApplyMenuTheme(); RefreshVisuals(); });
    }

    void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume) pollTimer.Change(3000, Settings.PollSeconds * 1000);
    }

    void OnDisplayChanged(object sender, EventArgs e) => ui.BeginInvoke(() => { widget.Dispose(); UpdateWidgetVisibility(); });

    protected override void ExitThreadCore()
    {
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
        pollTimer.Dispose();
        layoutTimer.Dispose();
        pulseTimer.Dispose();
        widget.Dispose();
        tray.Visible = false;
        tray.Dispose();
        popup?.Close();
        settingsForm?.Close();
        base.ExitThreadCore();
    }
}
