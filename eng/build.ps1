<#
    Builds the plugin, refreshes Langs/*.json and packs Dist/*.blp.
    Usage: pwsh ./eng/build.ps1 [-Version 1.2.3] [-Configuration Release] [-HostDir <checkout>]
#>
[CmdletBinding()]
param(
    [string]$Version,
    [string]$Configuration = 'Release',
    [string]$HostDir
)

$ErrorActionPreference = 'Stop'

$root = Split-Path $PSScriptRoot -Parent
$project = Join-Path $root 'BetterLyrics.Plugins.PostProcessor.JapaneseKanji/BetterLyrics.Plugins.PostProcessor.JapaneseKanji.csproj'
$manifestDir = Join-Path $root '.host'

& (Join-Path $PSScriptRoot 'get-host.ps1') -OutputDir $manifestDir -HostDir $HostDir
if ([string]::IsNullOrWhiteSpace($Version)) {
    $Version = & (Join-Path $PSScriptRoot 'version.ps1')
}

Write-Host "Building BetterLyrics.Plugins.PostProcessor.JapaneseKanji v$Version ($Configuration)"
dotnet build $project -c $Configuration -p:Version=$Version -p:BetterLyricsHostDir=$manifestDir
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$dist = Join-Path $root 'BetterLyrics.Plugins.PostProcessor.JapaneseKanji/Dist'
$blp = Get-ChildItem -LiteralPath $dist -Filter '*.blp' -ErrorAction SilentlyContinue |
    Sort-Object LastWriteTime -Descending |
    Select-Object -First 1
if ($null -ne $blp) {
    Write-Host "Package: $($blp.FullName)"
}
