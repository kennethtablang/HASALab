<#
.SYNOPSIS
  Installs HASA Console (with HASA Hub) on the teacher PC (spec 18.1).
.DESCRIPTION
  - Copies HASA Console, the problem bank and the compilers to C:\Program Files\HASA Lab Console.
  - Opens the Windows Firewall for HASA Hub on private and domain networks: TCP 5080 (students connect) and
    UDP 5081 (students find the Hub). Public networks stay closed.
  - Adds HASA Console to the Start menu, the desktop and Apps & features.
  - Checks for SQL Server (LocalDB or SQL Server Express). HASA Console's first-run setup creates the database
    when the teacher agrees; it never creates one on its own.
.EXAMPLE
  setup.cmd
.EXAMPLE
  .\Install-HasaConsole.ps1 -DryRun     # shows what would be done, changes nothing
#>
[CmdletBinding(PositionalBinding = $false)]
param(
    [string]$InstallDir = (Join-Path $env:ProgramFiles 'HASA Lab Console'),
    [switch]$NoFirewall,
    [switch]$DryRun
)
$ErrorActionPreference = 'Stop'

$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin -and -not $DryRun) {
    $argList = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$PSCommandPath`"", '-InstallDir', "`"$InstallDir`"")
    if ($NoFirewall) { $argList += '-NoFirewall' }
    $p = Start-Process powershell -Verb RunAs -ArgumentList $argList -Wait -PassThru
    exit $p.ExitCode
}

$source = Join-Path $PSScriptRoot 'files'
$version = (Get-Content -LiteralPath (Join-Path $PSScriptRoot 'VERSION.txt') -TotalCount 1 -ErrorAction SilentlyContinue) -replace '^HASA Lab ', ''
if (-not $version) { $version = '0.0.0' }
$exe = Join-Path $InstallDir 'HasaConsole.exe'

function Step([string]$what, [scriptblock]$action) {
    if ($DryRun) { Write-Host "[dry run] $what"; return }
    Write-Host "• $what"
    & $action
}

if (-not (Test-Path (Join-Path $source 'HasaConsole.exe'))) { throw "files\HasaConsole.exe not found next to this script ($source)." }

Step 'Close HASA Console if it is running' {
    Get-Process HasaConsole -ErrorAction SilentlyContinue | ForEach-Object { $_.CloseMainWindow() | Out-Null }
    Start-Sleep -Seconds 3
    Get-Process HasaConsole -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
}

Step "Copy the files to $InstallDir" {
    New-Item -ItemType Directory -Force $InstallDir | Out-Null
    robocopy $source $InstallDir /MIR /NFL /NDL /NJH /NJS /NP | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "Copying the files failed (robocopy $LASTEXITCODE)." }
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Uninstall-HasaConsole.ps1') -Destination $InstallDir -Force
}

if (-not $NoFirewall) {
    Step 'Open the firewall for HASA Hub on private and domain networks (TCP 5080, UDP 5081)' {
        Get-NetFirewallRule -Group 'HASA Lab' -ErrorAction SilentlyContinue | Remove-NetFirewallRule
        New-NetFirewallRule -DisplayName 'HASA Hub (students connect, TCP 5080)' -Group 'HASA Lab' -Direction Inbound -Program $exe `
            -Protocol TCP -LocalPort 5080 -Profile Domain, Private -Action Allow | Out-Null
        New-NetFirewallRule -DisplayName 'HASA Hub (students find it, UDP 5081)' -Group 'HASA Lab' -Direction Inbound -Program $exe `
            -Protocol UDP -LocalPort 5081 -Profile Domain, Private -Action Allow | Out-Null
    }
}

Step 'Add HASA Console to the Start menu and the desktop' {
    $shell = New-Object -ComObject WScript.Shell
    foreach ($folder in (Join-Path $env:ProgramData 'Microsoft\Windows\Start Menu\Programs'), [Environment]::GetFolderPath('CommonDesktopDirectory')) {
        $link = $shell.CreateShortcut((Join-Path $folder 'HASA Console.lnk'))
        $link.TargetPath = $exe
        $link.WorkingDirectory = $InstallDir
        $link.Save()
    }
}

Step 'Add HASA Console to Apps & features (for uninstalling)' {
    $key = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\HASALab.Console'
    New-Item -Path $key -Force | Out-Null
    Set-ItemProperty -Path $key -Name DisplayName -Value 'HASA Console'
    Set-ItemProperty -Path $key -Name DisplayVersion -Value $version
    Set-ItemProperty -Path $key -Name Publisher -Value 'Elevare Foundry'
    Set-ItemProperty -Path $key -Name InstallLocation -Value $InstallDir
    Set-ItemProperty -Path $key -Name DisplayIcon -Value $exe
    Set-ItemProperty -Path $key -Name UninstallString -Value "powershell.exe -NoProfile -ExecutionPolicy Bypass -File `"$(Join-Path $InstallDir 'Uninstall-HasaConsole.ps1')`""
    Set-ItemProperty -Path $key -Name NoModify -Value 1 -Type DWord
}

# SQL Server: HASA Console needs one (spec 14). Only checked here; the first-run setup creates the database.
$localDb = [bool](Get-Command sqllocaldb.exe -ErrorAction SilentlyContinue)
$express = [bool](Get-Service 'MSSQL$SQLEXPRESS' -ErrorAction SilentlyContinue)
Write-Host ''
if ($DryRun) { Write-Host 'Dry run: nothing was changed.' }
else { Write-Host "HASA Console $version is installed in $InstallDir." }
if ($express) { Write-Host 'SQL Server Express found: choose .\SQLEXPRESS in HASA Console''s first-run setup.' }
elseif ($localDb) { Write-Host 'SQL Server LocalDB found: HASA Console''s first-run setup can use (localdb)\MSSQLLocalDB.' }
else { Write-Warning 'No SQL Server found. Install SQL Server Express (free) before starting HASA Console; its first-run setup then creates the database.' }
Write-Host 'Students install HASA Student with the lab secret shown in HASA Console (Session page, Show lab secret).'
