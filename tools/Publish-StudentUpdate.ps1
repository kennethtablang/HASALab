<#
.SYNOPSIS
  Builds HASA Student and publishes it as a signed update to a feed folder (spec 18.3).

.DESCRIPTION
  Writes <Feed>\HasaStudent-<Version>.zip, <Feed>\manifest.json (with the package's SHA-256) and
  <Feed>\manifest.json.sig (the publisher's ECDSA P-256 signature of the manifest).

  The publisher key is created on first use in -KeyFile (default %APPDATA%\HasaLab\update-signing-key.json).
  Its private half is encrypted with Windows DPAPI for the current Windows user, and it must NEVER be put in
  the feed folder. Back it up somewhere safe: without it, installed copies can't accept new updates.
  The public half is built into every version this script publishes, so updated PCs keep trusting it.
  PCs installed some other way can trust it through hasa-student.json next to HasaStudent.exe:
      { "updateFeed": "\\\\teacher-pc\\HasaUpdates", "updatePublicKeys": [ "<public key printed below>" ] }
  Share the feed folder read-only for students. A web server serving the same three files works too.

.EXAMPLE
  .\tools\Publish-StudentUpdate.ps1 -Version 0.4.1 -Feed \\teacher-pc\HasaUpdates -Notes "New OOP problems; faster C# runs."
#>
param(
    [Parameter(Mandatory)] [string]$Version,
    [Parameter(Mandatory)] [string]$Feed,
    [string]$Notes = "",
    [string]$MinimumVersion = "",
    [string]$KeyFile = (Join-Path $env:APPDATA 'HasaLab\update-signing-key.json')
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Security
$root = Split-Path -Parent $PSScriptRoot
$work = Join-Path ([IO.Path]::GetTempPath()) "hasa-publish-$Version"
$curve = [Security.Cryptography.ECCurve+NamedCurves]::nistP256

$keyDir = [IO.Path]::GetFullPath((Split-Path -Parent $KeyFile)).TrimEnd('\') + '\'
$feedDir = [IO.Path]::GetFullPath($Feed).TrimEnd('\') + '\'
if ($keyDir.StartsWith($feedDir, [StringComparison]::OrdinalIgnoreCase)) {
    throw 'The signing key must not be stored in (or under) the feed folder: anyone who can read it could publish fake updates.'
}

# -- Publisher key: load, or create on first use ------------------------------------------------------
if (Test-Path $KeyFile) {
    $stored = Get-Content $KeyFile -Raw | ConvertFrom-Json
    $point = [Convert]::FromBase64String($stored.publicKey)
    $d = [Security.Cryptography.ProtectedData]::Unprotect([Convert]::FromBase64String($stored.privateKeyDpapi), $null, 'CurrentUser')
    $params = New-Object Security.Cryptography.ECParameters
    $params.Curve = $curve
    $q = New-Object Security.Cryptography.ECPoint
    $q.X = $point[0..31]
    $q.Y = $point[32..63]
    $params.Q = $q
    $params.D = $d
    $key = [Security.Cryptography.ECDsa]::Create($params)
    $publicKey = $stored.publicKey
}
else {
    $key = [Security.Cryptography.ECDsa]::Create($curve)
    $p = $key.ExportParameters($true)
    $publicKey = [Convert]::ToBase64String([byte[]]($p.Q.X + $p.Q.Y))
    New-Item -ItemType Directory -Force (Split-Path -Parent $KeyFile) | Out-Null
    $stored = [ordered]@{
        algorithm       = 'ECDSA P-256 / SHA-256'
        publicKey       = $publicKey
        privateKeyDpapi = [Convert]::ToBase64String([Security.Cryptography.ProtectedData]::Protect($p.D, $null, 'CurrentUser'))
        created         = (Get-Date).ToString('o')
    }
    [IO.File]::WriteAllText($KeyFile, ($stored | ConvertTo-Json), (New-Object Text.UTF8Encoding $false))
    Write-Host "Created a new update signing key: $KeyFile  (back it up; never copy it to the feed)"
}
Write-Host "Publisher public key: $publicKey"

# -- Build, with the public key built in ---------------------------------------------------------------
if (Test-Path $work) { Remove-Item $work -Recurse -Force }
Write-Host "Publishing HASA Student $Version..."
dotnet publish (Join-Path $root 'src\HasaLab.Student\HasaLab.Student.csproj') -c Release -o $work `
    -p:Version=$Version "-p:HasaUpdatePublicKey=$publicKey" -r win-x64 --self-contained true | Out-Host   # same as the installer (tools\Build-Release.ps1)
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed." }
# Lab-wide settings stay on each PC; never ship them inside an update.
Remove-Item (Join-Path $work 'hasa-student.json') -ErrorAction SilentlyContinue

New-Item -ItemType Directory -Force $Feed | Out-Null
$package = "HasaStudent-$Version.zip"
$zip = Join-Path $Feed $package
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path (Join-Path $work '*') -DestinationPath $zip
$hash = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()

$manifest = [ordered]@{
    product    = 'HasaStudent'
    version    = $Version
    package    = $package
    sha256     = $hash
    sizeBytes  = (Get-Item $zip).Length
    published  = (Get-Date).ToString('o')
    notes      = $Notes
}
if ($MinimumVersion) { $manifest.minimumVersion = $MinimumVersion }

# -- Sign the exact manifest bytes, then write the signature and the manifest last ---------------------
# (the package is already in place, so PCs never see a manifest whose package is missing).
$bytes = (New-Object Text.UTF8Encoding $false).GetBytes(($manifest | ConvertTo-Json))
$signature = [Convert]::ToBase64String($key.SignData($bytes, [Security.Cryptography.HashAlgorithmName]::SHA256))
[IO.File]::WriteAllText((Join-Path $Feed 'manifest.json.sig'), $signature, (New-Object Text.ASCIIEncoding))
[IO.File]::WriteAllBytes((Join-Path $Feed 'manifest.json'), $bytes)
$key.Dispose()
Remove-Item $work -Recurse -Force
Write-Host "Published and signed $package ($hash) to $Feed"
