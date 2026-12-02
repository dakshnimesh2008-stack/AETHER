; Build:  iscc /DAppVersion=1.0.0 installer\AETHER.iss   (expects publish output in publish\win-x64)
#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
[Setup]
AppId={{B4D1F7A2-6E0C-4C58-9A53-AE7B3C00A001}
AppName=AETHER
AppVersion={#AppVersion}
AppPublisher=AETHER
AppComments=Your Desktop. Your Atmosphere.
DefaultDirName={autopf}\AETHER
DefaultGroupName=AETHER
UninstallDisplayIcon={app}\AETHER.exe
SetupIconFile=..\src\Aether\Assets\aether.ico
WizardImageFile=wizard.bmp
WizardSmallImageFile=wizard-small.bmp
OutputDir=..\dist
OutputBaseFilename=AETHER-Setup
Compression=lzma2/max
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
AppMutex=AETHER-SingleInstance-7f3c
WizardStyle=modern
DisableProgramGroupPage=yes

[Tasks]
Name: "desktopicon"; Description: "Create a &desktop shortcut"; Flags: unchecked
Name: "startup"; Description: "Start AETHER with Windows"; Flags: unchecked

[Files]
Source: "..\publish\win-x64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\AETHER"; Filename: "{app}\AETHER.exe"
Name: "{group}\Uninstall AETHER"; Filename: "{uninstallexe}"
Name: "{autodesktop}\AETHER"; Filename: "{app}\AETHER.exe"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "AETHER"; ValueData: """{app}\AETHER.exe"" --minimized"; Tasks: startup; Flags: uninsdeletevalue

[Run]
Filename: "{app}\AETHER.exe"; Description: "Launch AETHER"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM AETHER.exe"; Flags: runhidden; RunOnceId: "KillAether"

[Code]
procedure CurrentUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then
    if MsgBox('Also delete AETHER settings, library, thumbnails and downloaded videos?' + #13#10 +
              'Your own video files are never touched.', mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
      DelTree(ExpandConstant('{localappdata}\AETHER'), True, True, True);
end;
