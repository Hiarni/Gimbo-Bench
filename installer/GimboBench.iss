; Gimbo Bench Setup (Inno Setup 6), gebaut im Workflow: iscc /DAppVersion=<Version> /DSourceDir=..\publish
; Die AppId steht auch in app\src\GimboBench.App\Services\InstallInfo.cs.

#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\publish"
#endif
#define AppName "Gimbo Bench"
#define AppExe "Gimbo Bench.exe"
#define RepoUrl "https://github.com/Hiarni/Gimbo-Bench"

[Setup]
AppId={{1474532A-E10D-40DC-8490-9DE6FEB237C1}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=Hiarni
AppPublisherURL=https://github.com/Hiarni
AppSupportURL={#RepoUrl}/issues
AppUpdatesURL={#RepoUrl}/releases
AppCopyright=Copyright (c) 2026 Hiarni
VersionInfoVersion={#AppVersion}
VersionInfoDescription={#AppName} Setup
; pro Benutzer, damit sich Gimbo Bench selbst aktualisieren kann; /ALLUSERS installiert nach „Programme“
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=commandline
DefaultDirName={autopf}\{#AppName}
DisableProgramGroupPage=yes
DisableDirPage=auto
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
WizardStyle=modern
SetupIconFile=..\app\src\GimboBench.App\Assets\GimboBench.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
OutputDir=..\setup-out
OutputBaseFilename=Gimbo-Bench-Setup
Compression=lzma2/max
SolidCompression=yes
; schließt ein laufendes Gimbo Bench (auch im Infobereich)
CloseApplications=force
RestartApplications=no
ShowLanguageDialog=auto

[Languages]
Name: "de"; MessagesFile: "compiler:Languages\German.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[CustomMessages]
de.RemoveWorlds=Auch die heruntergeladene 3D-Welt löschen (Wildwerk, mehrere GB)?%n%n%1%n%nErgebnisse und Einstellungen bleiben in jedem Fall. Eine portable Kopie von Gimbo Bench nutzt denselben Ordner.
en.RemoveWorlds=Also delete the downloaded 3D world (Wildwerk, several GB)?%n%n%1%n%nResults and settings are kept either way. A portable copy of Gimbo Bench uses the same folder.

[Files]
Source: "{#SourceDir}\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SourceDir}\LICENSE.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SourceDir}\THIRD-PARTY-NOTICES.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SourceDir}\LGPL-2.1.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
; laufendes Gimbo Bench beenden und den Autostart-Eintrag entfernen. Ergebnisse und Einstellungen bleiben.
Filename: "{app}\{#AppExe}"; Parameters: "--deinstallieren"; Flags: runhidden waituntilterminated skipifdoesntexist; RunOnceId: "GimboAufraeumen"
; Sensor-Helfer entfernen: die App prüft selbst und fragt nur nach Adminrechten, wenn er für dieses Konto eingerichtet ist
; (ein Check: hier wertete Inno schon beim Installieren aus). Gleiche RunOnceId wie der Eintrag älterer Setups im angehängten Protokoll: läuft nur einer.
Filename: "{app}\{#AppExe}"; Parameters: "--sensoren-pruefen"; Flags: runhidden waituntilterminated skipifdoesntexist; RunOnceId: "GimboSensoren"

[InstallDelete]
; Reste eines abgestürzten Updates: sonst nähme der erste Start nach dem Setup die frisch installierte Version zurück
Type: files; Name: "{app}\{#AppExe}.pruefen"
Type: files; Name: "{app}\{#AppExe}.old"

[UninstallDelete]
; Reste eines Updates aus dem Programm heraus
Type: files; Name: "{app}\{#AppExe}.old"
Type: files; Name: "{app}\{#AppExe}.new"
Type: files; Name: "{app}\{#AppExe}.old.*"
Type: files; Name: "{app}\{#AppExe}.pruefen"
; abgebrochene Update-Downloads und Schreibtest-Reste, sonst bliebe der Ordner stehen
Type: files; Name: "{app}\.gimbo-update-*"
Type: files; Name: "{app}\.gimbo-schreibtest-*"
; entpackte Laufzeit-Dateien der EXE, Ordner heißt wie die EXE ohne Endung
Type: filesandordirs; Name: "{%TEMP}\.net\Gimbo Bench"
; .NET nimmt zuerst TMP (meist derselbe Ordner wie TEMP)
Type: filesandordirs; Name: "{%TMP|{%TEMP}}\.net\Gimbo Bench"

[Code]
procedure CurUninstallStepChanged(Step: TUninstallStep);
var
  Worlds: String;
begin
  if Step <> usPostUninstall then Exit;
  Worlds := ExpandConstant('{localappdata}\Gimbo Bench\worlds');
  RemoveDir(Worlds + '\.download'); { bleibt nach dem Entfernen der Welt leer zurück }
  { RemoveDir löscht nur einen leeren Ordner. Still (Update-Werkzeuge) nie ungefragt löschen. }
  if not DirExists(Worlds) or RemoveDir(Worlds) or UninstallSilent then Exit;
  if MsgBox(FmtMessage(CustomMessage('RemoveWorlds'), [Worlds]), mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
    DelTree(Worlds, True, True, True);
end;
