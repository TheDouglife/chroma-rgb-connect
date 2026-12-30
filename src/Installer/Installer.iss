[Setup]
AppId=ChromaConnect
AppName={#Product}
AppVersion={#Version}
AppPublisher={#Authors}
WizardStyle=modern
DefaultDirName={autopf}\{#Product}
DefaultGroupName={#Product}
UninstallDisplayName={#Product}
UninstallDisplayIcon={app}\ChromaConnect.App.exe
Compression=lzma2
SolidCompression=yes
OutputDir={#ObjDir}
OutputBaseFileName=ChromaRGBConnectSetup-{#Version}
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
CloseApplications=force
; Makes Windows refresh its icons, so an update does not leave the old one on the taskbar.
ChangesAssociations=yes
#ifdef SignedUninstallerDir
; The first compilation writes the uninstaller here and stops. The second one uses it once it is signed.
SignedUninstaller=yes
SignedUninstallerDir={#SignedUninstallerDir}
#endif
SetupIconFile={#PublishDir}\wwwroot\favicon.ico
LicenseFile={#LicenseFile}
MissingRunOnceIdsWarning=no

[Tasks]
Name: "memorylighting"; Description: "Control memory lighting. Installs the PawnIO driver and runs the lighting service with administrator rights."; Flags: unchecked

[InstallDelete]
Type: files; Name: "{commonstartup}\{#Product}.lnk"
Type: files; Name: "{app}\memory-lighting.enabled"
; Clear the previous engine, including the WinRing0 driver that Windows Defender flags.
Type: filesandordirs; Name: "{app}\runtimes\win-x64\native"
Type: filesandordirs; Name: "{app}\runtimes\win-x86\native"
; Files that older versions installed and this one no longer needs. The build writes this list from UnusedFiles.props.
#include UnusedFilesList

[Files]
Source: "{#PublishDir}\**"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion; Excludes: "VC_redist.x64.exe"
Source: "{#PublishDir}\VC_redist.x64.exe"; DestName: "vc_redist.x64.exe"; Flags: dontcopy

[Icons]
Name: "{group}\{#Product}"; Filename: "{app}\ChromaConnect.App.exe"; WorkingDir: "{app}"
Name: "{commonstartup}\{#Product}"; Filename: "{app}\ChromaRGBConnect.Service.exe"; WorkingDir: "{app}"; Tasks: not memorylighting

[Run]
Filename: "{app}\ChromaRGBConnect.Service.exe"; WorkingDir: "{app}"; StatusMsg: "Starting Chroma RGB Connect service..."; Flags: runhidden nowait runasoriginaluser; Tasks: not memorylighting; BeforeInstall: RemoveServiceTask
Filename: "{app}\ChromaRGBConnect.Service.exe"; WorkingDir: "{app}"; StatusMsg: "Setting up memory lighting..."; Flags: runhidden nowait; Tasks: memorylighting; BeforeInstall: SetUpMemoryLighting
Filename: "{app}\ChromaConnect.App.exe"; WorkingDir: "{app}"; Description: "Start Chroma RGB Connect"; Flags: postinstall nowait skipifsilent

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM ChromaConnect.App.exe"; StatusMsg: "Stopping Chroma RGB Connect..."; Flags: runhidden
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM ChromaRGBConnect.Service.exe"; StatusMsg: "Stopping Chroma RGB Connect service..."; Flags: runhidden

Filename: "{sys}\schtasks.exe"; Parameters: "/Delete /F /TN ""Chroma RGB Connect Service"""; Flags: runhidden

[UninstallDelete]
Type: files; Name: "{app}\memory-lighting.enabled"
Type: filesandordirs; Name: "{app}\engine-config"

[Code]
const
  PawnIOUrl = 'https://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe';
  PawnIOHash = '1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032';
  PawnIORegistryKey = 'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO';
  ServiceTaskName = 'Chroma RGB Connect Service';
  WebView2BootstrapperUrl = 'https://go.microsoft.com/fwlink/p/?LinkId=2124703';
  VCRedistRegistryKeyX64 = 'SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64';
  WebView2ClientKey = 'Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}';

function IsVCRedistInstalled(const RegistryKey: String): Boolean;
var
  Installed: Cardinal;
begin
  Result := RegQueryDWordValue(HKLM, RegistryKey, 'Installed', Installed) and (Installed = 1);
end;

{ Windows 11 always has it, so most people skip a download here. }
function IsWebView2Installed: Boolean;
var
  Version: String;
begin
  Result := (RegQueryStringValue(HKLM32, 'SOFTWARE\' + WebView2ClientKey, 'pv', Version)
      or RegQueryStringValue(HKCU, 'Software\' + WebView2ClientKey, 'pv', Version))
    and (Version <> '') and (Version <> '0.0.0.0');
end;

function InstallBundledPrerequisite(const FileName, Parameters, Description: String): Boolean;
var
  InstallerPath: String;
  ResultCode: Integer;
begin
  Result := True;

  try
    ExtractTemporaryFile(FileName);
  except
    MsgBox('Unable to extract ' + Description + ' from the installer package.', mbError, MB_OK);
    Result := False;
    exit;
  end;

  InstallerPath := ExpandConstant('{tmp}\' + FileName);

  if not Exec(InstallerPath, Parameters, '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
  begin
    MsgBox('Unable to start the ' + Description + ' installer.', mbError, MB_OK);
    Result := False;
    exit;
  end;

  { 1638 means a compatible or newer VC++ runtime is already installed.
    3010 means installation succeeded and a reboot is recommended. }
  if (ResultCode <> 0) and (ResultCode <> 1638) and (ResultCode <> 3010) then
  begin
    MsgBox('Unable to install ' + Description + '. Installer exit code: ' + IntToStr(ResultCode) + '.', mbError, MB_OK);
    Result := False;
  end;
end;

function InstallDownloadedPrerequisite(const Url, FileName, Parameters, Description: String): Boolean;
var
  InstallerPath: String;
  DownloadSize: Int64;
  ResultCode: Integer;
begin
  Result := True;
  InstallerPath := ExpandConstant('{tmp}\' + FileName);
  DownloadSize := DownloadTemporaryFile(Url, FileName, '', nil);

  if DownloadSize < 0 then
  begin
    MsgBox('Unable to download ' + Description + '. Check your internet connection and try again.', mbError, MB_OK);
    Result := False;
    exit;
  end;

  if not Exec(InstallerPath, Parameters, '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
  begin
    MsgBox('Unable to start the ' + Description + ' installer.', mbError, MB_OK);
    Result := False;
    exit;
  end;

  if (ResultCode <> 0) and (ResultCode <> 1638) and (ResultCode <> 3010) then
  begin
    MsgBox('Unable to install ' + Description + '. Installer exit code: ' + IntToStr(ResultCode) + '.', mbError, MB_OK);
    Result := False;
  end;
end;

function InstallPrerequisites: Boolean;
begin
  Result := True;

  if not IsVCRedistInstalled(VCRedistRegistryKeyX64) then
  begin
    Result := InstallBundledPrerequisite(
      'vc_redist.x64.exe',
      '/install /quiet /norestart',
      'the Microsoft Visual C++ x64 runtime');
  end;

  if Result and (not IsWebView2Installed) then
  begin
    Result := InstallDownloadedPrerequisite(
      WebView2BootstrapperUrl,
      'MicrosoftEdgeWebview2Setup.exe',
      '/silent /install',
      'Microsoft Edge WebView2 Runtime');
  end;
end;

procedure StopProcess(const ImageName: String);
var
  ResultCode: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM ' + ImageName, '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
end;

procedure StopService(const ServiceName: String);
var
  ResultCode: Integer;
begin
  Exec(ExpandConstant('{sys}\sc.exe'), 'stop ' + ServiceName, '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
end;

procedure RemoveServiceTask;
var
  ResultCode: Integer;
begin
  Exec(ExpandConstant('{sys}\schtasks.exe'), '/Delete /F /TN "' + ServiceTaskName + '"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
end;

function InstallPawnIO: Boolean;
var
  ResultCode: Integer;
begin
  Result := True;

  if RegKeyExists(HKLM64, PawnIORegistryKey) then
    exit;

  try
    { The hash is checked, so only this exact driver installer is ever run. }
    DownloadTemporaryFile(PawnIOUrl, 'PawnIO_setup.exe', PawnIOHash, nil);
    Result := Exec(ExpandConstant('{tmp}\PawnIO_setup.exe'), '-install -silent', '', SW_HIDE, ewWaitUntilTerminated, ResultCode)
      and ((ResultCode = 0) or (ResultCode = 3010));
  except
    Result := False;
  end;
end;

{ Memory lighting needs administrator rights, so the service starts from a scheduled task when someone signs in. }
procedure SetUpMemoryLighting;
var
  Service, Folder, Command: String;
  ResultCode: Integer;
begin
  if not InstallPawnIO then
    SuppressibleMsgBox('The PawnIO driver could not be installed, so memory lights will not respond. Everything else works. Check your internet connection and run this installer again to retry.', mbError, MB_OK, IDOK);

  Service := ExpandConstant('{app}\ChromaRGBConnect.Service.exe');
  Folder := ExpandConstant('{app}');
  StringChangeEx(Service, '''', '''''', True);
  StringChangeEx(Folder, '''', '''''', True);

  Command := '$ErrorActionPreference=''Stop'';'
    + '$a=New-ScheduledTaskAction -Execute ''' + Service + ''' -WorkingDirectory ''' + Folder + ''';'
    + '$t=New-ScheduledTaskTrigger -AtLogOn;'
    + '$p=New-ScheduledTaskPrincipal -GroupId ''S-1-5-32-545'' -RunLevel Highest;'
    + '$s=New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit ([TimeSpan]::Zero);'
    + 'Register-ScheduledTask -Force -TaskName ''' + ServiceTaskName + ''' -Action $a -Trigger $t -Principal $p -Settings $s';

  if Exec(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'), '-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command "' + Command + '"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode) and (ResultCode = 0) then
    SaveStringToFile(ExpandConstant('{app}\memory-lighting.enabled'), '', False)
  else
    SuppressibleMsgBox('Memory lights will only respond until the next restart, because Windows did not accept the scheduled task.', mbError, MB_OK, IDOK);
end;

procedure SHChangeNotify(EventId: Integer; Flags: Cardinal; const Path: String; Unused: Cardinal);
  external 'SHChangeNotify@shell32.dll stdcall';

procedure CurStepChanged(CurStep: TSetupStep);
begin
  // SHCNE_UPDATEITEM with SHCNF_PATHW: Windows otherwise keeps showing the icon it remembers for the path of the app.
  if CurStep = ssPostInstall then
    SHChangeNotify($2000, $5, ExpandConstant('{app}\ChromaConnect.App.exe'), 0);
end;

function InitializeSetup: Boolean;
begin
  StopProcess('ChromaConnect.App.exe');
  StopProcess('ChromaRGBConnect.Service.exe');
  StopProcess('ChromaConnect.OpenRGB.exe');
  StopService('WinRing0x64');
  StopService('WinRing0_1_2_0');

  Result := InstallPrerequisites;
end;
