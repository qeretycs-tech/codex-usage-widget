[CmdletBinding()]
param(
    [switch]$RemoveSettings
)

$ErrorActionPreference = 'Stop'

$installDirectory = Join-Path $env:LOCALAPPDATA 'Programs\CodexUsageWidget'
$expectedParent = [IO.Path]::GetFullPath((Join-Path $env:LOCALAPPDATA 'Programs'))
$resolvedInstall = [IO.Path]::GetFullPath($installDirectory)
if (-not $resolvedInstall.StartsWith($expectedParent, [StringComparison]::OrdinalIgnoreCase)) {
    throw 'Refusing to remove a directory outside the expected per-user Programs location.'
}

Get-Process -Name 'CodexUsageWidget' -ErrorAction SilentlyContinue | Stop-Process -Force

$desktopShortcut = Join-Path ([Environment]::GetFolderPath([Environment+SpecialFolder]::DesktopDirectory)) 'Codex Usage Widget.lnk'
$startMenuDirectory = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\Codex Usage Widget'

if (Test-Path -LiteralPath $desktopShortcut) {
    Remove-Item -LiteralPath $desktopShortcut -Force
}
if (Test-Path -LiteralPath $startMenuDirectory) {
    Remove-Item -LiteralPath $startMenuDirectory -Recurse -Force
}
if (Test-Path -LiteralPath $resolvedInstall) {
    Remove-Item -LiteralPath $resolvedInstall -Recurse -Force
}

if ($RemoveSettings) {
    $settingsDirectory = Join-Path $env:LOCALAPPDATA 'CodexUsageWidget'
    if (Test-Path -LiteralPath $settingsDirectory) {
        Remove-Item -LiteralPath $settingsDirectory -Recurse -Force
    }
}

Write-Host 'Codex Usage Widget has been uninstalled.' -ForegroundColor Green
