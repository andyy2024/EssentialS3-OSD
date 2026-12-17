; Installer of Monitor Control Panel, made with Inno Setup 6 (https://jrsoftware.org/isinfo.php).
; Build it with: powershell -ExecutionPolicy Bypass -File build.ps1 -Installer

#define Exe "EssentialS3-OSD.exe"
#define Name "Monitor Control Panel"
#define Version GetStringFileInfo("..\dist\" + Exe, "ProductVersion")

[Setup]
; Never change AppId: it's how a new version finds the one that's installed.
AppId={{3D0B6C2E-7C0F-4B57-9B7E-51A0E6B0F3D3}
AppName={#Name}
AppVersion={#Version}
AppPublisher=andyy2024
AppPublisherURL=https://github.com/andyy2024/EssentialS3-OSD
VersionInfoVersion={#Version}
OutputDir=..\dist
OutputBaseFilename=EssentialS3-OSD-Setup
SetupIconFile=..\assets\icon.ico
UninstallDisplayName={#Name}
UninstallDisplayIcon={app}\{#Exe}
MinVersion=10.0
ArchitecturesInstallIn64BitMode=x64compatible
Compression=lzma2
SolidCompression=yes

; All users: C:\Program Files. Only me: %LOCALAPPDATA%\Programs. InitializeSetup asks which one: Inno Setup has its own
; question for this ("dialog"), but it comes before the language.
DefaultDirName={autopf}\EssentialS3-OSD
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=commandline

WizardStyle=modern dynamic
WizardSmallImageFile=..\assets\icon.png
WizardSmallImageFileDynamicDark=..\assets\icon.png
ShowLanguageDialog=yes
DisableWelcomePage=yes
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=yes
; PrepareToInstall closes the app.
CloseApplications=no

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"

[Messages]
; The page with the "Start with Windows" box is the last one before installing.
en.WizardSelectTasks=Ready to Install
en.SelectTasksDesc=Setup is now ready to install {#Name}.
en.SelectTasksLabel2=Click Install to continue.
es.WizardSelectTasks=Listo para instalar
es.SelectTasksDesc=Todo está listo para instalar {#Name}.
es.SelectTasksLabel2=Haga clic en Instalar para continuar.

; Also shown after one of the Leftover messages below, so it doesn't claim that everything was removed.
en.UninstalledAll=%1 was uninstalled.
es.UninstalledAll=%1 se desinstaló.

[CustomMessages]
en.StartWithWindows=Start with Windows
es.StartWithWindows=Iniciar con Windows
en.LeftoverTitle=One file is still in use
es.LeftoverTitle=Un archivo sigue en uso
en.LeftoverRestart=Windows will delete it the next time you restart the PC. It's in this folder:%n%n%1
es.LeftoverRestart=Windows lo eliminará la próxima vez que reinicies el PC. Está en esta carpeta:%n%n%1
en.LeftoverManual=It couldn't be deleted. Close the program that is using it, or restart the PC, and then delete this folder:%n%n%1
es.LeftoverManual=No se pudo eliminar. Cierra el programa que lo está usando, o reinicia el PC, y luego elimina esta carpeta:%n%n%1
en.OpenFolder=Open the folder
es.OpenFolder=Abrir la carpeta
en.Close=Close
es.Close=Cerrar

[Tasks]
Name: "startup"; Description: "{cm:StartWithWindows}"

[Files]
Source: "..\dist\{#Exe}"; DestDir: "{app}"; Flags: ignoreversion uninsneveruninstall
; uninsneveruninstall: RemoveApp deletes it, to be able to retry and to say where it is if that fails.

[Icons]
Name: "{autoprograms}\{#Name}"; Filename: "{app}\{#Exe}"; Parameters: "--panel"

[Registry]
; HKA is HKLM when installing for all users and HKCU otherwise. The app reads both values: see Startup.cs and Lang.cs.
Root: HKA; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "EssentialS3-OSD"; ValueData: """{app}\{#Exe}"" --startup"; Tasks: startup
Root: HKA; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "EssentialS3-OSD"; Flags: deletevalue; Tasks: not startup
Root: HKA; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "EssentialS3-OSD"; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\EssentialS3-OSD"; ValueType: string; ValueName: "Language"; ValueData: "{language}"; Flags: uninsdeletekey

[Run]
Filename: "{app}\{#Exe}"; Parameters: "--installed --panel"; Description: "{cm:LaunchProgram,{#Name}}"; Flags: nowait postinstall skipifsilent

[Code]
const
  UninstallKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{#SetupSetting("AppId")}_is1';

{ Windows' own function: Inno Setup's Exec and ShellExec refuse to start Setup itself. }
function ShellExecute(Wnd: HWND; Verb, FileName, Params, Dir: String; Show: Integer): UINT_PTR;
  external 'ShellExecuteW@shell32.dll stdcall';
function GetCurrentProcessId: DWORD;
  external 'GetCurrentProcessId@kernel32.dll stdcall';
function ProcessIdToSessionId(ProcessId: DWORD; var SessionId: DWORD): BOOL;
  external 'ProcessIdToSessionId@kernel32.dll stdcall';

var
  SessionsToReopen: TArrayOfInteger;

function HasParam(Name: String): Boolean;
var
  I: Integer;
begin
  Result := False;
  for I := 1 to ParamCount do
    if CompareText(ParamStr(I), Name) = 0 then Result := True;
end;

{ Asks who to install for. "All users" starts Setup again in that mode, and that one asks for admin permission. }
function InitializeSetup: Boolean;
var
  Buttons: TArrayOfString;
  Code: Integer;
begin
  Result := True;
  if WizardSilent or IsAdminInstallMode or HasParam('/CURRENTUSER') then Exit;
  if RegKeyExists(HKCU, ExpandConstant(UninstallKey)) then Exit; { updating: same place as before }

  SetArrayLength(Buttons, 2);
  Buttons[0] := SetupMessage(msgPrivilegesRequiredOverrideAllUsersRecommended);
  Buttons[1] := SetupMessage(msgPrivilegesRequiredOverrideCurrentUser);
  case TaskDialogMsgBox(SetupMessage(msgPrivilegesRequiredOverrideInstruction),
      FmtMessage(SetupMessage(msgPrivilegesRequiredOverrideText2), ['{#Name}']), mbConfirmation, MB_YESNOCANCEL, Buttons, IDYES) of
    IDYES:
      begin
        Code := ShellExecute(0, '', ExpandConstant('{srcexe}'), '/ALLUSERS /LANG=' + ActiveLanguage, '', SW_SHOWNORMAL);
        if Code <= 32 then MsgBox(SysErrorMessage(Code), mbCriticalError, MB_OK);
        Result := False;
      end;
    IDCANCEL: Result := False;
  end;
end;

{ Closes the app, also in other profiles when installing for all users. It saves its settings as they change. }
procedure CloseApp;
var
  ResultCode: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM {#Exe}', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Sleep(500);
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if CurPageID = wpSelectTasks then WizardForm.NextButton.Caption := SetupMessage(msgButtonInstall);
end;

{ Windows sessions, other than this one, where the app is running: one for each profile that is signed in. }
function OtherSessions: TArrayOfInteger;
var
  Wmi, Processes, Process: Variant;
  Own: DWORD;
  I, Session: Integer;
begin
  SetArrayLength(Result, 0);
  if not ProcessIdToSessionId(GetCurrentProcessId, Own) then Exit;
  Wmi := CreateOleObject('WbemScripting.SWbemLocator');
  Wmi := Wmi.ConnectServer('.', 'root\cimv2');
  Processes := Wmi.ExecQuery('SELECT SessionId FROM Win32_Process WHERE Name = ''{#Exe}''');
  for I := 0 to Processes.Count - 1 do
  begin
    Process := Processes.ItemIndex(I);
    Session := Process.SessionId;
    if Session = Own then Continue;
    SetArrayLength(Result, GetArrayLength(Result) + 1);
    Result[GetArrayLength(Result) - 1] := Session;
  end;
end;

{ Opens the app in SessionsToReopen. Only Windows can start a program in another profile's session, so it's done with a
  scheduled task for the Users group, which is deleted right after. }
procedure ReopenApp;
var
  Service, Folder, Definition, Action, Task: Variant;
  I: Integer;
begin
  Service := CreateOleObject('Schedule.Service');
  Service.Connect;
  Definition := Service.NewTask(0);
  Definition.Principal.GroupId := 'S-1-5-32-545';
  Definition.Principal.LogonType := 4; { TASK_LOGON_GROUP }
  { A task's defaults are for background jobs: they'd close the app after 3 days or on battery, and allow only one copy. }
  Definition.Settings.ExecutionTimeLimit := 'PT0S';
  Definition.Settings.DisallowStartIfOnBatteries := False;
  Definition.Settings.StopIfGoingOnBatteries := False;
  Definition.Settings.Priority := 5;
  Definition.Settings.MultipleInstances := 0; { TASK_INSTANCES_PARALLEL }
  Action := Definition.Actions.Create(0);
  Action.Path := ExpandConstant('{app}\{#Exe}');

  Folder := Service.GetFolder('\');
  Task := Folder.RegisterTaskDefinition('{#Name} Setup', Definition, 6, Unassigned, Unassigned, 4); { 6 = create or update }
  try
    for I := 0 to GetArrayLength(SessionsToReopen) - 1 do
      Task.RunEx(Unassigned, 4, SessionsToReopen[I], ''); { 4 = TASK_RUN_USE_SESSION_ID }
    for I := 1 to 10 do
      if GetArrayLength(OtherSessions) < GetArrayLength(SessionsToReopen) then Sleep(500);
  finally
    Folder.DeleteTask('{#Name} Setup', 0);
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  try
    if IsAdminInstallMode then SessionsToReopen := OtherSessions;
  except
    Log(GetExceptionMessage);
  end;
  CloseApp;
end;

{ In this session, the box in the last page opens it. }
procedure CurStepChanged(CurStep: TSetupStep);
begin
  if (CurStep <> ssPostInstall) or (GetArrayLength(SessionsToReopen) = 0) then Exit;
  try
    ReopenApp;
  except
    Log(GetExceptionMessage); { it will start the next time they sign in }
  end;
end;

{ Deletes the app, retrying for 5 seconds in case something like an antivirus has it open. }
function RemoveApp: Boolean;
var
  I: Integer;
begin
  for I := 1 to 10 do
  begin
    Result := DeleteFile(ExpandConstant('{app}\{#Exe}')) or not FileExists(ExpandConstant('{app}\{#Exe}'));
    if Result then Exit;
    Sleep(500);
  end;
end;

{ Makes Windows delete the app at the next restart, which only an admin can do. It's renamed first: with its own name,
  Windows would delete the new copy if the user installed the app again before restarting. }
function RemoveAtRestart: Boolean;
var
  OldName: String;
begin
  Result := False;
  OldName := GenerateUniqueName(ExpandConstant('{app}'), '.old');
  if not IsAdminInstallMode or not RenameFile(ExpandConstant('{app}\{#Exe}'), OldName) then Exit;
  try
    RestartReplace(OldName, '');
    RestartReplace(ExpandConstant('{app}'), ''); { only deleted if it's empty }
    Result := True;
  except
    Log(GetExceptionMessage);
  end;
end;

procedure ShowLeftover(AtRestart: Boolean);
var
  Buttons: TArrayOfString;
  Code: Integer;
begin
  if AtRestart then
  begin
    SetArrayLength(Buttons, 1);
    Buttons[0] := CustomMessage('Close');
    TaskDialogMsgBox(CustomMessage('LeftoverTitle'), FmtMessage(CustomMessage('LeftoverRestart'), [ExpandConstant('{app}')]),
      mbInformation, MB_OK, Buttons, 0);
    Exit;
  end;
  SetArrayLength(Buttons, 2);
  Buttons[0] := CustomMessage('OpenFolder');
  Buttons[1] := CustomMessage('Close');
  if TaskDialogMsgBox(CustomMessage('LeftoverTitle'), FmtMessage(CustomMessage('LeftoverManual'), [ExpandConstant('{app}')]),
      mbError, MB_YESNO, Buttons, 0) = IDYES then
    ShellExec('', ExpandConstant('{app}'), '', '', SW_SHOWNORMAL, ewNoWait, Code);
end;

var
  Removed, AtRestart: Boolean;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
  begin
    CloseApp;
    Removed := RemoveApp;
    if not Removed then AtRestart := RemoveAtRestart;
  end;
  if CurUninstallStep = usPostUninstall then
  begin
    RemoveDir(ExpandConstant('{app}')); { does nothing if something is left in it }
    if not Removed and not UninstallSilent then ShowLeftover(AtRestart);
  end;
end;
