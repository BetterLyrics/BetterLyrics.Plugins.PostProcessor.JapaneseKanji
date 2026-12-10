<#
.SYNOPSIS
    Resolves the BetterLyrics host manifest used to trim shared assemblies when packing a plugin.

.DESCRIPTION
    Looks for BetterLyrics.WinUI3.deps.json in this order:
      1. -HostDir, BETTERLYRICS_HOST_DIR or a sibling BetterLyrics checkout
      2. an existing manifest in -OutputDir
      3. the BetterLyrics.WinUI3.deps.json asset on the latest GitHub release
      4. the release test package (msixbundle -> msix) as a fallback

.PARAMETER OutputDir
    Folder that receives BetterLyrics.WinUI3.deps.json. Defaults to .host in the repository root.

.PARAMETER HostDir
    A local BetterLyrics checkout or publish folder that already contains the manifest.

.PARAMETER ReleaseTag
    Release tag to use, or 'latest'.
#>
[CmdletBinding()]
param(
    [string]$OutputDir = (Join-Path (Split-Path $PSScriptRoot -Parent) '.host'),
    [string]$HostDir,
    [string]$ReleaseTag = 'latest'
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

$repo = 'jayfunc/BetterLyrics'
$depsName = 'BetterLyrics.WinUI3.deps.json'
$hostDepsNames = @('BetterLyrics.WinUI3.deps.json', 'BetterLyrics.deps.json')
$OutputDir = [System.IO.Path]::GetFullPath($OutputDir)
$savedPath = Join-Path $OutputDir $depsName

function Find-HostManifest([string]$directory) {
    if ([string]::IsNullOrWhiteSpace($directory) -or -not (Test-Path -LiteralPath $directory -PathType Container)) {
        return $null
    }

    return Get-ChildItem -LiteralPath $directory -Recurse -Filter '*.deps.json' -ErrorAction SilentlyContinue |
        Where-Object { $hostDepsNames -contains $_.Name -and $_.FullName -notmatch '[\\/]obj[\\/]' } |
        Sort-Object LastWriteTime -Descending |
        Select-Object -First 1
}

function Save-HostManifest([System.IO.FileInfo]$file) {
    if ($file.FullName -eq $savedPath) {
        Write-Host "BetterLyrics host manifest: $savedPath"
        return
    }

    New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null
    Copy-Item -LiteralPath $file.FullName -Destination $savedPath -Force
    Write-Host "BetterLyrics host manifest: $savedPath"
}

# 1. Reuse a local BetterLyrics build when one is available.
$candidates = @(
    $HostDir,
    $env:BETTERLYRICS_HOST_DIR,
    (Join-Path $PSScriptRoot '..\..\BetterLyrics')
)
foreach ($candidate in $candidates) {
    if ([string]::IsNullOrWhiteSpace($candidate)) { continue }
    $found = Find-HostManifest $candidate
    if ($null -ne $found) {
        Save-HostManifest $found
        exit 0
    }
}

# 2. Reuse a manifest that was already downloaded.
if (Test-Path -LiteralPath $savedPath -PathType Leaf) {
    Write-Host "BetterLyrics host manifest: $savedPath"
    exit 0
}

# 3. Small release asset (preferred for CI).
if ($ReleaseTag -eq 'latest') {
    $assetUrl = "https://github.com/$repo/releases/latest/download/$depsName"
}
else {
    $assetUrl = "https://github.com/$repo/releases/download/$ReleaseTag/$depsName"
}

New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null
try {
    Write-Host "Downloading $depsName from $ReleaseTag..."
    Invoke-WebRequest -Uri $assetUrl -OutFile $savedPath -UseBasicParsing
    Write-Host "BetterLyrics host manifest: $savedPath"
    exit 0
}
catch {
    Remove-Item -LiteralPath $savedPath -Force -ErrorAction SilentlyContinue
    Write-Warning "The host manifest asset is unavailable ($($_.Exception.Message)). Falling back to the release package."
}

# 4. Fallback: pull the manifest out of the release test package.
$headers = @{}
if (-not [string]::IsNullOrWhiteSpace($env:GITHUB_TOKEN)) {
    $headers['Authorization'] = "Bearer $env:GITHUB_TOKEN"
}

if ($ReleaseTag -eq 'latest') {
    $apiUrl = "https://api.github.com/repos/$repo/releases/latest"
}
else {
    $apiUrl = "https://api.github.com/repos/$repo/releases/tags/$ReleaseTag"
}

$release = Invoke-RestMethod -Uri $apiUrl -Headers $headers
$asset = $release.assets | Where-Object { $_.name -like '*_Test.zip' } | Select-Object -First 1
if ($null -eq $asset) {
    throw "Release $($release.tag_name) does not contain a *_Test.zip package."
}

$temp = Join-Path ([System.IO.Path]::GetTempPath()) ("betterlyrics-host-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $temp | Out-Null

try {
    $packageZip = Join-Path $temp 'package.zip'
    $sizeMb = [Math]::Round($asset.size / 1MB, 1)
    Write-Host "Downloading $($asset.name) ($sizeMb MB)..."
    Invoke-WebRequest -Uri $asset.browser_download_url -OutFile $packageZip -UseBasicParsing

    Expand-Archive -LiteralPath $packageZip -DestinationPath (Join-Path $temp 'package') -Force
    $bundle = Get-ChildItem (Join-Path $temp 'package') -Recurse -Filter '*.msixbundle' | Select-Object -First 1
    if ($null -eq $bundle) { throw 'No .msixbundle found in the release package.' }

    $bundleZip = Join-Path $temp 'bundle.zip'
    Copy-Item -LiteralPath $bundle.FullName -Destination $bundleZip
    Expand-Archive -LiteralPath $bundleZip -DestinationPath (Join-Path $temp 'bundle') -Force

    $msix = Get-ChildItem (Join-Path $temp 'bundle') -Recurse -Filter '*.msix' |
        Where-Object { $_.Name -match 'x64' } | Select-Object -First 1
    if ($null -eq $msix) {
        $msix = Get-ChildItem (Join-Path $temp 'bundle') -Recurse -Filter '*.msix' | Select-Object -First 1
    }
    if ($null -eq $msix) { throw 'No .msix found in the bundle.' }

    $msixZip = Join-Path $temp 'msix.zip'
    Copy-Item -LiteralPath $msix.FullName -Destination $msixZip
    Expand-Archive -LiteralPath $msixZip -DestinationPath (Join-Path $temp 'msix') -Force

    $deps = Get-ChildItem (Join-Path $temp 'msix') -Recurse -Filter '*.deps.json' |
        Where-Object { $hostDepsNames -contains $_.Name } | Select-Object -First 1
    if ($null -eq $deps) { throw 'No BetterLyrics deps.json found in the package.' }

    Save-HostManifest $deps
}
finally {
    Remove-Item -LiteralPath $temp -Recurse -Force -ErrorAction SilentlyContinue
}
