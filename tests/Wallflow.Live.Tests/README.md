# Offscreen live wallpaper regression probe

## Multi-monitor controller diagnostic

`ControllerStartupDiagnostic.cs` isolates the controller-creation operation that
failed with `0x8007139F` during 0.4.17 restore and rapid Apply. Publish using
`controller-diagnostic.targets` in place of `probe.targets` in the command below,
and a separate output folder. This diagnostic excludes the wallpaper resources.

Run the resulting executable in the affected Windows desktop session. It keeps
its browser data and `controller-diagnostic-data/result.txt` beside itself. It
does not read or write the user's Pane configuration, navigate wallpaper pages,
play audio, install anything, or replace the running wallpapers. Native child
windows are staged offscreen and disposed on completion.

The log records each controller request's thread, apartment, thread/window DPI
contexts, and shared browser process ID. If the exact invalid-state error occurs,
it repeats requests against the same host and environment, alternating the host
window's DPI context with the failing request's context. These comparisons are
diagnostic only. The production fix uses `WindowDpiContext.Invoke` at the shared
controller-creation call site.

When Explorer is inaccessible, the diagnostic uses its own offscreen parent and
explicitly records that limitation. A successful fallback run cannot prove that
Explorer attachment or startup on the affected desktop works. Renderer-process
failures are recorded separately from controller-creation failures.

The December 20 restricted-session run reached all three controller creations,
where the previous diagnostic stopped before the first. All three creations
succeeded with DPI awareness 0. The environment also reported GPU/renderer
subprocess failures; in the run with dispatcher yields the browser exited and
restarted between requests, so that run cannot verify concurrent browser reuse.
The reported `0x8007139F` was not reproduced in that restricted session.

The user-run v3 diagnostic at 23:34 reproduced the original first-controller-only
behavior on Explorer's actual desktop parent. At 23:40 the v4 controlled test
created four additional controllers successfully under the host's awareness-2
context; all four awareness-0 comparisons failed. The successful requests all
reused browser process 21404. See `docs/LIVE_WALLPAPER_RESTORE_DIAGNOSIS.md` for
the evidence and scope of the 0.4.18 correction.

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
