# Signing Pane releases

## Current status

The 0.4.13 preview application, portable runtime helper and full installer are unsigned. The current release pipeline does not have a configured signing identity. An unrecognized-app or uncommon-download prompt can be a reputation warning; a named malware detection is a separate issue. The reported 0.4.13 Wacatac detection remains unresolved; see the [security review](security/2026-12-17-code-review.md).

Signing is not an immediate guarantee that all SmartScreen prompts disappear. Microsoft evaluates publisher and file reputation. A new unsigned build has its own file hash, so repeatedly replacing unsigned releases does not establish a persistent verified publisher identity. Self-signed certificates do not solve public distribution trust, and EV certificates no longer provide an immediate SmartScreen bypass.

## Publisher options

- Microsoft Artifact Signing (formerly Trusted Signing) supports US individual developers and organizations subject to identity validation. Microsoft's developer guidance lists a starting price of $9.99/month. Billing and identity setup require the owner's participation. The displayed publisher must match the validated identity; changing the application's company metadata alone does not establish it.
- A publicly trusted code-signing certificate from a certificate authority is another option.
- SignPath Foundation offers free signing for approved open-source projects. Eligibility includes licensing, verifiable builds, project reputation and approval requirements. Its foundation-issued signing identity is SignPath Foundation. Acceptance has not been requested or established for Pane.

## Release ordering once an identity is configured

1. Build and test the final version and compile `Pane Runtime Setup.exe`.
2. Sign and timestamp Pane's application and runtime helper using the verified identity. Verify their Authenticode signatures, publisher and timestamp before packaging.
3. Configure Inno Setup's signing integration and signed uninstaller support so the generated uninstaller is signed. Sign and verify the final installer as well.
4. Create the portable ZIP from the signed application payload and calculate SHA-256 checksums from the final signed artifacts. Do not replace or modify signed binaries afterward.
5. Test an ordinary Internet download, installation and uninstallation on the Windows 11 VM. Distinguish SmartScreen reputation prompts, normal administrator-consent prompts, and named antivirus detections.

A confirmed false malware detection should be investigated and submitted through Microsoft's software-developer submission process. Consumer SmartScreen reputation accumulates separately; submitting a file is not a guaranteed reputation bypass. Do not change user protection settings as a distribution workaround.

## Sources

- https://learn.microsoft.com/windows/apps/package-and-deploy/smartscreen-reputation
- https://learn.microsoft.com/azure/artifact-signing/quickstart
- https://signpath.org/terms
- https://jrsoftware.org/ishelp/topic_setup_signtool.htm
- https://jrsoftware.org/ishelp/topic_setup_signeduninstaller.htm
- https://learn.microsoft.com/defender-xdr/submission-guide
