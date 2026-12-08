using Microsoft.Win32;

namespace SteelSeriesIndicator;

/// <summary>Ties everything together: polling, tray, taskbar widget, charge alert, settings.</summary>
internal sealed class AppController : ApplicationContext
{
    public Settings Settings { get; private set; } = Settings.Load();
    public HeadsetStatus Status { get; private set; } = new() { DongleFound = true, Time = DateTime.Now };
    public Icon AppIcon { get; } = Icon.ExtractAssociatedIcon(Environment.ProcessPath) ?? SystemIcons.Application;

    readonly Control ui = new();                 // for marshalling to the UI thread
    readonly NotifyIcon tray = new();
    readonly ContextMenuStrip menu = new();
    readonly ToolStripMenuItem miHeader;
    readonly TaskbarWidget widget;
    readonly System.Windows.Forms.Timer layoutTimer = new() { Interval = 1500 };
    readonly System.Windows.Forms.Timer pulseTimer = new() { Interval = 650 };
    readonly System.Windows.Forms.Timer updateTimer = new() { Interval = 15_000 };   // first check shortly after start, then every 30 min
    readonly System.Threading.Timer pollTimer;
    int polling;
    bool pulseDim;

    SettingsForm settingsForm;
    AlarmPopup popup;
    bool alarmArmed = true;
    DateTime nextReminder = DateTime.MaxValue;

    public ReleaseInfo AvailableUpdate { get; private set; }
    readonly ToolStripMenuItem miUpdate = new() { Available = false };
    Version notifiedVersion;
    bool restoreTrayAfterBalloon;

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
        updateTimer.Tick += (_, _) => { updateTimer.Interval = 30 * 60_000; _ = AutoCheckUpdatesAsync(); };
        updateTimer.Start();
        miUpdate.Click += (_, _) => OfferUpdate(null);
        tray.BalloonTipClicked += (_, _) => { RestoreTray(); OfferUpdate(null); };
        tray.BalloonTipClosed += (_, _) => RestoreTray();

        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        SystemEvents.DisplaySettingsChanged += OnDisplayChanged;

        UpdateWidgetVisibility();
        RefreshVisuals();
        pollTimer = new System.Threading.Timer(_ => Poll(), null, 0, Settings.PollSeconds * 1000);
    }

    // ------------------------------------------------------------------ Polling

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

    // ------------------------------------------------------------------ Display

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
        UpdateMenuItem();
        menu.Items.Add(miHeader);
        menu.Items.Add(miUpdate);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(L.T("Akkustand neu abfragen", "Refresh battery status"), null, (_, _) => PollNow());
        menu.Items.Add(L.T("Einstellungen …", "Settings …"), null, (_, _) => ShowSettings());
        menu.Items.Add(L.T("Nach Updates suchen …", "Check for updates …"), null, async (_, _) => await CheckUpdatesFromMenu());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem(L.T("♥  Unterstützen auf Ko-fi", "♥  Support me on Ko-fi"), null, (_, _) => L.OpenKofi())
        { ForeColor = Color.FromArgb(0xFF, 0x5E, 0x5B) });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem($"SteelSeries Indicator {Updater.CurrentText}") { Enabled = false });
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

    // ------------------------------------------------------------------ Charge alert

    void CheckAlarm()
    {
        var st = Status;
        var s = Settings;
        if (!st.HasBattery) return;

        // Charging or back above the threshold (+ small hysteresis) → re-arm the alert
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

    // ------------------------------------------------------------------ Settings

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

    /// Signals from other processes: a second start opens the settings, the setup asks the app to exit.
    public void ListenForSignals(EventWaitHandle showSettings, EventWaitHandle exit) =>
        new Thread(() =>
        {
            var handles = new WaitHandle[] { showSettings, exit };
            while (true)
            {
                int i = WaitHandle.WaitAny(handles);
                if (ui.IsDisposed) return;
                if (i == 1) { ui.BeginInvoke(ExitThread); return; }
                ui.BeginInvoke(ShowSettings);
            }
        }) { IsBackground = true }.Start();

    public void ApplySettings(Settings s)
    {
        bool alarmChanged = s.AlarmAt != Settings.AlarmAt || s.AlarmEnabled != Settings.AlarmEnabled;
        bool langChanged = s.Language != Settings.Language;
        s.LastUpdateCheck = Settings.LastUpdateCheck;   // may have changed while the form was open
        Settings = s;
        if (langChanged) { L.Init(s.Language); BuildMenu(); }
        s.Save();
        tray.Visible = s.ShowTray;
        if (alarmChanged) { alarmArmed = true; nextReminder = DateTime.MaxValue; }
        pollTimer.Change(0, s.PollSeconds * 1000);
        UpdateWidgetVisibility();
        RefreshVisuals();
    }

    // ------------------------------------------------------------------ Updates

    /// Asks GitHub for the latest release; remembers it if it is newer. Null if there is no release yet.
    public async Task<ReleaseInfo> CheckUpdatesAsync()
    {
        var rel = await Updater.LatestAsync();
        Settings.LastUpdateCheck = DateTime.Now;
        Settings.Save();
        AvailableUpdate = rel != null && Releases.IsNewer(rel.Version, Updater.Current) ? rel : null;
        UpdateMenuItem();
        return rel;
    }

    async Task AutoCheckUpdatesAsync()
    {
        var s = Settings;
        if (!s.CheckUpdates || (s.LastUpdateCheck is { } last && DateTime.Now - last < TimeSpan.FromHours(20))) return;
        try { await CheckUpdatesAsync(); } catch { return; }   // offline etc.: try again next time
        if (AvailableUpdate is { } rel && rel.Version != notifiedVersion)
        {
            notifiedVersion = rel.Version;
            if (!tray.Visible) { restoreTrayAfterBalloon = true; tray.Visible = true; }
            tray.ShowBalloonTip(15_000, L.T($"Update verfügbar: Version {VersionText(rel)}", $"Update available: version {VersionText(rel)}"),
                L.T("Klicken zum Installieren.", "Click to install."), ToolTipIcon.Info);
        }
    }

    void RestoreTray()
    {
        if (!restoreTrayAfterBalloon) return;
        restoreTrayAfterBalloon = false;
        tray.Visible = Settings.ShowTray;
    }

    static string VersionText(ReleaseInfo r) => $"{r.Version.Major}.{r.Version.Minor}.{r.Version.Build}";

    void UpdateMenuItem()
    {
        miUpdate.Available = AvailableUpdate != null;
        if (AvailableUpdate != null)
        {
            miUpdate.Text = L.T($"⬆  Update auf {VersionText(AvailableUpdate)} installieren …", $"⬆  Install update {VersionText(AvailableUpdate)} …");
            miUpdate.ForeColor = Theme.DarkApps ? Color.FromArgb(0x60, 0xCD, 0xFF) : Color.FromArgb(0x00, 0x5F, 0xB8);
        }
    }

    /// "Check for updates" in the menu: offer the update, or say that this is the latest version.
    async Task CheckUpdatesFromMenu()
    {
        string error = null;
        ReleaseInfo rel = null;
        try { rel = await CheckUpdatesAsync(); }
        catch (Exception ex) { error = ex.Message; }
        if (AvailableUpdate != null) { OfferUpdate(null); return; }
        var page = new TaskDialogPage
        {
            Caption = "SteelSeries Indicator",
            Heading = error != null ? L.T("Prüfung fehlgeschlagen", "Check failed")
                    : rel == null ? L.T("Noch kein Release veröffentlicht", "No release published yet")
                    : L.T("Du hast die neueste Version", "You have the latest version"),
            Text = error ?? $"Version {Updater.CurrentText}",
            Icon = error != null ? TaskDialogIcon.Warning : TaskDialogIcon.Information,
            Buttons = { TaskDialogButton.OK },
        };
        TaskDialog.ShowDialog(page, TaskDialogStartupLocation.CenterScreen);
    }

    /// Confirm → download → restart. Owner: the settings window, if the offer comes from there.
    public void OfferUpdate(IWin32Window owner)
    {
        if (AvailableUpdate is not { } rel) return;
        if (!Updater.IsSingleFile)
        {
            Updater.OpenPage(rel.PageUrl);   // debug build: just show the release
            return;
        }
        var exe = UpdateDialog.Run(owner, rel);
        if (exe == null) return;
        try { Updater.Restart(exe); } catch { }
        ExitThread();
    }

    // ------------------------------------------------------------------ System events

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
        updateTimer.Dispose();
        widget.Dispose();
        tray.Visible = false;
        tray.Dispose();
        popup?.Close();
        settingsForm?.Close();
        base.ExitThreadCore();
    }
}
