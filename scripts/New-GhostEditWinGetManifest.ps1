[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $VersionTag,
    [Parameter(Mandatory)] [string] $InstallerPath,
    [Parameter(Mandatory)] [string] $InstallerUrl,
    [Parameter(Mandatory)] [string] $PackageIdentifier,
    [Parameter(Mandatory)] [string] $Publisher,
    [Parameter(Mandatory)] [string] $PackageUrl,
    [Parameter(Mandatory)] [string] $License,
    [Parameter(Mandatory)] [string] $LicenseUrl,
    [string] $OutputDirectory = '.artifacts\winget-manifest-sample'
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Import-Module (Join-Path $PSScriptRoot 'GhostEdit.Build.psm1') -Force

function ConvertTo-YamlScalar([string] $Value) {
    "'$(($Value -replace "'", "''"))'"
}

function Assert-HttpsUrl([string] $Value, [string] $Name) {
    $parsed = $null
    if (-not [Uri]::TryCreate($Value, [UriKind]::Absolute, [ref]$parsed) -or $parsed.Scheme -ne 'https') {
        throw "$Name must be an absolute HTTPS URL supplied by the package owner."
    }
}

$version = Resolve-GhostEditVersion -Tag $VersionTag
if ($version.IsPrerelease) { throw 'WinGet manifest generation is stable-release only; prerelease tags are not submitted.' }
if ($PackageIdentifier -notmatch '\A[A-Za-z0-9][A-Za-z0-9.-]*\.[A-Za-z0-9][A-Za-z0-9.-]*\z') {
    throw 'PackageIdentifier must be the owner-confirmed dotted WinGet identifier (for example, two or more dot-separated segments).'
}
foreach ($pair in @(@($Publisher, 'Publisher'), @($License, 'License'))) {
    if ([string]::IsNullOrWhiteSpace($pair[0])) { throw "$($pair[1]) must be supplied by the package owner; no identity or license is inferred." }
}
Assert-HttpsUrl $InstallerUrl 'InstallerUrl'
Assert-HttpsUrl $PackageUrl 'PackageUrl'
Assert-HttpsUrl $LicenseUrl 'LicenseUrl'
if (-not (Test-Path -LiteralPath $InstallerPath -PathType Leaf)) { throw "InstallerPath does not exist: $InstallerPath" }
$installer = (Resolve-Path -LiteralPath $InstallerPath).Path
$installerName = Split-Path $installer -Leaf
$expectedName = "GhostEdit-$VersionTag-x64-setup.exe"
if ($installerName -ne $expectedName) { throw "InstallerPath must be the verified versioned x64 installer '$expectedName'." }
$hash = (Get-FileHash -LiteralPath $installer -Algorithm SHA256).Hash.ToUpperInvariant()
$appId = '{F4D0D32A-4A5B-48AB-9A87-C5DCAC3B25A1}_is1'
$schemaVersion = '1.10.0'
$outputCandidate = if ([IO.Path]::IsPathRooted($OutputDirectory)) { $OutputDirectory } else { Join-Path (Resolve-Path (Join-Path $PSScriptRoot '..')).Path $OutputDirectory }
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$artifactsRoot = [IO.Path]::GetFullPath((Join-Path $repoRoot '.artifacts')).TrimEnd([IO.Path]::DirectorySeparatorChar)
if (Test-Path -LiteralPath $artifactsRoot) {
    $artifactsItem = Get-Item -LiteralPath $artifactsRoot -Force
    if (($artifactsItem.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) { throw "Refusing .artifacts reparse point: $artifactsRoot" }
}
$outputFull = [IO.Path]::GetFullPath($outputCandidate)
if (-not $outputFull.StartsWith($artifactsRoot + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
    throw "OutputDirectory must be a strict child of '$artifactsRoot'."
}
$cursor = $outputFull
while ($cursor.StartsWith($artifactsRoot + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
    if (Test-Path -LiteralPath $cursor) {
        $item = Get-Item -LiteralPath $cursor -Force
        if (($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) { throw "Refusing output path reparse point: $cursor" }
    }
    $parent = [IO.Directory]::GetParent($cursor)
    if ($null -eq $parent) { break }
    $cursor = $parent.FullName
}
New-Item -ItemType Directory -Path $outputFull -Force | Out-Null
$resolvedOutput = (Resolve-Path -LiteralPath $outputFull).Path
if (-not $resolvedOutput.StartsWith($artifactsRoot + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
    throw "Resolved OutputDirectory escaped .artifacts: $resolvedOutput"
}
$allowedNames = @("$PackageIdentifier.yaml", "$PackageIdentifier.installer.yaml", "$PackageIdentifier.locale.en-US.yaml")
$existingOutput = @(Get-ChildItem -LiteralPath $resolvedOutput -Force)
if ($existingOutput | Where-Object { ($_.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0 }) {
    throw "Refusing a reparse point in manifest output directory: $resolvedOutput"
}
$unexpected = @($existingOutput | Where-Object { $_.Name -notin $allowedNames })
if ($unexpected.Count -gt 0) { throw "Manifest output directory contains unrelated content: $($unexpected.Name -join ', ')" }

$yamlVersion = @"
# Local verification sample only. Owner identity and URLs were provided at invocation.
# yaml-language-server: `$schema=https://aka.ms/winget-manifest.version.$schemaVersion.schema.json
PackageIdentifier: $(ConvertTo-YamlScalar $PackageIdentifier)
PackageVersion: $(ConvertTo-YamlScalar $version.Version)
DefaultLocale: en-US
ManifestType: version
ManifestVersion: $schemaVersion
"@
$yamlInstaller = @"
# Local verification sample only; do not submit until the package owner confirms every field.
# yaml-language-server: `$schema=https://aka.ms/winget-manifest.installer.$schemaVersion.schema.json
PackageIdentifier: $(ConvertTo-YamlScalar $PackageIdentifier)
PackageVersion: $(ConvertTo-YamlScalar $version.Version)
InstallerLocale: en-US
Platform:
- Windows.Desktop
MinimumOSVersion: 10.0.19041.0
InstallModes:
- silent
- silentWithProgress
UpgradeBehavior: install
Installers:
- Architecture: x64
  InstallerUrl: $(ConvertTo-YamlScalar $InstallerUrl)
  InstallerSha256: $hash
  InstallerType: inno
  Scope: user
  ProductCode: $(ConvertTo-YamlScalar $appId)
ManifestType: installer
ManifestVersion: $schemaVersion
"@
$yamlLocale = @"
# Local verification sample only; do not submit until the package owner confirms every field.
# yaml-language-server: `$schema=https://aka.ms/winget-manifest.defaultLocale.$schemaVersion.schema.json
PackageIdentifier: $(ConvertTo-YamlScalar $PackageIdentifier)
PackageVersion: $(ConvertTo-YamlScalar $version.Version)
PackageLocale: en-US
Publisher: $(ConvertTo-YamlScalar $Publisher)
PackageName: GhostEdit
ShortDescription: Selected-text correction with GhostEdit
License: $(ConvertTo-YamlScalar $License)
LicenseUrl: $(ConvertTo-YamlScalar $LicenseUrl)
PackageUrl: $(ConvertTo-YamlScalar $PackageUrl)
ManifestType: defaultLocale
ManifestVersion: $schemaVersion
"@

$files = @(
    @{ Name = "$PackageIdentifier.yaml"; Content = $yamlVersion },
    @{ Name = "$PackageIdentifier.installer.yaml"; Content = $yamlInstaller },
    @{ Name = "$PackageIdentifier.locale.en-US.yaml"; Content = $yamlLocale }
)
foreach ($file in $files) {
    $path = Join-Path $resolvedOutput $file.Name
    Set-Content -LiteralPath $path -Value $file.Content.TrimStart() -Encoding utf8NoBOM
}
if ($yamlInstaller -notmatch "InstallerSha256: $hash" -or $yamlInstaller -notmatch [regex]::Escape($appId)) {
    throw 'Generated installer manifest lost the artifact hash or fixed Inno AppId.'
}
Write-Output "Verification-only WinGet manifest files: $resolvedOutput"
Write-Output "Package identifier and publisher came from explicit owner-supplied arguments; no submission was made."
