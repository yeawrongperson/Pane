# Tray shutdown regression probe

Build the app with this directory's `probe.targets` passed as `CustomAfterMicrosoftCommonTargets`, using the same pattern as `Wallflow.Live.Tests`. The target selects `Wallflow.ShutdownProbe` only for the app. Do not pass StartupObject globally: that also reaches the core library. Use an isolated publish directory, such as `artifacts/shutdown-validation/publish`, and run its Pane.exe with a bounded timeout. Production builds must omit the probe target and use `Wallflow.Program`.

The probe creates the actual MainWindow with smoke-test services, holds customization cleanup pending, invokes the real tray Exit callback, and attempts a window activation and a repeated Exit. It checks that Exit is marked immediately, the window stays hidden, and completing the pending task lets production shutdown end the application event loop. `shutdown-result.txt` records the checks. It does not touch desktop wallpapers, saved settings, installed files or the running user instance.

This checks shutdown reactivation and process completion, not the reported uninstall/reopen sequence. Repeat a full install, tray Exit and complete uninstall inside the Windows 11 VM. If Pane reappears, its diagnostics now identify the executable path and process ID as well as exit/shutdown events.
