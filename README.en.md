# Codex Usage Widget

[简体中文](README.md) · Windows 10/11 · .NET 8 · MIT

A lightweight Windows desktop widget for viewing Codex quota windows, reset times, and token usage trends.

Developed by [九应](https://github.com/qeretycs-tech).

![Codex Usage Widget](docs/screenshot.png)

## Highlights

- Shows primary and secondary quota windows, usage percentages, and reset times.
- Shows reset credits when the account provides them.
- Shows lifetime, recent-day, seven-day, and fourteen-day token usage.
- Adds a numeric Y axis, per-day hover details, and a highlighted current-day bar that refreshes every minute.
- Refreshes every minute and supports manual refresh.
- Supports edge/corner resizing, maximize/restore, and persisted window bounds.
- Includes four color palettes, live 0–100% background opacity, visible blur preview, and a Windows acrylic fallback.
- Supports a local PNG, JPG, JPEG, or BMP image as a DIY background; selected images remain on the device.
- Finds `codex.exe` through PATH, Microsoft Store locations, or a user-selected path.
- Ships as a self-contained single-file app; users do not need to install .NET separately.
- Communicates locally through Codex App Server and does not directly read, store, or upload login tokens.

## Requirements

- Windows 10 or Windows 11, x64 or ARM64.
- A recent Codex installation signed in with a ChatGPT account.
- A working Codex setup. API-key authentication may not expose ChatGPT plan quotas.

## Install

Download the correct ZIP from GitHub Releases, extract it, and either run `CodexUsageWidget.exe` as a portable app or run `Install.cmd` for a per-user installation. Administrator privileges are not required.

Unsigned community applications may trigger Windows SmartScreen. Verify the published SHA-256 checksum or build from source if preferred.

Managed computers using WDAC or AppLocker may block unsigned executables completely. Those environments require administrator approval, a trusted code-signing certificate, or a local source build.

## Build

Install the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0), then run:

```powershell
dotnet build .\CodexUsageWidget.sln -c Release
.\scripts\Build-Release.ps1 -Version 1.0.0 -Runtime win-x64
```

The release script never downloads or bundles `codex.exe`.

## Privacy

The app starts `codex app-server --stdio` locally and uses the user's existing Codex sign-in. It does not directly read `~/.codex/auth.json`, open a network listener, or transmit credentials. See [SECURITY.md](SECURITY.md).

Window, theme, and Codex path preferences are stored under `%LOCALAPPDATA%\CodexUsageWidget`. A selected DIY background is copied into that local folder, capped at 25 MB, rendered locally, and never bundled into releases or uploaded by the app.

## Disclaimer

This is an unofficial community project and is not affiliated with or endorsed by OpenAI. Codex App Server and its protocol may change between Codex versions.

Licensed under the [MIT License](LICENSE). Copyright © 2026 [九应](https://github.com/qeretycs-tech).
