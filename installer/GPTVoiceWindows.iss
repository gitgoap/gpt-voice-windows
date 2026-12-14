[Setup]
AppId={{230278AC-A621-455F-8684-35FF17441F35}
AppName=GPT Voice Windows
AppVersion={#AppVersion}
AppPublisher=gitgoap
AppPublisherURL=https://github.com/gitgoap/gpt-voice-windows
VersionInfoVersion={#AppVersion}
VersionInfoCompany=gitgoap
VersionInfoCopyright=Windows port copyright (c) 2026 gitgoap
DefaultDirName={code:InstallTarget}
PrivilegesRequired=lowest
MinVersion=10.0.19045
ArchitecturesAllowed=x64compatible arm64
DisableWelcomePage=yes
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableStartupPrompt=yes
WizardStyle=modern
OutputBaseFilename=GPT-Voice-Windows-Setup
SetupIconFile=..\src\gptvoice.ico
UninstallDisplayIcon={app}\GPTVoiceWindows.exe
CloseApplications=yes
RestartApplications=no
Compression=lzma2
SolidCompression=yes

[Files]
Source: "..\dist\GPTVoiceWindows.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{userprograms}\GPT Voice Windows"; Filename: "{app}\GPTVoiceWindows.exe"; WorkingDir: "{app}"

[Run]
Filename: "{app}\GPTVoiceWindows.exe"; Description: "Open GPT Voice Windows"; Flags: nowait postinstall skipifsilent

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "GPT Voice Windows"; Flags: uninsdeletevalue

[UninstallDelete]
Type: files; Name: "{localappdata}\GPT Voice Windows\Codex\codex-app-server.exe"
Type: files; Name: "{localappdata}\GPT Voice Windows\Codex\codex-app-server.exe.tmp"
Type: files; Name: "{localappdata}\GPT Voice Windows\Codex\codex-app-server.exe.zip.tmp"
Type: dirifempty; Name: "{localappdata}\GPT Voice Windows\Codex"

[Code]
const
  UninstallKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{230278AC-A621-455F-8684-35FF17441F35}_is1';
  StartupKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
  StartupName = 'GPT Voice Windows';

var
  PreviousInstallDir: String;
  RestoreStartup: Boolean;

function InstallTarget(Param: String): String;
begin
  if PreviousInstallDir <> '' then
    Result := PreviousInstallDir
  else
    Result := ExpandConstant('{localappdata}\Programs\GPT Voice Windows');
end;

procedure UpgradeError(const Detail: String);
begin
  Log(Detail);
  SuppressibleMsgBox(Detail, mbError, MB_OK, IDOK);
end;

function RemoveOlderVersion(const InstalledExe, Uninstaller: String): Boolean;
var
  ExitCode: Integer;
  Helper, Backup, StartupCommand: String;
  Removed, HelperRestored: Boolean;
begin
  Result := False;
  ExtractTemporaryFile('GPTVoiceWindows.exe');
  if not Exec(ExpandConstant('{tmp}\GPTVoiceWindows.exe'),
    '--close-for-upgrade "' + InstalledExe + '"', '', SW_HIDE, ewWaitUntilTerminated, ExitCode)
    or (ExitCode <> 0) then
  begin
    UpgradeError('Setup could not close GPT Voice Windows. Quit it from the system tray, then run Setup again.');
    Exit;
  end;

  RestoreStartup := RegQueryStringValue(HKCU, StartupKey, StartupName, StartupCommand);
  Helper := ExpandConstant('{localappdata}\GPT Voice Windows\Codex\codex-app-server.exe');
  Backup := Helper + '.upgrade-backup';
  if FileExists(Helper) and not RenameFile(Helper, Backup) then
  begin
    UpgradeError('Setup could not preserve the local sign-in helper. Close GPT Voice Windows and run Setup again.');
    Exit;
  end;

  try
    Log('Removing the older GPT Voice Windows installation.');
    Removed := Exec(Uninstaller, '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART', '', SW_HIDE,
      ewWaitUntilTerminated, ExitCode) and (ExitCode = 0) and
      not FileExists(InstalledExe) and not RegKeyExists(HKCU, UninstallKey);
  finally
    HelperRestored := not FileExists(Backup) or RenameFile(Backup, Helper);
  end;

  if not Removed and RestoreStartup and FileExists(InstalledExe) then
    RegWriteStringValue(HKCU, StartupKey, StartupName, StartupCommand);
  if not HelperRestored then
    UpgradeError('Setup could not restore the local sign-in helper. Run Setup again to retry.')
  else if not Removed then
    UpgradeError('Setup could not remove the older version. Uninstall GPT Voice Windows from Windows Settings, then run Setup again.')
  else
    Result := True;
end;

function InitializeSetup(): Boolean;
var
  InstallDir, InstalledExe, Uninstaller, UninstallerName, Helper, Backup: String;
  InstalledVersion, NewVersion: Int64;
begin
  Result := False;
  Helper := ExpandConstant('{localappdata}\GPT Voice Windows\Codex\codex-app-server.exe');
  Backup := Helper + '.upgrade-backup';
  if FileExists(Backup) then
    if FileExists(Helper) or not RenameFile(Backup, Helper) then
    begin
      UpgradeError('Setup could not recover the local sign-in helper from a previous upgrade.');
      Exit;
    end;

  Result := True;
  if not RegQueryStringValue(HKCU, UninstallKey, 'InstallLocation', InstallDir) or
    (InstallDir = '') then
    Exit;

  InstallDir := RemoveBackslashUnlessRoot(ExpandFileName(InstallDir));
  InstalledExe := AddBackslash(InstallDir) + 'GPTVoiceWindows.exe';
  if not GetPackedVersion(InstalledExe, InstalledVersion) or
    not StrToVersion('{#AppVersion}.0', NewVersion) or
    (ComparePackedVersion(InstalledVersion, NewVersion) >= 0) then
    Exit;

  Result := False;
  if not RegQueryStringValue(HKCU, UninstallKey, 'UninstallString', Uninstaller) then
    Uninstaller := '';
  Uninstaller := RemoveQuotes(Trim(Uninstaller));
  UninstallerName := ExtractFileName(Uninstaller);
  if (CompareText(ExtractFileDir(Uninstaller), InstallDir) <> 0) or
    (Length(UninstallerName) <> 12) or
    (CompareText(Copy(UninstallerName, 1, 5), 'unins') <> 0) or
    (StrToIntDef(Copy(UninstallerName, 6, 3), -1) < 0) or
    (CompareText(ExtractFileExt(UninstallerName), '.exe') <> 0) or
    not FileExists(Uninstaller) then
  begin
    UpgradeError('Setup could not find the older version''s uninstaller. Remove GPT Voice Windows from Windows Settings, then run Setup again.');
    Exit;
  end;

  if not WizardSilent and
    (MsgBox('Setup will close GPT Voice Windows and uninstall the older version.' + #13#10 + #13#10 +
      'Select Install on the next screen to finish updating. Continue?',
      mbConfirmation, MB_YESNO or MB_DEFBUTTON2) <> IDYES) then
    Exit;

  PreviousInstallDir := InstallDir;
  Result := RemoveOlderVersion(InstalledExe, Uninstaller);
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if (CurStep = ssPostInstall) and RestoreStartup then
    if not RegWriteStringValue(HKCU, StartupKey, StartupName,
      '"' + ExpandConstant('{app}\GPTVoiceWindows.exe') + '" --background') then
      Log('Could not restore the launch-at-sign-in setting.');
end;
