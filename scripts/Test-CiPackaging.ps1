$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Import-Module (Join-Path $PSScriptRoot 'GhostEdit.Build.psm1') -Force

$passed = 0
function Assert-Equal([object] $Expected, [object] $Actual, [string] $Name) {
    if ($Expected -ne $Actual) { throw "$Name expected '$Expected', got '$Actual'." }
    $script:passed++
}
function Assert-Contains([string] $Text, [string] $Pattern, [string] $Name) {
    if ($Text -notmatch $Pattern) { throw "$Name did not contain expected pattern '$Pattern'." }
    $script:passed++
}
function Assert-NotContains([string] $Text, [string] $Pattern, [string] $Name) {
    if ($Text -match $Pattern) { throw "$Name unexpectedly contained '$Pattern'." }
    $script:passed++
}
function Assert-Throws([scriptblock] $Action, [string] $ExpectedText, [string] $Name) {
    try { & $Action } catch {
        if ($_.Exception.Message -notlike "*$ExpectedText*") { throw "$Name threw an unexpected error: $($_.Exception.Message)" }
        $script:passed++
        return
    }
    throw "$Name should have failed."
}

$stable = Resolve-GhostEditVersion -Tag 'v12.34.56' -ForReleaseTag
Assert-Equal '12.34.56' $stable.Version 'Version'
Assert-Equal '12.34.56' $stable.BaseVersion 'BaseVersion'
Assert-Equal $false $stable.IsPrerelease 'Stable release classification'
$releaseCandidate = Resolve-GhostEditVersion -Tag 'v12.34.56-rc10' -ForReleaseTag
Assert-Equal '12.34.56-rc10' $releaseCandidate.Version 'Release candidate version'
Assert-Equal '12.34.56' $releaseCandidate.BaseVersion 'Release candidate numeric version'
Assert-Equal $true $releaseCandidate.IsPrerelease 'Release candidate classification'
foreach ($invalidReleaseTag in @('v1.2.3-beta1', 'v1.2.3-rc', 'v1.2.3-rc.1', 'v1.2.3-rc1-extra', 'v1.2.3-RC1', 'v1.2.3-manual')) {
    Assert-Throws { Resolve-GhostEditVersion -Tag $invalidReleaseTag -ForReleaseTag } 'Invalid release tag' "Reject $invalidReleaseTag for publication"
}
$pre = Resolve-GhostEditVersion -Tag 'v2.0.1-rc.1'
Assert-Equal '2.0.1-rc.1' $pre.Version 'Prerelease version'
Assert-Equal $true $pre.IsPrerelease 'Prerelease classification'
Assert-Equal '0.1.0-manual' (Resolve-GhostEditVersion -Tag 'v0.1.0-manual').Version 'Manual verification label'
$max = Resolve-GhostEditVersion -Tag 'v65535.65535.65535'
Assert-Equal '65535.65535.65535' $max.BaseVersion 'Maximum numeric version'
Assert-Throws { Resolve-GhostEditVersion -Tag '1.2.3' } 'Invalid version tag' 'Missing v prefix'
Assert-Throws { Resolve-GhostEditVersion -Tag 'v01.2.3' } 'Invalid version tag' 'Leading zero'
Assert-Throws { Resolve-GhostEditVersion -Tag 'v1.2.3-01' } 'Invalid version tag' 'Numeric prerelease leading zero'
Assert-Throws { Resolve-GhostEditVersion -Tag "v1.2.3`n" } 'Invalid version tag' 'Trailing line break'
Assert-Throws { Resolve-GhostEditVersion -Tag 'v65536.0.0' } 'Windows version limit' 'Version overflow'
Assert-Throws { Resolve-GhostEditVersion -Tag 'v1.2' } 'Invalid version tag' 'Missing version component'

$missingIscc = Join-Path $env:TEMP "GhostEdit-missing-ISCC-$([guid]::NewGuid().ToString('N')).exe"
$previousIscc = $env:INNO_SETUP_ISCC
$compilerFixture = (Get-Process -Id $PID).Path
try {
    $env:INNO_SETUP_ISCC = $compilerFixture
    Assert-Throws { Find-GhostEditIscc -IsccPath $missingIscc } 'was not found at the explicit -IsccPath' 'Missing explicit Inno compiler with fallback available'
    Assert-Equal $compilerFixture (Find-GhostEditIscc -IsccPath $compilerFixture) 'Explicit Inno compiler path'
    Assert-Equal $compilerFixture (Find-GhostEditIscc) 'Inno compiler discovery without explicit path'
} finally {
    $env:INNO_SETUP_ISCC = $previousIscc
}
Assert-Throws {
    & (Join-Path $PSScriptRoot 'Build-GhostEditInstaller.ps1') -VersionTag v1.2.3 -OutputDirectory .
} 'OutputDirectory must be a strict child' 'Reject repository root output'
Assert-Throws {
    & (Join-Path $PSScriptRoot 'Build-GhostEditInstaller.ps1') -VersionTag v1.2.3 -OutputDirectory src\GhostEdit.App
} 'OutputDirectory must be a strict child' 'Reject source tree output'
Assert-Throws {
    & (Join-Path $PSScriptRoot 'Build-GhostEditInstaller.ps1') -VersionTag 'invalid' -OutputDirectory .artifacts\negative
} 'Invalid version tag' 'Reject malformed tag before build'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$iss = Get-Content -LiteralPath (Join-Path $repoRoot 'installer\GhostEdit.iss') -Raw
$installerBuilder = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Build-GhostEditInstaller.ps1') -Raw
Assert-Contains $iss 'AppId=\{\{F4D0D32A-4A5B-48AB-9A87-C5DCAC3B25A1\}' 'Fixed GhostEdit AppId'
Assert-Contains $iss 'AppVersion=\{#AppVersion\}' 'Installer display version mapping'
Assert-Contains $iss 'VersionInfoProductVersion=\{#AppNumericVersion\}' 'Numeric executable metadata version mapping'
Assert-Contains $iss 'AppPublisher=\{#AppPublisher\}' 'Owner-configured publisher metadata'
Assert-Contains $iss 'PrivilegesRequired=lowest' 'Per-user default'
Assert-Contains $iss 'ArchitecturesAllowed=x64compatible' 'x64 installer architecture'
Assert-Contains $iss 'ArchitecturesInstallIn64BitMode=x64compatible' '64-bit installation registry view'
Assert-Contains $iss 'MinVersion=10\.0\.19041' 'Windows 19041 minimum'
Assert-Contains $iss 'DefaultDirName=\{localappdata\}\\Programs\\GhostEdit' 'Per-user installation directory'
Assert-Contains $iss 'skipifsilent' 'Silent install does not launch app'
Assert-NotContains $installerBuilder 'SignTool|/S[^a-zA-Z]' 'No configured signing tool'
Assert-Contains $installerBuilder 'Get-AuthenticodeSignature' 'Unsigned output verification'
Assert-NotContains $iss 'UninstallDelete' 'Preserve user settings on uninstall'
Assert-NotContains $iss 'taskkill|RunOnce|\\Run\b' 'No forced kill or startup registration'
$lifecycleScript = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Test-GhostEditInstallerLifecycle.ps1') -Raw
Assert-Contains $lifecycleScript 'GITHUB_ACTIONS.*AllowLocalDisposableRunner' 'Explicit disposable-runner gate'
Assert-Contains $lifecycleScript 'IncludeDescendants' 'Reparse-point tree guard before cleanup'
Assert-Contains $lifecycleScript 'WindowStyle Hidden' 'Hidden lifecycle installer processes'

$workflow = Get-Content -LiteralPath (Join-Path $repoRoot '.github\workflows\release.yml') -Raw
Assert-Contains $workflow ([regex]::Escape("'v[0-9]+.[0-9]+.[0-9]+'")) 'Stable tag trigger'
Assert-Contains $workflow ([regex]::Escape("'v[0-9]+.[0-9]+.[0-9]+-rc[0-9]+'")) 'Release candidate tag trigger'
Assert-Contains $workflow ([regex]::Escape('-ForReleaseTag:($env:GITHUB_EVENT_NAME -eq ''push'')')) 'Strict version validation for tag pushes'
Assert-Contains $workflow '(?m)^      - name: Resolve version from event input\r?\n        id: version\r?$' 'Version step exposes outputs to downstream jobs'
Assert-Contains $workflow 'Build-GhostEditInstaller\.ps1' 'Active Inno build entry point'
Assert-Contains $workflow 'contents: write' 'Scoped release permission'
Assert-Contains $workflow 'GHOSTEDIT_WINGET_PUBLISH_ENABLED' 'Explicit WinGet opt-in'
Assert-Contains $workflow 'Test-GhostEditInstallerLifecycle\.ps1' 'Disposable-runner lifecycle check'
Assert-Contains $workflow "version = '6.7.3'" 'Pinned Inno compiler package'
Assert-Contains $workflow 'dotnet nuget verify .*--all' 'Verify compiler package signature'
Assert-Contains $workflow 'needs\.prepare\.outputs\.prerelease == .false.' 'Stable-only WinGet job'
Assert-NotContains $workflow 'MakeAppx|MSIX|Store|GHOSTEDIT_STORE|\.msixupload|\.appxsym' 'No active Store/MSIX workflow dependency'
$writePermissionCount = ([regex]::Matches($workflow, 'contents: write')).Count
Assert-Equal 1 $writePermissionCount 'Single contents:write permission'
Assert-NotContains $workflow '(?m)^permissions:\s*\r?\n\s+contents:\s*write' 'No global write permission'

$artifactRoot = Join-Path $repoRoot '.artifacts\test-winget'
New-Item -ItemType Directory -Path $artifactRoot -Force | Out-Null
$setupFixture = Join-Path $artifactRoot 'GhostEdit-v1.2.3-x64-setup.exe'
$manifestRoot = Join-Path $artifactRoot 'manifests'
New-Item -ItemType Directory -Path $manifestRoot -Force | Out-Null
Set-Content -LiteralPath $setupFixture -Value 'synthetic installer fixture' -NoNewline -Encoding ascii
try {
    & (Join-Path $PSScriptRoot 'New-GhostEditWinGetManifest.ps1') `
        -VersionTag v1.2.3 -InstallerPath $setupFixture `
        -InstallerUrl 'https://example.invalid/GhostEdit-v1.2.3-x64-setup.exe' `
        -PackageIdentifier 'Test.GhostEdit' -Publisher 'Test Publisher' `
        -PackageUrl 'https://example.invalid/ghostedit' -License 'Test-only' `
        -LicenseUrl 'https://example.invalid/license' -OutputDirectory '.artifacts\test-winget\manifests'
    $manifestFiles = @(Get-ChildItem -LiteralPath $manifestRoot -Filter '*.yaml' -File)
    Assert-Equal 3 $manifestFiles.Count 'Generated WinGet manifest file count'
    $installerYaml = Get-Content -LiteralPath (Join-Path $manifestRoot 'Test.GhostEdit.installer.yaml') -Raw
    Assert-Contains $installerYaml 'InstallerType: inno' 'WinGet installer type'
    Assert-Contains $installerYaml 'Scope: user' 'WinGet install scope'
    Assert-Contains $installerYaml ([regex]::Escape((Get-FileHash -LiteralPath $setupFixture -Algorithm SHA256).Hash)) 'WinGet artifact SHA256'
    Assert-Contains $installerYaml '\{F4D0D32A-4A5B-48AB-9A87-C5DCAC3B25A1\}_is1' 'WinGet stable ProductCode'
    Assert-Contains $installerYaml 'yaml-language-server:.*winget-manifest\.installer\.1\.10\.0\.schema\.json' 'WinGet installer schema reference'
    Assert-Contains $installerYaml 'Local verification sample only' 'WinGet sample is non-submittable'
} finally {
    if (Test-Path -LiteralPath $artifactRoot) { Remove-Item -LiteralPath $artifactRoot -Recurse -Force }
    if (Test-Path -LiteralPath $setupFixture) { Remove-Item -LiteralPath $setupFixture -Force }
}
Assert-Throws {
    & (Join-Path $PSScriptRoot 'New-GhostEditWinGetManifest.ps1') `
        -VersionTag v1.2.3-rc.1 -InstallerPath $setupFixture `
        -InstallerUrl 'https://example.invalid/x.exe' -PackageIdentifier 'Test.GhostEdit' `
        -Publisher 'Test Publisher' -PackageUrl 'https://example.invalid/app' `
        -License 'Test-only' -LicenseUrl 'https://example.invalid/license'
} 'stable-release only' 'Skip prerelease WinGet manifests'
Assert-Throws {
    & (Join-Path $PSScriptRoot 'New-GhostEditWinGetManifest.ps1') `
        -VersionTag v1.2.3 -InstallerPath $setupFixture -InstallerUrl 'http://example.invalid/x.exe' `
        -PackageIdentifier 'Test.GhostEdit' -Publisher 'Test Publisher' `
        -PackageUrl 'https://example.invalid/app' -License 'Test-only' -LicenseUrl 'https://example.invalid/license'
} 'absolute HTTPS URL' 'Reject insecure installer URL'

$trxRoot = Join-Path $env:TEMP "GhostEdit-TrxGuard-$([guid]::NewGuid().ToString('N'))"
$trxPassed = Join-Path $trxRoot 'passed'
$trxNotExecuted = Join-Path $trxRoot 'not-executed'
$trxAborted = Join-Path $trxRoot 'aborted'
foreach ($directory in @($trxPassed, $trxNotExecuted, $trxAborted)) { New-Item -ItemType Directory -Path $directory -Force | Out-Null }
function Write-TrxFixture([string] $Directory, [string] $Outcome, [string] $Counters) {
    $xml = "<TestRun xmlns=`"http://microsoft.com/schemas/VisualStudio/TeamTest/2010`"><ResultSummary outcome=`"$Outcome`"><Counters $Counters /></ResultSummary></TestRun>"
    Set-Content -LiteralPath (Join-Path $Directory 'synthetic.trx') -Value $xml -Encoding utf8
}
try {
    Write-TrxFixture $trxPassed 'Completed' 'total="2" executed="2" passed="2" failed="0" error="0" timeout="0" aborted="0" inconclusive="0" passedButRunAborted="0" notRunnable="0" notExecuted="0" disconnected="0" inProgress="0" pending="0"'
    Write-TrxFixture $trxNotExecuted 'Completed' 'total="2" executed="0" passed="0" failed="0" error="0" timeout="0" aborted="0" inconclusive="0" passedButRunAborted="0" notRunnable="0" notExecuted="2" disconnected="0" inProgress="0" pending="0"'
    Write-TrxFixture $trxAborted 'Aborted' 'total="1" executed="1" passed="0" failed="0" error="0" timeout="0" aborted="1" inconclusive="0" passedButRunAborted="0" notRunnable="0" notExecuted="0" disconnected="0" inProgress="0" pending="0"'
    & (Join-Path $PSScriptRoot 'Assert-TestResults.ps1') -ResultsDirectory $trxPassed | Out-Null
    $passed++
    Assert-Throws { & (Join-Path $PSScriptRoot 'Assert-TestResults.ps1') -ResultsDirectory $trxNotExecuted } 'No tests were executed' 'All-not-executed TRX'
    Assert-Throws { & (Join-Path $PSScriptRoot 'Assert-TestResults.ps1') -ResultsDirectory $trxAborted } "Test run outcome is 'Aborted'" 'Aborted TRX'
} finally { Remove-Item -LiteralPath $trxRoot -Recurse -Force }
Write-Output "CI packaging contract tests passed: $passed assertions."
