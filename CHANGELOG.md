# Changelog

All notable changes to this project are documented here.

## [1.8.0] - 2026-07-18

### Added

- Explicit default-background option in the footer background menu.
- Original-byte image and video backgrounds with native-resolution image decoding.
- Silent looping video playback that pauses while the widget is hidden or minimized.
- One-click privacy mode plus the global `Ctrl+Alt+H` shortcut.
- Optional media hiding when the window loses focus.
- Windows screen-capture exclusion, enabled by default and configurable in settings.
- Edge docking, animated auto-hide tabs, free window resizing, and draggable settings window.
- Unified glass opacity, card opacity, material strength, and background brightness controls.
- Sanitized `--demo` mode for reproducible public screenshots without account data.

### Changed

- Codex executable selection now lives in the gear settings window.
- Clearing custom media can optionally delete only the app-managed copy; source files are never deleted.
- Public screenshots now use the built-in default background and fictional demo data.

## [1.0.0] - 2026-07-17

### Added

- Windows WPF widget for Codex quota and token usage.
- Automatic Codex CLI discovery with manual path fallback.
- Graceful fallback when historical token usage is unavailable.
- Self-contained x64 and ARM64 release packaging.
- Per-user install and uninstall scripts.
- GitHub Actions for CI and tagged releases.
- Privacy, security, contribution, and troubleshooting documentation.
- Visible developer attribution and a link to 九应's GitHub profile.
- Resizable, maximizable window with persisted dimensions and position.
- Theme panel with palettes, transparency, blur, acrylic, and local DIY backgrounds.
- Interactive daily chart with a numeric axis, full-column hover details, current-day highlighting, and per-minute refresh status.
- More tolerant daily usage date parsing and duplicate-bucket aggregation.
