; Interim consumer beta. Build from an exact reviewed commit.
[Setup]
AppId=WindowsAIControlConsumerBootstrap
AppName=Windows AI Control
AppVersion=0.1.0-beta.3
AppPublisher=Windows AI Control Project
VersionInfoVersion=0.1.0.3
VersionInfoProductVersion=0.1.0.3
VersionInfoProductTextVersion=0.1.0-beta.3
SetupLogging=yes
DefaultDirName={localappdata}\Windows-AI-Control-Setup
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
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
Source: "..\docs\consumer-installation-guide.md"; DestDir: "{tmp}\wac\docs"; Flags: deleteafterinstall
Source: "..\docs\beta-installation-faq.md"; DestDir: "{tmp}\wac\docs"; Flags: deleteafterinstall
Source: "..\docs\technical-reference.md"; DestDir: "{tmp}\wac\docs"; Flags: deleteafterinstall
Source: "..\docs\plain-language-policies.md"; DestDir: "{tmp}\wac\docs"; Flags: deleteafterinstall
Source: "..\docs\release-notes-v0.1.0-beta.1.md"; DestDir: "{tmp}\wac\docs"; Flags: deleteafterinstall
Source: "..\native-preview\*"; DestDir: "{tmp}\wac\native-preview"; Flags: recursesubdirs createallsubdirs deleteafterinstall
[Code]
var UpdateConfirmed: Boolean;

function InitializeSetup(): Boolean;
begin
  Result := False;
  if WizardSilent then begin
    Log('Silent installation is unsupported.');
    exit;
  end;
  if IsAdmin then begin
    MsgBox('Please close Setup and open it normally, without Run as administrator.', mbInformation, MB_OK);
    exit;
  end;
  Result := True;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if CurPageID = wpReady then begin
    UpdateConfirmed := False;
    if DirExists(ExpandConstant('{localappdata}\Windows-AI-Control-App')) or
      DirExists(ExpandConstant('{localappdata}\Windows-AI-Control-App.update-pending')) then begin
      UpdateConfirmed := MsgBox('Close Windows AI Control and disable scheduled monitoring before updating. Continue?', mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES;
      Result := UpdateConfirmed;
      if not Result then Log('Update declined before installation.');
    end;
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  ResultCode: Integer;
  Arguments: String;
begin
  if CurStep = ssPostInstall then begin
    Arguments := '-NoProfile -STA -File "' + ExpandConstant('{tmp}\wac\scripts\Install-Consumer.ps1') + '"';
    if UpdateConfirmed then Arguments := Arguments + ' -UpdateConfirmed';
    if not Exec(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'), Arguments, '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
      RaiseException('Could not start installation.');
    if ResultCode = 2 then begin
      Log('Update declined in the application installer.');
      exit;
    end;
    if ResultCode <> 0 then
      RaiseException('Installation did not complete. Review the Windows AI Control setup log in your local AppData folder and check the installed version.');
  end;
end;
