param([Parameter(Mandatory)][string] $ResultsDirectory)
$ErrorActionPreference = 'Stop'
$paths = @(Get-ChildItem -LiteralPath $ResultsDirectory -Filter '*.trx' -File -Recurse -ErrorAction SilentlyContinue)
if ($paths.Count -eq 0) { throw "No TRX test results were produced in '$ResultsDirectory'." }
$total = 0
$executed = 0
$passed = 0
$failed = 0
$notPassed = 0
foreach ($path in $paths) {
    [xml]$trx = Get-Content -LiteralPath $path.FullName -Raw
    $summary = $trx.SelectSingleNode("//*[local-name()='ResultSummary']")
    if ($null -eq $summary) { throw "TRX result summary is missing: $($path.FullName)" }
    $counters = $summary.SelectSingleNode("./*[local-name()='Counters']")
    if ($null -eq $counters) { throw "TRX counters are missing: $($path.FullName)" }
    $total += [int]$counters.GetAttribute('total')
    $executed += [int]$counters.GetAttribute('executed')
    $passed += [int]$counters.GetAttribute('passed')
    foreach ($counterName in @('failed', 'error', 'timeout', 'aborted', 'inconclusive', 'passedButRunAborted', 'notRunnable', 'disconnected', 'inProgress', 'pending')) {
        $notPassed += [int]$counters.GetAttribute($counterName)
    }
    if ($summary.GetAttribute('outcome') -ne 'Completed') {
        throw "Test run outcome is '$($summary.GetAttribute('outcome'))' in '$($path.FullName)', not Completed."
    }
}
if ($total -eq 0 -or $executed -eq 0) { throw 'No tests were executed. The regression gate requires at least one matched test.' }
if ($passed -eq 0) { throw "No tests passed across $executed executed test(s)." }
if ($notPassed -gt 0 -or $passed -ne $executed) {
    throw "Regression gate did not pass cleanly: total=$total, executed=$executed, passed=$passed, non-passing=$notPassed."
}
Write-Output "Regression gate verified $passed passed test(s) out of $executed executed, across $($paths.Count) completed TRX file(s)."
