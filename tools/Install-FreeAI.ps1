<#
.SYNOPSIS
  Sets up HASA Mentor's free-forever AI (spec 13.7.3): Ollama + an open-source code model.

.DESCRIPTION
  Installs Ollama (MIT licence) if it is missing, then downloads the model (default: qwen2.5-coder:7b,
  Apache 2.0, about 4.7 GB). Needs the internet ONCE for the downloads; after that the AI runs offline,
  with no account, no API key and no fees, for as long as you keep it.

  Run it on the PC that will answer AI requests:
    - a single PC (practice at home, or a teacher demo): run as is; HASA Student's defaults
      (http://localhost:11434, qwen2.5-coder:7b) already point here;
    - a lab: run on the teacher PC or a dedicated "AI PC" with -ShareOnLan, then deploy hasa-student.json next to
      HasaStudent.exe on every student PC:
        { "mentor": { "mode": "Local", "localEndpoint": "http://AI-PC-NAME:11434", "localModel": "qwen2.5-coder:7b" } }

  Model sizes (Ollama library): 1.5b = 1 GB (any PC, weakest), 7b = 4.7 GB (default; 8 GB+ GPU or a fast CPU),
  14b = 9 GB (12-16 GB GPU, best feedback).

.EXAMPLE
  .\tools\Install-FreeAI.ps1
.EXAMPLE
  .\tools\Install-FreeAI.ps1 -Model qwen2.5-coder:14b -ShareOnLan
#>
param(
    [string]$Model = 'qwen2.5-coder:7b',
    [switch]$ShareOnLan
)
$ErrorActionPreference = 'Stop'

function Find-Ollama {
    $cmd = Get-Command ollama -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    $default = Join-Path $env:LOCALAPPDATA 'Programs\Ollama\ollama.exe'
    if (Test-Path $default) { return $default }
    return $null
}

$ollama = Find-Ollama
if (-not $ollama) {
    Write-Host 'Installing Ollama (free, MIT licence)...'
    if (Get-Command winget -ErrorAction SilentlyContinue) {
        winget install --id Ollama.Ollama -e --accept-source-agreements --accept-package-agreements | Out-Host
    }
    else {
        $setup = Join-Path $env:TEMP 'OllamaSetup.exe'
        Invoke-WebRequest 'https://ollama.com/download/OllamaSetup.exe' -OutFile $setup
        Start-Process $setup -ArgumentList '/SILENT' -Wait
    }
    $ollama = Find-Ollama
    if (-not $ollama) { throw 'Ollama was not found after installing. Open a new terminal and run this script again.' }
}
Write-Host "Ollama: $ollama"

if ($ShareOnLan) {
    # Listen on the LAN so student PCs can reach this PC, and open the port on private networks only.
    [Environment]::SetEnvironmentVariable('OLLAMA_HOST', '0.0.0.0', 'User')
    $env:OLLAMA_HOST = '0.0.0.0'
    try {
        New-NetFirewallRule -DisplayName 'HASA Mentor (Ollama)' -Direction Inbound -Protocol TCP -LocalPort 11434 `
            -Profile Private,Domain -Action Allow -ErrorAction Stop | Out-Null
        Write-Host 'Firewall: allowed TCP 11434 on private/domain networks.'
    }
    catch {
        Write-Warning 'Could not add the firewall rule (run as administrator to add it).'
    }
    Write-Host 'Restart Ollama (quit it from the tray, then start it again) so it listens on the LAN.'
}

Write-Host "Downloading $Model (one time)..."
& $ollama pull $Model
if ($LASTEXITCODE -ne 0) { throw "Downloading $Model failed." }

try {
    $tags = Invoke-RestMethod 'http://localhost:11434/api/tags' -TimeoutSec 5
    Write-Host ("Ready. Models on this PC: " + (($tags.models | ForEach-Object name) -join ', '))
}
catch {
    Write-Warning 'The model is downloaded, but Ollama is not answering on port 11434 yet. Start Ollama from the Start menu.'
}
