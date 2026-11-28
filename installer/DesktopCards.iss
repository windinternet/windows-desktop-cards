#ifndef AppVersion
  #error AppVersion must be supplied by the release script
#endif
#ifndef PublishDir
  #error PublishDir must be supplied by the release script
#endif

[Setup]
AppId=DesktopCards.Windows
AppName=Desktop Cards
AppVersion={#AppVersion}
AppPublisher=Desktop Cards
DefaultDirName={localappdata}\Programs\DesktopCards
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
MinVersion=10.0.22000
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
UninstallDisplayIcon={app}\DesktopCards.exe
AppMutex=Local\AnyThing.DesktopCards
SetupIconFile=..\src\DesktopCards\Assets\DesktopCards.ico
OutputBaseFilename=DesktopCards-setup
WizardStyle=modern
Compression=lzma2
SolidCompression=yes

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\Desktop Cards"; Filename: "{app}\DesktopCards.exe"

[Run]
Filename: "{app}\DesktopCards.exe"; Description: "{cm:LaunchProgram,Desktop Cards}"; Flags: nowait postinstall skipifsilent

[Code]
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  RunKey, Command: String;
begin
  if CurUninstallStep = usUninstall then
  begin
    RunKey := 'Software\Microsoft\Windows\CurrentVersion\Run';
    if RegQueryStringValue(HKCU, RunKey, 'DesktopCards', Command) and
       (CompareText(Command, '"' + ExpandConstant('{app}\DesktopCards.exe') + '"') = 0) then
      RegDeleteValue(HKCU, RunKey, 'DesktopCards');
  end;
end;
