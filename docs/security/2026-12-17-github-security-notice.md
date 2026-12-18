# Security review status — Pane 0.4.13 preview

A Windows 11 test VM reported **Trojan:Win32/Wacatac.B!ml** for the 0.4.13 preview installer during download. This is an antivirus detection, separate from the SmartScreen “unrecognized app” reputation warning.

We reviewed the application, embedded wallpaper, installer and runtime-helper source for security-sensitive behavior. That review did not identify credential theft, hidden remote-command handling, process injection, or code that disables antivirus. Local recompilation reproduced both the shipped application and runtime-helper executables byte for byte. Local Defender custom scans reported no threats, but the host's definition/cloud configuration could not be established and the VM's removed download was not hashed for comparison.

**The cause of the VM detection is unresolved. A false positive has not been confirmed, and Microsoft has not reviewed or cleared this build.** This is a publisher-side review, not an independent security certification. Functional installation tests and matching rebuilds do not establish that a binary is malware-free.

The review also identified out-of-support .NET 8 and Windows App SDK 1.7 dependencies. An online dependency vulnerability check could not complete. These are open release-readiness items; we are not presenting this build as security-cleared for general distribution.

If protection blocks this build, keep it blocked rather than disabling antivirus or adding exclusions. The [detailed review](2026-12-17-code-review.md) and [detection investigation](2026-12-17-defender-0.4.13.md) document the evidence and limitations. A later release should update this notice with the exact artifact hash, supported dependency versions and any Microsoft analysis result.
