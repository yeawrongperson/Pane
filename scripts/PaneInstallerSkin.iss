// Pane's native wizard: static navigation, animation only during installation.
var
  PaneRail, PaneProgress: TBitmapImage;
  PaneProgressText: TNewStaticText;
  PaneProgressFrames: TBitmap;
  PaneLicenseText, PaneInfoText, PaneAfterText: TNewMemo;
  PaneTimer: UINT_PTR;
  PaneFrame, PanePercent, PaneActiveStep: Integer;
  PaneInstalling, PaneAnimate: Boolean;

function PaneSetTimer(Wnd: HWND; Event: UINT_PTR; Interval: UINT; Callback: NativeInt): UINT_PTR;
  external 'SetTimer@user32.dll stdcall';
function PaneKillTimer(Wnd: HWND; Event: UINT_PTR): Boolean;
  external 'KillTimer@user32.dll stdcall';
function PaneAnimationSetting(Action, Param: UINT; var Value: Integer; Flags: UINT): Boolean;
  external 'SystemParametersInfoW@user32.dll stdcall';

#ifdef PaneDesignPreview
procedure PaneCheckText(Control: TNewMemo; Expected: String);
begin
  if (Control.Text <> Expected) or (Control.Font.Color <> $FAF5F3) or
     (Control.Color <> $2D2420) or (Control.StyleElements <> []) or
     not Control.ReadOnly or not Control.WordWrap or
     (Control.ScrollBars <> ssVertical) then
    RaiseException('Native text-control verification failed.');
end;
#endif

function PaneRGB(R, G, B: Integer): TColor;
begin
  Result := R + (G shl 8) + (B shl 16);
end;

function PaneMix(A, B: TColor; Amount: Integer): TColor;
begin
  if Amount < 0 then Amount := 0;
  if Amount > 100 then Amount := 100;
  Result := PaneRGB(
    ((A and 255)*(100-Amount)+(B and 255)*Amount) div 100,
    (((A shr 8) and 255)*(100-Amount)+((B shr 8) and 255)*Amount) div 100,
    (((A shr 16) and 255)*(100-Amount)+((B shr 16) and 255)*Amount) div 100);
end;

procedure PaneFill(C: TCanvas; X, Y, W, H: Integer; Color: TColor);
begin
  C.Brush.Style := bsSolid; C.Brush.Color := Color; C.Pen.Color := Color;
  C.Rectangle(X, Y, X+W, Y+H);
end;

procedure PaneText(C: TCanvas; X, Y, Size: Integer; Text: String; Color: TColor; Bold: Boolean);
begin
  C.Brush.Style := bsClear; C.Font.Name := 'Segoe UI';
  C.Font.Size := Size; C.Font.Color := Color; C.Font.Style := [];
  if Bold then C.Font.Style := [fsBold];
  C.TextOut(X, Y, Text);
end;

procedure PaneDrawRail;
var
  C: TCanvas;
  Y, I, RowY: Integer;
  Caption: String;
  Color: TColor;
begin
  C := PaneRail.Bitmap.Canvas;
  for Y := 0 to PaneRail.Height-1 do
    PaneFill(C, 0, Y, PaneRail.Width, 1, PaneMix($281B17, $3E2F25, Y*100 div PaneRail.Height));
  PaneText(C, ScaleX(28), ScaleY(27), 30, 'Pane', $FAF5F3, True);
  PaneText(C, ScaleX(30), ScaleY(82), 8, 'ZEIGLER STUDIOS', $D6C6BD, False);
  PaneText(C, ScaleX(30), ScaleY(110), 8, '{#PaneVersion}', $D6C6BD, False);
  for I := 0 to 4 do begin
    RowY := ScaleY(175+I*49);
    case I of
      0: Caption := 'Welcome';
      1: Caption := 'Agreement';
      2: Caption := 'Folder';
      3: Caption := 'Shortcuts';
      4: Caption := 'Install';
    end;
    Color := $A3968B;
    if I = PaneActiveStep then begin
      Color := $FAF5F3;
      PaneFill(C, ScaleX(26), RowY-ScaleY(4), ScaleX(3), ScaleY(29), $D7BD90);
    end;
    PaneText(C, ScaleX(43), RowY, 10, '0'+IntToStr(I+1), $D7BD90, I = PaneActiveStep);
    PaneText(C, ScaleX(76), RowY, 10, Caption, Color, I = PaneActiveStep);
  end;
  PaneText(C, ScaleX(28), PaneRail.Height-ScaleY(43), 10, 'Your desktop. In motion.', $FAF5F3, True);
  PaneRail.Invalidate;
end;

// Cached GDI+ artwork is rendered at 2x resolution during the build. Native
// setup only composites frames, keeping animation cheap on slow/clean VMs.
function PaneStretchBlt(DestDC: HDC; X, Y, W, H: Integer; SourceDC: HDC;
  SX, SY, SW, SH: Integer; Operation: DWORD): Boolean;
  external 'StretchBlt@gdi32.dll stdcall';
function PaneStretchMode(DC: HDC; Mode: Integer): Integer;
  external 'SetStretchBltMode@gdi32.dll stdcall';

procedure PaneDrawProgress;
var
  C: TCanvas;
  W, H, Filled, SourceFilled, Frame, PreviousMode: Integer;
begin
  if (PaneProgress = nil) or (PaneProgressFrames = nil) then Exit;
  C := PaneProgress.Bitmap.Canvas; W := PaneProgress.Width; H := PaneProgress.Height;
  Frame := 0;
  if PaneAnimate and PaneInstalling then Frame := PaneFrame mod 64;
  PreviousMode := PaneStretchMode(C.Handle, 4); // HALFTONE downsampling
  // The empty and full artwork use the exact same antialiased rounded shape.
  PaneStretchBlt(C.Handle, 0, 0, W, H, PaneProgressFrames.Canvas.Handle,
    0, 64*108, 1128, 108, $00CC0020);
  Filled := Round(W*PanePercent/100.0);
  SourceFilled := Round(1128*PanePercent/100.0);
  if Filled > 0 then
    PaneStretchBlt(C.Handle, 0, 0, Filled, H, PaneProgressFrames.Canvas.Handle,
      0, Frame*108, SourceFilled, 108, $00CC0020);
  PaneStretchMode(C.Handle, PreviousMode);
  PaneProgressText.Caption := IntToStr(PanePercent)+'%';
  PaneProgress.Invalidate;
end;

procedure PaneTimerTick(Wnd: HWND; Msg: UINT; Event: UINT_PTR; Time: DWORD);
begin
  if not PaneInstalling then Exit;
  PaneFrame := (PaneFrame+1) mod 64;
  PaneDrawProgress;
end;
function PaneReadableText(Source: TMemo): TNewMemo;
begin
  Result := TNewMemo.Create(WizardForm);
  Result.Parent := Source.Parent;
  Result.SetBounds(Source.Left, Source.Top, Source.Width, Source.Height);
  Result.Anchors := Source.Anchors; Result.StyleElements := [];
  Result.Color := $2D2420;
  Result.Font.Name := 'Segoe UI'; Result.Font.Size := 10; Result.Font.Color := $FAF5F3;
  Result.ReadOnly := True; Result.ScrollBars := ssVertical;
  Result.BorderStyle := bsNone; Result.WordWrap := True; Result.TabStop := True;
  // Plain text avoids RichEdit's embedded black ink; original content is retained.
  Result.Text := Source.Text;
  Source.Visible := False;
end;

procedure PanePositionLabel(LabelControl: TNewStaticText; Top, Size: Integer);
begin
  LabelControl.SetBounds(ScaleX(32), ScaleY(Top), WizardForm.OuterNotebook.Width-ScaleX(64), ScaleY(88));
  LabelControl.Font.Name := 'Segoe UI'; LabelControl.Font.Size := Size;
end;

procedure InitializeWizard;
var
  CW, CH, Animations: Integer;
  Feature: TNewStaticText;
  #ifdef PaneDesignPreview
  PreviewText: AnsiString;
  PreviewFrame: Integer;
  PreviewName: String;
  #endif
begin
  WizardForm.Font.Name := 'Segoe UI'; WizardForm.Font.Size := 10;
  WizardForm.Font.Color := $FAF5F3;
  WizardForm.ClientWidth := ScaleX(880); WizardForm.ClientHeight := ScaleY(594);
  CW := WizardForm.ClientWidth; CH := WizardForm.ClientHeight;
  WizardForm.Caption := 'Pane | Make it yours';
  WizardForm.WizardBitmapImage.Visible := False;
  WizardForm.WizardBitmapImage2.Visible := False;
  WizardForm.WizardSmallBitmapImage.Visible := False;
  WizardForm.Bevel.Visible := False; WizardForm.Bevel1.Visible := False;
  WizardForm.OuterNotebook.SetBounds(ScaleX(252), 0, CW-ScaleX(252), CH-ScaleY(78));
  WizardForm.MainPanel.SetBounds(0, 0, WizardForm.OuterNotebook.Width, ScaleY(112));
  WizardForm.PageNameLabel.SetBounds(ScaleX(32), ScaleY(28), WizardForm.OuterNotebook.Width-ScaleX(64), ScaleY(30));
  WizardForm.PageNameLabel.Font.Size := 17;
  WizardForm.PageDescriptionLabel.SetBounds(ScaleX(32), ScaleY(69), WizardForm.OuterNotebook.Width-ScaleX(64), ScaleY(34));
  WizardForm.InnerNotebook.SetBounds(ScaleX(32), ScaleY(116), WizardForm.OuterNotebook.Width-ScaleX(64), WizardForm.OuterNotebook.Height-ScaleY(132));
  PanePositionLabel(WizardForm.WelcomeLabel1, 59, 27);
  WizardForm.WelcomeLabel1.Caption := 'A new view starts here.';
  PanePositionLabel(WizardForm.WelcomeLabel2, 167, 11);
  WizardForm.WelcomeLabel2.Caption := 'Put your desktop in motion with Pane.'+#13#10#13#10+
    'Live wallpapers, independent displays and saved Setups - made to feel at home on your PC.';
  Feature := TNewStaticText.Create(WizardForm); Feature.Parent := WizardForm.WelcomePage;
  Feature.SetBounds(ScaleX(32), ScaleY(327), WizardForm.OuterNotebook.Width-ScaleX(64), ScaleY(100));
  Feature.Caption := '01   Choose your installation folder'+#13#10#13#10+
    '02   Add the shortcuts you want'+#13#10#13#10+'03   Find your new favorite view';
  Feature.Font.Color := $D6C6BD;
  ConfigureMaintenanceWelcome(Feature);
  PanePositionLabel(WizardForm.FinishedHeadingLabel, 65, 24);
  PanePositionLabel(WizardForm.FinishedLabel, 162, 11);
  WizardForm.RunList.SetBounds(ScaleX(32), ScaleY(325), WizardForm.OuterNotebook.Width-ScaleX(64), ScaleY(70));
  WizardForm.CancelButton.SetBounds(CW-ScaleX(132), CH-ScaleY(58), ScaleX(108), ScaleY(36));
  WizardForm.NextButton.SetBounds(CW-ScaleX(254), CH-ScaleY(58), ScaleX(108), ScaleY(36));
  WizardForm.BackButton.SetBounds(CW-ScaleX(376), CH-ScaleY(58), ScaleX(108), ScaleY(36));
  PaneLicenseText := PaneReadableText(WizardForm.LicenseMemo);
  PaneInfoText := PaneReadableText(WizardForm.InfoBeforeMemo);
  PaneAfterText := PaneReadableText(WizardForm.InfoAfterMemo);
  WizardForm.ReadyMemo.StyleElements := [];
  WizardForm.ReadyMemo.Color := $2D2420; WizardForm.ReadyMemo.Font.Color := $FAF5F3;
  WizardForm.DirEdit.StyleElements := [];
  WizardForm.DirEdit.Color := $3E322C; WizardForm.DirEdit.Font.Color := $FAF5F3;
  PaneRail := TBitmapImage.Create(WizardForm); PaneRail.Parent := WizardForm;
  PaneRail.SetBounds(0, 0, ScaleX(252), CH);
  PaneRail.Bitmap.Width := PaneRail.Width; PaneRail.Bitmap.Height := PaneRail.Height;
  PaneActiveStep := 0; PaneDrawRail;
  ExtractTemporaryFile('PaneProgressFrames.bmp');
  PaneProgressFrames := TBitmap.Create;
  PaneProgressFrames.LoadFromFile(ExpandConstant('{tmp}\PaneProgressFrames.bmp'));
  PaneProgress := TBitmapImage.Create(WizardForm);
  PaneProgress.Parent := WizardForm.InstallingPage;
  PaneProgress.SetBounds(WizardForm.ProgressGauge.Left, WizardForm.ProgressGauge.Top,
    WizardForm.ProgressGauge.Width, ScaleY(54));
  PaneProgress.Bitmap.Width := PaneProgress.Width; PaneProgress.Bitmap.Height := PaneProgress.Height;
  PaneProgress.Visible := False;
  PaneProgressText := TNewStaticText.Create(WizardForm); PaneProgressText.Parent := WizardForm.InstallingPage;
  PaneProgressText.SetBounds(PaneProgress.Left, PaneProgress.Top+ScaleY(60), PaneProgress.Width, ScaleY(23));
  PaneProgressText.Alignment := taRightJustify; PaneProgressText.Font.Color := $FAF5F3;
  PaneProgressText.Visible := False;
  WizardForm.FilenameLabel.Top := PaneProgress.Top+ScaleY(94);
  Animations := 1; PaneAnimationSetting($1042, 0, Animations, 0);
  PaneAnimate := Animations <> 0;
  #ifdef PaneDesignPreview
  ExtractTemporaryFile('Pane-License-Preview.txt');
  LoadStringFromFile(ExpandConstant('{tmp}\Pane-License-Preview.txt'), PreviewText);
  PaneLicenseText.Text := String(PreviewText);
  PaneCheckText(PaneLicenseText, String(PreviewText));
  ExtractTemporaryFile('PaneInstallerInfo.txt');
  LoadStringFromFile(ExpandConstant('{tmp}\PaneInstallerInfo.txt'), PreviewText);
  PaneInfoText.Text := String(PreviewText);
  PaneCheckText(PaneInfoText, String(PreviewText));
  SaveStringToFile('{#PaneDesignPreview}\Native-Text-Checks.txt',
    'PASS: license and information retain complete text, explicit light ink, matching page background, no theme overrides, read-only scrolling and wrapping.', False);
  PanePercent := 25; PaneInstalling := True; PaneAnimate := True;
  PaneFrame := 240; PaneDrawProgress;
  PaneProgress.Bitmap.SaveToFile('{#PaneDesignPreview}\Progress-25.bmp');
  PanePercent := 60; PaneDrawProgress;
  PaneProgress.Bitmap.SaveToFile('{#PaneDesignPreview}\Progress-60.bmp');
  PanePercent := 95; PaneDrawProgress;
  PaneProgress.Bitmap.SaveToFile('{#PaneDesignPreview}\Progress-95.bmp');
  PaneFrame := 270; PaneDrawProgress;
  PaneProgress.Bitmap.SaveToFile('{#PaneDesignPreview}\Progress-95-Next.bmp');
  PanePercent := 100; PaneDrawProgress;
  PaneProgress.Bitmap.SaveToFile('{#PaneDesignPreview}\Installation-Progress.bmp');
  for PreviewFrame := 0 to 127 do begin
    PanePercent := PreviewFrame*100 div 63;
    if PanePercent > 100 then PanePercent := 100;
    PaneFrame := PreviewFrame; PaneDrawProgress;
    PreviewName := IntToStr(PreviewFrame);
    if PreviewFrame < 10 then PreviewName := '0'+PreviewName;
    PaneProgress.Bitmap.SaveToFile('{#PaneDesignPreview}\Frame-'+PreviewName+'.bmp');
  end;
  PanePercent := 95; PaneAnimate := False; PaneDrawProgress;
  PaneProgress.Bitmap.SaveToFile('{#PaneDesignPreview}\Reduced-Motion.bmp');
  PaneFrame := 999; PaneDrawProgress;
  PaneProgress.Bitmap.SaveToFile('{#PaneDesignPreview}\Reduced-Motion-Next.bmp');
  PaneRail.Bitmap.SaveToFile('{#PaneDesignPreview}\Navigation.bmp');
  // Preview builds never prepare runtimes, copy application files or register Pane.
  Abort;
  #endif
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  PaneInstalling := CurPageID = wpInstalling;
  PaneProgress.Visible := PaneInstalling; PaneProgressText.Visible := PaneInstalling;
  if PaneInstalling then begin
    WizardForm.ProgressGauge.Visible := False;
    PaneDrawProgress;
    if PaneAnimate and (PaneTimer = 0) then PaneTimer := PaneSetTimer(0, 0, 63, CreateCallback(@PaneTimerTick));
  end else if PaneTimer <> 0 then begin
    PaneKillTimer(0, PaneTimer); PaneTimer := 0;
  end;
  case CurPageID of
    wpWelcome: PaneActiveStep := 0;
    wpLicense: begin
      PaneActiveStep := 1; PaneLicenseText.Text := WizardForm.LicenseMemo.Text;
      WizardForm.LicenseMemo.Visible := False;
    end;
    wpInfoBefore: begin
      PaneActiveStep := 1; PaneInfoText.Text := WizardForm.InfoBeforeMemo.Text;
      WizardForm.InfoBeforeMemo.Visible := False;
    end;
    wpInfoAfter: begin
      PaneAfterText.Text := WizardForm.InfoAfterMemo.Text;
      WizardForm.InfoAfterMemo.Visible := False;
    end;
    wpSelectDir: PaneActiveStep := 2;
    wpSelectTasks: PaneActiveStep := 3;
    wpReady, wpPreparing, wpInstalling, wpFinished: PaneActiveStep := 4;
  end;
  PaneDrawRail;
end;

procedure CurInstallProgressChanged(CurProgress, MaxProgress: Integer);
var
  NewPercent: Integer;
begin
  NewPercent := 0;
  if MaxProgress > 0 then NewPercent := Round(CurProgress*100.0/MaxProgress);
  if NewPercent = PanePercent then Exit;
  PanePercent := NewPercent;
  PaneDrawProgress;
end;

procedure DeinitializeSetup;
begin
  PaneInstalling := False;
  if PaneTimer <> 0 then PaneKillTimer(0, PaneTimer);
  PaneProgress := nil;
  if PaneProgressFrames <> nil then PaneProgressFrames.Free;
  PaneProgressFrames := nil;
end;

