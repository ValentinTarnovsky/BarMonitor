# Builds BarMonitor with the C# 5 compiler that ships with Windows (.NET Framework 4.8).
# Keep this file pure ASCII: PowerShell 5.1 reads BOM-less scripts with the ANSI code page.
#
#   .\build.ps1              build bin\BarMonitor.exe
#   .\build.ps1 -SelfTest    build, then run the automatic checks
#   .\build.ps1 -Install     build, then copy to %LOCALAPPDATA%\Programs\BarMonitor and start
#   .\build.ps1 -Package     build, then write bin\BarMonitor-<version>.zip for a release
#   .\build.ps1 -RegenIcon   also redraw assets\app.ico and assets\logo.png
[CmdletBinding()]
param(
    [switch]$SelfTest,
    [switch]$Install,
    [switch]$Package,
    [switch]$RegenIcon
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw "csc.exe not found at $csc" }
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)

function Assert-NoForbiddenChars {
    # Project rule: never the en dash or em dash. U+FFFD means a file was decoded wrong at some point.
    $bad = @([char]0x2013, [char]0x2014, [char]0xFFFD)
    $targets = @(Get-ChildItem -Path src, tools -Recurse -File -Include *.cs)
    $targets += Get-ChildItem -Path . -File | Where-Object { '.ps1', '.config', '.manifest', '.md' -contains $_.Extension }
    foreach ($f in $targets) {
        $text = [System.IO.File]::ReadAllText($f.FullName, [System.Text.Encoding]::UTF8)
        if ($text.IndexOfAny($bad) -ge 0) { throw "Forbidden character (long dash or replacement char) in $($f.FullName)" }
    }
}

function Invoke-Csc([string[]]$lines, [string]$rspName) {
    New-Item -ItemType Directory -Force -Path obj | Out-Null
    $rsp = Join-Path 'obj' $rspName
    [System.IO.File]::WriteAllLines((Join-Path $root $rsp), $lines, $utf8NoBom)
    # /noconfig is ignored inside a response file, so it goes on the command line.
    & $csc /noconfig "@$rsp"
    if ($LASTEXITCODE -ne 0) { throw "csc failed with exit code $LASTEXITCODE" }
}

function Stop-RunningCopy {
    # Any copy: only one instance can run, wherever it was started from.
    $running = @(Get-Process -Name BarMonitor -ErrorAction SilentlyContinue)
    foreach ($p in $running) {
        if ($p.Path) { Start-Process -FilePath $p.Path -ArgumentList '--exit' -Wait }
        if (-not $p.WaitForExit(5000)) { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue }
    }
}

Assert-NoForbiddenChars
$common = @('/nologo', '/langversion:5', '/platform:x64', '/codepage:65001', '/utf8output', '/warn:4', '/optimize+')

# Application icon and logo, drawn by our own tool so no external software is needed.
if ($RegenIcon -or -not (Test-Path 'assets\app.ico')) {
    New-Item -ItemType Directory -Force -Path assets | Out-Null
    Invoke-Csc ($common + @('/target:exe', '/out:obj\IconGen.exe', '/r:System.dll', '/r:System.Drawing.dll',
        'tools\IconGen.cs', 'src\Ui\BarsGlyph.cs')) 'icongen.rsp'
    & 'obj\IconGen.exe' (Join-Path $root 'assets\app.ico') (Join-Path $root 'assets\logo.png')
    if ($LASTEXITCODE -ne 0) { throw 'IconGen failed' }
}

New-Item -ItemType Directory -Force -Path bin | Out-Null
$outExe = Join-Path $root 'bin\BarMonitor.exe'
if (Get-Process -Name BarMonitor -ErrorAction SilentlyContinue | Where-Object { $_.Path -ieq $outExe }) { Stop-RunningCopy }

$sources = @(Get-ChildItem -Path src -Recurse -File -Filter *.cs | Sort-Object FullName |
    ForEach-Object { $_.FullName.Substring($root.Length + 1) })
Invoke-Csc ($common + @('/target:winexe', '/highentropyva+', '/debug:pdbonly', '/win32manifest:app.manifest',
    '/win32icon:assets\app.ico', '/out:bin\BarMonitor.exe',
    '/r:System.dll', '/r:System.Core.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll',
    '/r:System.Web.Extensions.dll') + $sources) 'app.rsp'
Copy-Item -Force 'app.config' 'bin\BarMonitor.exe.config'
Write-Host ("BUILD OK ({0} files) -> {1}" -f $sources.Count, $outExe)

if ($SelfTest) {
    $p = Start-Process -FilePath $outExe -ArgumentList '--selftest' -Wait -PassThru
    $report = Join-Path $env:LOCALAPPDATA 'BarMonitor\logs\selftest.txt'
    [System.IO.File]::ReadAllLines($report, [System.Text.Encoding]::UTF8) | ForEach-Object { Write-Host $_ }
    if ($p.ExitCode -ne 0) { throw "Self test failed (exit code $($p.ExitCode))" }
}

if ($Package) {
    $version = (Get-Item $outExe).VersionInfo.FileVersion -replace '\.0$', ''
    $zip = Join-Path $root "bin\BarMonitor-$version.zip"
    Compress-Archive -Force -DestinationPath $zip -Path $outExe, 'bin\BarMonitor.exe.config', 'LICENSE', 'README.md'
    Write-Host "PACKAGE OK -> $zip"
}

if ($Install) {
    $dest = Join-Path $env:LOCALAPPDATA 'Programs\BarMonitor'
    New-Item -ItemType Directory -Force -Path $dest | Out-Null
    Stop-RunningCopy
    Copy-Item -Force $outExe, 'bin\BarMonitor.exe.config' $dest
    Start-Process -FilePath (Join-Path $dest 'BarMonitor.exe') -ArgumentList '--autostart'
    Write-Host "Installed and started: $dest"
}
