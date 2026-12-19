# Pane

### Your desktop. In motion.

Pane is a free, open source wallpaper manager for Windows 10 and 11. Use live wallpapers, slideshows or pictures on each monitor, then save the combination as a Setup.

[**Download 0.4.15 Preview**](https://github.com/yeawrongperson/Pane/releases/tag/v0.4.15-preview) | [What's new](docs/releases/0.4.15-preview.md) | [Report an issue](https://github.com/yeawrongperson/Pane/issues) | [Website](https://zeiglerstudios.com)

![Pane 0.4.15 with independent live wallpapers on three displays](docs/media/0.4.15-preview/pane-overview-clean.png)

*Pane 0.4.15 running across three displays: Northern Lights Outpost, Fluid and Neon Heights.*

## What Pane does

Put a live wallpaper on one monitor, a slideshow on another and a picture on a third. Save the arrangement as a **Setup** and switch between saved combinations.

- **Per-display control:** static images, independent slideshows, or live wallpapers.
- **Live customization:** adjust controls in a separate window and see changes immediately.
- **Setups:** save wallpaper choices, monitor layout, framing, background colors and live options.
- **Fits your screens:** Fill, Fit, Stretch and Center, with previews based on the target display.
- **Notification area:** closing the window keeps Pane running. Use Exit to stop it completely. Start minimized and monitor-name visibility can be changed in the Pane menu.

## Current release

**0.4.15 Preview** is the current public build. It includes eight live wallpapers, saved Setups, imports, live customization, and installer and portable downloads. Recent updates also cover wallpaper switching, previews and installation cleanup. See the [release notes](docs/releases/0.4.15-preview.md) for the full details.

## Included live wallpapers

The collection includes six 4K scenes, plus **Fluid** and **Fractured**. Fluid has Plasma, Storm and Soft ink looks, mouse trails, palettes and performance controls. It moves without music. Bass reaction is optional and off by default.

<table>
  <tr>
    <td width="33%" align="center" valign="top"><strong>Northern Lights Outpost</strong><br><br><img src="src/Wallflow/LiveWallpapers/northern-lights-outpost-4k/thumbnail.jpg" alt="Northern Lights Outpost preview" width="260" height="146"></td>
    <td width="33%" align="center" valign="top"><strong>Neon Heights</strong><br><br><img src="src/Wallflow/LiveWallpapers/neon-heights-4k/thumbnail.jpg" alt="Neon Heights preview" width="260" height="146"></td>
    <td width="33%" align="center" valign="top"><strong>Last Train Home</strong><br><br><img src="src/Wallflow/LiveWallpapers/last-train-home-4k/thumbnail.jpg" alt="Last Train Home preview" width="260" height="146"></td>
  </tr>
  <tr>
    <td width="33%" align="center" valign="top"><strong>Lumen Grove</strong><br><br><img src="src/Wallflow/LiveWallpapers/lumen-grove-4k/thumbnail.jpg" alt="Lumen Grove preview" width="260" height="146"></td>
    <td width="33%" align="center" valign="top"><strong>Midnight Frequency</strong><br><br><img src="src/Wallflow/LiveWallpapers/midnight-frequency-4k/thumbnail.jpg" alt="Midnight Frequency preview" width="260" height="146"></td>
    <td width="33%" align="center" valign="top"><strong>Stormbound</strong><br><br><img src="src/Wallflow/LiveWallpapers/stormbound-4k/thumbnail.jpg" alt="Stormbound preview" width="260" height="146"></td>
  </tr>
</table>

Audio-reactive scenes use Windows playback audio. Choose an output device when music plays somewhere other than the Windows default. Live wallpapers pause on displays covered by the foreground fullscreen app.

The six 4K scenes include audio calibration, framing, quality/FPS, reduced motion and lighting tests. The controls available in Pane depend on the wallpaper. Imported packs can supply their own additional controls.

## Live controls and saved Setups

Customize a live wallpaper in its own window while keeping the main app open. Changes preview immediately; Done saves them and Cancel restores the previous settings.

![Live customization for an imported Neon Heights wallpaper](docs/media/0.4.15-preview/live-customization-clean.png)

*Audio controls for an imported Neon Heights scene. Available controls depend on the wallpaper.*

<details>
<summary>See Setups, background colors and display settings</summary>

<table>
  <tr>
    <td width="50%" valign="top"><strong>Saved Setups</strong><br><br><img src="docs/media/0.4.15-preview/pane-setups-clean.png" alt="Switching between saved Main and Nighttime Setups" width="480"></td>
    <td width="50%" valign="top"><strong>Wallpaper background</strong><br><br><img src="docs/media/0.4.15-preview/wallpaper-background-clean.png" alt="Choosing a background color for a wallpaper" width="480"></td>
  </tr>
  <tr>
    <td width="50%" valign="top"><strong>Display style</strong><br><br><img src="docs/media/0.4.15-preview/monitor-options-clean.png" alt="Monitor display style options" width="480"></td>
    <td width="50%" valign="top"><strong>Startup and appearance</strong><br><br><img src="docs/media/0.4.15-preview/pane-settings-clean.png" alt="Start minimized and show monitor names preferences" width="480"></td>
  </tr>
</table>

</details>

## Bring your own wallpapers

Use **Gallery > Add**, or drop files, folders or a browser link onto Pane. Import HTML wallpapers, compatible Lively ZIP packs, folders, MP4, M4V, WebM and GIF files. Web and direct-media links load from their original addresses.

![The live wallpaper gallery in Pane 0.4.15](docs/media/0.4.15-preview/pane-gallery-clean.png)

Gallery menus let you select, customize, show files, remove or restore wallpapers. Removing an imported wallpaper keeps your original files untouched. Imported copies stay recoverable inside Pane's data folder; removing a gallery tile does not free their disk space.

## Download

**Windows 10 build 19041 or later / Windows 11 | x64 | Preview software**

[**Pane 0.4.15 Preview**](https://github.com/yeawrongperson/Pane/releases/tag/v0.4.15-preview) includes the new Fluid animation, current wallpaper collection and installer fixes. Choose the installer or portable ZIP below.

| Download | Best for | How it works |
| --- | --- | --- |
| [**Windows installer**](https://github.com/yeawrongperson/Pane/releases/download/v0.4.15-preview/Pane-0.4.15-preview-win-x64-Setup.exe) | A standard app installation | Installs for your Windows account, adds a Start menu shortcut and Windows uninstall entry. A desktop shortcut is optional. |
| [**Portable ZIP**](https://github.com/yeawrongperson/Pane/releases/download/v0.4.15-preview/Pane-0.4.15-preview-win-x64.zip) | Running from an extracted folder | Extract the complete ZIP. Run `Pane Runtime Setup.exe` if runtimes need preparation, then open `Pane.exe`. |

Setup prepares Microsoft's Visual C++ x64 and WebView2 runtimes when needed. Internet access is required for that step. .NET and Windows App SDK components are bundled. Ordinary Pane launches do not repeat runtime preparation.

### A note about preview downloads

Pane previews are unsigned. Windows may show an unrecognized-publisher or uncommon-download prompt. A Defender detection reported during 0.4.13 testing remains documented in the [download notice](docs/security/2026-12-17-github-security-notice.md), along with the investigation and its limits. Do not disable protection or add exclusions to run a blocked download.

## Updates and removal

Installer and portable copies share configuration under `%LOCALAPPDATA%\Pane`. Updates retain saved Setups and preferences.

To uninstall an installed copy, exit Pane from its notification-area menu, then remove it through Windows **Apps**. Saved data is kept by default. Select **Also remove all saved Pane data** to remove Pane's Setups, preferences, imported copies, caches and logs. Original images and shared Microsoft runtimes remain intact. Empty installation folders are removed; unrelated files are preserved.

For a portable copy, exit Pane and delete the extracted folder. Keep the shared data folder if another copy of Pane still uses it. See [release testing](docs/RELEASE_TESTING.md) for the full install/removal behavior.

## Feedback

If something fails, [open an issue](https://github.com/yeawrongperson/Pane/issues) with your Pane version, Windows version, monitor resolutions and scaling, and the steps that caused it. For startup or live wallpaper problems, include a report from **Pane > Diagnostics** after checking it for personal paths.

Older release notes describe the builds they shipped with. They are kept as history; use the current download links above for 0.4.15. Experimental builds are separate from the public release.

## Source, credits and development

Pane is written in C# with WinUI 3 and the Windows App SDK. The current source targets .NET 8; supported-runtime upgrades are tracked in the [review](docs/security/2026-12-17-code-review.md). The source is GPL-3.0; see [LICENSE](LICENSE).

Fluid and Fractured adapt MIT-licensed work by Pavel Dobryakov, rocksdanister and Maksim Surguy. See [third-party notices](THIRD_PARTY_NOTICES.md) for source links and license text.

Development uses Visual Studio with Windows App SDK support and the matching .NET SDK. From a Developer PowerShell:

```powershell
dotnet restore Wallflow.slnx
msbuild Wallflow.slnx /p:Configuration=Debug /p:Platform=x64
dotnet test tests/Wallflow.Core.Tests/Wallflow.Core.Tests.csproj
```

Build release packages with `.\scripts\release.ps1`. Read [release testing](docs/RELEASE_TESTING.md) and [code signing](docs/CODE_SIGNING.md) before distributing a build.

