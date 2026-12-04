<#
.SYNOPSIS
  Read-only check of HASA Guard on a lab PC, for the lockdown trial (docs\Lockdown-Trial.md). Changes nothing.
.DESCRIPTION
  Reports: the service and HASA Student install, the install folder's permissions, the lab secret, the lockdown
  policy values of every signed-in user, the restore journal, and the end of HASA Guard's log.
  Run it as administrator (the Guard's data folder is administrators-only).
.EXAMPLE
  .\Test-HasaGuard.ps1              # after installing, during a session, after a session
.EXAMPLE
  .\Test-HasaGuard.ps1 -ExpectLocked:$false   # fails (exit 1) if any lockdown value is still set
#>
param(
    [string]$InstallDir = (Join-Path $env:ProgramFiles 'HASA Lab'),
    [Nullable[bool]]$ExpectLocked = $null
)
$problems = 0
function Ok([string]$text) { Write-Host "  OK    $text" -ForegroundColor Green }
function Bad([string]$text) { Write-Host "  FAIL  $text" -ForegroundColor Red; $script:problems++ }
function Info([string]$text) { Write-Host "        $text" }

Write-Host 'HASA Guard check' -ForegroundColor Cyan
$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin) { Write-Warning 'Not running as administrator: the data folder can''t be read, so some checks are skipped.' }

# Install
$exe = Join-Path $InstallDir 'HasaStudent.exe'
$guardExe = Join-Path $InstallDir 'Guard\HasaGuard.exe'
if (Test-Path $exe) { Ok "HASA Student installed ($exe)" } else { Bad "HASA Student not found in $InstallDir" }
if (Test-Path $guardExe) { Ok 'HASA Guard installed' } else { Bad 'HASA Guard not found' }
$svc = Get-CimInstance Win32_Service -Filter "Name='HasaGuard'" -ErrorAction SilentlyContinue
if (-not $svc) { Bad 'The HasaGuard service is not installed' }
else {
    if ($svc.State -eq 'Running') { Ok 'Service running' } else { Bad "Service is $($svc.State)" }
    if ($svc.StartMode -eq 'Auto') { Ok 'Service starts automatically' } else { Bad "Service start mode is $($svc.StartMode)" }
    if ($svc.StartName -eq 'LocalSystem') { Ok 'Service runs as LocalSystem' } else { Bad "Service runs as $($svc.StartName)" }
}
$run = (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Run' -ErrorAction SilentlyContinue).'HASA Student'
if ($run) { Ok 'HASA Student starts at sign-in' } else { Bad 'HASA Student isn''t set to start at sign-in' }

# Settings
$settingsFile = Join-Path $InstallDir 'hasa-student.json'
if (Test-Path $settingsFile) {
    $settings = Get-Content -LiteralPath $settingsFile -Raw | ConvertFrom-Json
    Info "hasa-student.json: hub=$($settings.hubAddress) lockdown=$($settings.lockdown) blockUsbStorage=$($settings.blockUsbStorage)"
} else { Bad 'hasa-student.json is missing' }

# Permissions: nobody but SYSTEM / administrators / TrustedInstaller may change the install folder (spec 9.5).
$trusted = 'S-1-5-18', 'S-1-5-32-544', 'S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464', 'S-1-3-0'
$writeRights = [Security.AccessControl.FileSystemRights]'WriteData, AppendData, WriteExtendedAttributes, WriteAttributes, DeleteSubdirectoriesAndFiles, Delete, ChangePermissions, TakeOwnership'
foreach ($folder in $InstallDir, (Join-Path $InstallDir 'Guard'), (Join-Path $InstallDir 'Guard\data')) {
    if (-not (Test-Path $folder)) { Info "$folder doesn't exist yet"; continue }
    try {
        $acl = Get-Acl -LiteralPath $folder
        $loose = $acl.Access | Where-Object {
            $_.AccessControlType -eq 'Allow' -and ($_.FileSystemRights -band $writeRights) -and
            ($trusted -notcontains $_.IdentityReference.Translate([Security.Principal.SecurityIdentifier]).Value)
        }
        if ($loose) { Bad "$folder can be changed by: $(($loose.IdentityReference | Select-Object -Unique) -join ', ')" } else { Ok "$folder is administrators-only" }
    } catch { Info "Can't read the permissions of $folder ($($_.Exception.Message))" }
}
# Guard\data holds the lab secret: nobody but SYSTEM and administrators may even read it.
$dataFolder = Join-Path $InstallDir 'Guard\data'
if (Test-Path $dataFolder) {
    try {
        $readers = foreach ($item in @(Get-Item -LiteralPath $dataFolder) + @(Get-ChildItem -LiteralPath $dataFolder -Recurse -Force)) {
            (Get-Acl -LiteralPath $item.FullName).Access | Where-Object {
                $_.AccessControlType -eq 'Allow' -and
                ('S-1-5-18', 'S-1-5-32-544' -notcontains $_.IdentityReference.Translate([Security.Principal.SecurityIdentifier]).Value)
            } | ForEach-Object { "$($_.IdentityReference) on $($item.Name)" }
        }
        if ($readers) { Bad "Guard\data can be read by others: $(($readers | Select-Object -Unique) -join '; ')" } else { Ok 'Guard\data is readable by SYSTEM and administrators only' }
    } catch { Info "Can't read the permissions of $dataFolder ($($_.Exception.Message))" }
}
$secret = Join-Path $InstallDir 'Guard\data\lab-secret.bin'
if ($isAdmin) { if (Test-Path $secret) { Ok 'Lab secret stored (unlock codes work)' } else { Bad 'No lab secret: the teacher''s unlock codes won''t work (reinstall with LABSECRET=…)' } }

# Policies of every signed-in user (HKEY_USERS\<SID>).
$names = @{ System = 'DisableTaskMgr', 'DisableLockWorkstation', 'DisableChangePassword'; Explorer = 'NoLogoff', 'NoClose' }
$anySet = $false
Get-ChildItem Registry::HKEY_USERS | Where-Object { $_.PSChildName -match '^S-1-5-21-[\d-]+$' } | ForEach-Object {
    $sid = $_.PSChildName
    $set = foreach ($group in $names.Keys) {
        $key = "Registry::HKEY_USERS\$sid\Software\Microsoft\Windows\CurrentVersion\Policies\$group"
        foreach ($n in $names[$group]) { if ((Get-ItemProperty -Path $key -Name $n -ErrorAction SilentlyContinue).$n -eq 1) { $n } }
    }
    $user = try { ([Security.Principal.SecurityIdentifier]$sid).Translate([Security.Principal.NTAccount]).Value } catch { $sid }
    if ($set) { $anySet = $true; Info "$user`: lockdown values set: $($set -join ', ')" } else { Info "$user`: no lockdown values set" }
}
$usb = (Get-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Services\USBSTOR' -ErrorAction SilentlyContinue).Start
Info "USB storage: Start = $usb ($(if ($usb -eq 4) { 'blocked' } else { 'allowed' }))"
if ($ExpectLocked -eq $true -and -not $anySet) { Bad 'Expected a lockdown, but no policy values are set' }
if ($ExpectLocked -eq $false -and ($anySet -or $usb -eq 4)) { Bad 'Expected no lockdown, but lockdown values are still set' }
if ($ExpectLocked -eq $false -and -not $anySet -and $usb -ne 4) { Ok 'Nothing is locked down' }

# Journal and log.
$journal = Join-Path $InstallDir 'Guard\data\restore.json'
if ($isAdmin) {
    if (Test-Path $journal) { Info "Restore journal present: $((Get-Content -LiteralPath $journal -Raw | ConvertFrom-Json).Count) value(s) to restore" }
    else { Info 'Restore journal empty (nothing to restore)' }
    $log = Join-Path $InstallDir 'Guard\data\guard.log'
    if (Test-Path $log) { Info 'Last lines of guard.log:'; Get-Content -LiteralPath $log -Tail 8 | ForEach-Object { Info "  $_" } }
}

Write-Host ''
if ($problems -eq 0) { Write-Host 'All checks passed.' -ForegroundColor Green; exit 0 }
Write-Host "$problems problem(s) found." -ForegroundColor Red
exit 1
