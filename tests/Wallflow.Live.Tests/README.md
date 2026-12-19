# Offscreen live wallpaper regression probe

## Fluid autoplay

Run `node tests/Wallflow.Live.Tests/fluid-drift.cjs` to check the real autoplay
controller: evolving flow count, screen coverage, force bounds at maximum
settings, 30/60 FPS equivalence, audio decay, off/quiet modes and saved defaults.
This checks motion inputs rather than rendered pixels.

Run `node tests/Wallflow.Live.Tests/fluid-bass.cjs` to check kick attack/release,
sustained bass, bounded highlights, rejection of high-only audio, stale audio,
reset and zero/off equivalence with calm autoplay. Kicks never add dye events.

For visual review, publish the app with
`/p:CustomAfterMicrosoftCommonTargets=<repo>/tests/Wallflow.Live.Tests/fluid-preview.targets`
to a separate output directory. Its test-only entry point opens the real
bundled Fluid renderer in a native window and feeds it system loopback audio.
It uses isolated data, never applies a wallpaper, and stops capture when closed.
The bass preview includes a React to bass switch, a Bass reaction slider and
a low-frequency input meter and an audio-output selector. It starts on the Windows default output;
it does not change volume or save adjustments to the user's wallpaper settings.
Publish the production app again without that target before delivery.

This probe uses the real `LiveWallpaperService` and WebView2 controllers on an offscreen native window. It keeps test data beside the probe executable and does not apply a desktop wallpaper or capture audio. It checks direct switching through all bundled scenes in both directions, release before replacement, independent displays, cancellation, Stop during loading, and recovery of the previous scene after a failed replacement.

From the repository root, in a Visual Studio Developer PowerShell:

```powershell
$probeOutput = Join-Path (Get-Location) 'artifacts/live-switching-validation/publish'
$probeTargets = Join-Path (Get-Location) 'tests/Wallflow.Live.Tests/probe.targets'
msbuild src/Wallflow/Wallflow.csproj /t:Publish /restore:false /p:Configuration=Release /p:Platform=x64 /p:PublishProfile=win-x64 "/p:CustomAfterMicrosoftCommonTargets=$probeTargets" "/p:PublishDir=$probeOutput/"
if ($LASTEXITCODE -ne 0) { throw 'Probe build failed.' }
$probeProcess = Start-Process (Join-Path $probeOutput 'Pane.exe') -WindowStyle Hidden -Wait -PassThru
Get-Content (Join-Path $probeOutput 'probe-data/result.txt')
if ($probeProcess.ExitCode -ne 0) { throw 'Probe failed; inspect probe-data/diagnostics.log.' }
```

WebView2 must be able to launch renderer processes in the environment running this check. The restricted agent environment returned `RenderProcessExited / LaunchFailed / 0x00000031` on the first scene, so the original Windows 11 VM case remains a required manual check. This probe is separate from the core test suite and is never included in production packages.

## Outpost independent water clock

Run `node tests/Wallflow.Live.Tests/outpost-clock.cjs` from the repository root. It executes the real Outpost engine with deterministic time and a recording WebGL interface. It checks independent water motion and shader uniform delivery, zero speed, off, reduced motion, pause and resume. It does not render pixels; GPU comparisons belong to the separate shader rendering check.
