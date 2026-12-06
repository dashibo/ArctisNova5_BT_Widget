using System.Text.RegularExpressions;

namespace SteelSeriesIndicator;

/// <summary>Update offer → confirm → download with progress → restart (Windows task dialog).</summary>
internal static class UpdateDialog
{
    const string Caption = "SteelSeries Indicator";

    /// Returns the path of the new EXE if it was installed and the app should restart, otherwise null.
    public static string Run(IWin32Window owner, ReleaseInfo rel)
    {
        string v = $"{rel.Version.Major}.{rel.Version.Minor}.{rel.Version.Build}";
        string installed = null;
        using var cts = new CancellationTokenSource();

        var btnInstall = new TaskDialogButton(L.T("Jetzt installieren", "Install now")) { AllowCloseDialog = false };
        var btnLater = new TaskDialogButton(L.T("Später", "Later"));
        string notes = Notes(rel.Notes);
        var offer = new TaskDialogPage
        {
            Caption = Caption,
            Heading = L.T($"Version {v} ist verfügbar", $"Version {v} is available"),
            Text = L.T($"Installiert ist Version {Updater.CurrentText}.\nDas Update wird von GitHub geladen, per SHA-256 geprüft und die App danach neu gestartet.",
                       $"You have version {Updater.CurrentText}.\nThe update is downloaded from GitHub, verified with SHA-256 and the app restarts afterwards."),
            Icon = TaskDialogIcon.Information,
            Buttons = { btnInstall, btnLater },
            DefaultButton = btnInstall,
            AllowCancel = true,
            EnableLinks = true,
            Footnote = Releases.IsSafePage(rel.PageUrl)
                ? new TaskDialogFootnote($"<a href=\"{rel.PageUrl}\">{L.T("Release-Seite öffnen", "Open release page")}</a>")
                : null,
            Expander = notes.Length > 0
                ? new TaskDialogExpander(notes) { CollapsedButtonText = L.T("Was ist neu?", "What's new?"), ExpandedButtonText = L.T("Was ist neu?", "What's new?") }
                : null,
        };
        offer.LinkClicked += (_, e) => Updater.OpenPage(e.LinkHref);

        var bar = new TaskDialogProgressBar(TaskDialogProgressBarState.Marquee);
        var progress = new TaskDialogPage
        {
            Caption = Caption,
            Heading = L.T($"Update auf {v} wird installiert …", $"Installing update {v} …"),
            Text = L.T("Wird heruntergeladen …", "Downloading …"),
            ProgressBar = bar,
            Buttons = { TaskDialogButton.Cancel },
            AllowCancel = true,
        };
        progress.Buttons[0].Click += (_, _) => cts.Cancel();

        progress.Created += async (_, _) =>
        {
            try
            {
                var p = new Progress<int>(pct =>
                {
                    if (bar.State != TaskDialogProgressBarState.Normal) bar.State = TaskDialogProgressBarState.Normal;
                    bar.Value = Math.Clamp(pct, 0, 100);
                });
                installed = await Updater.DownloadAndReplaceAsync(rel, p, cts.Token);
                progress.BoundDialog?.Close();
            }
            catch (OperationCanceledException) when (cts.IsCancellationRequested) { }
            catch (Exception ex)
            {
                if (progress.BoundDialog == null) return;
                var error = new TaskDialogPage
                {
                    Caption = Caption,
                    Heading = L.T("Update fehlgeschlagen", "Update failed"),
                    Text = ex.Message + "\n\n" + L.T("Es wurde nichts ersetzt. Du kannst die neue Version auch von der Release-Seite laden.",
                                                      "Nothing was replaced. You can also download the new version from the release page."),
                    Icon = TaskDialogIcon.Error,
                    Buttons = { TaskDialogButton.Close },
                    EnableLinks = true,
                    Footnote = Releases.IsSafePage(rel.PageUrl)
                        ? new TaskDialogFootnote($"<a href=\"{rel.PageUrl}\">{L.T("Release-Seite öffnen", "Open release page")}</a>")
                        : null,
                };
                error.LinkClicked += (_, e) => Updater.OpenPage(e.LinkHref);
                progress.Navigate(error);
            }
        };

        btnInstall.Click += (_, _) => offer.Navigate(progress);

        if (owner != null) TaskDialog.ShowDialog(owner, offer, TaskDialogStartupLocation.CenterOwner);
        else TaskDialog.ShowDialog(offer, TaskDialogStartupLocation.CenterScreen);
        return installed;
    }

    /// Release notes as plain text: the part before the download table, without Markdown markup.
    static string Notes(string md)
    {
        if (string.IsNullOrWhiteSpace(md)) return "";
        int cut = md.IndexOf("## Download", StringComparison.OrdinalIgnoreCase);
        if (cut >= 0) md = md[..cut];
        md = Regex.Replace(md, @"^#+\s*", "", RegexOptions.Multiline);              // headings
        md = Regex.Replace(md, @"\[([^\]]+)\]\([^)]+\)", "$1");                      // links
        md = md.Replace("**", "").Replace("`", "").Replace("\r", "");
        md = Regex.Replace(md, @"^\s*[-*]\s+", "• ", RegexOptions.Multiline);
        md = Regex.Replace(md, @"\n{3,}", "\n\n").Trim();
        return md.Length > 1500 ? md[..1500] + " …" : md;
    }
}
