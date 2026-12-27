# Main window probe

Runs the real main window offscreen with three pretend displays, a recording wallpaper service and a
data folder beside the probe executable. It never changes the desktop, reads the saved Pane
configuration or contacts a running copy of Pane. It checks that:

- a slideshow whose folder is missing waits, says so and does not hold back the other displays
- a Setup switch cancels an unfinished Apply, and the old wallpaper can never land afterwards
- an Apply made while a Setup switch is preparing never lands in the new Setup
- the current slideshow keeps running until its replacement is ready, and survives a failed replacement
- a live wallpaper offers to install or update WebView2, and photos never do (the update itself is simulated)
- previews show every fit mode at preview size, and a damaged photo is refused with a message

From the repository root:

```powershell
$probe = Join-Path (Get-Location) 'artifacts/window-probe'
$targets = Join-Path (Get-Location) 'tests/Wallflow.Window.Tests/probe.targets'
dotnet publish src/Wallflow/Wallflow.csproj -c Release -p:Platform=x64 -p:PublishProfile=win-x64 -p:PublishSingleFile=false "-p:CustomAfterMicrosoftCommonTargets=$targets" "-p:PublishDir=$probe/"
$process = Start-Process (Join-Path $probe 'Pane.exe') -WindowStyle Hidden -Wait -PassThru
Get-Content (Join-Path $probe 'probe-data/result.txt')
if ($process.ExitCode -ne 0) { throw 'Window probe failed.' }
```

Publish the production app again without that target before delivery. The probe is never included in packages.
