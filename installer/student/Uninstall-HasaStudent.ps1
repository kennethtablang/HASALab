<#
.SYNOPSIS
  Removes HASA Student and HASA Guard from a lab PC. Any lockdown settings are restored first.
  Students' saved work in their own profiles (%LOCALAPPDATA%\HasaLab) is kept.
#>
param([switch]$DryRun)
$ErrorActionPreference = 'Stop'
$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin -and -not $DryRun) {
    $p = Start-Process powershell -Verb RunAs -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$PSCommandPath`"") -Wait -PassThru
    exit $p.ExitCode
}

$key = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\HASALab.Student'
$installDir = (Get-ItemProperty -Path $key -ErrorAction SilentlyContinue).InstallLocation
if (-not $installDir -or -not (Test-Path (Join-Path $installDir 'HasaStudent.exe'))) {
    # Never delete a folder Windows doesn't list as the install (e.g. this script run from the setup package).
    Write-Host 'HASA Student isn''t installed on this PC (no Apps & features entry).'
    exit 1
}
$guardExe = Join-Path $installDir 'Guard\HasaGuard.exe'

function Step([string]$what, [scriptblock]$action) {
    if ($DryRun) { Write-Host "[dry run] $what"; return }
    Write-Host "• $what"
    & $action
}

Step 'Stop HASA Student and HASA Guard' {
    Get-Process HasaStudent -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    if (Get-Service HasaGuard -ErrorAction SilentlyContinue) { Stop-Service HasaGuard -Force -ErrorAction SilentlyContinue }
}
Step 'Restore any settings a lockdown left behind' {
    if (Test-Path $guardExe) { & $guardExe restore }
}
Step 'Remove the HASA Guard service' {
    if (Get-Service HasaGuard -ErrorAction SilentlyContinue) { sc.exe delete HasaGuard | Out-Null }
}
Step 'Remove the sign-in start, the Start menu entry and the Apps & features entry' {
    Remove-ItemProperty -Path 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Run' -Name 'HASA Student' -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath (Join-Path $env:ProgramData 'Microsoft\Windows\Start Menu\Programs\HASA Student.lnk') -ErrorAction SilentlyContinue
    Remove-Item -Path $key -Recurse -ErrorAction SilentlyContinue
}
Step "Delete $installDir" {
    Set-Location $env:SystemRoot
    Remove-Item -LiteralPath $installDir -Recurse -Force
}
if ($DryRun) { Write-Host 'Dry run: nothing was changed.' } else { Write-Host 'HASA Student and HASA Guard are removed.' }
