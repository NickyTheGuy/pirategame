param([ValidateSet('Dry','Flood','Deck')] [string]$View = 'Dry')
$ErrorActionPreference = 'Stop'
$builds = Join-Path (Split-Path $PSScriptRoot) 'Builds'
$exe = Join-Path $builds 'Client/PirateGame.exe'
if (!(Test-Path -LiteralPath $exe)) { throw 'Build the Windows client first.' }
$folder = "$builds/Frames/$(Get-Date -Format yyyyMMdd-HHmmss)-$View"
New-Item -ItemType Directory -Path $folder -Force | Out-Null
$log = "$folder/player.log"
$mode = @{Dry='-dryTrace'; Flood='-flood'; Deck=''}[$View]
$expected = @{Dry=1; Flood=5; Deck=2}[$View]
$player = Start-Process -FilePath $exe -WindowStyle Hidden -WorkingDirectory $folder -PassThru -ArgumentList (
    "-mute -solo -frameTest -uncapped $mode -force-d3d11 -screen-fullscreen 0 " +
    "-screen-width 1920 -screen-height 1080 -logFile `"$log`"")

# Idle editors can keep compiler processes alive. Measure their CPU time.
function Get-FrameTestCPU([string]$Name) {
    $workers = [Diagnostics.Process]::GetProcessesByName($Name)
    $seconds = 0
    foreach ($worker in $workers) {
        try { $seconds += $worker.TotalProcessorTime.TotalSeconds }
        catch [InvalidOperationException] { } # Finished between listing and sampling.
        finally { $worker.Dispose() }
    }
    $seconds
}
$playerName = [IO.Path]::GetFileNameWithoutExtension($exe)
$activity = while (!$player.WaitForExit(1000)) {
    $clients = [Diagnostics.Process]::GetProcessesByName($playerName)
    [pscustomobject]@{
        UTC=[DateTime]::UtcNow.ToString('o')
        CompilerCPUSeconds=Get-FrameTestCPU 'UnityShaderCompiler'
        EditorCPUSeconds=Get-FrameTestCPU 'Unity'
        Players=$clients.Length
    }
    foreach ($client in $clients) { $client.Dispose() }
}
$activity | Export-Csv "$folder/Compilers.csv"
Write-Output "Frame test saved in $folder"
if ($player.ExitCode -ne 0 -or !(Select-String -LiteralPath $log -SimpleMatch 'Muted player. Listener volume=0' -Quiet)) {
    throw "Player or mute check failed. See $log"
}
$views = @(Select-String -LiteralPath $log -Pattern '^Frame test .*offscreen=')
if ($views.Count -ne $expected) { throw "Incomplete camera measurements. See $log" }
$views.Line
if ($activity.Players -gt 1) {
    Write-Warning 'Another copy of the game was running during this launch. Check the overlap in Compilers.csv.'
}
for ($i = 1; $i -lt $activity.Count; $i++) {
    if ($activity[$i].CompilerCPUSeconds - $activity[$i-1].CompilerCPUSeconds -gt 1 -or
        $activity[$i].EditorCPUSeconds - $activity[$i-1].EditorCPUSeconds -gt 1) {
        Write-Warning 'Unity editor or shader worker activity overlapped this launch. Check Compilers.csv before comparing timings.'
        break
    }
}
