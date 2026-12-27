# 14. Native desktop releases from main

Build NativeAOT on each target OS and CPU. Keep the per-user Windows MSI.
Use a disk image containing an app bundle on macOS and a Debian package plus
a standalone archive on Linux. Each push receives one three-part version
across platforms so an installed build can be traced to its release.

Add [bblanchon.PDFium.macOS](https://www.nuget.org/packages/bblanchon.PDFium.macOS/152.0.7961)
at the same version as the Windows and Linux packages. It supplies the native
library for both Apple silicon and Intel. Keep the three versions together on
upgrades and run the existing PDF round-trip tests on every platform.

Use Apple's [SecItem API](https://developer.apple.com/documentation/technotes/tn3137-on-mac-keychains)
with the default login keychain. It works without a provisioning profile.
Pass secrets in memory. Never fall back to plaintext if access is denied.
An ad hoc signature identifies no publisher and Keychain may ask for access
again after an update. Trusted distribution needs publisher signing and
Apple notarization, separate from assembling the installers.
