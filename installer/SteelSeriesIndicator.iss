; Inno Setup script for SteelSeries Indicator (Arctis Nova 5 taskbar widget)
; Build:  ISCC /DAppVersion=1.1.0 /DSourceExe=..\out\fd\SteelSeriesIndicator.exe installer\SteelSeriesIndicator.iss
; Installs per user (no admin rights) to %LOCALAPPDATA%\Programs\SteelSeriesIndicator.
; Ships the small framework-dependent EXE (low memory use) and installs the .NET 10 Desktop Runtime
; from Microsoft only if it is missing (only that step asks for admin rights).

#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif
#ifndef SourceExe
  #define SourceExe "..\out\fd\SteelSeriesIndicator.exe"
#endif
#define AppName "SteelSeries Indicator"
#define ExeName "SteelSeriesIndicator.exe"
#define RepoUrl "https://github.com/dashibo/ArctisNova5_BT_Widget"
#define RuntimeUrl "https://aka.ms/dotnet/10.0/windowsdesktop-runtime-win-x64.exe"
#define RuntimeFile "windowsdesktop-runtime-win-x64.exe"

[Setup]
; Same AppId as Updater.AppId in the app (keeps "Apps" in Windows settings in sync after self-updates)
AppId={{8F3C2A71-5B9E-4D6A-9C1E-7A2B4D6E8F10}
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

[Tasks]
Name: "autostart"; Description: "{cm:AutoStart}"; GroupDescription: "{cm:Options}"
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#SourceExe}"; DestDir: "{app}"; DestName: "{#ExeName}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#ExeName}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#ExeName}"; Tasks: desktopicon

[Registry]
; Same value the app's own "Start with Windows" option uses
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "SteelSeriesIndicator"; ValueData: """{app}\{#ExeName}"""; Tasks: autostart

[Run]
Filename: "{app}\{#ExeName}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/IM {#ExeName} /F"; Flags: runhidden; RunOnceId: "StopApp"

[UninstallDelete]
; left behind by the app's self-update
Type: files; Name: "{app}\{#ExeName}.old"
Type: files; Name: "{app}\*.download"
Type: dirifempty; Name: "{app}"

[Code]
const
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';

var
  DownloadPage: TDownloadWizardPage;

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

// Stop a running instance (installed or portable) so the EXE can be replaced
// and the freshly installed one is not blocked by the single-instance check.
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Code: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/IM {#ExeName} /F', '', SW_HIDE, ewWaitUntilTerminated, Code);
  if Code = 0 then Sleep(500);
  Result := '';
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if (CurStep = ssInstall) and not RuntimeInstalled then InstallRuntime;
end;

// Remove the autostart entry on uninstall, but only if it points to this installation.
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Value: String;
begin
  if CurUninstallStep = usPostUninstall then
    if RegQueryStringValue(HKCU, RunKey, 'SteelSeriesIndicator', Value) then
      if Pos(Lowercase(ExpandConstant('{app}')), Lowercase(Value)) > 0 then
        RegDeleteValue(HKCU, RunKey, 'SteelSeriesIndicator');
end;
