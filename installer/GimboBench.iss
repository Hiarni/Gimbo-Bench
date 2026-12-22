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
; Sensor-Helfer: in CurUninstallStepChanged, denn ein Check hier würde schon beim Installieren ausgewertet (Helfer kommt meist erst später)

[Code]
// Name der Aufgabe wie SensorSetup.TaskName: Zeichen ausser Buchstaben, Ziffern, - _ . werden zu _ (Nicht-ASCII bleibt, wie char.IsLetter)
function SafeName(S: String): String;
var
  I: Integer;
  C: Char;
begin
  Result := S;
  for I := 1 to Length(Result) do
  begin
    C := Result[I];
    if not (((C >= 'a') and (C <= 'z')) or ((C >= 'A') and (C <= 'Z')) or ((C >= '0') and (C <= '9'))
            or (C = '-') or (C = '_') or (C = '.') or (Ord(C) >= 128)) then
      Result[I] := '_';
  end;
end;

// nur wenn dieses Konto eine eigene Aufgabe hat: sonst fragte das Deinstallieren umsonst nach Adminrechten
function SensorHelperInstalled: Boolean;
var
  Rc: Integer;
begin
  Result := DirExists(ExpandConstant('{commonpf64}\Gimbo Bench\Sensoren'))
    and Exec(ExpandConstant('{sys}\schtasks.exe'), '/query /tn "\Gimbo Bench\Sensoren (' + SafeName(ExpandConstant('{username}')) + ')"',
             '', SW_HIDE, ewWaitUntilTerminated, Rc)
    and (Rc = 0);
end;

// Sensor-Helfer entfernen, nur wenn eingerichtet: fragt einmal nach Adminrechten
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Rc: Integer;
begin
  if (CurUninstallStep = usUninstall) and SensorHelperInstalled then
    ShellExec('runas', ExpandConstant('{app}\{#AppExe}'), '--uninstall-sensors --user "' + ExpandConstant('{username}') + '"',
              '', SW_SHOWNORMAL, ewWaitUntilTerminated, Rc);
end;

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
