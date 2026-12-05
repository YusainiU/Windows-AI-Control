; Development prototype. Build only from a reviewed checkout.
[Setup]
AppId=WindowsAIControlConsumerBootstrap
AppName=Windows AI Control
AppVersion=0.1.0-beta.2-dev
DefaultDirName={localappdata}\Windows-AI-Control-Setup
PrivilegesRequired=lowest
CreateAppDir=no
Uninstallable=no
DisableDirPage=yes
DisableProgramGroupPage=yes
OutputBaseFilename=Windows-AI-Control-Setup
WizardStyle=modern
Compression=lzma2
SolidCompression=yes
[Files]
Source: "..\windows-ai-control.ps1"; DestDir: "{tmp}\wac"; Flags: deleteafterinstall
Source: "..\Windows-AI-Control-GUI.ps1"; DestDir: "{tmp}\wac"; Flags: deleteafterinstall
Source: "..\Launch-GUI.cmd"; DestDir: "{tmp}\wac"; Flags: deleteafterinstall
Source: "..\Setup.cmd"; DestDir: "{tmp}\wac"; Flags: deleteafterinstall
Source: "..\Setup-GUI.ps1"; DestDir: "{tmp}\wac"; Flags: deleteafterinstall
Source: "..\VERSION"; DestDir: "{tmp}\wac"; Flags: deleteafterinstall
Source: "..\README.md"; DestDir: "{tmp}\wac"; Flags: deleteafterinstall
Source: "..\LICENSE"; DestDir: "{tmp}\wac"; Flags: deleteafterinstall
Source: "..\CHANGELOG.md"; DestDir: "{tmp}\wac"; Flags: deleteafterinstall
Source: "..\config\*"; DestDir: "{tmp}\wac\config"; Flags: recursesubdirs createallsubdirs deleteafterinstall
Source: "..\modules\*"; DestDir: "{tmp}\wac\modules"; Flags: recursesubdirs createallsubdirs deleteafterinstall
Source: "..\scripts\*"; DestDir: "{tmp}\wac\scripts"; Flags: recursesubdirs createallsubdirs deleteafterinstall
Source: "..\tests\*"; DestDir: "{tmp}\wac\tests"; Flags: recursesubdirs createallsubdirs deleteafterinstall
Source: "..\docs\*"; DestDir: "{tmp}\wac\docs"; Flags: recursesubdirs createallsubdirs deleteafterinstall
[Code]
procedure CurStepChanged(CurStep: TSetupStep);
var ResultCode: Integer;
begin
  if CurStep = ssPostInstall then begin
    if not Exec(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'), '-NoProfile -STA -File "' + ExpandConstant('{tmp}\wac\scripts\Install-Consumer.ps1') + '"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
      RaiseException('Could not start installation.');
    if ResultCode = 2 then
      RaiseException('Update cancelled; existing installation retained.');
    if ResultCode <> 0 then
      RaiseException('Installation did not complete. See the setup error and existing installation status.');
  end;
end;
