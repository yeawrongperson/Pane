# Installed update package selection

The Windows 11 VM's local 0.4.16 test selected a newer release but reported
`The new release is still missing its update package`. The local feed contained
the correctly named, verified 0.4.18 installer and no portable ZIP.

`MainWindow.IsInstalledCopy` compared the uninstall registration's InstallLocation
with `AppContext.BaseDirectory`. The published WinUI bundle's runtime base was
observed under the temporary `.net` extraction directory, separate from Pane.exe.
The comparison therefore classified an installed copy as portable. The updater
then requested a ZIP that was absent from the installed-only feed. The same
runtime-directory assumption also affected lookup of the external update helper.

The earlier feed verifier passed `installed: true` directly. It verified release
selection, streaming and hashing but did not cover the application's installation
classification. Its successful result did not validate the VM's failing path.

## Correction

`PaneProgramLocation` derives program and helper paths from Environment.ProcessPath.
Installation matching uses that directory and the registered location. Both the
normal 0.4.19 preview and the corrected 0.4.18-updater-test use this shared path.
Update diagnostics record the selected installation type and both directories.

Nine new regression cases cover real-program directory matching, case/trailing
separators, portable copies elsewhere, missing registration, selecting an
installer when a bundled runtime is elsewhere, sidecar lookup and missing paths.
The in-process suite passed 348 cases, zero failed, one existing symlink case
inconclusive. The bundle-specific probe also checks these locations using an
actual self-contained WinUI executable rather than only synthetic path inputs.

That bundle probe passed on December 21 at 03:22 local time: the actual runtime
base was in the temporary `.net` extraction cache, the old fixture comparison
returned false, the corrected fixture comparison returned true, and the helper
beside the real executable existed. No saved settings or wallpaper assignments
were used or changed by that probe.

The 0.4.16 test can be upgraded directly to the corrected 0.4.18 test installer
without removing saved data. The new kit then offers the normal 0.4.19 preview.
The older 0.4.18 kit and 0.4.18 preview should not be used for public release
validation.

## Windows 11 VM result, December 21

The user reports that the corrected test build offered the new release,
downloaded it, ran installation and reopened automatically. The saved Home
Setup, Main 1 monitor name, monitor-name visibility preference, blue static
background color and image assignment all survived and were applied.
The restored Home/Main 1/static wallpaper/blue color were also visible during
a read-only review of the VM window. The user then confirmed the Pane menu shows
`0.4.19-preview`. The local installed download/install/relaunch/state-retention
test has therefore passed.

Automatic reopening took an estimated 20–30 seconds. No timings separating
installation from application startup were collected, so the cause of the delay
is unconfirmed. Track it as a follow-up rather than attribute it to the VM.
The real hosted GitHub download path remains a separate post-publication check.
