<#
make-setup.ps1 - pack the Windows build into one setup.exe (installer + game) for sharing the demo.
Date: 2026-12-03 - Background: owner wants a setup.exe to share. tools\Setup (C#) is the installer stub (self-contained,
players need no .NET); this zips %USERPROFILE%\gtO\Build\Windows, appends it to the stub with a small trailer and writes
dist\typeO-setup-<version>.exe. Upload it as a GitHub Release asset (repo files are limited to 100 MB).
  .\tools\make-setup.ps1            -> dist\typeO-setup-<VERSION>.exe
#>
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$build = Join-Path $env:USERPROFILE 'gtO\Build\Windows'
if (-not (Test-Path (Join-Path $build 'typeO.exe'))) { throw "no build at $build (run tools\play-test.ps1 first)" }
$ver = if (Test-Path (Join-Path $root 'VERSION')) { (Get-Content (Join-Path $root 'VERSION') -TotalCount 1).Trim() } else { '0.0.0' }
$dist = Join-Path $root 'dist'; New-Item -ItemType Directory -Force $dist | Out-Null
$tmp = Join-Path $env:TEMP 'typeO-setup'; Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue; New-Item -ItemType Directory $tmp | Out-Null
# 1. installer stub
dotnet publish (Join-Path $PSScriptRoot 'Setup') -c Release -o (Join-Path $tmp 'stub') -v q -p:DebugType=none | Out-Null
$stub = Join-Path $tmp 'stub\typeO-setup.exe'
# 2. game zip (no crash dumps / burst debug info)
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$zip = Join-Path $tmp 'game.zip'
$z = [IO.Compression.ZipFile]::Open($zip, 'Create')
try {
    Get-ChildItem $build -Recurse -File | Where-Object { $_.FullName -notmatch 'BurstDebugInformation_DoNotShip|\\Crashes\\|\.pdb$' } | ForEach-Object {
        $rel = $_.FullName.Substring($build.Length + 1).Replace('\', '/')
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($z, $_.FullName, $rel, [IO.Compression.CompressionLevel]::Optimal)
    }
} finally { $z.Dispose() }
# 3. setup.exe = stub + zip + length(8) + "TYPEOPK1"
$out = Join-Path $dist "typeO-setup-$ver.exe"
$o = [IO.File]::Create($out)
try {
    foreach ($f in $stub, $zip) { $i = [IO.File]::OpenRead($f); $i.CopyTo($o); $i.Dispose() }
    $len = (Get-Item $zip).Length
    $o.Write([BitConverter]::GetBytes([long]$len), 0, 8)
    $o.Write([Text.Encoding]::ASCII.GetBytes('TYPEOPK1'), 0, 8)
} finally { $o.Dispose() }
Remove-Item $tmp -Recurse -Force
"RESULT ok: $out ({0:N0} MB)" -f ((Get-Item $out).Length / 1MB)
