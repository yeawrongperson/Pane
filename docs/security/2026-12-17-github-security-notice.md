# Preview download notice

During 0.4.13 testing, a Windows 11 VM flagged the installer in Microsoft Defender. **We suspect a false positive based on our investigation:** local Defender scans reported no threats, and our review did not identify credential theft, hidden remote-command handling, process injection or code that disables antivirus. Local recompilation also reproduced the reviewed application and runtime-helper executables byte for byte.

That is our assessment, not a Microsoft-confirmed result. The host's Defender definition/cloud configuration could not be established, and the VM's removed download was unavailable for a direct hash comparison. The [technical investigation](2026-12-17-defender-0.4.13.md) records the exact detection, hashes and scan limitations. No Microsoft review has been submitted or received.

Pane previews are currently unsigned. Windows may separately show an uncommon-download or unrecognized-publisher prompt; that reputation warning is different from a Defender malware alert. Code signing is planned, but it does not guarantee antivirus acceptance. If protection blocks a download, do not disable it or add exclusions as a workaround.

The [source review](2026-12-17-code-review.md) also records dependency maintenance work: the bundled .NET 8 and Windows App SDK 1.7 need supported-version upgrades, and the online dependency advisory check must be completed. This publisher-side review is not an independent certification. The 0.4.13 review and its scan results should not be read as approval of every later binary; each release has its own hashes and validation results.
