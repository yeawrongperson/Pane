<div align="center">

# Pane

### Your desktop. In motion.

A free, open source wallpaper manager for Windows 10 and 11.<br>
Set live wallpapers, slideshows or static images independently on each display.

**[Download for Windows](https://github.com/yeawrongperson/Pane/releases/download/v0.4.20-preview/Pane-0.4.20-preview-win-x64-Setup.exe)** &nbsp; | &nbsp; [Portable ZIP](https://github.com/yeawrongperson/Pane/releases/download/v0.4.20-preview/Pane-0.4.20-preview-win-x64.zip) &nbsp; | &nbsp; [Release notes](docs/releases/0.4.20-preview.md)

[Features](#features) &nbsp; | &nbsp; [Wallpapers](#included-wallpapers) &nbsp; | &nbsp; [Updates](#updates) &nbsp; | &nbsp; [Help](#help)

<img src="docs/media/0.4.15-preview/pane-overview-clean.png" alt="Pane showing independent live wallpapers across three displays" width="760">

<sub>Pane 0.4.15 shown with Northern Lights Outpost, Fluid and Neon Heights.</sub>

</div>

## Download

**0.4.20 Preview** | Windows 10 build 19041 or newer / Windows 11 | x64

| Version | Choose this if | Getting started |
| --- | --- | --- |
| [**Windows installer**](https://github.com/yeawrongperson/Pane/releases/download/v0.4.20-preview/Pane-0.4.20-preview-win-x64-Setup.exe) | You want a normal installation, Start menu shortcut and Windows uninstall entry. | Run Setup, then open Pane. |
| [**Portable ZIP**](https://github.com/yeawrongperson/Pane/releases/download/v0.4.20-preview/Pane-0.4.20-preview-win-x64.zip) | You want to run Pane from an extracted folder. | Extract everything. Run `Pane Runtime Setup.exe` if runtimes need preparation, then open `Pane.exe`. |

Setup prepares Microsoft's Visual C++ x64 runtime and WebView2 when needed. Live wallpapers require WebView2 144.0.3719.77 or newer. Static wallpapers and slideshows do not require WebView2. Internet access may be needed to install or update these runtimes. .NET and Windows App SDK components are bundled.

This is an unsigned preview. See the [download notice](docs/security/2026-12-17-github-security-notice.md) for Windows warnings and the earlier Defender report. [Checksums and all downloads](https://github.com/yeawrongperson/Pane/releases/tag/v0.4.20-preview).

## Features

<table>
  <tr>
    <td width="50%" valign="top"><strong>Every display, your choice</strong><br><br>Use a live scene on one screen, a slideshow on another and a favorite picture on a third. Each display has its own controls.</td>
    <td width="50%" valign="top"><strong>Save the whole desktop</strong><br><br>Setups keep wallpaper choices, framing, background colors and live controls together. Switch arrangements without setting everything up again.</td>
  </tr>
  <tr>
    <td valign="top"><strong>Make it fit</strong><br><br>Choose Fill, Fit, Stretch or Center. Adjust each display with previews, monitor names and independent slideshow settings.</td>
    <td valign="top"><strong>Tune your live wallpapers</strong><br><br>Customize motion, lighting, audio and performance in a separate window. Preview changes immediately, then save or cancel.</td>
  </tr>
  <tr>
    <td valign="top"><strong>Bring your own collection</strong><br><br>Add compatible Lively packs, HTML wallpapers, videos, GIFs and web links. Use Gallery &gt; Add or drop files and folders onto Pane.</td>
    <td valign="top"><strong>Keep your desktop running</strong><br><br>Pane stays in the notification area when its window is closed. Live wallpapers pause on displays covered by the foreground fullscreen app.</td>
  </tr>
</table>

<details>
<summary><strong>See customization, Setups and display controls</strong></summary>

<table>
  <tr>
    <td width="50%" valign="top"><strong>Live customization</strong><br><br><img src="docs/media/0.4.15-preview/live-customization-clean.png" alt="Live wallpaper audio and scene controls" width="480"></td>
    <td width="50%" valign="top"><strong>Saved Setups</strong><br><br><img src="docs/media/0.4.15-preview/pane-setups-clean.png" alt="Switching between saved Main and Nighttime Setups" width="480"></td>
  </tr>
  <tr>
    <td valign="top"><strong>Wallpaper background</strong><br><br><img src="docs/media/0.4.15-preview/wallpaper-background-clean.png" alt="Choosing a background color" width="480"></td>
    <td valign="top"><strong>Display options</strong><br><br><img src="docs/media/0.4.15-preview/monitor-options-clean.png" alt="Framing and display options" width="480"></td>
  </tr>
</table>

Screenshots show 0.4.15. Available live controls depend on the wallpaper. Done saves your changes; Cancel restores the previous settings.

</details>

## Included wallpapers

Eight live wallpapers are included: six 4K scenes, **Fluid** and **Fractured**.

<table>
  <tr>
    <td width="33%" align="center" valign="top"><img src="src/Wallflow/LiveWallpapers/northern-lights-outpost-4k/thumbnail.jpg" alt="Northern Lights Outpost" width="260" height="146"><br><strong>Northern Lights Outpost</strong></td>
    <td width="33%" align="center" valign="top"><img src="src/Wallflow/LiveWallpapers/neon-heights-4k/thumbnail.jpg" alt="Neon Heights" width="260" height="146"><br><strong>Neon Heights</strong></td>
    <td width="33%" align="center" valign="top"><img src="src/Wallflow/LiveWallpapers/last-train-home-4k/thumbnail.jpg" alt="Last Train Home" width="260" height="146"><br><strong>Last Train Home</strong></td>
  </tr>
  <tr>
    <td align="center" valign="top"><img src="src/Wallflow/LiveWallpapers/lumen-grove-4k/thumbnail.jpg" alt="Lumen Grove" width="260" height="146"><br><strong>Lumen Grove</strong></td>
    <td align="center" valign="top"><img src="src/Wallflow/LiveWallpapers/midnight-frequency-4k/thumbnail.jpg" alt="Midnight Frequency" width="260" height="146"><br><strong>Midnight Frequency</strong></td>
    <td align="center" valign="top"><img src="src/Wallflow/LiveWallpapers/stormbound-4k/thumbnail.jpg" alt="Stormbound" width="260" height="146"><br><strong>Stormbound</strong></td>
  </tr>
</table>

**Fluid** brings smooth neon currents with Plasma, Storm and Soft ink looks, palettes and mouse trails. It moves on its own. Optional bass reaction starts off and can be enabled in Customize.

Audio-reactive scenes use Windows playback audio. Choose an output device in Customize if music plays somewhere other than the Windows default.

<details>
<summary><strong>See the wallpaper gallery</strong></summary>

<img src="docs/media/0.4.15-preview/pane-gallery-clean.png" alt="Pane's live wallpaper gallery in 0.4.15" width="760">

Import HTML, compatible Lively ZIP packs, folders, MP4, M4V, WebM and GIF files. Web and direct media links load from their original addresses. Gallery menus let you apply, customize, show files, remove or restore wallpapers.

</details>

## Updates

### What's new in 0.4.20

* **WebP compatibility:** fixed image application in static wallpapers and slideshows.
* **Display scaling:** improved live wallpaper placement and window behavior at higher scaling percentages.
* **Rendering and runtimes:** updated the image engine, bundled runtimes and WebView2 dependency handling.

[Full 0.4.20 release notes](docs/releases/0.4.20-preview.md) | [Release history](docs/releases/README.md)

### How to update

Open the Pane menu and choose **Check for updates now**. Launch checks are on by default, and automatic downloads are optional. Pane saves your desktop settings before closing and reopens after installation. Installed copies update in place; portable copies stay in their extracted folder.

**Coming from 0.4.15 or earlier?** Install 0.4.20 manually once to get the updater. Setups, monitor names, wallpaper choices, controls and imports are retained.

<details>
<summary><strong>Repair, uninstall and saved data</strong></summary>

Reopen Setup to use **Repair / reinstall**, **Update Pane** when the setup is newer, or **Uninstall Pane**. Repair replaces program files and keeps saved data.

To remove an installed copy, use Setup or Windows **Apps**. Setup can ask Pane to save and close. Uninstall keeps saved data unless you select **Also remove all saved Pane data**. That option removes Pane's Setups, preferences, imported copies, caches and logs. Original images and shared Microsoft runtimes remain intact; unrelated files are preserved.

For a portable copy, exit Pane and delete its extracted folder. Installer and portable copies share `%LOCALAPPDATA%\Pane`, so keep that data folder if another copy still uses it. See [installation and removal details](docs/RELEASE_TESTING.md).

</details>

## Help

[**Report a bug**](https://github.com/yeawrongperson/Pane/issues) | [Website](https://zeiglerstudios.com)

Include your Pane version, Windows version, monitor resolutions and scaling, and the steps that caused the problem. For startup or live wallpaper issues, open **Pane > Diagnostics** and review the report for personal paths before sharing it.

### Common questions

<details>
<summary><strong>Do WebP images need special encoding settings?</strong></summary>

No. Pane 0.4.20 fixes the WebP decoding problem reported in [issue #20](https://github.com/yeawrongperson/Pane/issues/20). Normal WebP images work in static wallpaper and slideshow modes. If an image still fails, please report it with the file format and the steps to reproduce the problem.

</details>

<details>
<summary><strong>Does Pane support Windows display scaling?</strong></summary>

Pane 0.4.20 uses per-monitor V2 DPI awareness. Scaling changes between 100%, 150%, 175% and 200% were tested on Windows 10 without visible application or live wallpaper issues. Windows 11 VM testing also passed through 200%. Physical mixed-DPI configurations still need more testing.

</details>

<details>
<summary><strong>Do I need Lively Wallpaper installed?</strong></summary>

No. Pane runs the included scenes itself and can import compatible Lively wallpaper packs. Live wallpapers require Microsoft's WebView2 Runtime (144.0.3719.77 or newer), which Setup prepares when needed.

</details>

<details>
<summary><strong>Does Pane work on Windows 10?</strong></summary>

Yes. Pane supports Windows 10 build 19041 or newer and Windows 11 on x64 PCs.

</details>

<details>
<summary><strong>Why does Pane stay open after I close its window?</strong></summary>

Closing the main window keeps Pane in the notification area so your wallpapers keep running. Choose **Exit Pane** from the tray menu to stop it completely. Startup and appearance preferences are available in the Pane menu.

</details>

<details>
<summary><strong>Does removing an imported wallpaper delete my original files?</strong></summary>

No. Your original files stay untouched. Imported copies remain recoverable inside Pane's data folder, so removing a gallery tile does not free their disk space.

</details>

<details>
<summary><strong>Why does Windows show a download warning?</strong></summary>

The preview is unsigned, so Windows may show an unrecognized-publisher or uncommon-download prompt. A Defender detection reported during 0.4.13 testing remains documented in the [download notice](docs/security/2026-12-17-github-security-notice.md), along with the investigation and its limits. Do not disable protection or add exclusions to run a blocked download.

</details>

## Source and credits

Pane is free and open source under [GPL-3.0](LICENSE). Fluid and Fractured adapt MIT licensed work by Pavel Dobryakov, rocksdanister and Maksim Surguy. See [third party notices](THIRD_PARTY_NOTICES.md).

<details>
<summary><strong>Build from source</strong></summary>

Pane uses C#, WinUI 3, the Windows App SDK and .NET 10. Development requires the .NET 10 SDK. Visual Studio is optional; use a version that supports .NET 10. See the [technical review](docs/security/2026-12-17-code-review.md) for the earlier dependency and security findings.

```powershell
dotnet restore Wallflow.slnx
dotnet build Wallflow.slnx -c Debug -p:Platform=x64
dotnet test tests/Wallflow.Core.Tests/Wallflow.Core.Tests.csproj
```

Build release packages with `.\scripts\release.ps1`. Read [release testing](docs/RELEASE_TESTING.md) and [code signing](docs/CODE_SIGNING.md) before distributing a build.

</details>
