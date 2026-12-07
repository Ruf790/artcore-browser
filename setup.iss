; ArtCore Browser installer — Inno Setup 6.3+
; Build: run build.bat (dotnet publish first, then this script). The program brings its own Chromium (CEF).
; Expects the published program in dist\ArtCoreBrowser\.

#define AppName      "ArtCore Browser"
#define AppVersion   "3.1.0"
#define AppPublisher "ArtCore"
#define AppURL       "https://github.com/Ruf790/artcore-browser"
#define AppExe       "ArtCoreBrowser.exe"
#define ProgHtml     "ArtCoreBrowserHTML"
#define ProgUrl      "ArtCoreBrowserURL"
#define ClientKey    "Software\Clients\StartMenuInternet\ArtCoreBrowser"

[Setup]
; Never change AppId: Windows uses it to find the installed copy for updates/uninstall
AppId={{18763207-4B0B-47A2-8346-7D8C77A91451}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL={#AppURL}
AppSupportURL={#AppURL}
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
OutputDir=installer
OutputBaseFilename=ArtCoreBrowser-Setup-{#AppVersion}
SetupIconFile=assets\icon.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
AppCopyright=Copyright (C) 2026 Ruf790 — GNU GPL v3
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
AppMutex=ArtCoreBrowserMutex
CloseApplications=yes
RestartApplications=no
ShowLanguageDialog=auto
UsedUserAreasWarning=no
ChangesAssociations=yes

[Languages]
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
ru.GroupIntegration=Интеграция с Windows:
en.GroupIntegration=Windows integration:
ru.RegisterBrowser=Добавить в список браузеров Windows (чтобы его можно было сделать браузером по умолчанию)
en.RegisterBrowser=Add to the Windows list of browsers (so it can be made the default browser)
ru.HtmlDoc=Документ HTML ArtCore Browser
en.HtmlDoc=ArtCore Browser HTML Document
ru.UrlDoc=Адрес ArtCore Browser
en.UrlDoc=ArtCore Browser URL
ru.Description=Браузер на своём Chromium с блокировкой рекламы и вертикальными вкладками
en.Description=A browser on its own Chromium with ad blocking and vertical tabs

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"
Name: "registerbrowser"; Description: "{cm:RegisterBrowser}"; GroupDescription: "{cm:GroupIntegration}"

[Files]
Source: "dist\ArtCoreBrowser\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion
Source: "THIRD-PARTY.md"; DestDir: "{app}"; DestName: "THIRD-PARTY.txt"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"; AppUserModelID: "ArtCore.Browser"
Name: "{autoprograms}\{#AppName} InPrivate"; Filename: "{app}\{#AppExe}"; Parameters: "--private"; AppUserModelID: "ArtCore.Browser"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Registry]
; HKA = HKLM for "all users", HKCU for "just me".
; "Open with" entry
Root: HKA; Subkey: "Software\Classes\Applications\{#AppExe}"; ValueType: string; ValueName: "FriendlyAppName"; ValueData: "{#AppName}"; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\Classes\Applications\{#AppExe}\shell\open\command"; ValueType: string; ValueData: """{app}\{#AppExe}"" ""%1"""
; ProgIDs for web pages and links
Root: HKA; Subkey: "Software\Classes\{#ProgHtml}"; ValueType: string; ValueData: "{cm:HtmlDoc}"; Flags: uninsdeletekey; Tasks: registerbrowser
Root: HKA; Subkey: "Software\Classes\{#ProgHtml}\DefaultIcon"; ValueType: string; ValueData: "{app}\{#AppExe},0"; Tasks: registerbrowser
Root: HKA; Subkey: "Software\Classes\{#ProgHtml}\shell\open\command"; ValueType: string; ValueData: """{app}\{#AppExe}"" ""%1"""; Tasks: registerbrowser
Root: HKA; Subkey: "Software\Classes\{#ProgUrl}"; ValueType: string; ValueData: "{cm:UrlDoc}"; Flags: uninsdeletekey; Tasks: registerbrowser
Root: HKA; Subkey: "Software\Classes\{#ProgUrl}"; ValueType: string; ValueName: "URL Protocol"; ValueData: ""; Tasks: registerbrowser
Root: HKA; Subkey: "Software\Classes\{#ProgUrl}\DefaultIcon"; ValueType: string; ValueData: "{app}\{#AppExe},0"; Tasks: registerbrowser
Root: HKA; Subkey: "Software\Classes\{#ProgUrl}\shell\open\command"; ValueType: string; ValueData: """{app}\{#AppExe}"" ""%1"""; Tasks: registerbrowser
; the browser in Windows' Default apps
Root: HKA; Subkey: "{#ClientKey}"; ValueType: string; ValueData: "{#AppName}"; Flags: uninsdeletekey; Tasks: registerbrowser
Root: HKA; Subkey: "{#ClientKey}\DefaultIcon"; ValueType: string; ValueData: "{app}\{#AppExe},0"; Tasks: registerbrowser
Root: HKA; Subkey: "{#ClientKey}\shell\open\command"; ValueType: string; ValueData: """{app}\{#AppExe}"""; Tasks: registerbrowser
Root: HKA; Subkey: "{#ClientKey}\Capabilities"; ValueType: string; ValueName: "ApplicationName"; ValueData: "{#AppName}"; Tasks: registerbrowser
Root: HKA; Subkey: "{#ClientKey}\Capabilities"; ValueType: string; ValueName: "ApplicationDescription"; ValueData: "{cm:Description}"; Tasks: registerbrowser
Root: HKA; Subkey: "{#ClientKey}\Capabilities"; ValueType: string; ValueName: "ApplicationIcon"; ValueData: "{app}\{#AppExe},0"; Tasks: registerbrowser
Root: HKA; Subkey: "{#ClientKey}\Capabilities\StartMenu"; ValueType: string; ValueName: "StartMenuInternet"; ValueData: "ArtCoreBrowser"; Tasks: registerbrowser
Root: HKA; Subkey: "{#ClientKey}\Capabilities\FileAssociations"; ValueType: string; ValueName: ".htm"; ValueData: "{#ProgHtml}"; Tasks: registerbrowser
Root: HKA; Subkey: "{#ClientKey}\Capabilities\FileAssociations"; ValueType: string; ValueName: ".html"; ValueData: "{#ProgHtml}"; Tasks: registerbrowser
Root: HKA; Subkey: "{#ClientKey}\Capabilities\FileAssociations"; ValueType: string; ValueName: ".shtml"; ValueData: "{#ProgHtml}"; Tasks: registerbrowser
Root: HKA; Subkey: "{#ClientKey}\Capabilities\FileAssociations"; ValueType: string; ValueName: ".xhtml"; ValueData: "{#ProgHtml}"; Tasks: registerbrowser
Root: HKA; Subkey: "{#ClientKey}\Capabilities\FileAssociations"; ValueType: string; ValueName: ".svg"; ValueData: "{#ProgHtml}"; Tasks: registerbrowser
Root: HKA; Subkey: "{#ClientKey}\Capabilities\FileAssociations"; ValueType: string; ValueName: ".pdf"; ValueData: "{#ProgHtml}"; Tasks: registerbrowser
Root: HKA; Subkey: "{#ClientKey}\Capabilities\URLAssociations"; ValueType: string; ValueName: "http"; ValueData: "{#ProgUrl}"; Tasks: registerbrowser
Root: HKA; Subkey: "{#ClientKey}\Capabilities\URLAssociations"; ValueType: string; ValueName: "https"; ValueData: "{#ProgUrl}"; Tasks: registerbrowser
Root: HKA; Subkey: "Software\RegisteredApplications"; ValueType: string; ValueName: "{#AppName}"; ValueData: "{#ClientKey}\Capabilities"; Flags: uninsdeletevalue; Tasks: registerbrowser

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent
; silent update from the browser itself: start it again afterwards
Filename: "{app}\{#AppExe}"; Flags: nowait runasoriginaluser; Check: LaunchAfterSilent

[InstallDelete]
; an older Chromium goes away completely (its file names change between versions)
Type: filesandordirs; Name: "{app}\locales"
Type: filesandordirs; Name: "{app}\ui"

[UninstallDelete]
; Settings, favorites, passwords and the profile (%APPDATA% / %LOCALAPPDATA%\ArtCoreBrowser) are kept on purpose.
Type: filesandordirs; Name: "{app}"

[Code]
{ a silent update started by the browser itself runs it again afterwards, unless it was installed when the browser closed (/NOLAUNCH) }
function LaunchAfterSilent: Boolean;
begin
  Result := WizardSilent and (Pos('/NOLAUNCH', UpperCase(GetCmdTail)) = 0);
end;
