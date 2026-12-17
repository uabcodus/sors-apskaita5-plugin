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
; Shown only when Apskaita5 is not where its installer puts it (ShouldSkipPage); Next starts the search.
DisableWelcomePage=no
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
WelcomeLabel1=Apskaita5 nerasta įprastoje vietoje
WelcomeLabel2=Paspauskite „Next“ ir diegimo programa paieškos Apskaita5 C: diske. Tai gali užtrukti iki minutės.%n%nNeradus katalogą galėsite nurodyti patys.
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
  SearchDepth = 10;
  SearchSeconds = 60;
  AttributeDirectory = $10;
  AttributeReparsePoint = $400;

var
  SearchPage: TOutputMarqueeProgressWizardPage;

function GetTickCount: DWORD;
external 'GetTickCount@kernel32.dll stdcall';

function HasApskaita(Dir: String): Boolean;
begin
  Result := FileExists(AddBackslash(Dir) + 'Apskaita5.exe');
end;

function QueryInstallLocation(RootKey: Integer; var Dir: String): Boolean;
begin
  Result := RegQueryStringValue(RootKey, ApskaitaUninstallKey, 'InstallLocation', Dir)
    or RegQueryStringValue(RootKey, ApskaitaUninstallKey, 'Inno Setup: App Path', Dir);
  if Result then
  begin
    Dir := RemoveBackslashUnlessRoot(Trim(Dir));
    Result := (Dir <> '') and HasApskaita(Dir);
  end;
end;

function ApskaitaDir(Param: String): String;
begin
  if QueryInstallLocation(HKLM, Result) then exit;
  if IsWin64 and QueryInstallLocation(HKLM64, Result) then exit;
  if QueryInstallLocation(HKCU, Result) then exit;
  Result := ExpandConstant('{pf32}\Apskaita5');
end;

{ Breadth first, so a copy near the root wins over one deep in a backup. Links are not followed. }
function SearchApskaita(Root: String): String;
var
  Level, Next: TStringList;
  Found: TFindRec;
  Started: DWORD;
  Depth, I: Integer;
begin
  Result := '';
  Started := GetTickCount;
  Level := TStringList.Create;
  Next := TStringList.Create;
  try
    Level.Add(RemoveBackslash(Root));
    for Depth := 0 to SearchDepth do
    begin
      for I := 0 to Level.Count - 1 do
      begin
        if I mod 50 = 0 then
        begin
          SearchPage.SetText('Ieškoma Apskaita5...', Level[I] + '\');
          SearchPage.Animate;
          if GetTickCount - Started > SearchSeconds * 1000 then exit;
        end;
        if HasApskaita(Level[I] + '\') then
        begin
          Result := Level[I];
          exit;
        end;
        if (Depth < SearchDepth) and FindFirst(Level[I] + '\*', Found) then
        try
          repeat
            if (Found.Attributes and AttributeDirectory <> 0) and (Found.Attributes and AttributeReparsePoint = 0)
              and (Found.Name <> '.') and (Found.Name <> '..') and (Found.Name[1] <> '$')
              and (CompareText(Level[I] + '\' + Found.Name, ExpandConstant('{win}')) <> 0) then
              Next.Add(Level[I] + '\' + Found.Name);
          until not FindNext(Found);
        finally
          FindClose(Found);
        end;
      end;
      Level.Assign(Next);
      Next.Clear;
    end;
  finally
    Level.Free;
    Next.Free;
  end;
end;

procedure InitializeWizard;
begin
  SearchPage := CreateOutputMarqueeProgressPage('Apskaita5 paieška', 'Ieškomas katalogas, kuriame įdiegta Apskaita5.');
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := (PageID = wpWelcome) and HasApskaita(WizardDirValue);
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var
  Dir: String;
begin
  Result := True;
  if (CurPageID = wpWelcome) and not HasApskaita(WizardDirValue) then
  begin
    SearchPage.Show;
    try
      Dir := SearchApskaita(ExpandConstant('{sd}'));
    finally
      SearchPage.Hide;
    end;
    if Dir <> '' then
      WizardForm.DirEdit.Text := Dir
    else
      WizardForm.SelectDirLabel.Caption := 'Apskaita5 nerasta. Nurodykite katalogą, kuriame ji įdiegta (jame yra Apskaita5.exe).';
  end;
  if (CurPageID = wpSelectDir) and not HasApskaita(WizardDirValue) then
    Result := MsgBox('Kataloge ' + WizardDirValue + ' nerasta Apskaita5.exe.' + #13#10 +
      'Ar tikrai įdiegti įskiepį čia?', mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES;
end;
