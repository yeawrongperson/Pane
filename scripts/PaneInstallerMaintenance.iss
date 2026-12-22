// Reopening Setup manages the registered per-user installation in place.
const
  PaneUninstallKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{8D06FCBA-5ACB-46B1-B76E-B84C2911559A}_is1';
var
  MaintenanceAvailable, MaintenanceOlderSetup, MaintenanceUninstallRequested: Boolean;
  MaintenanceDirectory, MaintenanceVersion, MaintenanceUninstaller, MaintenanceAction: String;

function InitializeSetup: Boolean;
var
  InstalledPacked, SetupPacked: Int64;
begin
  Result := True;
  MaintenanceAction := 'Repair / reinstall';
  #ifndef PaneDesignPreview
  MaintenanceAvailable := RegQueryStringValue(HKCU, PaneUninstallKey, 'InstallLocation', MaintenanceDirectory);
  if not MaintenanceAvailable or (MaintenanceDirectory = '') then
  begin
    MaintenanceAvailable := False;
    Exit;
  end;
  MaintenanceDirectory := RemoveBackslashUnlessRoot(ExpandFileName(MaintenanceDirectory));
  if not RegQueryStringValue(HKCU, PaneUninstallKey, 'DisplayVersion', MaintenanceVersion) then
    MaintenanceVersion := 'unknown';
  if RegQueryStringValue(HKCU, PaneUninstallKey, 'UninstallString', MaintenanceUninstaller) then
  begin
    MaintenanceUninstaller := RemoveQuotes(MaintenanceUninstaller);
    if (CompareText(AddBackslash(ExtractFileDir(MaintenanceUninstaller)), AddBackslash(MaintenanceDirectory)) <> 0) or
       (CompareText(ExtractFileExt(MaintenanceUninstaller), '.exe') <> 0) or
       (Pos('unins', Lowercase(ExtractFileName(MaintenanceUninstaller))) <> 1) then
      MaintenanceUninstaller := '';
  end;
  if GetPackedVersion(AddBackslash(MaintenanceDirectory) + 'Pane.exe', InstalledPacked) and
     StrToVersion('{#GetFileVersion(PaneSourceDir + "\Pane.exe")}', SetupPacked) then
  begin
    MaintenanceOlderSetup := ComparePackedVersion(InstalledPacked, SetupPacked) > 0;
    if ComparePackedVersion(InstalledPacked, SetupPacked) < 0 then MaintenanceAction := 'Update Pane';
  end;
  #endif
end;

procedure MaintenanceUninstallClick(Sender: TObject);
begin
  if (MaintenanceUninstaller = '') or not FileExists(MaintenanceUninstaller) then
  begin
    MsgBox('Pane''s uninstaller is missing. Repair / reinstall Pane to restore it, then open Setup again to uninstall.', mbError, MB_OK);
    Exit;
  end;
  MaintenanceUninstallRequested := True;
  WizardForm.Close;
end;

procedure ConfigureMaintenanceWelcome(Feature: TNewStaticText);
var
  UninstallButton: TNewButton;
begin
  if not MaintenanceAvailable or WizardSilent or (ExpandConstant('{param:PANEUPDATE|0}') = '1') then Exit;
  WizardForm.WelcomeLabel1.Caption := 'Manage Pane.';
  WizardForm.WelcomeLabel2.Caption := 'Installed version: ' + MaintenanceVersion + #13#10 +
    'This setup: {#PaneVersion}' + #13#10#13#10 +
    'Repair / reinstall replaces Pane''s program files. A newer setup updates the existing installation.' + #13#10#13#10 +
    'Your Setups, settings and wallpapers are kept. Uninstall keeps saved data unless you choose to remove it.';
  WizardForm.WelcomeLabel2.Height := ScaleY(150);
  Feature.Visible := False;
  UninstallButton := TNewButton.Create(WizardForm);
  UninstallButton.Parent := WizardForm.WelcomePage;
  UninstallButton.SetBounds(ScaleX(32), ScaleY(345), ScaleX(180), ScaleY(38));
  UninstallButton.Caption := 'Uninstall Pane';
  UninstallButton.OnClick := @MaintenanceUninstallClick;
  WizardForm.DirEdit.Text := MaintenanceDirectory;
end;

<event('CurPageChanged')>
procedure MaintenancePageChanged(CurPageID: Integer);
begin
  if MaintenanceAvailable and (CurPageID = wpWelcome) then
    WizardForm.NextButton.Caption := MaintenanceAction;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if MaintenanceAvailable and (CurPageID = wpWelcome) then
  begin
    if MaintenanceOlderSetup then
    begin
      MsgBox('A newer version of Pane is already installed. Use that version''s setup to repair it, or check for updates inside Pane.', mbInformation, MB_OK);
      Result := False;
      Exit;
    end;
    WizardForm.DirEdit.Text := MaintenanceDirectory;
  end;
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := MaintenanceAvailable and (PageID = wpSelectDir);
end;

procedure CancelButtonClick(CurPageID: Integer; var Cancel, Confirm: Boolean);
begin
  if MaintenanceUninstallRequested then Confirm := False;
end;

<event('DeinitializeSetup')>
procedure StartMaintenanceUninstaller;
var
  ExitCode: Integer;
begin
  if MaintenanceUninstallRequested then
    if not Exec(MaintenanceUninstaller, '', MaintenanceDirectory, SW_SHOW, ewNoWait, ExitCode) then
      MsgBox('Windows could not open Pane''s uninstaller: ' + SysErrorMessage(ExitCode), mbError, MB_OK);
end;
