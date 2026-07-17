[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string]$PackageDirectory
)

$ErrorActionPreference = 'Stop'
$resolved = (Resolve-Path -LiteralPath $PackageDirectory).Path
$required = @(
    'CodexUsageWidget.exe',
    'Install.cmd',
    'Install.ps1',
    'Uninstall.cmd',
    'Uninstall.ps1',
    'README.md',
    'LICENSE',
    'SECURITY.md'
)

foreach ($name in $required) {
    $path = Join-Path $resolved $name
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "Missing required release file: $name"
    }
}

$forbiddenNames = @('auth.json', 'settings.json', '.env', 'codex.exe')
$forbidden = Get-ChildItem -LiteralPath $resolved -Recurse -File | Where-Object {
    $forbiddenNames -contains $_.Name.ToLowerInvariant()
}

if ($forbidden) {
    throw ('Forbidden files found: ' + (($forbidden | Select-Object -ExpandProperty FullName) -join ', '))
}

Write-Host 'Release package structure is valid.' -ForegroundColor Green
