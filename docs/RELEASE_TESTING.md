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
- Run `Pane Setup.exe` with an internet connection. Confirm it checks Microsoft's current Visual C++ x64 installer and invokes the WebView2 Evergreen updater even when runtimes are already registered. It must skip VC installation when the installed version is equal or newer.
- On a machine missing a runtime, confirm setup installs it. With an older VC runtime or a WebView2 runtime below Pane's SDK requirement, confirm setup upgrades it or reports a clear failure instead of opening Pane with an incompatible runtime.
- Confirm a failed installer is not treated as success just because an older runtime is registered. Confirm a restart request is reported without launching Pane prematurely.
- Disconnect the network and run setup: confirm the download error identifies the component and setup log. Existing compatible installations must still open normally through `Pane.exe` without an internet check.
- Confirm `%TEMP%\PaneSetup-*` downloads are removed after setup, and that no extra SDK, x86 runtime, wallpaper application, or media-codec package is installed.
- Launch Pane and confirm no console window appears.
- Confirm connected monitors are detected at startup.
- Apply a static wallpaper independently to each monitor.
- Apply a built-in live wallpaper before running any other wallpaper app. Confirm it appears behind the icons, including on a secondary display if available.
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

## Installer and removal

Build both downloads using `scripts/release.ps1`. It calls `scripts/build-installer.ps1`, which requires Inno Setup 6.6 or newer. Supply `-InnoCompiler <path-to-ISCC.exe>` if needed. The installer can also be rebuilt from an existing complete portable folder with `scripts/build-installer.ps1 -SourceDirectory <folder> -OutputDirectory <output> -Version <same-version>`.

- Run the installer as a standard user. Confirm runtime preparation occurs before application files are installed; only Microsoft's Visual C++ installer should need elevation.
- Confirm Pane appears in Windows Apps and the Start menu. Verify the optional desktop shortcut and normal launch without repeating prerequisite downloads.
- With Pane running or hidden to the tray, confirm install/update and uninstall request **Exit Pane** rather than force-killing it.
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
