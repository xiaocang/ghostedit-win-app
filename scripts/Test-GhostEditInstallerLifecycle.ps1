[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $InstallerPath,
    [Parameter(Mandatory)] [string] $VersionTag,
    [string] $TestDirectory = '.artifacts\installer-lifecycle',
    [switch] $AllowLocalDisposableRunner
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Import-Module (Join-Path $PSScriptRoot 'GhostEdit.Build.psm1') -Force
$expectedVersion = (Resolve-GhostEditVersion -Tag $VersionTag).Version
if ($env:GITHUB_ACTIONS -ne 'true' -and -not $AllowLocalDisposableRunner) {
    throw 'This test installs/uninstalls GhostEdit. It is limited to a disposable GitHub Actions runner; local execution requires -AllowLocalDisposableRunner and an isolated disposable Windows account or VM.'
}
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$artifactRoot = [IO.Path]::GetFullPath((Join-Path $repoRoot '.artifacts')).TrimEnd([IO.Path]::DirectorySeparatorChar)
$testPath = if ([IO.Path]::IsPathRooted($TestDirectory)) { [IO.Path]::GetFullPath($TestDirectory) } else { [IO.Path]::GetFullPath((Join-Path $repoRoot $TestDirectory)) }
if (-not $testPath.StartsWith($artifactRoot + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
    throw "Installer lifecycle test directory must be a strict child of '$artifactRoot'."
}

function Assert-NoReparsePoints([string] $Path, [switch] $IncludeDescendants) {
    $fullPath = [IO.Path]::GetFullPath($Path)
    $cursor = $fullPath
    while ($true) {
        if (Test-Path -LiteralPath $cursor) {
            $item = Get-Item -LiteralPath $cursor -Force
            if (($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) {
                throw "Refusing a reparse point in the installer lifecycle test path: $cursor"
            }
        }
        if ($cursor.Equals($repoRoot, [StringComparison]::OrdinalIgnoreCase)) { break }
        $parent = [IO.Directory]::GetParent($cursor)
        if ($null -eq $parent -or -not $cursor.StartsWith($repoRoot + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
            throw "Test path escaped the repository root during safety validation: $cursor"
        }
        $cursor = $parent.FullName
    }
    if ($IncludeDescendants -and (Test-Path -LiteralPath $fullPath -PathType Container)) {
        $links = @(Get-ChildItem -LiteralPath $fullPath -Force -Recurse -ErrorAction Stop |
            Where-Object { ($_.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0 })
        if ($links.Count -gt 0) { throw "Refusing to recursively clean a tree containing reparse points: $fullPath" }
    }
}

Assert-NoReparsePoints -Path $testPath -IncludeDescendants
$installer = (Resolve-Path -LiteralPath $InstallerPath).Path
if ([IO.Path]::GetExtension($installer) -ne '.exe') { throw 'InstallerPath must be the built setup EXE.' }
$appId = '{F4D0D32A-4A5B-48AB-9A87-C5DCAC3B25A1}'
$uninstallKeyPath = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\${appId}_is1"
if (Test-Path -LiteralPath $uninstallKeyPath) {
    throw "A GhostEdit installation with AppId $appId already exists. Run this check only on a disposable, clean hosted runner."
}
if (Test-Path -LiteralPath $testPath) {
    Assert-NoReparsePoints -Path $testPath -IncludeDescendants
    Remove-Item -LiteralPath $testPath -Recurse -Force
}
New-Item -ItemType Directory -Path $testPath -Force | Out-Null
$installDirectory = Join-Path $testPath 'installed'
$installArguments = @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/SP-', ('/DIR="{0}"' -f $installDirectory))
$installAttempted = $false
try {
    for ($attempt = 1; $attempt -le 2; $attempt++) {
        $installAttempted = $true
        $process = Start-Process -FilePath $installer -ArgumentList $installArguments -WindowStyle Hidden -Wait -PassThru
        if ($process.ExitCode -ne 0) { throw "Silent install/reinstall attempt $attempt exited with code $($process.ExitCode)." }
        if (-not (Test-Path -LiteralPath (Join-Path $installDirectory 'GhostEdit.App.exe') -PathType Leaf)) {
            throw "Silent install attempt $attempt did not create the app executable in the requested per-user directory."
        }
        if (-not (Test-Path -LiteralPath $uninstallKeyPath)) { throw 'Silent install did not register its per-user uninstall entry.' }
        $uninstall = Get-ItemProperty -LiteralPath $uninstallKeyPath
        if ([IO.Path]::GetFullPath($uninstall.InstallLocation).TrimEnd('\') -ne [IO.Path]::GetFullPath($installDirectory).TrimEnd('\')) {
            throw "Uninstall metadata InstallLocation does not match the installed executable path: $($uninstall.InstallLocation)"
        }
        if ($uninstall.DisplayVersion -ne $expectedVersion) {
            throw "Uninstall metadata DisplayVersion '$($uninstall.DisplayVersion)' does not match expected '$expectedVersion'."
        }
    }
} finally {
    if ($installAttempted -and (Test-Path -LiteralPath $uninstallKeyPath)) {
        $uninstall = Get-ItemProperty -LiteralPath $uninstallKeyPath
        $uninstallerMatch = [regex]::Match([string]$uninstall.UninstallString, '^\s*"(?<exe>[^"]+\.exe)"')
        if (-not $uninstallerMatch.Success) { $uninstallerMatch = [regex]::Match([string]$uninstall.UninstallString, '^\s*(?<exe>\S+\.exe)') }
        if (-not $uninstallerMatch.Success) { throw "Could not safely resolve the uninstaller from registry entry '$uninstallKeyPath'." }
        $uninstaller = $uninstallerMatch.Groups['exe'].Value
        if (-not (Test-Path -LiteralPath $uninstaller -PathType Leaf) -or
            -not $uninstaller.StartsWith($installDirectory + '\', [StringComparison]::OrdinalIgnoreCase)) {
            throw "Refusing to run an uninstaller outside the disposable test install directory: $uninstaller"
        }
        $remove = Start-Process -FilePath $uninstaller -ArgumentList @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/SP-') -WindowStyle Hidden -Wait -PassThru
        if ($remove.ExitCode -ne 0) { throw "Silent uninstall exited with code $($remove.ExitCode)." }
        if (Test-Path -LiteralPath $installDirectory) { throw 'Silent uninstall left the disposable install directory behind.' }
        if (Test-Path -LiteralPath $uninstallKeyPath) { throw 'Silent uninstall left its Add/Remove Programs registration behind.' }
    }
    if (Test-Path -LiteralPath $testPath -PathType Container) {
        Assert-NoReparsePoints -Path $testPath -IncludeDescendants
        Remove-Item -LiteralPath $testPath -Recurse -Force -ErrorAction SilentlyContinue
    }
}
Write-Output 'Silent per-user install, same-version reinstall, and uninstall passed on this disposable runner.'
