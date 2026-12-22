# Testing Pane updates and maintenance

## Published release

0.4.19 Preview is public on GitHub with the normal installer, portable ZIP and both checksum files. GitHub's uploaded package digests match the tested local packages. The release source and current download documentation are merged into main. The local VM update checks below passed before publication; a complete update installation using the public GitHub downloads remains a separate manual check.

## Corrected kit after the Windows 11 VM failure

Use the 0.4.19 kit. The earlier 0.4.16 test misclassified its installed bundle
as portable by comparing the registry with the runtime extraction directory.
The corrected 0.4.18-updater-test and normal 0.4.19 preview use Pane.exe's actual
directory for package selection and helper lookup. See
`UPDATER_LOCATION_DIAGNOSIS.md` for the evidence and regression coverage.

Exit the VM's 0.4.16 copy and install the new 0.4.18-updater-test over it. No
uninstall or redoing saved edits is required. Then exit from the tray and use
the launcher from the NEW kit to check for 0.4.19-preview.

## 0.4.18 restore correction

Install `Pane-0.4.19-preview-win-x64-Setup.exe` over the installed 0.4.18 copy.
Confirm saved Fractured on ASUS, Fluid on LG and Outpost on HP resume without
Apply. Exit from the tray and relaunch twice, then apply changes on different
displays in quick succession. Verify the original controls remain saved and the
diagnostics log contains successful renderer starts for all three displays with
no `0x8007139F` controller failure. A separately extracted 0.4.19 portable copy
uses the same saved settings and can check the corrected restore path too.

The affected-PC restart and saved-layout check passed on December 21. This
validates the installed upgrade and corrected startup path. The refreshed local
kit below targets the exact 0.4.19 release installer. On December 21 the user
completed its in-app download, installation, automatic relaunch and saved-state
check successfully in the Windows 11 VM. The user confirmed the running-version
menu shows `0.4.19-preview`, completing this local installed-update check.
Relaunch took an estimated 20-30 seconds; its cause is unconfirmed.
See `LIVE_WALLPAPER_RESTORE_DIAGNOSIS.md` for the controlled causal evidence.

Two versions are prepared:

| Version | Purpose |
| --- | --- |
| `0.4.18-updater-test` | Corrected VM baseline containing the executable-location fix and local feed. This is different from regular 0.4.18. Do not publish it. |
| `0.4.19-preview` | The normal release target, including the verified DPI correction and Setup maintenance options. |

Both installers use Pane's normal installation identity. Use the Windows VM for a clean test. Installing them over an existing copy updates that copy and shares its saved data.

## Test locally before publishing

1. Extract the complete `Pane-0.4.19-Update-Test-Kit.zip` into one folder in the VM.
2. Install the included `Pane-0.4.18-updater-test-win-x64-Setup.exe`.
3. Save a Setup, change wallpaper controls and a startup preference, then **Exit Pane** from its notification-area menu.
4. Open **Start Pane Update Test.exe** from the kit folder. This launches the older test build with the local release packages. Choose **Check for updates now** if launch checks are disabled.
5. Download the offered 0.4.19-preview update and choose **Restart and install**. It should install and reopen as 0.4.19-preview with all saved data intact.
6. Reopen the included 0.4.19 Setup to test Repair / reinstall and Uninstall Pane using the steps below.

The local test uses the normal release selection, download verification, update helper and installer. Its release metadata and download bytes come from files in the kit, so nothing needs to be published. It does not verify GitHub connectivity. The local feed handler is compiled only into the explicitly labeled updater test build; the regular 0.4.19 application uses GitHub. The final kit's installer copies were checked against the release checksum files. Release selection and the complete target installer stream also passed the normal SHA-256 download verifier in process.

To repeat an installed update test, uninstall the newer version in the VM with saved-data removal unchecked before reinstalling the older test build. Older Setup deliberately refuses to overwrite a newer installed version. Leave the main PC's working installation in place.

## Test the real in-app update

1. Use the published **0.4.19-preview** release with tag `v0.4.19-preview`. Both `Pane-0.4.19-preview-win-x64-Setup.exe` and `Pane-0.4.19-preview-win-x64.zip` are uploaded with matching checksum files. Do not publish the older test build or local test kits.
2. In the VM, install `Pane-0.4.18-updater-test-win-x64-Setup.exe`. Open Pane and verify that version in its menu.
3. Save a named Setup, choose wallpapers, change a live wallpaper control, and change a startup preference. Import a wallpaper if you want to check imported-file retention too.
4. Start the older build normally, without the local-kit launcher, and select **Check for updates now**. It should offer 0.4.19-preview from GitHub. Download it, wait for the ready notice, and choose **Restart and install**.
5. Confirm Pane closes, shows installation progress and reopens. Its menu should show 0.4.19-preview. Check that the Setup, wallpaper choices, controls, imports and preferences match what you saved. Complete this hosted check before posting announcements.
6. Check Windows Apps: there should still be one Pane entry. After about 15 seconds, `%LOCALAPPDATA%\Pane\updates` should contain no package, staging, backup or worker files from the successful update.

Before publishing, opening the newer installer manually over the test build can verify installation and data retention, but it does not test GitHub detection or downloading. Without a newer published release, **You're using the latest version** is the expected result.

For portable coverage after publication, extract `Pane-0.4.18-updater-test-win-x64.zip` into its own folder in the VM and repeat the real in-app test. It should download the 0.4.19 portable ZIP, update that same folder, keep an unrelated file you place there, and create no installation entry or shortcuts. Keep the runtime helper beside Pane.exe. The installed-only local kit does not include portable update packages.

## Test Repair / reinstall and Uninstall

1. With 0.4.19 installed, reopen its Setup. It should show the installed version, this setup's version, **Repair / reinstall**, and **Uninstall Pane**.
2. Leave Pane running and choose Repair / reinstall. Accept **Save and close Pane**. It should save and exit, then restore the program in its existing folder without asking for a new folder or resetting saved data. In a VM, you can exit Pane and delete `Pane.exe` first to separately verify that repair restores a missing file. Versions before this shutdown support require one manual tray exit.
3. Reopen Setup and click Uninstall Pane. Setup should close and open the existing uninstaller. Cancel once to verify nothing is removed.
4. Repeat removal with **Also remove all saved Pane data** left unchecked. The program, its shortcuts and its Windows Apps entry should disappear. Reinstall and confirm saved settings and imported wallpapers return.
5. After installing 0.4.19, opening the older test installer should refuse to overwrite the newer program. Its Uninstall button should still be available.

For the reported restore regression, assign Fluid to the LG display and Northern Lights Outpost to the HP display. After updating or relaunching, both should resume without Apply. Temporary WebView2 state failures should recover automatically over the next few seconds, while stopped wallpapers stay stopped. Check a changed Fluid control as well as the selected scene.

Repair reinstalls the program files from the setup you opened. It can restore missing or damaged program files. It does not guarantee a fix for an application bug, a driver problem, or invalid saved settings, and it deliberately keeps your saved data.


