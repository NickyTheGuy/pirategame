param(
    [ValidateSet('Client','Server','LinuxServer','Both')]
    [string]$Target = 'Both',
    [string]$Editor
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$version = ((Get-Content "$root/ProjectSettings/ProjectVersion.txt" -First 1) -split ': ')[1]
if (!$Editor) { $Editor = "$env:ProgramFiles/Unity/Hub/Editor/$version/Editor/Unity.exe" }
if (!(Test-Path $Editor)) { throw "Unity $version missing. Supply -Editor with the full Unity.exe path." }
$installed = (Get-Item -LiteralPath $Editor).VersionInfo.ProductVersion -split '_' | Select-Object -First 1
if ($installed -ne $version) { throw "Expected Unity $version but found $installed. Select the pinned editor before building." }
New-Item -ItemType Directory -Force "$root/Builds" | Out-Null
$targets = if ($Target -eq 'Both') { 'Client','Server' } else { $Target }
foreach ($item in $targets) {
    $log = "$root/Builds/$item.log"
    $platform = if ($item -eq 'LinuxServer') { 'Linux64' } else { 'Win64' }
    $build = Start-Process -FilePath $Editor -PassThru -WindowStyle Hidden -ArgumentList (
        "-batchmode -nographics -quit -projectPath `"$root`" -buildTarget $platform " +
        "-executeMethod PirateBuild.$item -logFile `"$log`"")
    # Let a running game keep its frame budget during cold shader builds.
    # On Windows the compiler workers inherit the batch editor's priority.
    if ($env:OS -eq 'Windows_NT' -and !$build.HasExited) {
        $build.PriorityClass = [Diagnostics.ProcessPriorityClass]::BelowNormal
    }
    $build.WaitForExit()
    if ($build.ExitCode -ne 0) { throw "$item failed. See $log" }
    Write-Output "$item built. See $log"
}
