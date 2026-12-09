# One-line installer:
#   irm https://raw.githubusercontent.com/Jotakie/RightClickConvert/main/web-install.ps1 | iex
# Downloads the latest source from GitHub, then runs install.ps1 (per-user, no admin).
$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$tmp = Join-Path $env:TEMP ("RightClickConvert-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tmp | Out-Null
try {
    Write-Host 'Downloading RightClickConvert...'
    $zip = Join-Path $tmp 'src.zip'
    Invoke-WebRequest 'https://github.com/Jotakie/RightClickConvert/archive/refs/heads/main.zip' -OutFile $zip -UseBasicParsing
    Expand-Archive -Path $zip -DestinationPath $tmp -Force

    $installer = Join-Path $tmp 'RightClickConvert-main\install.ps1'
    powershell -NoProfile -ExecutionPolicy Bypass -File $installer
    if ($LASTEXITCODE -ne 0) { throw 'Install failed.' }
}
finally {
    Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue
}
