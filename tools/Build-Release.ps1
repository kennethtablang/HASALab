<#
.SYNOPSIS
  Builds the HASA Lab release packages (spec 18): one for student PCs, one for the teacher PC.
.DESCRIPTION
  Writes publish\HASA-Lab-<Version>\ with:
    HASA-Student-Setup\   setup.cmd + Install-HasaStudent.ps1 + files\ (HASA Student, HASA Guard, content, compilers)
    HASA-Console-Setup\   setup.cmd + Install-HasaConsole.ps1 + files\ (HASA Console with HASA Hub, content, compilers)
  and a .zip of each. Everything is self-contained (win-x64): lab PCs need no .NET install and no internet.
  With -CertificateThumbprint every HASA executable and assembly is Authenticode-signed (needs signtool from the
  Windows SDK and the code-signing certificate in the current user's store). Without it the build is unsigned and
  Windows SmartScreen and some antivirus programs will warn about it.
  HASA Student is built with the update publisher's public key (from -UpdateKeyFile, the key
  tools\Publish-StudentUpdate.ps1 signs with), so installed PCs accept that publisher's updates, which HASA Guard
  installs when the teacher pushes them (spec 18.3). Only the public half is read.
.EXAMPLE
  .\tools\Build-Release.ps1 -Version 0.9.0
.EXAMPLE
  .\tools\Build-Release.ps1 -Version 1.0.0 -CertificateThumbprint 0123456789ABCDEF0123456789ABCDEF01234567
.EXAMPLE
  .\tools\Build-Release.ps1 -Version 0.9.0 -NoToolchains -NoZip      # quick build to try the installers
#>
param(
    [string]$Version = '0.9.0',
    [string]$Output = '',
    [string]$CertificateThumbprint = '',
    [string]$TimestampUrl = 'http://timestamp.digicert.com',
    [switch]$NoToolchains,
    [switch]$NoZip,
    [string]$UpdateKeyFile = (Join-Path $env:APPDATA 'HasaLab\update-signing-key.json')
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (-not $Output) { $Output = Join-Path $root 'publish' }
$release = Join-Path $Output "HASA-Lab-$Version"
$studentPkg = Join-Path $release 'HASA-Student-Setup'
$consolePkg = Join-Path $release 'HASA-Console-Setup'
$studentFiles = Join-Path $studentPkg 'files'
$consoleFiles = Join-Path $consolePkg 'files'

# Which source this is: a release must come from a commit, not from files being edited.
$commit = (git -C $root rev-parse --short HEAD 2>$null)
$dirty = @(git -C $root status --porcelain 2>$null).Count -gt 0
if (-not $commit) { $commit = 'unknown' }
if ($dirty) { Write-Warning "Uncommitted changes in $root`: this build can't be traced to commit $commit. Commit first for a real release." }

if (Test-Path $release) { Remove-Item -LiteralPath $release -Recurse -Force }
New-Item -ItemType Directory -Force $studentFiles, $consoleFiles | Out-Null

# The update publisher's public key, built into HASA Student (spec 18.3).
$updateKey = ''
if (Test-Path -LiteralPath $UpdateKeyFile) { $updateKey = (Get-Content -LiteralPath $UpdateKeyFile -Raw | ConvertFrom-Json).publicKey }
if ($updateKey) { Write-Host "Update publisher key: $updateKey" }
else { Write-Warning "No update signing key at $UpdateKeyFile`: installed PCs will refuse updates until one is given (setup UPDATEKEY=). Run tools\Publish-StudentUpdate.ps1 once to create it." }

function Publish([string]$project, [string]$target) {
    Write-Host "Publishing $project ..."
    $extra = @()
    if ($project -eq 'HasaLab.Student' -and $updateKey) { $extra += "-p:HasaUpdatePublicKey=$updateKey" }
    dotnet publish (Join-Path $root "src\$project\$project.csproj") -c Release -r win-x64 --self-contained true `
        -p:Version=$Version -p:DebugType=none -o $target @extra | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish $project failed." }
}

function Copy-Tree([string]$from, [string]$to, [string[]]$excludeDirs = @()) {
    $robo = @($from, $to, '/E', '/NFL', '/NDL', '/NJH', '/NJS', '/NP')
    if ($excludeDirs.Count -gt 0) { $robo += "/XD"; $robo += $excludeDirs }
    robocopy @robo | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "Copying $from failed (robocopy $LASTEXITCODE)." }
}

Publish 'HasaLab.Student' $studentFiles
Publish 'HasaLab.Guard.Service' (Join-Path $studentFiles 'Guard')
Publish 'HasaLab.Teacher' $consoleFiles

Write-Host 'Copying the problem bank ...'
Copy-Tree (Join-Path $root 'content') (Join-Path $studentFiles 'content')
Copy-Tree (Join-Path $root 'content') (Join-Path $consoleFiles 'content')

if (-not $NoToolchains) {
    $toolchains = Join-Path $root 'toolchains'
    if (-not (Test-Path (Join-Path $toolchains 'toolchains.json'))) { throw 'toolchains\ is missing: run tools\Get-Toolchains.ps1 first (or pass -NoToolchains for a test build).' }
    Write-Host 'Copying the compilers (about 1.5 GB per package) ...'
    Copy-Tree $toolchains (Join-Path $studentFiles 'toolchains') @('_downloads')
    Copy-Tree $toolchains (Join-Path $consoleFiles 'toolchains') @('_downloads')
} else {
    Write-Warning 'Built without compilers: HASA Student can only run code if they are installed separately.'
}

# Code signing (spec 18: SmartScreen and antivirus trust signed programs).
$signed = $false
if ($CertificateThumbprint) {
    $signtool = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin" -Recurse -Filter signtool.exe -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -match '\\x64\\' } | Sort-Object FullName -Descending | Select-Object -First 1
    if (-not $signtool) { throw 'signtool.exe not found: install the Windows 10/11 SDK (Signing Tools), or build without -CertificateThumbprint.' }
    $toSign = Get-ChildItem $studentFiles, $consoleFiles -Recurse -Include 'HasaStudent.exe', 'HasaGuard.exe', 'HasaConsole.exe', 'HasaLab.*.dll', 'HasaStudent.dll', 'HasaGuard.dll', 'HasaConsole.dll' |
        Where-Object { $_.FullName -notmatch '\\toolchains\\' }
    Write-Host "Signing $($toSign.Count) files ..."
    & $signtool.FullName sign /sha1 $CertificateThumbprint /fd SHA256 /tr $TimestampUrl /td SHA256 $toSign.FullName | Out-Host
    if ($LASTEXITCODE -ne 0) { throw 'Signing failed.' }
    $signed = $true
} else {
    Write-Warning 'Not signed: pass -CertificateThumbprint for a release (unsigned programs get SmartScreen and antivirus warnings).'
}

# Installers.
Copy-Item (Join-Path $root 'installer\student\*') $studentPkg -Recurse -Force
Copy-Item (Join-Path $root 'installer\console\*') $consolePkg -Recurse -Force
foreach ($pkg in $studentPkg, $consolePkg) {
    Set-Content -LiteralPath (Join-Path $pkg 'VERSION.txt') -Encoding ascii -Value @(
        "HASA Lab $Version", "Built $(Get-Date -Format 'yyyy-MM-dd HH:mm')", "Commit: $commit$(if ($dirty) { ' (plus uncommitted changes)' })",
        "Signed: $signed", "Compilers included: $(-not $NoToolchains)")
}

if (-not $NoZip) {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    foreach ($pkg in $studentPkg, $consolePkg) {
        $zip = "$pkg-$Version.zip"
        if (Test-Path $zip) { Remove-Item -LiteralPath $zip }
        Write-Host "Zipping $(Split-Path -Leaf $pkg) ..."
        [IO.Compression.ZipFile]::CreateFromDirectory($pkg, $zip, [IO.Compression.CompressionLevel]::Optimal, $true)
    }
    Get-ChildItem $release -Filter *.zip | ForEach-Object {
        "{0}  {1}" -f (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant(), $_.Name
    } | Set-Content -LiteralPath (Join-Path $release 'SHA256SUMS.txt') -Encoding ascii
}

Write-Host ""
Write-Host "Release $Version is in $release"

exit 0
