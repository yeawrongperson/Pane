# Pane 0.4.13 preview: source and build security review

Date: December 17, 2026. Status: publisher-side review completed with open findings. **This is not an independent audit, malware-free certification, or Microsoft clearance.**

## Result

The reviewed application, wallpaper, installer and runtime-helper code did not reveal a credential-stealing, hidden remote-command, process-injection, or antivirus-disabling implementation. The local app and runtime-helper executables were rebuilt from the current source using the existing toolchain and cached dependencies and matched the shipped binaries byte for byte.

There are material outstanding issues. The build bundles out-of-support runtime dependencies; an online dependency advisory check could not complete; and the Windows 11 VM's Defender detection remains unresolved. A successful install or a clean scan elsewhere does not close those findings. This build should not be described as security-cleared or ready for general distribution on the strength of this review.

## Scope and method

Reviewed the application/core architecture, startup and shutdown, native desktop integration, live-wallpaper imports and browser restrictions, playback audio capture, settings and library storage, diagnostics, prerequisite acquisition and trust checks, installer/uninstaller, build scripts and embedded wallpaper code. Whole-tree automated searches supplemented targeted manual security review. They are triage, not proof that every possible malicious construct is absent.

The initial source inventory contains 179 code/config/test files, approximately 25,830 lines. A separate post-fix manifest hashes application/build/resource inputs, including wallpaper assets. Generated bin/obj files and the retired non-4K Neon Heights directory are excluded. The latter is also excluded from shipped embedded resources. Tests, manifests, build logs and scan transcripts are retained locally under `artifacts/security-audit-0.4.13/` and `artifacts/defender-investigation-0.4.13/`.

This review does not independently inspect the internals of Microsoft runtimes, NuGet packages, the compiler or Inno Setup. It does not establish a clean build-machine supply chain, independently reproduce the entire installer, perform penetration testing of Chromium, or certify artwork ownership/licensing. The working tree has substantial unpublished changes; the eventual release must include its corresponding source and a specific version tag.

## Findings

| ID | Priority | Finding | Required action / status |
| --- | --- | --- | --- |
| R1 | High maintenance | Self-contained publish uses .NET / Windows Desktop runtime **8.0.18**. .NET 8 ended support November 10, 2026. Installing a newer shared runtime does not update a self-contained application. | Move to a supported runtime and current servicing patch, rebuild and retest. Open. |
| R2 | High maintenance | `Microsoft.WindowsAppSDK` is **1.7.250606001**. The 1.7 line ended servicing March 18, 2026. | Upgrade to a supported stable release with compatibility testing. Open. |
| R3 | Release hold | VM Defender reports **Trojan:Win32/Wacatac.B!ml** for the 0.4.13 installer. The exact classification cause and inner component are unknown. | Obtain analysis of the exact flagged artifact from Microsoft. No submission or clearance received. Possible false positive remains unconfirmed. |
| R4 | Validation gap | NuGet vulnerability lookup could not reach `api.nuget.org`; builds emit NU1900. The explicit advisory command was cancelled after it stalled. | Repeat against a reachable current advisory feed, assess applicability and remediate. Do not claim zero vulnerable dependencies. |
| R5 | Medium hardening / unverified | Local HTML has CSP plus URL resource interception, but this is not OS-level network isolation. RTC-specific network behavior was not tested or separately restricted. | Test WebRTC and other browser connection paths before promising imported HTML is universally offline. This review has not demonstrated a bypass or exploit. |
| R6 | Low hardening | Website/media links accept HTTP as well as HTTPS. Arbitrary website wallpapers intentionally access the network. | Prefer HTTPS; make the network behavior clear when importing websites. Open. |
| R7 | Low hardening | Import/archive limits exist, but decoded image pixel budgets and local state-file size limits are not explicit. Folder copy sizes can change after their initial check; runtime downloads have no explicit total size cap. | Add bounded decoding/reads/copies and cancellation where practical. Primarily local resource-exhaustion concerns; no code execution demonstrated. |
| R8 | Release process | Binaries are unsigned. No package lock file, SDK-pinning global.json, or checked-in CI workflow was found. There is no independent SBOM/third-party binary attestation. | Publish matching source/tag and checksums, pin inputs, add CI/advisory checks and code signing. Signing authenticates the publisher; it does not guarantee Defender clearance. |
| R9 | Functional, fixed | Uninstall could preserve an empty installation directory if it existed before installation. | Added explicit empty-directory removal. Three native installer/uninstaller fixtures passed. |

R1/R2 are confirmed lifecycle findings, not an established explanation for Wacatac or a claim that a particular CVE is exploitable in Pane. A major runtime migration was not mixed into the small installer fixes during this audit.

## Code review by subsystem

| Area / principal files | Behavior and assessment |
| --- | --- |
| Startup, tray and shutdown: `Program.cs`, `PaneInstanceGuard.cs`, `App.xaml.cs`, `TrayIconService.cs`, `MainWindow.xaml.cs` | Single-instance coordination uses a mutex and Windows activation messages. Closing the main window normally hides to tray. Explicit Exit blocks later activation while closing and exits the application after cleanup. No custom Run-key, startup task or scheduled restart path was identified. The earlier reported reopening after uninstall has not been reproduced or conclusively explained. |
| Desktop/display: `NativeServices.cs`, `DesktopWallpaperWindow.cs`, `MonitorShellRenderer.cs` | Reads monitor topology/EDID and attaches wallpaper windows to the desktop using normal Windows UI APIs. Wallpaper changes use Windows desktop-wallpaper COM. These window operations are not remote-process memory injection. No `WriteProcessMemory`/remote-thread path was identified. Keep image decoders and native dependencies serviced. |
| Live rendering: `LiveWallpaperService.cs`, `LiveWallpaperCatalog.cs`, gallery/settings code | WebView2 host objects and web messages are disabled; permission requests are denied; downloads, popups and external URI-scheme launching are blocked. Local wallpaper navigation is pinned and frame navigation blocked. Imported HTML requests receive an additional external-resource filter. Website wallpapers use a separate InPrivate profile and intentionally allow web navigation. Built-ins are not covered by the same imported-HTML filter; no active external upload/command endpoint was identified in their reviewed code. |
| Imports: `LiveWallpaperImports.cs`, `WallpaperLibraryStore.cs` | ZIP/folder imports have 2 GB / 8,000-file limits, HTML/metadata limits, path validation, traversal and linked-path rejection, and exclusive file creation. Unsupported executable wallpaper players are rejected. HTML receives CSP; links are restricted to HTTP/HTTPS with length/user-info checks. Browser sandboxing remains essential because imported HTML is executable web content. Library removal is scoped to owned imported IDs and recoverable library records. |
| Audio: `LoopbackAudio.cs` | Uses WASAPI playback loopback, transient sample buffers and FFT bands for audio-reactive scenes. No microphone-endpoint selection, recording-file path or raw-audio upload implementation was identified. Website imports do not receive the audio/cursor signals. Some imported Lively HTML explicitly opts into spectrum data through its manifest. |
| Settings/cache: `SetupStateStore.cs`, `SetupStateValidator.cs`, `PaneStartupPreferenceStore.cs`, `Services.cs`, `WallpaperCacheManager.cs` | Primary setup/preference writes use staging and replacement. Invalid setup state is preserved rather than overwritten. Schema/IDs/layouts are validated. Cache pruning is limited to generated names with reparse protections and size/age rules. The older profile writer uses a fixed temporary filename; consolidate it with the stronger atomic-write pattern. User paths/preferences are ordinary per-user files, not encrypted secrets. |
| Diagnostics: `PaneDiagnostics.cs`, `MainWindow.Diagnostics.cs` | Local rotating log, bounded to roughly 96 KB; diagnostic export/copy is user initiated. No application analytics/upload endpoint was identified. Logs can contain executable paths, usernames, wallpaper IDs and runtime-download error details. Review reports before posting publicly. |
| Prerequisites: `PaneSetup.cs`, `PaneSetupDownload.cs`, `PaneRuntimePolicy.cs`, `PanePrerequisites.cs` | Downloads use official Microsoft endpoints and system TLS policy. Downloaded executables are checked with WinVerifyTrust and Microsoft signer identity before execution. VC++ installation can request UAC through its normal Microsoft installer. Compatibility, installed-version and reboot-result handling are explicit. No Defender exclusion or disable command was identified. |
| Uninstall: `PaneInstaller.iss`, `PaneRemoval.cs` | Per-user install; checks for a running Pane instance before removal. Data deletion is opt-in and scoped to Pane's LocalAppData tree with containment/reparse validation. Original user images and shared Microsoft runtimes are retained. Silent uninstall preserves saved data. No automatic application restart is configured. |
| UI/artwork/build | The installer animation is generated bitmap artwork with a normal timer, not a downloaded player or command bridge. Footer cleanup changes presentation only. App UI/controller code is large and would benefit from separation and narrower exception handling. Build scripts validate payload/version/architecture and generate hashes; those hashes alone do not authenticate a publisher. Third-party notices are included, but this review is not a legal opinion. |

## Build, scan and test evidence

| Check | Result and limit |
| --- | --- |
| Full application Rebuild + Publish | Succeeded using local cached dependencies. `Pane.exe` SHA-256 exactly matches shipped 0.4.13. No fresh independent dependency retrieval was performed. |
| Runtime-helper recompilation | Exact match after using the original source-file order. The current release script orders inputs differently, which produced a different first comparison; matching the original order reproduced the shipped file. No helper source change was needed. |
| Core tests | **308 passed, 0 failed, 1 skipped**. The skipped reparse-file test requires unavailable file-symlink privilege. Results: `test-results/core-audit.trx`. |
| Aurora engine checks | Passed actual engine clock/uniform checks at 60 and 5 FPS, plus zero/off/reduced-motion/pause/resume cases. This validates timing behavior, not final visual quality. |
| Empty-folder uninstall fixtures | **3 passed**: pre-existing empty folder removed; newly created folder removed; unrelated user file preserved. Uses the actual production `[Dirs]` rule in isolated native install/uninstall fixtures. It does not repeat a complete VM install. |
| Host Defender scans | Original 0.4.13 installer, Pane.exe, runtime helper and prior 0.4.12 installer: reported no threats, exit 0. Host definition/cloud details could not be established because status APIs denied access. These results do not override the VM detection. |
| Cleanup-test installer scan | Host Defender reported no threats, exit 0. Same limitations as above; a changed artifact hash is not evidence that the original detection has been resolved. |
| Online package advisory check | Incomplete / unavailable. No clean dependency-health conclusion is justified. |

Original artifact identifiers:

| Artifact | SHA-256 |
| --- | --- |
| `Pane-0.4.13-preview-win-x64-Setup.exe` | `454aed98037e47abddd469c46f0f18534a28a1fe5ee9ca53ace7c4b476116ddc` |
| `Pane.exe` | `7647a1959e6100e91b5b65c9ab6f2208858fb5c0da83ba0093e4b893aab3c00e` |
| `Pane Runtime Setup.exe` | `6d98af37faa0d4f1e0b42c4c9f1e364294a0d9992afd38056054ed70941c4edc` |

The VM download was removed before hashing, so it has not been independently compared with these bytes. The whole installer was not reproduced byte for byte. No binary has been submitted externally in this investigation, and no antivirus settings were changed.

## Installer fix candidate

The separately named `Pane-0.4.13-preview-win-x64-Setup-cleanup-test.exe` contains the unchanged app and runtime helper, with the empty-folder uninstall rule and removal of `STATIC / SLIDESHOW / LIVE` from the installer footer. `Your desktop. In motion.` remains. Original release artifacts were not overwritten. This is a functional-test candidate, **not a security-cleared new public release**; its app version is still 0.4.13 preview.

Candidate SHA-256: `8a1531e3584432c62e258aac0536407d351bec701a29f3a476151abe7eb495f3`.

## Public wording and follow-up

Use the accompanying [GitHub security notice](2026-12-17-github-security-notice.md). Avoid “nothing was found,” “guaranteed safe,” “Microsoft approved,” or “confirmed false positive.” Accurate wording distinguishes the source review, matching local rebuilds, conflicting scan results, and outstanding dependency servicing.

Before a new general-distribution release: upgrade supported runtimes; complete advisory checks; request Microsoft analysis of the exact flagged sample using a supported submission route; record the result; publish matching source/tag and artifact hashes; and retest the final installer/portable binaries on the fresh VM. Do not ask users to disable protection or add exclusions as a release workaround.

## Primary references

- [.NET support policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core)
- [Windows App SDK servicing policy](https://learn.microsoft.com/en-us/windows/apps/windows-app-sdk/release-channels)
- [Inno Setup directory flags](https://jrsoftware.org/inno-setup/documentation/topic_dirssection.htm): `uninsalwaysuninstall` attempts deletion only if the directory is empty, including pre-existing directories.
- [Microsoft file submission guide](https://learn.microsoft.com/en-us/defender-xdr/submission-guide)
- [Microsoft public submission form](https://www.microsoft.com/en-us/wdsi/filesubmission): currently displays a 50 MB upload limit; the installer exceeds it. No submission was made.
- [Defender command-line reference](https://learn.microsoft.com/en-us/defender-endpoint/command-line-arguments-microsoft-defender-antivirus)
- [Content Security Policy specification](https://www.w3.org/TR/CSP3/): browser request restrictions should not be presented as an independently verified OS network boundary.
