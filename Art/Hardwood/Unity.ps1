[CmdletBinding()]
param([switch]$Film,[switch]$Stills)
$ErrorActionPreference='Stop'
$project=(Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$version=(Get-Content (Join-Path $project 'ProjectSettings/ProjectVersion.txt') -First 1).Split(' ')[1]
$editor=Join-Path $env:ProgramFiles "Unity/Hub/Editor/$version/Editor/Unity.exe"
if(!(Test-Path $editor)){throw "Missing Unity Editor $version"}
if(Test-Path (Join-Path $project 'Temp/UnityLockfile')){throw 'Close the Palm project in Unity before running the batch capture.'}
$hub=Get-Command unityhub.exe -ErrorAction SilentlyContinue
if($hub -and !(Get-Process -Name 'Unity Hub' -ErrorAction SilentlyContinue)){
    Start-Process -FilePath $hub.Source -WindowStyle Hidden -ArgumentList '--silent'
    Start-Sleep -Seconds 8
}
$log=Join-Path $PSScriptRoot 'UnityBatch.log'
$mode='-nographics -quit -executeMethod HardwoodBuilder.Build'
if($Film -or $Stills){$mode='-force-d3d11 -solo -survey -executeMethod HardwoodBuilder.Proof'}
if($Film){$mode+=' -hardwoodFilm'}
$argsForEditor="-batchmode $mode -projectPath `"$project`" -logFile `"$log`""
$proc=Start-Process -FilePath $editor -WindowStyle Hidden -ArgumentList $argsForEditor -Wait -PassThru
if($proc.ExitCode -eq 198){throw 'Unity could not activate. Open Unity Hub and verify your session and license.'}
if($proc.ExitCode -ne 0){throw "Unity exited with $($proc.ExitCode). See $log"}
if((Select-String -Path $log -Pattern 'Hardwood check ').Count -ne 30){throw "Missing tree validation records. See $log"}
if(Select-String -Path $log -Pattern 'Shader error|error CS[0-9]|Exception:'){throw "Unity reported an error. See $log"}
if($Film -and (Select-String -Path $log -Pattern 'Hardwood shot complete').Count -ne 4){throw "Video did not complete. See $log"}
Write-Output "Hardwood checks passed. See $log"
