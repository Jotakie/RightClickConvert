# Removes RightClickConvert's menu entries and program files.
$ErrorActionPreference = 'SilentlyContinue'

$base = 'HKCU:\Software\Classes\SystemFileAssociations'
Get-ChildItem $base | ForEach-Object {
    $key = Join-Path $_.PSPath 'shell\RightClickConvert'
    if (Test-Path $key) { Remove-Item $key -Recurse -Force }
}
Remove-Item (Join-Path $env:LOCALAPPDATA 'RightClickConvert') -Recurse -Force

Write-Host 'RightClickConvert removed.' -ForegroundColor Green
