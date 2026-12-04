<#
.SYNOPSIS
  Removes HASA Console from the teacher PC. The database (classes, problems, results) is NOT deleted; remove it
  with SQL Server tools if it is no longer needed.
#>
param([switch]$DryRun)
$ErrorActionPreference = 'Stop'
$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin -and -not $DryRun) {
    $p = Start-Process powershell -Verb RunAs -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$PSCommandPath`"") -Wait -PassThru
    exit $p.ExitCode
}

$key = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\HASALab.Console'
$installDir = (Get-ItemProperty -Path $key -ErrorAction SilentlyContinue).InstallLocation
if (-not $installDir -or -not (Test-Path (Join-Path $installDir 'HasaConsole.exe'))) {
    # Never delete a folder Windows doesn't list as the install (e.g. this script run from the setup package).
    Write-Host 'HASA Console isn''t installed on this PC (no Apps & features entry).'
    exit 1
}

function Step([string]$what, [scriptblock]$action) {
    if ($DryRun) { Write-Host "[dry run] $what"; return }
    Write-Host "• $what"
    & $action
}

Step 'Close HASA Console' {
    Get-Process HasaConsole -ErrorAction SilentlyContinue | ForEach-Object { $_.CloseMainWindow() | Out-Null }
    Start-Sleep -Seconds 3
    Get-Process HasaConsole -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
}
Step 'Remove the firewall rules' { Get-NetFirewallRule -Group 'HASA Lab' -ErrorAction SilentlyContinue | Remove-NetFirewallRule }
Step 'Remove the shortcuts and the Apps & features entry' {
    Remove-Item -LiteralPath (Join-Path $env:ProgramData 'Microsoft\Windows\Start Menu\Programs\HASA Console.lnk') -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath (Join-Path ([Environment]::GetFolderPath('CommonDesktopDirectory')) 'HASA Console.lnk') -ErrorAction SilentlyContinue
    Remove-Item -Path $key -Recurse -ErrorAction SilentlyContinue
}
Step "Delete $installDir" {
    Set-Location $env:SystemRoot
    Remove-Item -LiteralPath $installDir -Recurse -Force
}
if ($DryRun) { Write-Host 'Dry run: nothing was changed.' } else { Write-Host 'HASA Console is removed. Its database was kept.' }
