# Removes BarMonitor from this PC: stops it, removes the autostart entry and deletes the installed
# copy and the logs. Settings are kept unless -RemoveSettings is given.
# Keep this file pure ASCII (PowerShell 5.1 reads it as ANSI).
[CmdletBinding()]
param([switch]$RemoveSettings)

$ErrorActionPreference = 'Stop'

foreach ($p in @(Get-Process -Name BarMonitor -ErrorAction SilentlyContinue)) {
    if ($p.Path) { Start-Process -FilePath $p.Path -ArgumentList '--exit' -Wait }
    if (-not $p.WaitForExit(5000)) { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue }
}

$explorer = 'HKCU:\Software\Microsoft\Windows\CurrentVersion'
Remove-ItemProperty -Path "$explorer\Run" -Name 'BarMonitor' -ErrorAction SilentlyContinue
Remove-ItemProperty -Path "$explorer\Explorer\StartupApproved\Run" -Name 'BarMonitor' -ErrorAction SilentlyContinue

$folders = @((Join-Path $env:LOCALAPPDATA 'Programs\BarMonitor'), (Join-Path $env:LOCALAPPDATA 'BarMonitor'))
if ($RemoveSettings) { $folders += Join-Path $env:APPDATA 'BarMonitor' }
foreach ($folder in $folders) {
    if (Test-Path -LiteralPath $folder) { Remove-Item -LiteralPath $folder -Recurse -Force }
}
Write-Host 'BarMonitor removed.'
