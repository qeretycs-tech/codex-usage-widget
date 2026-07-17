# Contributing

Contributions are welcome.

1. Fork the repository and create a focused branch.
2. Build with `dotnet build .\CodexUsageWidget.sln -c Release`.
3. If signed in to Codex locally, run the smoke test documented in `README.md`.
4. Do not commit `codex.exe`, credentials, local settings, logs, or generated build output.
5. Keep changes compatible with Windows 10/11 and avoid adding runtime dependencies without a clear need.
6. Open a Pull Request explaining the user-visible behavior and verification performed.

When reporting a protocol compatibility issue, include a sanitized Codex version and error message. Never post authentication material.
