<#
.SYNOPSIS
  Installs HASA Student and HASA Guard on a lab PC (spec 18.2).
.DESCRIPTION
  - Copies HASA Student, HASA Guard, the problem bank and the compilers to C:\Program Files\HASA Lab (folder
    writable by administrators only, as HASA Guard requires).
  - Writes the lab-wide settings file hasa-student.json (HASA Hub address, lockdown, USB, update feed).
  - Installs the HASA Guard service (LocalSystem, automatic start, restarts if it stops) and gives it the lab secret,
    so the teacher's offline unlock codes work on this PC.
  - Starts HASA Student at every sign-in, adds it to the Start menu and to Apps & features (uninstall).
  Student Windows accounts must be standard users (spec 9.4).
.EXAMPLE
  setup.cmd /quiet LABSECRET=ABCD-EFGH-... HUBIP=auto
.EXAMPLE
  .\Install-HasaStudent.ps1 -LabSecret ABCD-EFGH-... -HubAddress teacher-pc -Lockdown auto
.EXAMPLE
  .\Install-HasaStudent.ps1 -DryRun     # shows what would be done, changes nothing
#>
[CmdletBinding(PositionalBinding = $false)]
param(
    [string]$LabSecret = '',
    [string]$HubAddress = 'auto',
    [ValidateSet('auto', 'on', 'off')] [string]$Lockdown = 'auto',
    [switch]$BlockUsbStorage,
    [string]$UpdateFeed = '',
    [string]$InstallDir = (Join-Path $env:ProgramFiles 'HASA Lab'),
    [switch]$NoGuard,
    [switch]$Quiet,
    [switch]$DryRun,
    [Parameter(ValueFromRemainingArguments)] [string[]]$Rest = @()
)
$ErrorActionPreference = 'Stop'

# The spec's installer syntax: /quiet LABSECRET=… HUBIP=… LOCKDOWN=… BLOCKUSB=1 UPDATEFEED=…
foreach ($item in $Rest) {
    if ($item -match '^[/-]quiet$') { $Quiet = $true; continue }
    if ($item -match '^[/-]dryrun$') { $DryRun = $true; continue }
    if ($item -notmatch '^([A-Za-z]+)=(.*)$') { throw "Unknown option: $item" }
    switch ($Matches[1].ToUpperInvariant()) {
        'LABSECRET' { $LabSecret = $Matches[2] }
        'HUBIP' { $HubAddress = $Matches[2] }
        'HUBADDRESS' { $HubAddress = $Matches[2] }
        'LOCKDOWN' { $Lockdown = $Matches[2].ToLowerInvariant() }
        'BLOCKUSB' { $BlockUsbStorage = $Matches[2] -in '1', 'true', 'yes' }
        'UPDATEFEED' { $UpdateFeed = $Matches[2] }
        'INSTALLDIR' { $InstallDir = $Matches[2] }
        default { throw "Unknown option: $item" }
    }
}
if ($Lockdown -notin 'auto', 'on', 'off') { throw 'LOCKDOWN must be auto, on or off.' }

$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin -and -not $DryRun) {
    # Ask for administrator rights once, with the same options.
    $argList = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$PSCommandPath`"", '-HubAddress', "`"$HubAddress`"", '-Lockdown', $Lockdown, '-InstallDir', "`"$InstallDir`"")
    if ($LabSecret) { $argList += @('-LabSecret', "`"$LabSecret`"") }
    if ($UpdateFeed) { $argList += @('-UpdateFeed', "`"$UpdateFeed`"") }
    if ($BlockUsbStorage) { $argList += '-BlockUsbStorage' }
    if ($NoGuard) { $argList += '-NoGuard' }
    if ($Quiet) { $argList += '-Quiet' }
    $p = Start-Process powershell -Verb RunAs -ArgumentList $argList -Wait -PassThru
    exit $p.ExitCode
}

$source = Join-Path $PSScriptRoot 'files'
$version = (Get-Content -LiteralPath (Join-Path $PSScriptRoot 'VERSION.txt') -TotalCount 1 -ErrorAction SilentlyContinue) -replace '^HASA Lab ', ''
if (-not $version) { $version = '0.0.0' }

function Step([string]$what, [scriptblock]$action) {
    if ($DryRun) { Write-Host "[dry run] $what"; return }
    Write-Host "• $what"
    & $action
}

if (-not (Test-Path (Join-Path $source 'HasaStudent.exe'))) { throw "files\HasaStudent.exe not found next to this script ($source)." }
if (-not $NoGuard -and -not $LabSecret -and -not $Quiet) {
    Write-Warning 'No LABSECRET given: lockdown works, but the teacher''s offline unlock codes won''t on this PC. Copy the lab secret from HASA Console (Session page, Show lab secret).'
}
if ($InstallDir -notlike "$env:ProgramFiles*") {
    Write-Warning "Installing outside Program Files: the folder's permissions are set to administrators-only so HASA Guard trusts it."
}

$exe = Join-Path $InstallDir 'HasaStudent.exe'
$guardExe = Join-Path $InstallDir 'Guard\HasaGuard.exe'
$guardData = Join-Path $InstallDir 'Guard\data'

Step 'Stop HASA Guard and HASA Student if they are running' {
    if (Get-Service HasaGuard -ErrorAction SilentlyContinue) { Stop-Service HasaGuard -Force -ErrorAction SilentlyContinue }
    Get-Process HasaStudent, HasaGuard -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Seconds 1
}

Step "Copy the files to $InstallDir (HASA Guard's data folder is kept)" {
    New-Item -ItemType Directory -Force $InstallDir | Out-Null
    robocopy $source $InstallDir /MIR /XD $guardData /XF hasa-student.json /NFL /NDL /NJH /NJS /NP | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "Copying the files failed (robocopy $LASTEXITCODE)." }
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Uninstall-HasaStudent.ps1') -Destination $InstallDir -Force
}

Step 'Allow only administrators to change the install folder (users can read and run it); HASA Guard''s data stays administrators-only' {
    # On the folder itself (no /T): the files inherit it, while Guard\data keeps its own protected list. A recursive
    # reset would give users read access to the lab secret on every reinstall.
    icacls $InstallDir /inheritance:r /grant:r '*S-1-5-18:(OI)(CI)F' '*S-1-5-32-544:(OI)(CI)F' '*S-1-5-32-545:(OI)(CI)RX' '*S-1-15-2-1:(OI)(CI)RX' /C /Q | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Setting the folder permissions failed.' }
    if (Test-Path $guardData) {
        icacls $guardData /inheritance:r /grant:r '*S-1-5-18:(OI)(CI)F' '*S-1-5-32-544:(OI)(CI)F' /T /C /Q | Out-Null
        if ($LASTEXITCODE -ne 0) { throw 'Locking HASA Guard''s data folder failed.' }
    }
}

Step "Write the lab-wide settings (hub: $HubAddress, lockdown: $Lockdown, USB blocked: $([bool]$BlockUsbStorage))" {
    $file = Join-Path $InstallDir 'hasa-student.json'
    $settings = [ordered]@{}
    if (Test-Path $file) {
        # Keep what a technician already set (update feed and keys, HASA Mentor).
        (Get-Content -LiteralPath $file -Raw | ConvertFrom-Json).PSObject.Properties | ForEach-Object { $settings[$_.Name] = $_.Value }
    }
    $settings['hubAddress'] = $HubAddress
    $settings['lockdown'] = $Lockdown
    $settings['blockUsbStorage'] = [bool]$BlockUsbStorage
    if ($UpdateFeed) { $settings['updateFeed'] = $UpdateFeed }
    $settings | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $file -Encoding utf8
}

if (-not $NoGuard) {
    Step 'Install the HASA Guard service (LocalSystem, starts automatically, restarts if it stops)' {
        $bin = "`"$guardExe`""
        if (Get-Service HasaGuard -ErrorAction SilentlyContinue) { sc.exe config HasaGuard binPath= $bin start= auto | Out-Null }
        else { sc.exe create HasaGuard binPath= $bin start= auto DisplayName= 'HASA Guard' | Out-Null }
        if ($LASTEXITCODE -ne 0) { throw 'Creating the HASA Guard service failed.' }
        sc.exe description HasaGuard 'Locks down this PC during HASA Lab sessions and always releases it afterwards.' | Out-Null
        sc.exe failure HasaGuard reset= 86400 actions= restart/5000/restart/5000/restart/30000 | Out-Null
    }
    if ($LabSecret) {
        Step 'Give HASA Guard the lab secret (for the teacher''s offline unlock codes)' {
            & $guardExe set-secret $LabSecret
            if ($LASTEXITCODE -ne 0) { throw 'Saving the lab secret failed (see the message above).' }
        }
    }
    Step 'Start HASA Guard (it first restores anything a previous lockdown left behind)' { Start-Service HasaGuard }
}

Step 'Start HASA Student at every sign-in, and add it to the Start menu' {
    Set-ItemProperty -Path 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Run' -Name 'HASA Student' -Value "`"$exe`""
    $shell = New-Object -ComObject WScript.Shell
    $link = $shell.CreateShortcut((Join-Path $env:ProgramData 'Microsoft\Windows\Start Menu\Programs\HASA Student.lnk'))
    $link.TargetPath = $exe
    $link.WorkingDirectory = $InstallDir
    $link.Save()
}

Step 'Add HASA Student to Apps & features (for uninstalling)' {
    $key = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\HASALab.Student'
    New-Item -Path $key -Force | Out-Null
    Set-ItemProperty -Path $key -Name DisplayName -Value 'HASA Student (with HASA Guard)'
    Set-ItemProperty -Path $key -Name DisplayVersion -Value $version
    Set-ItemProperty -Path $key -Name Publisher -Value 'Elevare Foundry'
    Set-ItemProperty -Path $key -Name InstallLocation -Value $InstallDir
    Set-ItemProperty -Path $key -Name DisplayIcon -Value $exe
    Set-ItemProperty -Path $key -Name UninstallString -Value "powershell.exe -NoProfile -ExecutionPolicy Bypass -File `"$(Join-Path $InstallDir 'Uninstall-HasaStudent.ps1')`""
    Set-ItemProperty -Path $key -Name NoModify -Value 1 -Type DWord
}

Write-Host ''
if ($DryRun) { Write-Host 'Dry run: nothing was changed.' }
else {
    Write-Host "HASA Student $version is installed in $InstallDir."
    if (-not $Quiet) { Write-Host 'Make sure student Windows accounts are standard users (not administrators).' }
}
