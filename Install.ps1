[CmdletBinding()]
param(
    [switch]$NoDesktopShortcut,
    [switch]$NoLaunch
)

$ErrorActionPreference = 'Stop'

$sourceDirectory = Split-Path -Parent $MyInvocation.MyCommand.Path
$sourceExecutable = Join-Path $sourceDirectory 'CodexUsageWidget.exe'
if (-not (Test-Path -LiteralPath $sourceExecutable -PathType Leaf)) {
    throw 'CodexUsageWidget.exe was not found next to Install.ps1.'
}

$running = Get-Process -Name 'CodexUsageWidget' -ErrorAction SilentlyContinue
if ($running) {
    throw 'Codex Usage Widget is running. Close it before installing or updating.'
}

$installDirectory = Join-Path $env:LOCALAPPDATA 'Programs\CodexUsageWidget'
$targetExecutable = Join-Path $installDirectory 'CodexUsageWidget.exe'
New-Item -ItemType Directory -Path $installDirectory -Force | Out-Null

foreach ($name in @(
    'CodexUsageWidget.exe',
    'Uninstall.ps1',
    'Uninstall.cmd',
    'README.md',
    'README.en.md',
    'LICENSE',
    'SECURITY.md',
    'THIRD_PARTY_NOTICES.md'
)) {
    $source = Join-Path $sourceDirectory $name
    if (Test-Path -LiteralPath $source -PathType Leaf) {
        Copy-Item -LiteralPath $source -Destination $installDirectory -Force
    }
}

$shell = New-Object -ComObject WScript.Shell
$startMenuDirectory = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\Codex Usage Widget'
New-Item -ItemType Directory -Path $startMenuDirectory -Force | Out-Null

function New-Shortcut {
    param(
        [Parameter(Mandatory)][string]$ShortcutPath,
        [Parameter(Mandatory)][string]$TargetPath,
        [string]$Arguments = '',
        [string]$Description = ''
    )

    $shortcut = $shell.CreateShortcut($ShortcutPath)
    $shortcut.TargetPath = $TargetPath
    $shortcut.Arguments = $Arguments
    $shortcut.WorkingDirectory = $installDirectory
    $shortcut.Description = $Description
    if ($TargetPath -eq $targetExecutable) {
        $shortcut.IconLocation = $targetExecutable + ',0'
    }
    $shortcut.Save()
}

New-Shortcut `
    -ShortcutPath (Join-Path $startMenuDirectory 'Codex Usage Widget.lnk') `
    -TargetPath $targetExecutable `
    -Description 'View Codex quota and token usage'

$powerShellPath = Join-Path $PSHOME 'powershell.exe'
if (-not (Test-Path -LiteralPath $powerShellPath)) {
    $powerShellPath = 'powershell.exe'
}

New-Shortcut `
    -ShortcutPath (Join-Path $startMenuDirectory 'Uninstall Codex Usage Widget.lnk') `
    -TargetPath $powerShellPath `
    -Arguments ('-NoProfile -ExecutionPolicy Bypass -File "' + (Join-Path $installDirectory 'Uninstall.ps1') + '"') `
    -Description 'Uninstall Codex Usage Widget'

if (-not $NoDesktopShortcut) {
    $desktopDirectory = [Environment]::GetFolderPath([Environment+SpecialFolder]::DesktopDirectory)
    New-Shortcut `
        -ShortcutPath (Join-Path $desktopDirectory 'Codex Usage Widget.lnk') `
        -TargetPath $targetExecutable `
        -Description 'View Codex quota and token usage'
}

Write-Host ('Installed to ' + $installDirectory) -ForegroundColor Green

if (-not $NoLaunch) {
    Start-Process -FilePath $targetExecutable -WorkingDirectory $installDirectory
}
