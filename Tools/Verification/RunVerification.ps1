param(
    [ValidateSet('Core','Runtime','Tooling','StateCleanup','SignalCore','SignalRuntime')][string]$Suite = 'Core',
    [ValidateRange(1,10)][int]$Repeat = 1,
    [switch]$Reverse,
    [switch]$CompileAll,
    [ValidateRange(10000,600000)][int]$TimeoutMs = 120000
)
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$groups = @{
    SignalCore = @('VerifyGameSeparation.Core','VerifySignalProgress.Core','VerifySignalContentSchema.Core','VerifySignalEconomy.Core','VerifySignalCrafting.Core','VerifySignalLootEquipment.Core','VerifySignalElements.Core','VerifySignalItems.Core')
    SignalRuntime = @('VerifyGameSeparation.Runtime','VerifySignalProgress.Runtime','VerifySignalProgress.Ui','VerifySignalEconomy.Runtime','VerifySignalCrafting.Runtime','VerifySignalLootEquipment.Runtime','VerifySignalElements.Runtime','VerifySignalItems.Runtime','VerifySignalHandInput.Runtime','VerifySignalBossParts.Runtime')
    Core = @('VerifyCoreRegression.Run', 'VerifyHuntModel.Core', 'VerifyMonsterCombat.Core', 'VerifyPortrait.Run', 'VerifyBiomeDataConnections.Regression', 'VerifyToolArchitecture.Core')
    Runtime = @('VerifyHuntModel.Runtime', 'VerifyMonsterCombat.Runtime', 'VerifySensorOutput.Runtime', 'VerifyBiomeDataConnections.Run', 'VerifyAppLifecycle.Runtime', 'VerifyFieldIsolation.Runtime', 'VerifyObjectPresentationData.Motions')
    Tooling = @('VerifyVerificationTools.Runtime')
    StateCleanup = @('VerifyInstallationFlow.Preview','VerifyInstallationFlow.Run','VerifyDeviceControls.Run','VerifyBossBattle.Runtime','VerifyBossBattle.MovingUi','VerifyBossBattle.Review','VerifyBiomeRetry.Run','VerifyGameplayData.Runtime','VerifyVoiceLifecycle.Runtime','VerifyAdaptiveLighting.Live','VerifyFieldMainLight.Live','VerifyEngineModels.Live','DesktopBugSweep.Preview','DesktopBugSweep.Run','VerifyRuleConnections.Runtime','VerifyToolArchitecture.Runtime','VerifySharedEncounters.Runtime')
}
Push-Location $projectRoot
try {
    $cases = @($groups[$Suite])
    if ($Reverse) { [array]::Reverse($cases) }
    $results = [System.Collections.Generic.List[object]]::new()
    $logDir = Join-Path $projectRoot 'Logs/Verification'
    New-Item -ItemType Directory -Force $logDir | Out-Null
    $logPath = Join-Path $logDir ('run-' + [guid]::NewGuid().ToString('N') + '.json')
    for ($pass = 1; $pass -le $Repeat; $pass++) {
        $entries = if ($CompileAll) { Get-ChildItem Tools/Verification,Tools/Review,Tools/Setup -Filter *.cs | Sort-Object FullName } else { $cases }
        foreach ($entry in $entries) {
            if ($CompileAll) {
                $label = $entry.FullName
                $arguments = @('command','run_script','--file',$entry.FullName,'--dry_run','true','--format','json')
            } else {
                $label = $entry
                $className = $entry.Split('.')[0]
                $arguments = @('command','run_script','--file',"Tools/Verification/$className.cs",'--entry',$entry,'--timeout_ms',"$TimeoutMs",'--format','json')
            }
            $raw = & unity @arguments
            $exitCode = $LASTEXITCODE
            $response = ($raw -join "`n") | ConvertFrom-Json
            $results.Add([pscustomobject]@{pass=$pass;entry=$label;response=$response})
            ConvertTo-Json -InputObject @($results) -Depth 50 | Set-Content -LiteralPath $logPath -Encoding utf8
            if ($exitCode -ne 0 -or !$response.success -or $response.data.result.success -eq $false) {
                $timedOut = @($response.errors | Where-Object { "$($_.code)" -match 'TIMEOUT' }).Count -gt 0
                if ($timedOut) {
                    Write-Warning "The entry exceeded $TimeoutMs ms. run_script reports a timeout but the detached task keeps running inside the editor; the CLI cannot stop it, and re-entering Play mode does not guarantee it ends. Wait, or restart the editor if in doubt."
                }
                throw "Verification failed: $label. Details: $logPath"
            }
            Write-Host "PASS $pass : $label"
        }
    }
    Write-Host "Completed $($results.Count) entries. Results: $logPath"
} finally { Pop-Location }
