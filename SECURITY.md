# Security Policy

## Supported versions

Security fixes are provided for the latest published release.

## Reporting a vulnerability

Please report security issues privately through GitHub's **Report a vulnerability** feature when available. Do not include credentials, `auth.json`, access tokens, cookies, or account screenshots in public Issues.

Include only the information needed to reproduce the problem:

- Application version
- Codex version from `codex --version`
- Windows version and architecture
- Sanitized error text
- Minimal reproduction steps

## Security design

- The app communicates with a child `codex app-server --stdio` process using local standard input/output.
- It does not expose a WebSocket or TCP listener.
- It does not directly parse or copy Codex authentication files.
- It stores the selected Codex executable path, window/material preferences, and optional user-selected background media under `%LOCALAPPDATA%\CodexUsageWidget`.
- DIY images and videos are copied byte-for-byte, rendered locally, and are never uploaded by the application.
- Selecting the default background can optionally delete the app-managed media copy; the source file is never deleted.
- Screen-capture exclusion uses the Windows `SetWindowDisplayAffinity` API. It helps with common Windows screenshots and screen-sharing tools, but cannot protect against external cameras or specialized capture hardware.
- Release archives must not contain `codex.exe`, `.env`, `auth.json`, logs, or local settings.

## Trusting releases

Release workflows publish a SHA-256 checksum beside every ZIP archive. Because community builds may be unsigned, users should verify checksums or build from source when their environment requires stronger provenance.
