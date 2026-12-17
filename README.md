# Pane

**A modern wallpaper manager built around multi-monitor Windows setups.**

Pane gives each display its own static wallpaper, slideshow, or live wallpaper and lets you save complete desktop configurations as **Setups**. Switch between them without rebuilding everything monitor by monitor.

> **Pane is currently in preview.**
> Windows 10/11 · x64



<p align="center">
  <img src="docs/0.3.1 preview screenshots 1.png" alt="Pane main interface in the previous preview" width="90%">
</p>

## What Pane does

### Independent control for every monitor

Each connected display gets its own configuration.

* Static wallpapers
* Independent slideshows
* Live wallpapers with system audio
* Fill, Fit, Stretch and Center
* Custom slideshow intervals
* Shuffle or sequential playback
* Loop control
* Per-monitor previews

Pane uses Windows' native wallpaper APIs for static images and slideshows.

### Live wallpapers

Select a display, open **Live**, choose **Neon Heights**, **Fluids Bass Plus**, or **Fractured**, then click **Apply**. Use **Customize** to adjust each scene's audio, motion, colors, and rendering settings. Setups remember the selected scene and its options for each display.

Open **Gallery** to browse wide previews. **Add** accepts web wallpaper links, direct media links, HTML files, ZIP packages, folders, and MP4, M4V, WebM, or GIF files. You can also drop files, folders, or a browser link on Pane. For an HTML wallpaper with separate images or scripts, choose its folder or ZIP to import the complete wallpaper. Compatible Lively packs keep their settings and audio controls. Imported files are copied into Pane's catalog, and links load from their original websites.

**Audio output** defaults to the Windows playback device. Choose your speakers or headphones directly if your music plays through a different device. Pane uses the Microsoft Edge WebView2 Runtime to render the built-in scenes. Live wallpapers pause on displays covered by the foreground fullscreen app.

### Background colors and previews

Choose a background color for each display to fill the space around fitted or centered images. Setups save that color, and the editor and monitor thumbnails show it. Image fitting is calculated at the target monitor's resolution before scaling the preview.

### Adaptive Setups

A Setup saves the wallpaper configuration for your whole desktop.

Create different layouts for different uses and switch between them without having to reconfigure every screen.

For example:

* Daily
* Gaming PC
* Photography
* Night

Setups remember their own monitor wallpaper settings and display layout. Pane also keeps track of displays that are temporarily disconnected so their configuration is still there when they return.

Setup switching includes an **Undo** option in case you want to jump straight back to the previous desktop.

### Monitor aliases

Physical monitor names aren't always useful.

Pane lets you rename them to something that actually makes sense, such as:

* Main Monitor
* Vertical
* TV
* Drawing Display

Aliases persist across Setups and are kept separate from the monitor's underlying Windows identity.

### Display-aware interface

Pane reads the monitors connected to Windows and presents their actual desktop arrangement inside the app, including display position, orientation and resolution information.

Saved Setups also include a miniature view of their monitor arrangement and currently assigned wallpapers.

### Runs in the notification area

Closing the Pane window keeps slideshows and live wallpapers running in the notification area.

Pane can remain running from the Windows notification area and be reopened when you need to make a change.

Enable **Start minimized** in the Pane menu to start future launches in the notification area. This preference does not register Pane to start automatically with Windows.

---

## Download

The latest preview builds are available under **[Releases](https://github.com/yeawrongperson/Pane/releases)**.

Choose either Windows x64 download:

* **Installer:** `Pane-<version>-win-x64-Setup.exe` installs for your Windows account, adds a Start menu shortcut, and registers an uninstall entry in Windows Apps. A desktop shortcut is optional. Setup prepares the required Microsoft runtimes before installing Pane.
* **Portable ZIP:** `Pane-<version>-win-x64.zip` runs from the folder you extract, without registering an application installation. Run **Pane Setup.exe** once to prepare the Microsoft runtimes, then open **Pane.exe** normally.

Both options use the same saved configuration under `%LOCALAPPDATA%\Pane`. An internet connection is required when preparing or updating Microsoft runtimes. Ordinary Pane launches do not repeat that check.

The portable ZIP contains:

```text
Pane.exe
Pane Setup.exe
```

Extract the complete ZIP somewhere you want to keep Pane. After runtime preparation, launch:

```text
Pane.exe
```

Pane is distributed as an unpackaged, self-contained Windows application.

### Runtime preparation

Setup downloads Microsoft's current Visual C++ x64 installer and WebView2 Evergreen updater, installs missing components, and checks existing installations for updates. A newer VC runtime is never downgraded. WebView2 uses Microsoft's shared Evergreen updater; setup verifies compatibility with Pane's SDK. Temporary downloads are removed afterward. The release already includes .NET and the Windows App SDK. For live wallpaper errors, open **Pane → Diagnostics** to copy or save the runtime status and recent events.

### Uninstall or remove Pane

For an installed copy, exit Pane through its notification-area menu, then uninstall it from Windows **Apps**. The uninstaller removes the application, its shortcuts, and its uninstall entry. Saved data is kept by default. Select **Also remove all saved Pane data** for complete removal of Setups, preferences, imported copies of wallpapers, caches, and logs. That data is shared with portable copies. Displays using images inside the removed data folder return to the Windows default background. Original wallpaper files elsewhere and shared Microsoft runtimes are preserved.

For a portable copy, exit Pane and delete its extracted folder. To remove saved data too, first choose a wallpaper in Windows Settings, then remove `%LOCALAPPDATA%\Pane`. Keep that data folder if you use another copy of Pane or want to retain your configuration.

### Windows SmartScreen

Preview builds are currently **unsigned**.

Windows may show an **Unknown Publisher** or SmartScreen warning when opening Pane for the first time. Code signing is planned for a future release.

---

## Requirements

* Windows 10 version 2004 / build 19041 or newer
* Windows 11
* x64 PC

---

## Preview status

Pane is usable, but it is still early software.

The 0.4.0 preview adds live wallpapers, background colors, and installer/removal support alongside fixes to previews and monitor layouts. See the [release notes](docs/releases/0.4.0-preview.md) for changes and testing limits.

There are still features I want to add, and parts of the interface may change as Pane develops.

Some areas planned for future versions include:

* Faster controls from the notification area
* More slideshow controls
* Automatic Setup switching
* Wallpaper transitions
* Additional drag-and-drop interactions
* Import/export and backup options
* General onboarding and settings improvements

No dates are attached to the roadmap.

---

## Data and configuration

Pane stores its configuration locally under:

```text
%LOCALAPPDATA%\Pane
```

This includes saved Setups, monitor configuration and wallpaper state.

Static images and slideshow folders remain in their original locations. Imported live wallpaper packages are copied into Pane's saved-data folder; web links continue loading from their original websites.

---

## Building from source

Pane is built with:

* C#
* .NET 8
* WinUI 3
* Windows App SDK

Development requirements:

* Windows 10 19041+ or Windows 11
* x64
* Visual Studio 2022
* .NET 8 SDK
* Windows App SDK development support

Restore the solution:

```powershell
dotnet restore Wallflow.slnx
```

From a Visual Studio Developer PowerShell, build x64:

```powershell
msbuild Wallflow.slnx /p:Configuration=Debug /p:Platform=x64
```

Run the core tests:

```powershell
dotnet test tests/Wallflow.Core.Tests/Wallflow.Core.Tests.csproj
```

Debug builds are unpackaged and framework-dependent.

---

## Building a release

Pane includes a release pipeline for producing the self-contained Windows build.

From the repository root:

```powershell
.\scripts\release.ps1
```

A specific version can also be supplied:

```powershell
.\scripts\release.ps1 -Version 0.4.0-preview
```

Release output is written to:

```text
artifacts\releases\
```

The distributable artifacts are:

```text
Pane-<version>-win-x64.zip
Pane-<version>-win-x64-Setup.exe
```

Do not distribute files from `bin`, `obj`, Debug output or intermediate build directories.

The release pipeline builds Pane in Release/x64, runs the automated tests, publishes the self-contained application, performs an isolated smoke test and creates the portable ZIP, installer, and SHA-256 checksums. Installer compilation requires Inno Setup 6.6 or newer; pass `-InnoCompiler <path-to-ISCC.exe>` if it is not detected automatically.

---

## Project status

Pane is currently developed and maintained as an independent project.

Bug reports and useful feedback are welcome while the preview develops.
