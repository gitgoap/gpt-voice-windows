[Setup]
AppId={{230278AC-A621-455F-8684-35FF17441F35}
AppName=GPT Voice Windows
AppVersion={#AppVersion}
AppPublisher=gitgoap
AppPublisherURL=https://github.com/gitgoap/gpt-voice-windows
VersionInfoVersion={#AppVersion}
VersionInfoCompany=gitgoap
VersionInfoCopyright=Windows port copyright (c) 2026 gitgoap
DefaultDirName={localappdata}\Programs\GPT Voice Windows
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
