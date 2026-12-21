# Live wallpaper restore diagnosis

## Reported behavior

After updating to 0.4.17-preview or restarting Pane, HP restored first while
ASUS and LG failed with `0x8007139F`. Rapid Apply on different displays could
produce the same error. Saved assignments remained present. Delayed retries
sometimes recovered the missing renderers.

## Confirmed reproduction, December 20

The isolated controller diagnostic run at 23:34:27 local time used the actual
Explorer wallpaper parent on Windows 10.0.19045 and WebView2 159.0.4402.72.

- Controller 1 was created successfully in browser process 30812.
- Controllers 2 and 3 failed with `COMException (0x8007139F)`.
- Creation was sequential, using one environment and a private diagnostic data
  folder. No wallpaper pages, saved assignments or audio were involved.
- The requesting thread had DPI awareness 0, context `0x6010`.
- Every wallpaper host had DPI awareness 2, context `0x22`, at 96 DPI.
- The browser log included `failed to set WebView dpi awareness of 2`.
- Repeating requests under the first successful request's context also failed:
  both the first and subsequent requests used the same unaware thread context.

This reproduces the failure before page navigation and without concurrent
controller creation. The thread/window awareness mismatch is observed directly;
the v3 comparison did not vary that mismatch and therefore cannot establish
that changing it fixes the error.

## Controlled comparison

The v4 diagnostic alternates the wallpaper host's own DPI context with the
original request context, using the same host and environment. It restores the
thread context immediately after each asynchronous request is started, before
awaiting completion. Browser process IDs are logged for successful requests.

The affected desktop run at 23:40:19 reproduced the baseline failure again.
Against both failing hosts, matching context `0x22` succeeded twice and returning
to context `0x6010` failed twice. All four successful comparison controllers used
the first controller's browser process, 21404. No browser restart, delay or new
environment was needed to make the matched requests succeed.

This repeated A/B/A/B result establishes the mismatched request DPI context as
the cause of the reproduced controller-creation failure.

## Fix in 0.4.18-preview

`WindowDpiContext.Invoke` gets the native host's DPI awareness context, switches
the requesting thread only while starting the asynchronous controller request,
then restores the original context in `finally`, before awaiting completion.
Both local and website/in-private controller creation use this helper in
`LiveWallpaperService.WallpaperView.OpenAsync`. All existing callers of that
method receive the same fix, including startup, Apply, previews and recovery.

The process-wide DPI mode, wallpaper positions, browser data, saved assignments
and update handoff are unchanged. Native API regression checks cover matched
invocation, restoration before asynchronous completion, restoration after a
synchronous exception and rejection of an invalid host. The full application
still needs the affected desktop's restart/rapid Apply check after installation.

The four native regression cases passed. The core suite's actual test methods
and DataRows were invoked in process: 339 passed, zero failed, one inconclusive
because file symlink creation is unavailable. VSTest's subprocess connection
could not be established in this environment; no VSTest execution success is
claimed. The local release wrapper substitutes that in-process test invocation
while retaining the repository's build, metadata, smoke and packaging checks.

## Execution limitation

The agent's restricted desktop has no Explorer wallpaper parent. Its fallback
parent does not reproduce the inherited DPI context, and browser graphics
subprocesses fail or restart. Its successful controller creations do not
validate the affected desktop path. The user-run diagnostic is the relevant
reproduction.
