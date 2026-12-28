# 15. Separate workspace protection, recovery and release signing

## Decision

Keep local encryption tied to the operating system credential store. Offer explicit migration
of readable legacy files. Put the list summary inside each new encrypted application. Read
older documents in full. Opening a result and creating a backup both require the full application.
If a file cannot be read, report it and stop the backup to avoid silently omitting work.

For portability, store one snapshot in a new file, capped at 128 MiB. Version 1 uses
`CvBackup1` as the header and authenticated data, a random 16-byte salt, a fresh 12-byte
nonce, a 16-byte tag and AES-256-GCM ciphertext. Derive the key with PBKDF2-HMAC-SHA256
and 600,000 iterations. Validate the snapshot and application IDs before recovery.
Write a new folder with the destination device's local protection. The passphrase cannot be
recovered. A failed recovery may leave an incomplete copy. The active workspace stays in place.

## Release setup

Run pull requests on hosted runners. Reserve isolated signing runners for trusted main builds
and restrict access to those runners at the GitHub organization level. Never let untrusted
workflows run on a machine with a signing key. Set only public selectors in repository variables.

| Platform | Runner labels | Signing inputs on each runner |
| --- | --- | --- |
| Windows | `CVCARE_WINDOWS_RUNNER` | SignTool on PATH, certificate in the current user's store, `CVCARE_WINDOWS_CERT` set to its 40-digit hex thumbprint |
| macOS | `CVCARE_MAC_ARM_RUNNER`, `CVCARE_MAC_INTEL_RUNNER` | `CVCARE_MAC_IDENTITY` with the full Developer ID Application identity and `CVCARE_NOTARY_PROFILE` naming the notarytool keychain profile |

For local packages set the signing inputs as environment variables. Leave them unset for
unsigned Windows and ad hoc Mac builds. Test with the real identities on trusted machines
before enabling signing for distribution. Never put private keys or passwords in the repository.

Signed installations also check the downloaded package's publisher. Windows requires a
[trusted signature](https://learn.microsoft.com/en-us/windows/win32/api/wintrust/nf-wintrust-winverifytrust)
and the same signing certificate as the running executable. Plan for a manual upgrade at
certificate rollover. Mac builds require the same Apple team and Gatekeeper approval after
[notarization](https://developer.apple.com/documentation/security/notarizing-macos-software-before-distribution).
Unsigned installations and Linux builds still rely on the release channel and checksums.
A checksum published alongside a download cannot independently establish publisher identity.
