param([ValidateRange(1,65535)][int]$Port = 17777)
$ErrorActionPreference = 'Stop'
$builds = Join-Path (Split-Path $PSScriptRoot) 'Builds'
$client = Join-Path $builds 'Client/PirateGame.exe'
$server = Join-Path $builds 'Server/PirateServer.exe'
$logs = New-Item -ItemType Directory -Path "$builds/smoke-$([guid]::NewGuid())"
$players = @{}

function Start-Peer($name, $exe, $options) {
    $log = Join-Path $logs.FullName "$name.log"
    $players[$name] = Start-Process -FilePath $exe -WindowStyle Hidden -PassThru -ArgumentList (
        "-batchmode -nographics -port $Port $options -logFile `"$log`"")
}

function Wait-EventLine($name, $pattern) {
    $log = Join-Path $logs.FullName "$name.log"
    $deadline = (Get-Date).AddSeconds(45)
    while ((Get-Date) -lt $deadline) {
        if ($players[$name].HasExited) { break }
        if (Test-Path $log) {
            $line = Select-String -Path $log -Pattern $pattern | Select-Object -First 1
            if ($line) { return $line.Matches[0].Groups[1].Value }
        }
        Start-Sleep -Milliseconds 200
    }
    throw "Expected $pattern in $log"
}

try {
    Start-Peer server $server '-bind 127.0.0.1'
    Wait-EventLine server "Voyage listening on 127\.0\.0\.1:$Port$" | Out-Null
    foreach ($name in 'first','second','replacement') {
        Start-Peer $name $client '-connect 127.0.0.1 -walkTest'
        $id = Wait-EventLine $name 'Voyage ClientConnected id=(\d+)'
        Wait-EventLine server "Voyage ClientConnected id=$id$" | Out-Null
        Wait-EventLine $name 'Deck walk and jump confirmed' | Out-Null
        if ($name -eq 'first') { $firstId = $id }
        if ($name -eq 'second') {
            if ($firstId -eq $id) { throw 'Duplicate crew ID' }
            $players.first.Kill()
            Wait-EventLine server "Voyage ClientDisconnected id=$firstId$" | Out-Null
        }
    }
    Wait-EventLine second "Voyage PeerDisconnected id=$firstId$" | Out-Null
    Wait-EventLine second "Voyage PeerConnected id=$id$" | Out-Null
    if ($players.second.HasExited -or (Select-String -Path "$logs/second.log" -Pattern 'Voyage ClientDisconnected')) {
        throw 'Remaining client lost connection'
    }
    if (Select-String -Path "$logs/*.log" -Pattern 'Exception:|Transport failed|\[Netcode\] Error') {
        throw "Runtime error in $logs"
    }
    Write-Output "PASS - walk and jump confirmed, surviving client saw departure and replacement. Logs in $logs"
}
finally {
    foreach ($peer in $players.Values) {
        if (!$peer.HasExited) { $peer.Kill() }
        $peer.WaitForExit()
    }
}
