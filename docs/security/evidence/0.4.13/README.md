# Local review evidence

These files record the local December 17, 2026 review, not an independent attestation.

- `source-manifest.json`: initial code/config/test inventory, before the empty-folder and footer fixes.
- `post-fix-input-manifest.json`: application/build/resource input snapshot after those fixes. Documentation written afterward is not covered by this manifest.
- `rebuild-comparison.json` and `helper-rebuild-comparison.json`: local byte-for-byte comparisons against original release executables. Helper reproduction used the original source-file order.
- `resolved-dependencies.json`: cached restore inventory, not a completed vulnerability check or verified SBOM. A cached internal project version is restore metadata, not proof of the compiled assembly version.

Hashes describe raw local Windows file bytes. Git line-ending normalization can change text-file hashes without changing the source semantics. Generated binaries, private local configuration and raw logs are not committed here. The detailed review describes the tests, conflicting scan results and remaining validation gaps. The full installer and build-machine supply chain were not independently reproduced or certified.
