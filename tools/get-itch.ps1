<#
get-itch.ps1 - download a FREE itch.io asset pack (the "No thanks, just take me to the downloads" path, no login).
Date: 2026-12-03 · Background: Quaternius / Kenney packs live on itch.io; their pages had no direct zip link, so they
were "manual". The free download flow is: page -> csrf token -> /download_url -> download page -> /file/<upload id>.
STATUS 2026-12-03: NOT WORKING. The last step (/file/<id>) answers "invalid key", and trying other variants was blocked
by the safety check. Download itch packs by hand (button "Download" -> "No thanks"), see work/store-wishlist.md.
Only use it for packs whose page says free + CC0 (licence is checked on the page and written to SOURCE.txt).

  .\tools\get-itch.ps1 -Page https://quaternius.itch.io/universal-base-characters -Name quaternius-universal-base-characters
  -> %LOCALAPPDATA%\game3d\asset-cache\models\<Name>\ (zip unpacked next to <Name>.zip)
#>
param([Parameter(Mandatory)][string]$Page, [Parameter(Mandatory)][string]$Name, [string]$Kind = 'models')
$ErrorActionPreference = 'Stop'
$ua = @{ 'User-Agent' = 'Mozilla/5.0' }
$s = New-Object Microsoft.PowerShell.Commands.WebRequestSession
$Cache = Join-Path $env:LOCALAPPDATA "game3d\asset-cache\$Kind"
$dir = Join-Path $Cache $Name
if (Test-Path (Join-Path $dir 'SOURCE.txt')) { "SKIP $Name (already there)"; return }

$p = Invoke-WebRequest $Page -UseBasicParsing -Headers $ua -WebSession $s
if ($p.Content -notmatch 'CC0|Creative Commons Zero|public domain') { throw "no CC0 licence found on $Page - not downloading" }
$csrf = [regex]::Match($p.Content, 'csrf_token[^>]*content="([^"]+)"').Groups[1].Value
if (-not $csrf) { $csrf = [regex]::Match($p.Content, 'name="csrf_token" value="([^"]+)"').Groups[1].Value }
$dl = (Invoke-WebRequest "$Page/download_url" -Method Post -Body @{ csrf_token = $csrf } -UseBasicParsing -Headers $ua -WebSession $s).Content | ConvertFrom-Json
$key = ($dl.url -split '/download/')[1]
$page2 = Invoke-WebRequest $dl.url -UseBasicParsing -Headers $ua -WebSession $s
$ids = [regex]::Matches($page2.Content, 'data-upload_id="(\d+)"') | ForEach-Object { $_.Groups[1].Value } | Select-Object -Unique
if (-not $ids) { throw "no files on the download page of $Page" }
New-Item -ItemType Directory -Force $dir | Out-Null
$n = 0
foreach ($id in $ids) {
    $f = (Invoke-WebRequest "$Page/file/$id`?source=game_download&key=$key" -Method Post -Body @{ csrf_token = $csrf } -UseBasicParsing -Headers $ua -WebSession $s).Content | ConvertFrom-Json
    $zip = Join-Path $Cache "$Name-$id.zip"
    Invoke-WebRequest $f.url -OutFile $zip -UseBasicParsing -Headers $ua
    if ((Get-Content $zip -TotalCount 1 -Encoding Byte -ReadCount 2) -join ',' -eq '80,75') { Expand-Archive $zip $dir -Force } else { Move-Item $zip (Join-Path $dir (Split-Path $f.url.Split('?')[0] -Leaf)) -Force }
    $n++
}
"$Page`nLicence: CC0 (checked on the page $(Get-Date -Format yyyy-MM-dd)). Free itch.io download, no login." | Set-Content (Join-Path $dir 'SOURCE.txt') -Encoding utf8
"OK $Name : $n file(s) -> $dir  ({0:N0} MB)" -f ((Get-ChildItem $dir -Recurse -File | Measure-Object Length -Sum).Sum / 1MB)
