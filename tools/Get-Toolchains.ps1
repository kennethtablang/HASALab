<#
.SYNOPSIS
    Downloads the portable "built-in compiler" toolchains (§4.1) into .\toolchains and writes
    toolchains.json with SHA-256 hashes of every executable HASA Judge launches.

.DESCRIPTION
    Run once on a developer PC (needs internet). The same folder is what the installer packages.
    Already-extracted toolchains are skipped, so the script can be re-run to fill gaps or to
    regenerate the manifest only.

.EXAMPLE
    pwsh tools\Get-Toolchains.ps1
    pwsh tools\Get-Toolchains.ps1 -Only Python,JavaScript
    pwsh tools\Get-Toolchains.ps1 -ManifestOnly
#>
[CmdletBinding()]
param(
    [string]   $Root,                       # default: <repo>\toolchains
    [string[]] $Only = @('C#', 'C', 'Java', 'Python', 'PHP', 'JavaScript'),   # C covers C and C++
    [switch]   $ManifestOnly
)

$ErrorActionPreference = 'Stop'
$ProgressPreference    = 'SilentlyContinue'   # Invoke-WebRequest is 10x slower with the progress bar
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

if (-not $Root) { $Root = Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) '..\toolchains' }
$Root      = [IO.Path]::GetFullPath($Root)
$Downloads = Join-Path $Root '_downloads'
New-Item -ItemType Directory -Force $Root, $Downloads | Out-Null

function Get-File([string]$Url, [string]$FileName) {
    $dest = Join-Path $Downloads $FileName
    if (-not (Test-Path $dest)) {
        Write-Host "  downloading $Url"
        Invoke-WebRequest -Uri $Url -OutFile "$dest.part" -UseBasicParsing -Headers @{ 'User-Agent' = 'hasa-lab-toolchain-fetch' }
        Move-Item "$dest.part" $dest
    }
    return $dest
}

# Extracts a zip whose content sits in a single top-level folder, then renames that folder to $Target.
function Expand-Into([string]$Zip, [string]$Target, [switch]$Flat) {
    $targetPath = Join-Path $Root $Target
    if (Test-Path $targetPath) { Remove-Item -Recurse -Force $targetPath }
    if ($Flat) { Expand-Archive $Zip -DestinationPath $targetPath; return }
    $tmp = Join-Path $Root "_x_$Target"
    if (Test-Path $tmp) { Remove-Item -Recurse -Force $tmp }
    Expand-Archive $Zip -DestinationPath $tmp
    $inner = Get-ChildItem $tmp -Directory | Select-Object -First 1
    Move-Item $inner.FullName $targetPath
    Remove-Item -Recurse -Force $tmp
}

function Want([string]$lang) { $Only -contains $lang }

if (-not $ManifestOnly) {
    # ── C# : portable .NET 10 runtime (Roslyn itself is a library inside the app) ─────────────
    if ((Want 'C#') -and -not (Test-Path "$Root\dotnet\dotnet.exe")) {
        Write-Host 'C#: .NET 10 runtime'
        $zip = Get-File 'https://aka.ms/dotnet/10.0/dotnet-runtime-win-x64.zip' 'dotnet-runtime-10-win-x64.zip'
        Expand-Into $zip 'dotnet' -Flat
    }

    # ── C / C++ : WinLibs MinGW-w64 (GCC, UCRT, POSIX threads, no LLVM) ─────────────────────────
    if ((Want 'C') -and -not (Test-Path "$Root\mingw64\bin\gcc.exe")) {
        Write-Host 'C/C++: MinGW-w64 GCC (WinLibs)'
        $releases = Invoke-RestMethod 'https://api.github.com/repos/brechtsanders/winlibs_mingw/releases?per_page=30' -Headers @{ 'User-Agent' = 'hasa-lab-toolchain-fetch' }
        $asset = $releases | Where-Object { -not $_.prerelease } | ForEach-Object { $_.assets } |
            Where-Object { $_.name -match '^winlibs-x86_64-posix-seh-gcc-[\d.]+-mingw-w64ucrt-[\d.]+-r\d+\.zip$' } |
            Select-Object -First 1
        if (-not $asset) { throw 'Could not find a WinLibs MinGW-w64 (no-LLVM) zip in recent releases.' }
        $zip = Get-File $asset.browser_download_url $asset.name
        Expand-Into $zip 'mingw64'          # the zip's top folder is already "mingw64"
    }

    # ── Java : Eclipse Temurin OpenJDK 21 ───────────────────────────────────────────────────────
    if ((Want 'Java') -and -not (Test-Path "$Root\jdk-21\bin\javac.exe")) {
        Write-Host 'Java: OpenJDK 21 (Temurin)'
        $zip = Get-File 'https://api.adoptium.net/v3/binary/latest/21/ga/windows/x64/jdk/hotspot/normal/eclipse?project=jdk' 'temurin-jdk-21-win-x64.zip'
        Expand-Into $zip 'jdk-21'
    }

    # ── Python : official embeddable package 3.12 ───────────────────────────────────────────────
    if ((Want 'Python') -and -not (Test-Path "$Root\python-3.12\python.exe")) {
        Write-Host 'Python: 3.12 embeddable'
        $zip = Get-File 'https://www.python.org/ftp/python/3.12.10/python-3.12.10-embed-amd64.zip' 'python-3.12.10-embed-amd64.zip'
        Expand-Into $zip 'python-3.12' -Flat
    }

    # ── PHP : PHP for Windows 8.3, NTS x64 ──────────────────────────────────────────────────────
    if ((Want 'PHP') -and -not (Test-Path "$Root\php-8.3\php.exe")) {
        Write-Host 'PHP: 8.3 NTS x64'
        $rel = Invoke-RestMethod 'https://windows.php.net/downloads/releases/releases.json'
        $entry = $rel.'8.3'
        $build = $entry.PSObject.Properties | Where-Object { $_.Name -match '^nts-vs\d+-x64$' } | Select-Object -First 1
        if (-not $build) { throw 'Could not find a PHP 8.3 NTS x64 build in releases.json.' }
        $file = $build.Value.zip.path
        $zip = Get-File "https://windows.php.net/downloads/releases/$file" $file
        Expand-Into $zip 'php-8.3' -Flat
    }

    # ── JavaScript : Node.js 20 LTS ─────────────────────────────────────────────────────────────
    if ((Want 'JavaScript') -and -not (Test-Path "$Root\node\node.exe")) {
        Write-Host 'JavaScript: Node.js 20'
        $index = Invoke-RestMethod 'https://nodejs.org/dist/index.json'
        $v = ($index | Where-Object { $_.version -like 'v20.*' -and $_.files -contains 'win-x64-zip' } | Select-Object -First 1).version
        $zip = Get-File "https://nodejs.org/dist/$v/node-$v-win-x64.zip" "node-$v-win-x64.zip"
        Expand-Into $zip 'node'
    }
}

# ── Manifest ─────────────────────────────────────────────────────────────────────────────────
function Hash([string]$rel) {
    $p = Join-Path $Root $rel
    if (Test-Path $p) { return (Get-FileHash $p -Algorithm SHA256).Hash.ToLowerInvariant() }
    return $null
}
function Version-Of([string]$exe, [string[]]$exeArgs) {
    $p = Join-Path $Root $exe
    if (-not (Test-Path $p)) { return $null }
    try { return ((& $p @exeArgs 2>&1) | Select-Object -First 1).ToString().Trim() } catch { return $null }
}

$entries = [ordered]@{}
function Add-Entry([string]$name, [System.Collections.Specialized.OrderedDictionary]$e, [string[]]$exes) {
    foreach ($x in $exes) { if (-not (Test-Path (Join-Path $Root $x))) { Write-Warning "$name skipped: $x not found"; return } }
    $hashes = [ordered]@{}
    foreach ($x in $exes) { $hashes[$x] = Hash $x }
    $e['sha256'] = $hashes
    $entries[$name] = $e
}

$dotnetVer = (Get-ChildItem "$Root\dotnet\shared\Microsoft.NETCore.App" -Directory -ErrorAction SilentlyContinue |
              Sort-Object { [version]($_.Name -replace '-.*$', '') } -Descending | Select-Object -First 1).Name

Add-Entry 'C#' ([ordered]@{ version = $dotnetVer; run = 'dotnet\dotnet.exe'; runArgs = 'main.dll' }) @('dotnet\dotnet.exe')
Add-Entry 'C' ([ordered]@{ version = (Version-Of 'mingw64\bin\gcc.exe' @('-dumpfullversion'));
                           compile = 'mingw64\bin\gcc.exe'; compileArgs = 'main.c -O2 -std=c17 -static -o main.exe -lm' }) @('mingw64\bin\gcc.exe')
Add-Entry 'C++' ([ordered]@{ version = (Version-Of 'mingw64\bin\g++.exe' @('-dumpfullversion'));
                             compile = 'mingw64\bin\g++.exe'; compileArgs = 'main.cpp -O2 -std=c++17 -static -o main.exe' }) @('mingw64\bin\g++.exe')
Add-Entry 'Java' ([ordered]@{ version = '21'; compile = 'jdk-21\bin\javac.exe'; compileArgs = '-encoding UTF-8 -J-Xshare:auto Main.java';
                              run = 'jdk-21\bin\java.exe'; runArgs = '-Xmx256m -Xms16m -Xss64m -XX:+UseSerialGC -XX:TieredStopAtLevel=1 -XX:-UsePerfData -Dstdout.encoding=UTF-8 -Dstderr.encoding=UTF-8 -cp . Main' }) @('jdk-21\bin\javac.exe', 'jdk-21\bin\java.exe')
Add-Entry 'Python' ([ordered]@{ version = '3.12'; compile = 'python-3.12\python.exe'; compileArgs = '-I -B -X utf8 -m py_compile main.py';
                                run = 'python-3.12\python.exe'; runArgs = '-I -B -X utf8 main.py' }) @('python-3.12\python.exe')
Add-Entry 'PHP' ([ordered]@{ version = '8.3'; compile = 'php-8.3\php.exe'; compileArgs = '-n -l main.php';
                             run = 'php-8.3\php.exe'; runArgs = '-n -d display_errors=stderr main.php' }) @('php-8.3\php.exe')
Add-Entry 'JavaScript' ([ordered]@{ version = (Version-Of 'node\node.exe' @('--version'));
                                    compile = 'node\node.exe'; compileArgs = '--check main.js';
                                    run = 'node\node.exe'; runArgs = 'main.js' }) @('node\node.exe')

$manifestPath = Join-Path $Root 'toolchains.json'
$entries | ConvertTo-Json -Depth 5 | Set-Content -Encoding utf8 $manifestPath
Write-Host "Wrote $manifestPath with: $($entries.Keys -join ', ')"
