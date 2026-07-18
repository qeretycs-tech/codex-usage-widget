# Codex Usage Widget

[简体中文](README.md) · Windows 10/11 · .NET 8 · MIT

A Windows desktop widget for viewing Codex quota windows, reset times, and token usage trends.

Developed by [九应](https://github.com/qeretycs-tech).

![Codex Usage Widget default interface](docs/screenshot.png)

## Highlights

- Displays Codex quota remaining/used percentages, reset time, and available reset credits.
- Shows lifetime, latest-day, seven-day, and fourteen-day token trends.
- Refreshes every minute and supports manual refresh.
- Supports window dragging, edge/corner resizing, always-on-top, and animated edge auto-hide.
- Provides a separately draggable gear settings window.
- Applies unified opacity and glass-material controls to cards and action buttons.
- Imports original PNG, JPEG, BMP, GIF, TIFF images and MP4, M4V, MOV, WMV, AVI, MPG, MPEG videos without recompression or transcoding.
- Decodes images at native resolution while preserving aspect ratio; videos loop silently and pause while hidden or minimized.
- Includes an explicit built-in default-background choice in the footer menu.
- Offers one-click privacy mode and a global `Ctrl+Alt+H` shortcut.
- Optionally hides private media when the window loses focus.
- Enables Windows screen-capture exclusion by default.
- Finds `codex.exe` automatically or lets the user select it from gear settings.

![Default background menu](docs/background-menu.png)

## Download and install

1. Open [GitHub Releases](https://github.com/qeretycs-tech/codex-usage-widget/releases).
2. Download `CodexUsageWidget-win-x64.zip` for most PCs or `win-arm64` for Windows on ARM.
3. Extract the archive and run `CodexUsageWidget.exe`, or run `Install.cmd` for a per-user installation.

Release archives are self-contained single-file builds. Public community builds are not signed with a paid publicly trusted certificate, so Windows SmartScreen may warn. Verify the published SHA-256 checksum or build from source if preferred.

## Media and privacy

- Selected background media is copied only to `%LOCALAPPDATA%\CodexUsageWidget\backgrounds` and is never uploaded.
- Returning to the default background can optionally remove the app-managed copy; the original source file is never deleted.
- Local settings, private media, Codex authentication files, and local signing certificates are excluded from the repository and releases.
- Capture protection uses Windows window-display affinity. It covers common screenshot and screen-sharing tools, but not external cameras or specialized capture hardware.
- Temporarily disable capture protection in gear settings when you intentionally need a screenshot.

The app communicates locally through `codex app-server --stdio`. It does not directly read or display login tokens from `~/.codex/auth.json` and does not open a public network listener. See [SECURITY.md](SECURITY.md).

## Build from source

Install the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0), then run:

```powershell
dotnet build .\CodexUsageWidget.sln -c Release
.\scripts\Build-Release.ps1 -Version 1.8.0 -Runtime win-x64
```

The build script never downloads or bundles `codex.exe`. Maintainers can launch `CodexUsageWidget.exe --demo` to render fictional data for public screenshots without exposing account usage.

## Requirements

- Windows 10 or Windows 11, x64 or ARM64.
- A recent Codex installation signed in with a ChatGPT account.
- Video compatibility depends on installed Windows codecs; H.264 MP4 is recommended.

## Disclaimer

This is an unofficial community project and is not affiliated with or endorsed by OpenAI. Codex App Server and its protocol may change between Codex versions.

Licensed under the [MIT License](LICENSE). Copyright © 2026 [九应](https://github.com/qeretycs-tech).
