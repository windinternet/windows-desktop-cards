# Windows Desktop Cards

[简体中文](README.md)

![Desktop Cards logo](docs/images/logo.png)

A lightweight organizer for Windows 11. Put files, folders, and shortcuts into cards attached to the Explorer desktop and access them when you return to the desktop with `Win+D`.

## Download

Get `DesktopCards-portable.zip` or `DesktopCards-setup.exe` from [GitHub Releases](https://github.com/windinternet/windows-desktop-cards/releases). Extract the portable ZIP and run `DesktopCards.exe`, or use the installer to install for the current user and create a Start menu shortcut.

Both packages include the .NET runtime. The app runs natively on Windows 11 x64 and through x64 emulation on Windows 11 Arm64. [Microsoft's Windows on Arm documentation](https://learn.microsoft.com/windows/arm/apps-on-arm-x86-emulation)

## Screenshots

![English General settings with language and sign-in options](docs/images/settings-general-en.png)

[Chinese layout preview](docs/images/settings-layout-zh.png) · [Chinese appearance settings](docs/images/settings-appearance-zh.png)

## Features

- **Desktop organization**. Drop items into a card, double-click to open them, or right-click to remove them. Eligible items on your personal desktop are temporarily hidden while their card is visible. Their original paths are preserved.
- **Layout editing**. Place cards freely or snap them to a grid. All cards share a configurable desktop origin. Move cards on the desktop or in Settings, and resize from any of the four corners.
- **Appearance**. Set a default style and override it per card. Customize titles, icon size and spacing, labels, text and glass colors, transparency, blur, corner radius, and borders.
- **System tray**. Open Settings, show or hide cards, or exit. Edits preview immediately, and you can save or cancel them.
- **General settings**. Switch from the default Simplified Chinese interface to English, or start the app when you sign in to Windows.

## Run from source

Requires Windows 11 and the .NET 9 SDK. Running the built executable requires the .NET 9 Desktop Runtime. This standalone import retains the original .NET 9 target, which is out of Microsoft support. The upgrade is tracked in the maintenance backlog. [Download .NET 9](https://dotnet.microsoft.com/download/dotnet/9.0) · [Support policy](https://dotnet.microsoft.com/platform/support/policy/dotnet-core) · [Maintenance backlog](docs/exec-plans/tech-debt-tracker.md)

    git clone https://github.com/windinternet/windows-desktop-cards.git
    cd windows-desktop-cards
    dotnet run --project src/DesktopCards/DesktopCards.csproj -c Release

To open Settings at launch:

    dotnet run --project src/DesktopCards/DesktopCards.csproj -c Release -- --settings

You can also build the project and run `src/DesktopCards/bin/Release/net9.0-windows/DesktopCards.exe` directly.

    dotnet build src/DesktopCards/DesktopCards.csproj -c Release

## Use the app

1. The first launch creates three cards in the upper-right corner of your primary display. Drop a file, folder, or shortcut onto a card, or right-click a blank area to add a file.
2. Double-click the tray icon or select **Settings** from its context menu. On the **Layout** tab, add, close, delete, move, and resize cards. Grid spacing is adjustable and defaults to 24 logical pixels.
3. On the **Appearance** tab, set the default style. Select an individual card to give it a title or turn off inheritance and adjust its appearance separately.
4. On the **General** tab, choose a display language or enable **Start when I sign in to Windows**. Sign-in startup defaults to off. If you move the portable app, enable startup again from the new location.
5. Select **Save settings** to apply your changes. Eligible desktop items reappear when you close or delete their card, remove them from the card, hide all cards, or exit normally. Items referenced by another visible card remain hidden.

## Current scope and recovery

- Layout uses the work area of the primary display. The glass effect samples the static desktop wallpaper.
- Automatic hiding applies to files, folders, and file-based shortcuts in the current user's desktop directory. Windows manages the public desktop and system icons such as the Recycle Bin.
- If desktop items remain hidden after a crash, open the app again, then exit through the tray menu. Keep the local recovery record until the items are visible again.

## Development

The C#, WinForms, and Windows Shell code lives in `src/DesktopCards/`. The local layout and recovery records are under `%LOCALAPPDATA%\AnyThing\DesktopCards\`. The standalone build uses the same layout as earlier builds. Run the build and documentation link checks in PowerShell before submitting changes:

    pwsh -File scripts/verify.ps1

Pushing a version tag such as `v1.2.3` runs verification and packaging in GitHub Actions and creates a GitHub Release. With Inno Setup 6.3 or later installed, you can build the same packages locally.

    pwsh -File scripts/package.ps1 -Version 1.2.3

[Agent guide](AGENTS.md) · [Architecture](ARCHITECTURE.md) · [Documentation](docs/README.md) · [Report an issue](https://github.com/windinternet/windows-desktop-cards/issues)

## License

Distributed under the MIT License. [LICENSE](LICENSE)
