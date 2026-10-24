$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Import-Module (Join-Path $PSScriptRoot 'GhostEdit.Build.psm1') -Force

$passed = 0
function Assert-Equal([object] $Expected, [object] $Actual, [string] $Name) {
    if ($Expected -ne $Actual) { throw "$Name expected '$Expected', got '$Actual'." }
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

$stable = Resolve-GhostEditVersion -Tag 'v1.2.3'
Assert-Equal '1.2.3' $stable.Version 'Version'
Assert-Equal '1.2.3' $stable.BaseVersion 'BaseVersion'
Assert-Equal '1.2.3.0' $stable.PackageVersion 'PackageVersion'
Assert-Equal $false $stable.IsPrerelease 'Stable release classification'
$pre = Resolve-GhostEditVersion -Tag 'v2.0.1-rc.1'
Assert-Equal '2.0.1-rc.1' $pre.Version 'Prerelease version'
Assert-Equal '2.0.1.0' $pre.PackageVersion 'Prerelease package version'
Assert-Equal $true $pre.IsPrerelease 'Prerelease classification'
$max = Resolve-GhostEditVersion -Tag 'v65535.65535.65535'
Assert-Equal '65535.65535.65535.0' $max.PackageVersion 'Maximum package version'
Assert-Throws { Resolve-GhostEditVersion -Tag '1.2.3' } 'Invalid version tag' 'Missing v prefix'
Assert-Throws { Resolve-GhostEditVersion -Tag 'v01.2.3' } 'Invalid version tag' 'Leading zero'
Assert-Throws { Resolve-GhostEditVersion -Tag 'v1.2.3-01' } 'Invalid version tag' 'Numeric prerelease leading zero'
Assert-Throws { Resolve-GhostEditVersion -Tag "v1.2.3`n" } 'Invalid version tag' 'Trailing line break'
Assert-Throws { Resolve-GhostEditVersion -Tag "v1.2.3`r`n" } 'Invalid version tag' 'Trailing CRLF'
Assert-Throws { Resolve-GhostEditVersion -Tag ' v1.2.3' } 'Invalid version tag' 'Leading whitespace'
Assert-Throws { Resolve-GhostEditVersion -Tag "v1.2.3`t" } 'Invalid version tag' 'Trailing whitespace'
Assert-Throws { Resolve-GhostEditVersion -Tag 'v65536.0.0' } 'Windows package version limit' 'Package version overflow'
Assert-Throws { Resolve-GhostEditVersion -Tag 'v999999999999999999999999999999.0.0' } 'Windows package version limit' 'Oversized package version component'
Assert-Throws { Resolve-GhostEditVersion -Tag 'v1.2' } 'Invalid version tag' 'Missing version component'

$dev = Resolve-GhostEditPackageIdentity -Mode Development
Assert-Equal $false $dev.IsStoreIdentity 'Development identity classification'
Assert-Equal 'GhostEdit.Windows.Development' $dev.Name 'Development package identity'
Assert-Throws { Resolve-GhostEditPackageIdentity -Mode Store } 'GHOSTEDIT_STORE_IDENTITY_NAME' 'Required Store identity'
Assert-Throws {
    Resolve-GhostEditPackageIdentity -Mode Store -Name 'GhostEdit.Windows' -Publisher 'CN=GhostEdit' -PublisherDisplayName ''
} 'GHOSTEDIT_STORE_PUBLISHER_DISPLAY_NAME' 'Required Store publisher display name'
$store = Resolve-GhostEditPackageIdentity -Mode Store -Name 'GhostEdit.Windows' `
    -Publisher 'CN=GhostEdit, O=Example' -PublisherDisplayName 'GhostEdit'
Assert-Equal $true $store.IsStoreIdentity 'Configured Store identity classification'
Assert-Throws {
    & (Join-Path $PSScriptRoot 'Publish-GhostEditArtifacts.ps1') -VersionTag v1.2.3 -OutputDirectory . -IdentityMode Development
} 'OutputDirectory must be a strict child' 'Reject repository root output'
Assert-Throws {
    & (Join-Path $PSScriptRoot 'Publish-GhostEditArtifacts.ps1') -VersionTag v1.2.3 -OutputDirectory src\GhostEdit.App -IdentityMode Development
} 'OutputDirectory must be a strict child' 'Reject source tree output'

Assert-Throws { Find-GhostEditMakeAppx -WindowsKitsRoot (Join-Path $env:TEMP 'GhostEdit-missing-Windows-Kit') } `
    'Windows SDK MakeAppx was not found' 'Missing Windows SDK'

$trxRoot = Join-Path $env:TEMP "GhostEdit-TrxGuard-$([guid]::NewGuid().ToString('N'))"
$trxPassed = Join-Path $trxRoot 'passed'
$trxNotExecuted = Join-Path $trxRoot 'not-executed'
$trxAborted = Join-Path $trxRoot 'aborted'
foreach ($directory in @($trxPassed, $trxNotExecuted, $trxAborted)) {
    New-Item -ItemType Directory -Path $directory -Force | Out-Null
}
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
} finally {
    Remove-Item -LiteralPath $trxRoot -Recurse -Force
}
Write-Output "CI packaging contract tests passed: $passed assertions."
