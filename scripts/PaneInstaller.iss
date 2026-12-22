#if VER < EncodeVer(7, 0, 0)
  #error Inno Setup 7 or newer is required for Pane's dark installer.
#endif
#ifndef PaneSourceDir
  #error PaneSourceDir must name the completed portable release folder.
#endif
#ifndef PaneOutputDir
  #error PaneOutputDir must name the installer output folder.
#endif
#ifndef PaneVersion
  #error PaneVersion must match the portable release version.
#endif
#ifndef PaneProgressAssets
  #error PaneProgressAssets must name the rendered progress bitmap sheet.
#endif

[Setup]
AppId={{8D06FCBA-5ACB-46B1-B76E-B84C2911559A}
AppName=Pane
AppVersion={#PaneVersion}
AppPublisher=Zeigler Studios
AppPublisherURL=https://github.com/yeawrongperson/Pane
AppSupportURL=https://github.com/yeawrongperson/Pane/issues
AppUpdatesURL=https://github.com/yeawrongperson/Pane/releases
#ifdef PaneDesignPreview
DefaultDirName={#PaneDesignPreview}\NoInstall
UsePreviousAppDir=no
#else
DefaultDirName={localappdata}\Programs\Pane
#endif
DefaultGroupName=Pane
DisableProgramGroupPage=yes
DisableWelcomePage=no
DisableDirPage=no
Uninstallable=yes
CreateUninstallRegKey=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
WizardStyle=modern dark polar includetitlebar hidebevels
WizardBackColor=$2D2420
WizardImageBackColor=$2D2420
WizardSizePercent=140,135
WizardResizable=no
LicenseFile=..\LICENSE
InfoBeforeFile=PaneInstallerInfo.txt
OutputDir={#PaneOutputDir}
OutputBaseFilename=Pane-{#PaneVersion}-win-x64-Setup
SetupIconFile=..\src\Wallflow\Assets\Pane.ico
UninstallDisplayIcon={app}\Pane.exe
UninstallDisplayName=Pane
Compression=lzma2/fast
SolidCompression=yes
CloseApplications=yes
CloseApplicationsFilter=Pane.exe,Pane Runtime Setup.exe,Pane Setup.exe
RestartApplications=no
VersionInfoVersion={#GetFileVersion(PaneSourceDir + "\Pane.exe")}

[Tasks]
Name: desktopicon; Description: "Create a desktop shortcut"; Flags: unchecked

[Dirs]
; Reinstalls can start with an existing empty folder. Remove it on uninstall
; once owned files are gone, while preserving any unrelated user files.
Name: "{app}"; Flags: uninsalwaysuninstall

[Files]
Source: "{#PaneProgressAssets}"; DestName: "PaneProgressFrames.bmp"; Flags: dontcopy
#ifndef PaneDesignPreview
; Keep the small helper first so prerequisites can run before extracting Pane.
Source: "{#PaneSourceDir}\Pane Runtime Setup.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PaneSourceDir}\Pane.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion
Source: "{#PaneSourceDir}\THIRD_PARTY_NOTICES.md"; DestDir: "{app}"; Flags: ignoreversion
#else
; A small, abort-before-install fixture for actual native-control rendering.
Source: "..\LICENSE"; DestName: "Pane-License-Preview.txt"; Flags: dontcopy
Source: "PaneInstallerInfo.txt"; Flags: dontcopy
#endif

[InstallDelete]
; Remove the previous name of Pane's owned runtime helper during an upgrade.
Type: files; Name: "{app}\Pane Setup.exe"

[Icons]
Name: "{group}\Pane"; Filename: "{app}\Pane.exe"; WorkingDir: "{app}"
Name: "{autodesktop}\Pane"; Filename: "{app}\Pane.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\Pane.exe"; Description: "Open Pane"; WorkingDir: "{app}"; Flags: nowait postinstall skipifsilent

[Code]
var
  PrerequisitesReady: Boolean;
  RemoveSavedData: Boolean;

#include "PaneInstallerMaintenance.iss"
#include "PaneInstallerSkin.iss"

function InstallFolderIsData: Boolean;
var
  Destination, DataFolder: String;
begin
  Destination := AddBackslash(ExpandFileName(WizardDirValue));
  DataFolder := AddBackslash(ExpandConstant('{localappdata}\Pane'));
  Result := Pos(Lowercase(DataFolder), Lowercase(Destination)) = 1;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Helper: String;
  ExitCode: Integer;
begin
  Result := '';
  if MaintenanceAvailable then
  begin
    if MaintenanceOlderSetup then
    begin
      Result := 'A newer version of Pane is already installed. Use its setup to repair or update it.';
      Exit;
    end;
    WizardForm.DirEdit.Text := MaintenanceDirectory;
  end;
  if InstallFolderIsData then
  begin
    Result := 'Choose an application folder outside Pane''s saved-data folder (%LOCALAPPDATA%\Pane).';
    Exit;
  end;
  ExtractTemporaryFile('Pane Runtime Setup.exe');
  Helper := ExpandConstant('{tmp}\Pane Runtime Setup.exe');
  if not Exec(Helper, '--check-running', '', SW_HIDE, ewWaitUntilTerminated, ExitCode) or (ExitCode <> 0) then
  begin
    if WizardSilent then
    begin
      Result := 'Pane is still running. Close it before continuing the update.';
      Exit;
    end;
    if TaskDialogMsgBox('Close Pane and continue?',
      'Pane will save your Setup and wallpaper settings, then close so Setup can replace its program files.',
      mbConfirmation, MB_OKCANCEL, ['Save and close Pane', 'Cancel'], 0) <> IDOK then
    begin
      Result := 'Update paused. Pane is still open.';
      Exit;
    end;
    if not Exec(Helper, '--close-for-update', '', SW_HIDE, ewWaitUntilTerminated, ExitCode) or (ExitCode <> 0) then
    begin
      if ExitCode = 2 then
        Result := 'This older version needs to be exited once from its notification-area menu. Newer Pane versions can save and close automatically for Setup.'
      else Result := 'Pane could not finish saving and closing. Check its save message, then click Retry.';
      Exit;
    end;
  end;
  if PrerequisitesReady then Exit;
  if Exec(Helper, '--check', '', SW_HIDE, ewWaitUntilTerminated, ExitCode) and (ExitCode = 0) then
    begin
      PrerequisitesReady := True;
      Exit;
    end;
  WizardForm.StatusLabel.Caption := 'Preparing Microsoft runtimes...';
  if not Exec(Helper, '--prepare', '', SW_SHOW, ewWaitUntilTerminated, ExitCode) then
    Result := 'Windows could not start the Microsoft runtime preparation helper.'
  else if (ExitCode = 3010) or (ExitCode = 1641) then
  begin
    NeedsRestart := True;
    Result := 'Restart Windows to finish preparing the Microsoft runtimes, then run this installer again.';
  end
  else if ExitCode <> 0 then
      Result := 'Microsoft runtime preparation did not finish. Review the runtime setup message and the log in %LOCALAPPDATA%\Pane\setup.log, then click Retry.'
  else PrerequisitesReady := True;
end;

function ChooseRemovalOptions: Boolean;
var
  Options: TSetupForm;
  Description, Details: TNewStaticText;
  RemoveCheck: TNewCheckBox;
  ContinueButton, CancelButton: TNewButton;
begin
  Options := CreateCustomForm(480, 236, True, True);
  try
    Options.Caption := 'Uninstall Pane';
    Description := TNewStaticText.Create(Options);
    Description.Parent := Options;
    Description.SetBounds(ScaleX(20), ScaleY(20), ScaleX(440), ScaleY(40));
    Description.AutoSize := False;
    Description.WordWrap := True;
    Description.Caption := 'Remove Pane and its shortcuts. By default, your saved data stays available if you reinstall.';
    RemoveCheck := TNewCheckBox.Create(Options);
    RemoveCheck.Parent := Options;
    RemoveCheck.SetBounds(ScaleX(20), ScaleY(76), ScaleX(440), ScaleY(24));
    RemoveCheck.Caption := 'Also remove all saved Pane data';
    RemoveCheck.Checked := False;
    Details := TNewStaticText.Create(Options);
    Details.Parent := Options;
    Details.SetBounds(ScaleX(40), ScaleY(106), ScaleX(420), ScaleY(76));
    Details.AutoSize := False;
    Details.WordWrap := True;
    Details.Caption := 'Includes Setups, preferences, imported wallpapers, caches and logs shared with portable copies. Displays using removed images return to the Windows default. Your original images and shared Microsoft runtimes are kept.';
    ContinueButton := TNewButton.Create(Options);
    ContinueButton.Parent := Options;
    ContinueButton.SetBounds(ScaleX(276), ScaleY(196), ScaleX(88), ScaleY(28));
    ContinueButton.Caption := 'Continue';
    ContinueButton.ModalResult := mrOk;
    ContinueButton.Default := True;
    CancelButton := TNewButton.Create(Options);
    CancelButton.Parent := Options;
    CancelButton.SetBounds(ScaleX(372), ScaleY(196), ScaleX(88), ScaleY(28));
    CancelButton.Caption := 'Cancel';
    CancelButton.ModalResult := mrCancel;
    CancelButton.Cancel := True;
    Result := Options.ShowModal = mrOk;
    RemoveSavedData := Result and RemoveCheck.Checked;
  finally
    Options.Free;
  end;
end;

function InitializeUninstall: Boolean;
var
  ExitCode: Integer;
begin
  Result := False;
  if not FileExists(ExpandConstant('{app}\Pane Runtime Setup.exe')) then
  begin
    SuppressibleMsgBox('Pane''s removal helper is missing. Reinstall Pane to repair it, then uninstall again.', mbError, MB_OK, IDOK);
    Exit;
  end;
  if not Exec(ExpandConstant('{app}\Pane Runtime Setup.exe'), '--check-running', '', SW_HIDE, ewWaitUntilTerminated, ExitCode) or (ExitCode <> 0) then
  begin
    SuppressibleMsgBox('Exit Pane from its notification-area menu before uninstalling it.', mbError, MB_OK, IDOK);
    Exit;
  end;
  // Silent uninstall keeps saved data; deletion requires the interactive opt-in.
  RemoveSavedData := False;
  Result := UninstallSilent;
  if not Result then Result := ChooseRemovalOptions;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  ExitCode: Integer;
begin
  if (CurUninstallStep = usUninstall) and RemoveSavedData then
    if not Exec(ExpandConstant('{app}\Pane Runtime Setup.exe'), '--remove-data', '', SW_SHOW, ewWaitUntilTerminated, ExitCode) or (ExitCode <> 0) then
      RaiseException('Pane could not remove all saved data. Uninstallation was stopped; resolve the reported problem and try again.');
end;
