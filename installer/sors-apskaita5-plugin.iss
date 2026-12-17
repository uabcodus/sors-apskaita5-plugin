; Installs A5Plugin.dll into an existing Apskaita5 installation:
;   <Apskaita5 dir>\InvoiceAdapters\sors\A5Plugin.dll
; Build with build.ps1, which passes:
;   /DSourceDll=<path to A5Plugin.dll>   (required; its file version becomes the setup version)
;   /DSignToolName=sorssign /Ssorssign=... (optional; signs the setup and its uninstaller)

#ifndef SourceDll
  #error Pass /DSourceDll=<path to A5Plugin.dll>
#endif
#define FileVersion GetVersionNumbersString(SourceDll)
; The file version is the release version plus ".0" (Directory.Build.props).
#define AppVersion Copy(FileVersion, 1, RPos(".", FileVersion) - 1)
#define PluginSubDir "InvoiceAdapters\sors"

[Setup]
AppId={{F61780AA-3434-48B8-BB12-A26F4116B1C3}
AppName=sors sąskaitų importas Apskaita5 programai
AppVersion={#AppVersion}
AppVerName=sors sąskaitų importas Apskaita5 programai {#AppVersion}
AppPublisher=sors
VersionInfoVersion={#FileVersion}
VersionInfoDescription=sors invoice import plugin for Apskaita5
; {app} is the Apskaita5 directory; the plugin only ever writes below {app}\{#PluginSubDir}.
DefaultDirName={code:ApskaitaDir}
DirExistsWarning=no
AppendDefaultDirName=no
UsePreviousAppDir=no
DisableProgramGroupPage=yes
CreateUninstallRegKey=yes
UninstallDisplayName=sors sąskaitų importas Apskaita5 programai
; Apskaita5's own unins000.exe lives in {app}; keep ours apart.
UninstallFilesDir={app}\{#PluginSubDir}
PrivilegesRequired=admin
; No ArchitecturesInstallIn64BitMode: 32-bit install mode, like Apskaita5's installer, so
; HKLM resolves to the same WOW6432Node uninstall key Apskaita5 wrote.
CloseApplications=yes
RestartApplications=no
MinVersion=6.1sp1
OutputDir=..\artifacts
OutputBaseFilename=sors-apskaita5-plugin-{#AppVersion}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
#ifdef SignToolName
SignTool={#SignToolName}
SignedUninstaller=yes
#endif

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Messages]
SelectDirLabel3=Pasirinkite katalogą, kuriame įdiegta Apskaita5 (jame yra Apskaita5.exe).
SelectDirBrowseLabel=Įskiepis bus įdiegtas į šio katalogo poaplankį InvoiceAdapters\sors.

[Files]
Source: "{#SourceDll}"; DestDir: "{app}\{#PluginSubDir}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}\{#PluginSubDir}"; DestName: "LICENSE.txt"; Flags: ignoreversion
Source: "..\lib\apskaita5\LICENSE-Ms-PL.md"; DestDir: "{app}\{#PluginSubDir}"; DestName: "LICENSE-Ms-PL.txt"; Flags: ignoreversion

[UninstallDelete]
Type: dirifempty; Name: "{app}\{#PluginSubDir}"

[Code]
const
  ApskaitaUninstallKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\Apskaita5MD_is1';

function QueryInstallLocation(RootKey: Integer; var Dir: String): Boolean;
begin
  Result := RegQueryStringValue(RootKey, ApskaitaUninstallKey, 'InstallLocation', Dir)
    or RegQueryStringValue(RootKey, ApskaitaUninstallKey, 'Inno Setup: App Path', Dir);
  if Result then
  begin
    Dir := RemoveBackslashUnlessRoot(Trim(Dir));
    Result := Dir <> '';
  end;
end;

function ApskaitaDir(Param: String): String;
begin
  if QueryInstallLocation(HKLM, Result) then exit;
  if IsWin64 and QueryInstallLocation(HKLM64, Result) then exit;
  if QueryInstallLocation(HKCU, Result) then exit;
  Result := ExpandConstant('{pf32}\Apskaita5');
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if (CurPageID = wpSelectDir) and not FileExists(AddBackslash(WizardDirValue) + 'Apskaita5.exe') then
    Result := MsgBox('Kataloge ' + WizardDirValue + ' nerasta Apskaita5.exe.' + #13#10 +
      'Ar tikrai įdiegti įskiepį čia?', mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES;
end;
