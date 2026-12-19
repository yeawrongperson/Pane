# Pane Release Testing

The portable release is self-contained, but a successful launch on the development PC does not prove that it works on a clean computer. Test the ZIP on hardware that does not have Visual Studio, the .NET SDK, or a separately installed Windows App Runtime.

## Clean-machine matrix

- Windows 10 x64, current supported update
- Windows 11 x64, current supported update
- No Visual Studio or Build Tools
- No .NET SDK
- No separately installed Windows App Runtime
- Lively Wallpaper has never been installed or started
- Standard user account; allow Windows elevation only when the Microsoft Visual C++ installer needs it

## Functional checklist

- Extract the entire ZIP before launching.
- Confirm `Pane.exe` displays the correct Pane icon.
- Run `Pane Runtime Setup.exe` with an internet connection. Confirm it checks Microsoft's current Visual C++ x64 installer and invokes the WebView2 Evergreen updater even when runtimes are already registered. It must skip VC installation when the installed version is equal or newer.
- On a machine missing a runtime, confirm setup installs it. With an older VC runtime or a WebView2 runtime below Pane's SDK requirement, confirm setup upgrades it or reports a clear failure instead of opening Pane with an incompatible runtime.
- Confirm a failed installer is not treated as success just because an older runtime is registered. Confirm a restart request is reported without launching Pane prematurely.
- On Windows 11 with WebView2 159.0.4402.55 already installed, confirm updater exit `0x80040828` is accepted after checking the registered version against the minimum. An older/missing runtime must still use the standalone fallback or fail, and unrelated errors must still stop setup. This result must not prompt a restart.
- Disconnect the network and run setup: confirm the download error identifies the component and setup log. Existing compatible installations must still open normally through `Pane.exe` without an internet check.
- Confirm `%TEMP%\PaneSetup-*` downloads are removed after setup, and that no extra SDK, x86 runtime, wallpaper application, or media-codec package is installed.
- Launch Pane and confirm no console window appears.
- Confirm connected monitors are detected at startup.
- Apply a static wallpaper independently to each monitor.
- Apply a built-in live wallpaper before running any other wallpaper app. Confirm it appears behind the icons, including on a secondary display if available.
- On a fresh Windows 11 VM, switch directly from Neon Heights 4K to Fluid, Stormbound 4K, and Northern Lights Outpost without pressing Stop. Repeat in reverse and on independent displays. Confirm no `Element not found` or `0x8007139F` error and that a failed replacement can recover the previous wallpaper.
- Press Stop on Live. Confirm the gallery, selected tile and saved options remain visible, Apply starts the selected wallpaper, and a stopped wallpaper stays stopped after restarting Pane or switching away from and back to its Setup.
- Simulate an unavailable primary Visual C++ download endpoint. Confirm setup tries Microsoft's alternate endpoint, retains signature verification, and records HTTP/network/TLS details when both downloads fail. Missing runtimes and unsuccessful upgrades must still block setup.
- Open **Pane → Diagnostics** and check that it reports WebView2 startup, Explorer layer setup, and renderer readiness. Verify that **Copy report** and **Save report** capture the same recent activity.
- Configure and run independent slideshows on multiple monitors.
- Verify slideshow interval, shuffle, loop, and fit behavior.
- Verify available transition behavior; desktop transitions are currently immediate.
- Close with X and confirm Pane remains in the notification area.
- Reopen from the notification icon and confirm settings remain.
- Exit from the notification icon, reopen Pane, and confirm configured slideshows resume.
- Reboot Windows and manually launch Pane; startup launch is not currently implemented.
- Test a missing static wallpaper file.
- Test a missing or empty slideshow folder.
- Disconnect/reconnect a monitor and use Refresh Displays.
- Confirm settings are stored under `%LocalAppData%\Pane`, not beside `Pane.exe`.

## Live customization and 4K collection

- Open a tile's three-dot menu and its right-click menu, including via Shift+F10. Confirm Select, Customize, Show files and Remove target that tile even when another tile is selected. Video/web wallpapers without controls must disable Customize.
- Remove a playing imported wallpaper used in multiple Setups and on disconnected displays. Confirm only that scene stops, references/options are cleared, original source files remain, and Restore removed returns the imported copy. Cancel must change nothing. Repeat with a bundled scene and with an otherwise empty gallery.
- With confirmed legacy imported Outpost v1.5, v1.6, v2.0 or v3.0 artwork and saved options, launch the update. Confirm only the corrected bundled entry remains visible and affected Setups retain the wallpaper's saved values. Newer or modified Outpost artwork must not be auto-retired.

- Check small live previews in the monitor diagram and Setup cards against the larger preview. They should retain sharp cabin edges and triangular facets. Switch from a static wallpaper using Center to a live scene; its thumbnail must fill the monitor rather than inherit the static crop. Check flat, curved, portrait and disconnected monitor shapes.
- Confirm the Fluid preview is a clean 16:9 simulation capture rather than the old square stock thumbnail. Saved fluid settings must remain intact.

- Confirm all eight built-in entries appear in the gallery and work without importing a ZIP. The original non-4K Neon Heights must not reappear through Restore removed. Existing Setups using it, including disconnected monitors, should migrate to Neon Heights 4K while retaining saved options and any pre-existing 4K preferences.
- For each new 4K scene, verify audio calibration, framing, quality/FPS, reduced motion and lighting test controls are available. Custom colors, weather and individual effect styling must not appear. Confirm the scene retains its original default look and motion.
- With a live scene running, drag a slider continuously, change a dropdown, toggle audio, and (on Fluid/Fractured or an imported pack) change a color. The desktop must update before Done is pressed, with the same category and scroll position retained.
- Make rapid adjustments, then press Cancel immediately. The original settings must be the final state. Reopen customization and confirm canceled values were not saved.
- Reset all while scrolled down; confirm the scene changes immediately and the settings window stays open. Cancel must restore the settings from before the dialog opened.
- Done must preserve the previewed settings after reopening customization, switching Setups, and restarting Pane.
- Choose a different wallpaper without applying it, then open Customize. Confirm it previews. Cancel must restore the previously running scene, or stop the temporary preview if none was running. Other displays must be unaffected.
- Test an imported HTML package: its controls must preview live, remain scoped to the selected monitor, and retain all controls supplied by the package.
- Confirm Fluid and Fractured show original author credits and source links. Check THIRD_PARTY_NOTICES.md exists in both portable and installed folders. Fluid must not include the two removed stock photographs or request them when loading an older profile.

## Installer and removal checks

Build both downloads using `scripts/release.ps1`. It calls `scripts/build-installer.ps1`, which requires Inno Setup 7 or newer. Supply `-InnoCompiler <path-to-ISCC.exe>` if needed. The installer can also be rebuilt from an existing complete portable folder with `scripts/build-installer.ps1 -SourceDirectory <folder> -OutputDirectory <output> -Version <same-version>`.

- Run the installer as a standard user. Confirm runtime preparation occurs before application files are installed; only Microsoft's Visual C++ installer should need elevation.
- Inspect the dark wizard on Welcome, License, Information, Folder, Shortcuts, Ready and Finished pages. All text, links and selected controls must be readable, particularly the light license text on its dark surface. Check keyboard navigation, scrolling and 100%/150% display scaling.
- Confirm the sidebar contains static numbered steps, with no vertical gauge or animation on the agreement, information or other navigation pages. License, information and summary text must match the page background with readable light text, full content, keyboard access and scrolling.
- During file installation, confirm the horizontal bar follows actual file extraction. Soft round glows and translucent ribbons should flow smoothly with no pixel-square particles. The gradient must fill the rounded interior, including all corners at completion. Artwork stays inside the actual progress edge. Runtime preparation has the same soft flow without a percentage. Disabling Windows animation effects must retain a static frame. Check 100% and 150% scaling and smoothness on a slow VM. Cached artwork uses the Windows-provided GDI+ renderer at build time and native bitmap scaling during installation.
- On a fresh live selection, confirm Northern Lights Outpost is first. Confirm a previously saved different wallpaper remains selected after updating. Verify the embedded Outpost is the supplied v4.0 Open Lake renderer and artwork together, with independent reflection motion and the same existing saved controls and snow amount. Reduced motion must freeze sky, reflection and particle motion.
- Confirm Pane appears in Windows Apps and the Start menu. Verify the optional desktop shortcut and normal launch without repeating prerequisite downloads.
- With Pane running or hidden to the tray, confirm install/update and uninstall request **Exit Pane** rather than force-killing it.
- Exit while customization is open or still loading, then trigger a shortcut activation during cleanup. Pane must not reopen while exiting. Confirm the process and tray icon disappear. After complete uninstall, wait and close all remaining installer windows; Pane must remain closed. If it reappears, capture the launched path/process and shutdown entries in its diagnostics to distinguish a surviving instance from a different copy being launched.
- Reinstall/update over the installed copy. Confirm there is one uninstall entry and saved Setups, aliases, imports, and preferences survive.
- Uninstall with saved-data removal unchecked. Confirm application files, created shortcuts, and the Windows Apps entry disappear, while saved data and user-added files in the installation directory remain. Reinstall and check the saved configuration.
- Back up `%LOCALAPPDATA%\Pane` before testing complete removal on a development PC. Check **Also remove all saved Pane data**. Confirm the data folder is gone, external originals are intact, and shared Visual C++/WebView2 runtimes remain installed.
- For complete removal, include one monitor using a Pane-generated cached image and another using an external image. Only the former should return to the Windows default background.
- Confirm cancellation leaves the application and saved data intact. A cleanup error must stop uninstall before application files are removed, rather than report complete removal.
- Confirm the portable ZIP works independently and does not register its own installation or uninstall entry. Its configuration is intentionally shared with the installed copy.
- Do not install into `%LOCALAPPDATA%\Pane` or a child folder; setup must reject that saved-data location.

Automated checks cover scoped data deletion, read-only files, path containment, and refusing junctions before deleting data. Actual installation, upgrade, uninstallation, and desktop background transitions require manual verification.

## Security and signing

Pane beta builds are currently unsigned. Windows SmartScreen or antivirus software may show an unknown-publisher or unrecognized-app warning. Do not disable security controls. Production distribution should add a trusted code-signing certificate later.

See [signing Pane releases](CODE_SIGNING.md) for the verified-publisher options and signing order, including the application, runtime helper, installer and uninstaller. A named antivirus detection must be investigated separately from a reputation warning.
