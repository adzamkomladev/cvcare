using static Tool;

internal static class UnixPackages
{
    public static string[] Build(string publish, string prefix, Version version, string rid)
    {
        DirectoryInfo staging = Directory.CreateTempSubdirectory("cvcare-");
        try
        {
            if (OperatingSystem.IsMacOS())
            {
                Mac(publish, staging.FullName, version, prefix + ".dmg");
                return [prefix + ".dmg"];
            }

            Linux(publish, Path.Combine(staging.FullName, "deb"), version, rid == "linux-x64" ? "amd64" : "arm64", prefix);
            return [prefix + ".deb", prefix + ".tar.gz"];
        }
        finally
        {
            staging.Delete(recursive: true);
        }
    }

    // Only the files reviewed for distribution. The publish folder also holds symbols and may contain old builds.
    private static void Stage(string publish, string bin, string resources, string pdfium)
    {
        Directory.CreateDirectory(bin);
        File.Copy(Path.Combine(publish, "CvCare"), Path.Combine(bin, "CvCare"));
        File.Copy(Path.Combine(publish, pdfium), Path.Combine(bin, pdfium));
        Copy("Assets/Fonts", Payload.Fonts);
        Copy("licenses", Payload.Notices);

        void Copy(string path, string[] names)
        {
            Directory.CreateDirectory(Path.Combine(resources, path));
            foreach (string name in names)
            {
                File.Copy(Path.Combine(publish, path, name), Path.Combine(resources, path, name));
            }
        }
    }

    private static void Linux(string publish, string root, Version version, string architecture, string prefix)
    {
        string bin = Path.Combine(root, "usr/lib/cvcare");
        Stage(publish, bin, bin, "libpdfium.so");

        Directory.CreateDirectory(Path.Combine(root, "DEBIAN"));
        File.WriteAllText(Path.Combine(root, "DEBIAN/control"), $"""
            Package: cvcare
            Version: {version}
            Architecture: {architecture}
            Maintainer: CvCare <adzamkomladev@users.noreply.github.com>
            Section: editors
            Priority: optional
            Depends: libc6 (>= 2.34), libgcc-s1, libstdc++6, zlib1g, libssl3 | libssl3t64, libsecret-tools, libvulkan1, libx11-6, libxkbcommon0
            Recommends: gnome-keyring, mesa-vulkan-drivers
            Description: Build and tailor a CV from your own profile

            """);
        Directory.CreateDirectory(Path.Combine(root, "usr/share/applications"));
        Directory.CreateDirectory(Path.Combine(root, "usr/share/icons/hicolor/scalable/apps"));
        File.Copy("src/CvCare.Desktop/Assets/cv-care-app.svg", Path.Combine(root, "usr/share/icons/hicolor/scalable/apps/cvcare.svg"));
        File.WriteAllText(Path.Combine(root, "usr/share/applications/cvcare.desktop"), """
            [Desktop Entry]
            Type=Application
            Name=CV Care
            Exec=/usr/lib/cvcare/CvCare
            Icon=cvcare
            Categories=Office;
            Terminal=false

            """);
        // Checkouts on mounted filesystems can mark every font and notice executable.
        if (OperatingSystem.IsLinux())
        {
            const UnixFileMode Data = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead;
            const UnixFileMode Executable = Data | UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;
            File.SetUnixFileMode(root, Executable);
            foreach (string path in Directory.EnumerateFileSystemEntries(root, "*", SearchOption.AllDirectories))
            {
                bool execute = Directory.Exists(path) || path == Path.Combine(bin, "CvCare");
                File.SetUnixFileMode(path, execute ? Executable : Data);
            }
        }

        Run("tar", "--owner=0", "--group=0", "-czf", prefix + ".tar.gz", "-C", Path.Combine(root, "usr/lib"), "cvcare");
        Run("dpkg-deb", "--build", "--root-owner-group", "-Zxz", root, prefix + ".deb");
        Run("dpkg-deb", "--info", prefix + ".deb");
    }

    private static void Mac(string publish, string root, Version version, string dmg)
    {
        string volume = Path.Combine(root, "volume");
        string app = Path.Combine(volume, "CV Care.app");
        string contents = Path.Combine(app, "Contents");
        string bin = Path.Combine(contents, "MacOS");
        string resources = Path.Combine(contents, "Resources");
        Stage(publish, bin, resources, "libpdfium.dylib");
        Directory.CreateSymbolicLink(Path.Combine(bin, "Assets"), "../Resources/Assets");
        Directory.CreateSymbolicLink(Path.Combine(volume, "Applications"), "/Applications");
        string plist = Path.Combine(contents, "Info.plist");
        File.WriteAllText(plist, $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <plist version="1.0">
            <dict>
              <key>CFBundleExecutable</key><string>CvCare</string>
              <key>CFBundleName</key><string>CV Care</string>
              <key>CFBundleIdentifier</key><string>com.github.adzamkomladev.cvcare</string>
              <key>CFBundleIconFile</key><string>CvCare.icns</string>
              <key>CFBundlePackageType</key><string>APPL</string>
              <key>CFBundleShortVersionString</key><string>{version}</string>
              <key>CFBundleVersion</key><string>{version}</string>
              <key>NSHighResolutionCapable</key><true/>
              <key>LSFileQuarantineEnabled</key><true/>
            </dict>
            </plist>
            """);
        Run("plutil", "-lint", plist);
        Icon(root, resources);
        Signing.Mac(Path.Combine(bin, "libpdfium.dylib"));
        Signing.Mac(app);
        Run("codesign", "--verify", "--deep", "--strict", app);
        // Build machines sometimes hold on to the volume for a moment: hdiutil then fails with "Resource busy".
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                Run("hdiutil", "create", "-ov", "-volname", "CV Care", "-srcfolder", volume, "-format", "UDZO", dmg);
                break;
            }
            catch (InvalidOperationException) when (attempt < 4)
            {
                Thread.Sleep(TimeSpan.FromSeconds(5 * attempt));
            }
        }

        Signing.Notarize(dmg);
        Run("hdiutil", "verify", dmg);
    }

    // The ICO already contains PNG images. Give iconutil the sizes it recognises.
    private static void Icon(string root, string resources)
    {
        string icons = Directory.CreateDirectory(Path.Combine(root, "CvCare.iconset")).FullName;
        using BinaryReader ico = new(File.OpenRead("src/CvCare.Desktop/Assets/cv-care.ico"));
        ico.BaseStream.Position = 4;
        int count = ico.ReadUInt16();
        for (int i = 0; i < count; i++)
        {
            ico.BaseStream.Position = 6 + 16 * i;
            int size = ico.ReadByte();
            size = size == 0 ? 256 : size;
            if (size is 16 or 32 or 128 or 256)
            {
                ico.BaseStream.Position += 7;
                int length = ico.ReadInt32();
                ico.BaseStream.Position = ico.ReadInt32();
                File.WriteAllBytes(Path.Combine(icons, $"icon_{size}x{size}.png"), ico.ReadBytes(length));
            }
        }

        Run("iconutil", "-c", "icns", "-o", Path.Combine(resources, "CvCare.icns"), icons);
    }
}
