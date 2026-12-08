; Inno Setup script for SteelSeries Indicator (Arctis Nova 5 taskbar widget)
; Build:  ISCC /DAppVersion=1.2.0 /DSourceExe=..\out\fd\SteelSeriesIndicator.exe installer\SteelSeriesIndicator.iss
; Installs per user (no admin rights) to %LOCALAPPDATA%\Programs\SteelSeriesIndicator.
; Ships the small framework-dependent EXE (low memory use) and installs the .NET 10 Desktop Runtime
; from Microsoft only if it is missing (only that step asks for admin rights).
; Updates: detects an installed version, skips the questions already answered, closes a running
; instance cleanly (signal, then taskkill as fallback) and starts it again afterwards.

#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif
#ifndef SourceExe
  #define SourceExe "..\out\fd\SteelSeriesIndicator.exe"
#endif
#define AppName "SteelSeries Indicator"
#define ExeName "SteelSeriesIndicator.exe"
#define AppGuid "8F3C2A71-5B9E-4D6A-9C1E-7A2B4D6E8F10"
#define RepoUrl "https://github.com/dashibo/ArctisNova5_BT_Widget"
#define RuntimeUrl "https://aka.ms/dotnet/10.0/windowsdesktop-runtime-win-x64.exe"
#define RuntimeFile "windowsdesktop-runtime-win-x64.exe"

[Setup]
; Same AppId as Updater.AppId in the app (keeps "Apps" in Windows settings in sync after self-updates)
AppId={{{#AppGuid}}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=dashibo
AppPublisherURL={#RepoUrl}
AppSupportURL={#RepoUrl}/issues
AppUpdatesURL={#RepoUrl}/releases
AppComments=Taskbar battery widget for the SteelSeries Arctis Nova 5 / 5X
VersionInfoVersion={#AppVersion}
VersionInfoDescription={#AppName} Setup
PrivilegesRequired=lowest
DefaultDirName={autopf}\SteelSeriesIndicator
DisableProgramGroupPage=yes
DisableDirPage=auto
UsePreviousTasks=yes
ShowLanguageDialog=auto
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
WizardStyle=modern
SetupIconFile=..\app.ico
UninstallDisplayIcon={app}\{#ExeName}
UninstallDisplayName={#AppName} (Arctis Nova 5)
OutputDir=..\dist
OutputBaseFilename=SteelSeriesIndicator-Setup
Compression=lzma2/max
SolidCompression=yes
; the running app is closed by [Code] (CloseRunningApp), not by the Restart Manager
CloseApplications=no

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "de"; MessagesFile: "compiler:Languages\German.isl"

[CustomMessages]
en.AutoStart=Start with Windows
de.AutoStart=Mit Windows starten
en.Options=Options:
de.Options=Optionen:
en.RuntimeTitle=Downloading the .NET 10 Desktop Runtime
de.RuntimeTitle=.NET 10 Desktop Runtime wird geladen
en.RuntimeDesc=SteelSeries Indicator needs it to run. It is downloaded from Microsoft and installed once.
de.RuntimeDesc=SteelSeries Indicator braucht sie zum Starten. Sie wird von Microsoft geladen und einmalig installiert.
en.RuntimeStatus=Installing the .NET 10 Desktop Runtime …
de.RuntimeStatus=.NET 10 Desktop Runtime wird installiert …
en.RuntimeFailed=The .NET 10 Desktop Runtime could not be installed (code %1).%nSteelSeries Indicator needs it to run. You can install it later from https://dotnet.microsoft.com/download/dotnet/10.0
de.RuntimeFailed=Die .NET 10 Desktop Runtime konnte nicht installiert werden (Code %1).%nSteelSeries Indicator braucht sie zum Starten. Du kannst sie später von https://dotnet.microsoft.com/download/dotnet/10.0 installieren.
en.UpdateTitle=Update SteelSeries Indicator
de.UpdateTitle=SteelSeries Indicator aktualisieren
en.UpdateDesc=Version %1 is installed and will be updated to %2.
de.UpdateDesc=Version %1 ist installiert und wird auf %2 aktualisiert.
en.ReinstallDesc=Version %1 is already installed and will be installed again.
de.ReinstallDesc=Version %1 ist bereits installiert und wird erneut installiert.
en.UpdateReady=Your settings are kept. If SteelSeries Indicator is running, it is closed and started again afterwards.
de.UpdateReady=Deine Einstellungen bleiben erhalten. Läuft SteelSeries Indicator, wird es geschlossen und danach wieder gestartet.
en.UpdateButton=&Update
de.UpdateButton=&Aktualisieren
en.MemoVersion=Version:
de.MemoVersion=Version:
en.ClosingApp=Closing SteelSeries Indicator …
de.ClosingApp=SteelSeries Indicator wird geschlossen …
en.Downgrade=A newer version (%1) of SteelSeries Indicator is already installed.%n%nInstall the older version %2 anyway?
de.Downgrade=Eine neuere Version (%1) von SteelSeries Indicator ist bereits installiert.%n%nTrotzdem die ältere Version %2 installieren?

[Tasks]
Name: "autostart"; Description: "{cm:AutoStart}"; GroupDescription: "{cm:Options}"
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#SourceExe}"; DestDir: "{app}"; DestName: "{#ExeName}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#ExeName}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#ExeName}"; Tasks: desktopicon

[Run]
; "Start with Windows" = a per-user logon task, created by the app itself (same code as its own option).
; Fresh install: if chosen. Update: only to migrate an old Run entry (before 1.3.0) – an autostart the
; user switched off in the app since must stay off.
Filename: "{app}\{#ExeName}"; Parameters: "--autostart on"; Flags: runhidden waituntilterminated; Check: AutostartWanted
; Update: the app was running before → start it again (also in silent mode, e.g. winget upgrade)
Filename: "{app}\{#ExeName}"; Flags: nowait; Check: AppWasRunning
; Fresh install: offer to start it on the last page
Filename: "{app}\{#ExeName}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent; Check: not AppWasRunning

[UninstallRun]
; remove the logon task (and an old Run entry) while the EXE is still there
Filename: "{app}\{#ExeName}"; Parameters: "--autostart off"; Flags: runhidden waituntilterminated; RunOnceId: "RemoveAutostart"

[UninstallDelete]
; left behind by the app's self-update
Type: files; Name: "{app}\{#ExeName}.old"
Type: files; Name: "{app}\*.download"
Type: dirifempty; Name: "{app}"

[Code]
const
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
  UninstallKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{{#AppGuid}}_is1';
  AppMutex = 'SteelSeriesIndicator.SingleInstance';   // held by the running app (Program.cs)
  ExitEvent = 'SteelSeriesIndicator.Exit';            // set → the app exits cleanly (Program.cs)
  EVENT_MODIFY_STATE = $0002;

var
  DownloadPage: TDownloadWizardPage;
  InstalledVersion: String;
  WasRunning: Boolean;

function OpenEvent(Access: Cardinal; Inherit: Integer; Name: String): THandle;
  external 'OpenEventW@kernel32.dll stdcall';
function SetEvent(Handle: THandle): Integer;
  external 'SetEvent@kernel32.dll stdcall';
function CloseHandle(Handle: THandle): Integer;
  external 'CloseHandle@kernel32.dll stdcall';

// ---------------------------------------------------------------- versions

function NextVersionPart(var S: String): Integer;
var
  P: Integer;
begin
  P := Pos('.', S);
  if P = 0 then
  begin
    Result := StrToIntDef(S, 0);
    S := '';
  end else
  begin
    Result := StrToIntDef(Copy(S, 1, P - 1), 0);
    Delete(S, 1, P);
  end;
end;

// < 0: A older than B, 0: same, > 0: A newer (major.minor.build)
function CompareVersions(A, B: String): Integer;
var
  I, X, Y: Integer;
begin
  Result := 0;
  for I := 1 to 3 do
  begin
    X := NextVersionPart(A);
    Y := NextVersionPart(B);
    if X <> Y then
    begin
      if X > Y then Result := 1 else Result := -1;
      Exit;
    end;
  end;
end;

function IsUpdate: Boolean;
begin
  Result := InstalledVersion <> '';
end;

function AppWasRunning: Boolean;
begin
  Result := WasRunning;
end;

function AutostartWanted: Boolean;
var
  Value: String;
begin
  if IsUpdate then
    Result := RegQueryStringValue(HKCU, RunKey, 'SteelSeriesIndicator', Value)
              and (Pos(Lowercase(ExpandConstant('{app}')), Lowercase(Value)) > 0)
  else
    Result := WizardIsTaskSelected('autostart');
end;

// ---------------------------------------------------------------- running app

// Ask the app to exit (it removes its tray icon properly); kill it only if it does not react,
// e.g. versions before 1.2.0 that do not know the signal.
procedure CloseRunningApp;
var
  H: THandle;
  I, Code: Integer;
begin
  if not CheckForMutexes(AppMutex) then Exit;
  WasRunning := True;
  H := OpenEvent(EVENT_MODIFY_STATE, 0, ExitEvent);
  if H <> 0 then
  begin
    SetEvent(H);
    CloseHandle(H);
  end;
  for I := 1 to 50 do
  begin
    if not CheckForMutexes(AppMutex) then Break;
    Sleep(100);
  end;
  if CheckForMutexes(AppMutex) then
  begin
    Log('App did not exit on request, using taskkill');
    Exec(ExpandConstant('{sys}\taskkill.exe'), '/IM {#ExeName} /F', '', SW_HIDE, ewWaitUntilTerminated, Code);
    Sleep(500);
  end;
end;

// ---------------------------------------------------------------- setup flow

function InitializeSetup: Boolean;
begin
  Result := True;
  if not RegQueryStringValue(HKCU, UninstallKey, 'DisplayVersion', InstalledVersion) then
    InstalledVersion := '';
  Log('Installed version: "' + InstalledVersion + '", this setup: {#AppVersion}');
  if IsUpdate and (CompareVersions(InstalledVersion, '{#AppVersion}') > 0) then
    Result := SuppressibleMsgBox(FmtMessage(CustomMessage('Downgrade'), [InstalledVersion, '{#AppVersion}']),
                                 mbConfirmation, MB_YESNO or MB_DEFBUTTON2, IDNO) = IDYES;
end;

function RuntimeInstalled: Boolean;
var
  FindRec: TFindRec;
begin
  Result := FindFirst(ExpandConstant('{commonpf64}\dotnet\shared\Microsoft.WindowsDesktop.App\10.*'), FindRec);
  if Result then FindClose(FindRec);
end;

function RuntimeSetup: String;
begin
  Result := ExpandConstant('{tmp}\{#RuntimeFile}');
end;

procedure InitializeWizard;
begin
  DownloadPage := CreateDownloadPage(CustomMessage('RuntimeTitle'), CustomMessage('RuntimeDesc'), nil);
end;

// Update: the tasks were chosen at the first install (UsePreviousTasks) – go straight to "Ready"
function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := (PageID = wpSelectTasks) and IsUpdate;
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if (CurPageID = wpReady) and IsUpdate then
  begin
    WizardForm.PageNameLabel.Caption := CustomMessage('UpdateTitle');
    if CompareVersions(InstalledVersion, '{#AppVersion}') = 0 then
      WizardForm.PageDescriptionLabel.Caption := FmtMessage(CustomMessage('ReinstallDesc'), ['{#AppVersion}'])
    else
      WizardForm.PageDescriptionLabel.Caption := FmtMessage(CustomMessage('UpdateDesc'), [InstalledVersion, '{#AppVersion}']);
    WizardForm.ReadyLabel.Caption := CustomMessage('UpdateReady');
    WizardForm.NextButton.Caption := CustomMessage('UpdateButton');
  end;
end;

function UpdateReadyMemo(Space, NewLine, MemoUserInfoInfo, MemoDirInfo, MemoTypeInfo,
  MemoComponentsInfo, MemoGroupInfo, MemoTasksInfo: String): String;
begin
  Result := '';
  if IsUpdate then
    if CompareVersions(InstalledVersion, '{#AppVersion}') = 0 then
      Result := CustomMessage('MemoVersion') + NewLine + Space + '{#AppVersion}' + NewLine + NewLine
    else
      Result := CustomMessage('MemoVersion') + NewLine + Space + InstalledVersion + '  →  {#AppVersion}' + NewLine + NewLine;
  if MemoDirInfo <> '' then Result := Result + MemoDirInfo + NewLine + NewLine;
  if MemoTasksInfo <> '' then Result := Result + MemoTasksInfo;
end;

// Interactive setup: download the runtime (with progress) after "Install" was clicked
function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if (CurPageID = wpReady) and not RuntimeInstalled and not FileExists(RuntimeSetup) then
  begin
    DownloadPage.Clear;
    DownloadPage.Add('{#RuntimeUrl}', '{#RuntimeFile}', '');
    DownloadPage.Show;
    try
      try
        DownloadPage.Download;
      except
        if not DownloadPage.AbortedByUser then
          SuppressibleMsgBox(AddPeriod(GetExceptionMessage), mbError, MB_OK, IDOK);
        Result := False;
      end;
    finally
      DownloadPage.Hide;
    end;
  end;
end;

procedure InstallRuntime;
var
  Code: Integer;
begin
  // silent setup (e.g. winget) skipped the download page
  if not FileExists(RuntimeSetup) then
    try
      DownloadTemporaryFile('{#RuntimeUrl}', '{#RuntimeFile}', '', nil);
    except
      Log('Runtime download failed: ' + GetExceptionMessage);
    end;
  if not FileExists(RuntimeSetup) then
  begin
    SuppressibleMsgBox(FmtMessage(CustomMessage('RuntimeFailed'), ['download']), mbError, MB_OK, IDOK);
    Exit;
  end;
  WizardForm.StatusLabel.Caption := CustomMessage('RuntimeStatus');
  // ShellExec, not Exec: the runtime installer asks for elevation itself (UAC)
  if not ShellExec('', RuntimeSetup, '/install /quiet /norestart', '', SW_SHOW, ewWaitUntilTerminated, Code)
     or ((Code <> 0) and (Code <> 3010) and (Code <> 1638)) then
    SuppressibleMsgBox(FmtMessage(CustomMessage('RuntimeFailed'), [IntToStr(Code)]), mbError, MB_OK, IDOK);
end;

// Close a running instance (installed or portable) before files are replaced; it is
// started again after the update ([Run], Check: AppWasRunning).
function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  WizardForm.PreparingLabel.Caption := CustomMessage('ClosingApp');
  CloseRunningApp;
  Result := '';
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if (CurStep = ssInstall) and not RuntimeInstalled then InstallRuntime;
end;

// ---------------------------------------------------------------- uninstall

function InitializeUninstall: Boolean;
begin
  CloseRunningApp;
  Result := True;
end;

// Remove the autostart entry, but only if it points to this installation.
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Value: String;
begin
  if CurUninstallStep = usPostUninstall then
    if RegQueryStringValue(HKCU, RunKey, 'SteelSeriesIndicator', Value) then
      if Pos(Lowercase(ExpandConstant('{app}')), Lowercase(Value)) > 0 then
        RegDeleteValue(HKCU, RunKey, 'SteelSeriesIndicator');
end;
