# 8. Per-user Windows Installer package

Use the WiX command-line tool pinned in the local .NET tool manifest to build a
single win-x64 MSI with an embedded cabinet. Only the release machine needs WiX.
Windows Installer handles repair, upgrades and removal. A per-user installation
keeps the program in LocalAppData/Programs and out of the profile data directory.
The installer owns no user documents or credentials.

Keep an explicit list of shipped files. It takes maintenance when adding assets
or changing dependency licences, but a build directory may also hold symbols,
test data or unrelated files. Only ship reviewed binaries, typefaces and notices.
A new release requires a higher three-part version. Signing needs a publisher's
certificate and is separate from the reproducible build steps.
