param(
    [ValidateSet('Core','Runtime','Tooling','StateCleanup','SignalCore','SignalRuntime')][string]$Suite = 'Core',
    [ValidateRange(1,10)][int]$Repeat = 1,
    [switch]$CompileAll,
    [ValidateRange(60,3600)][int]$TimeoutSeconds = 1200
)
# Runs one suite of the project's tests in the open editor and fails when a test fails.
#
# A suite is a test class of the ArHunt.Tests assembly (Assets/_Project/Tests): <Suite>Tests. Core and SignalCore
# run in edit mode; the others enter Play mode in Signal Hunter's scene themselves and stop it when they end, so
# the editor must not be playing when a run starts. The same tests are in the editor's Test Runner window.
# -CompileAll compiles the scripts under Tools/Review and Tools/Setup without running them (the tests themselves
# are compiled by the editor).
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
Push-Location $projectRoot
try {
    $results = [System.Collections.Generic.List[object]]::new()
    $logDir = Join-Path $projectRoot 'Logs/Verification'
    New-Item -ItemType Directory -Force $logDir | Out-Null
    $logPath = Join-Path $logDir ('run-' + [guid]::NewGuid().ToString('N') + '.json')
    # The test assembly writes a finished run's results here (TestRunLog).
    $reportPath = Join-Path $logDir 'test-run.json'
    function Save { ConvertTo-Json -InputObject @($results) -Depth 20 | Set-Content -LiteralPath $logPath -Encoding utf8 }
    for ($pass = 1; $pass -le $Repeat; $pass++) {
        if ($CompileAll) {
            foreach ($file in Get-ChildItem Tools/Review,Tools/Setup -Filter *.cs | Sort-Object FullName) {
                $raw = & unity command run_script --file $file.FullName --dry_run true --format json
                $exitCode = $LASTEXITCODE
                $response = ($raw -join "`n") | ConvertFrom-Json
                $ok = $exitCode -eq 0 -and $response.success -and $response.data.result.success -ne $false
                $results.Add([pscustomobject]@{pass=$pass;entry=$file.FullName;passed=$ok;response=$response})
                Save
                if (!$ok) { throw "Compilation failed: $($file.FullName). Details: $logPath" }
                Write-Host "PASS $pass : $($file.FullName)"
            }
            continue
        }
        $filter = "ArHunt.Tests.${Suite}Tests."
        Remove-Item -LiteralPath $reportPath -ErrorAction SilentlyContinue
        $raw = & unity command run_tests --mode editor --filter $filter --async_tests true --timeout $TimeoutSeconds --format json
        $started = ($raw -join "`n") | ConvertFrom-Json
        if ($LASTEXITCODE -ne 0 -or !$started.success) { throw "The tests of $Suite could not be started: $($raw -join ' ')" }
        $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
        while (!(Test-Path -LiteralPath $reportPath)) {
            if ((Get-Date) -ge $deadline) {
                throw "The tests of $Suite did not end within $TimeoutSeconds seconds; they keep running in the editor."
            }
            Start-Sleep -Seconds 3
            # The editor does not answer while it reloads scripts on entering or leaving Play mode.
            $raw = & unity command test_status --format json
            if ($LASTEXITCODE -ne 0) { continue }
            try { $status = (($raw -join "`n") | ConvertFrom-Json).data.result } catch { continue }
            if ($status.status -eq 'error' -or $status.status -eq 'cancelled') {
                throw "The tests of $Suite ended as '$($status.status)': $($status.message)"
            }
        }
        Start-Sleep -Milliseconds 500
        $report = Get-Content -LiteralPath $reportPath -Raw -Encoding utf8 | ConvertFrom-Json
        $tests = @($report.results)
        # A report of other tests, or of no test at all, is not a pass.
        if (@($tests | Where-Object { !$_.name.StartsWith($filter) }).Count -gt 0) {
            throw "The run did not report the tests of $Suite."
        }
        foreach ($test in ($tests + $report.suiteFailures)) {
            $ok = $test.status -eq 'Passed'
            $results.Add([pscustomobject]@{pass=$pass;entry=$test.name;passed=$ok;status=$test.status;duration=$test.duration;message=$test.message;stackTrace=$test.stackTrace})
            if ($ok) { Write-Host "PASS $pass : $($test.name)" } else { Write-Host "FAIL $pass : $($test.name)`n$($test.message)" }
        }
        Save
        if ($report.status -ne 'Passed' -or $report.failed -gt 0 -or $tests.Count -eq 0) {
            throw "Verification failed: $Suite ended as '$($report.status)' with $($report.failed) failure(s) and $($tests.Count) test(s). Details: $logPath"
        }
    }
    Write-Host "Completed $($results.Count) entries. Results: $logPath"
} finally { Pop-Location }
