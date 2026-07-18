[CmdletBinding()]
param(
    [Parameter()]
    [ValidatePattern('^\d+\.\d+\.\d+([-.][0-9A-Za-z.-]+)?$')]
    [string]$Version = '1.8.0',

    [Parameter()]
    [ValidateSet('win-x64', 'win-arm64')]
    [string[]]$Runtime = @('win-x64')
)

$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repoRoot 'CodexUsageWidget.csproj'
$artifactRoot = Join-Path $repoRoot 'artifacts'

New-Item -ItemType Directory -Path $artifactRoot -Force | Out-Null

foreach ($rid in $Runtime) {
    $publishDirectory = Join-Path $artifactRoot ('publish-' + $rid)
    $packageDirectory = Join-Path $artifactRoot ('CodexUsageWidget-' + $rid)
    $zipPath = Join-Path $artifactRoot ('CodexUsageWidget-' + $rid + '.zip')
    $checksumPath = $zipPath + '.sha256'

    foreach ($path in @($publishDirectory, $packageDirectory)) {
        if (Test-Path -LiteralPath $path) {
            Remove-Item -LiteralPath $path -Recurse -Force
        }
    }

    foreach ($path in @($zipPath, $checksumPath)) {
        if (Test-Path -LiteralPath $path) {
            Remove-Item -LiteralPath $path -Force
        }
    }

    dotnet publish $project `
        --configuration Release `
        --runtime $rid `
        --self-contained true `
        --output $publishDirectory `
        --nologo `
        -p:Version=$Version `
        -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true

    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish failed for $rid."
    }

    New-Item -ItemType Directory -Path $packageDirectory -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $publishDirectory 'CodexUsageWidget.exe') -Destination $packageDirectory

    foreach ($name in @(
        'Install.cmd',
        'Install.ps1',
        'Uninstall.cmd',
        'Uninstall.ps1',
        'README.md',
        'README.en.md',
        'LICENSE',
        'SECURITY.md',
        'THIRD_PARTY_NOTICES.md'
    )) {
        Copy-Item -LiteralPath (Join-Path $repoRoot $name) -Destination $packageDirectory
    }

    Compress-Archive -Path (Join-Path $packageDirectory '*') -DestinationPath $zipPath -CompressionLevel Optimal
    $hash = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
    Set-Content -LiteralPath $checksumPath -Value ($hash + '  ' + (Split-Path -Leaf $zipPath)) -Encoding ascii

    Write-Host ("Created {0}" -f $zipPath) -ForegroundColor Green
    Write-Host ("SHA-256 {0}" -f $hash) -ForegroundColor Green
}
