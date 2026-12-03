<#
get-assets.ps1 - download free (CC0) assets that need no login into the shared local asset cache.
Date: 2026-12-02 · Background: typeO needs a big, dark, realistic-leaning asset library before the game is built;
the 3d project already filled %LOCALAPPDATA%\game3d\asset-cache (6 GB, Quaternius/Kenney/KayKit/ambientCG/Poly Haven),
so this script reuses that cache and adds what typeO's darker look needs. Catalogue: work/ASSETS.md (tools\catalog.ps1).

  .\tools\get-assets.ps1                    -> everything new (skips what is already there)
  .\tools\get-assets.ps1 -Only phmodels     -> one group: phmodels | textures | hdris
  .\tools\get-assets.ps1 -Max 40            -> items per search word / category (default 25)
  .\tools\get-assets.ps1 -Res 1k            -> texture resolution (default 2k)
  .\tools\get-assets.ps1 -List              -> print what it would fetch, download nothing
Store / login packs (Asset Store, Mixamo, Fab, itch buttons): work/store-wishlist.md.
#>
param([string]$Only = '', [int]$Max = 25, [string]$Res = '2k', [switch]$List, [switch]$Manifest)
# -Manifest: fetch exactly the packs the game needs (tools/assets-manifest.csv) - the PC2 rebuild path; manual ones are listed
if ($Manifest) {
    $ProgressPreference = 'SilentlyContinue'; [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    $cache = Join-Path $env:LOCALAPPDATA 'game3d\asset-cache'; $got = 0; $have = 0; $manual = @()
    foreach ($r in Import-Csv (Join-Path $PSScriptRoot 'assets-manifest.csv')) {
        $dir = Join-Path $cache ($r.pack -replace '/', '\')
        if (Test-Path $dir) { $have++; continue }
        if ($r.mode -ne 'direct') { $manual += "$($r.pack)  <- download the zip from $($r.url), unzip into $dir"; continue }
        New-Item -ItemType Directory -Force $dir | Out-Null
        Invoke-WebRequest $r.url -OutFile "$dir.zip" -Headers @{ 'User-Agent' = 'game-asset-fetch/1.0' } -UseBasicParsing
        Expand-Archive "$dir.zip" -DestinationPath $dir -Force
        Set-Content (Join-Path $dir 'SOURCE.txt') "$($r.url)`r`nlicence: $($r.licence)" -Encoding UTF8; $got++
    }
    "manifest: fetched $got, already there $have, manual $($manual.Count)"; $manual | ForEach-Object { "MANUAL $_" }
    return
}
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'   # PS 5.1 progress bar makes Invoke-WebRequest 10x slower
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
$Cache = Join-Path $env:LOCALAPPDATA 'game3d\asset-cache'
$UA = @{ 'User-Agent' = 'game-asset-fetch/1.0' }
$ok = 0; $skip = 0; $fail = @()

function Save-Url([string]$Url, [string]$Out) {
    New-Item -ItemType Directory -Force (Split-Path $Out) | Out-Null
    Invoke-WebRequest $Url -OutFile $Out -Headers $UA -UseBasicParsing -MaximumRedirection 5
}
function Write-Source([string]$Dir, [string]$Url, [string]$Licence) {
    Set-Content (Join-Path $Dir 'SOURCE.txt') "$Url`r`nlicence: $Licence`r`nfetched: $(Get-Date -Format yyyy-MM-dd)" -Encoding UTF8
}

# 1. Poly Haven 3D models (CC0, realistic, FBX + textures) - the realistic-prop base for typeO
if (-not $Only -or $Only -eq 'phmodels') {
    try {
        $all = Invoke-RestMethod 'https://api.polyhaven.com/assets?t=models' -Headers $UA
        $want = 'props|furniture|nature|rocks|plants|decorative|containers|tools|industrial|food|lighting|weapons|statue'
        $ids = @($all.PSObject.Properties | Where-Object { ($_.Value.categories -join ' ') -match $want } | ForEach-Object Name)
        if ($Max -lt 999) { $ids = $ids | Select-Object -First ($Max * 8) }
        foreach ($id in $ids) {
            $dir = Join-Path $Cache "models\polyhaven-$id"
            if ($List) { "LIST phmodels/$id"; continue }
            if (Test-Path "$dir\SOURCE.txt") { $skip++; continue }
            try {
                $f = Invoke-RestMethod "https://api.polyhaven.com/files/$id" -Headers $UA
                $fbx = $f.fbx.$Res.fbx
                if (-not $fbx) { $fbx = $f.fbx.'1k'.fbx }
                if (-not $fbx) { continue }
                Save-Url $fbx.url (Join-Path $dir ([IO.Path]::GetFileName(([Uri]$fbx.url).AbsolutePath)))
                if ($fbx.include) { foreach ($p in $fbx.include.PSObject.Properties) { Save-Url $p.Value.url (Join-Path $dir $p.Name) } }
                Write-Source $dir "https://polyhaven.com/a/$id" 'CC0 (Poly Haven)'
                $ok++
            } catch { $fail += "phmodels/$id : $($_.Exception.Message)" }
        }
    } catch { $fail += "polyhaven models list : $($_.Exception.Message)" }
}

# 2. ambientCG materials (CC0) for regions in guide.txt: peaks (snow/ice), forest (bark/moss), steppes (sand),
#    swamp (mud), dungeons (stone/plaster/marble/rust), hell (lava)
if (-not $Only -or $Only -eq 'textures') {
    $words = 'snow','ice','bark','leaves','sand','mud','dirt','stone','cobblestone','plaster','marble','rust','lava','roofing','concrete','fabric','leather','bones'
    $resU = $Res.ToUpper()
    foreach ($q in $words) {
        try {
            $r = Invoke-RestMethod "https://ambientcg.com/api/v2/full_json?type=Material&q=$q&sort=Popular&limit=$Max" -Headers $UA
            foreach ($a in $r.foundAssets) {
                $dir = Join-Path $Cache "textures\ambientcg-$($a.assetId)"
                $url = "https://ambientcg.com/get?file=$($a.assetId)_$resU-JPG.zip"
                if ($List) { "LIST textures/$($a.assetId)"; continue }
                if (Test-Path $dir) { $skip++; continue }
                try {
                    Save-Url $url "$dir.zip"; Expand-Archive "$dir.zip" -DestinationPath $dir -Force
                    Write-Source $dir "https://ambientcg.com/a/$($a.assetId)" 'CC0 (ambientCG)'; $ok++
                } catch { $fail += "ambientcg/$($a.assetId) : $($_.Exception.Message)" }
            }
        } catch { $fail += "ambientcg $q : $($_.Exception.Message)" }
    }
}

# 3. Poly Haven HDRIs (CC0) for dusk / night / overcast / storm skies
if (-not $Only -or $Only -eq 'hdris') {
    foreach ($c in 'night','sunrise-sunset','overcast','skies') {
        try {
            $all = Invoke-RestMethod "https://api.polyhaven.com/assets?t=hdris&c=$c" -Headers $UA
            foreach ($id in ($all.PSObject.Properties.Name | Select-Object -First $Max)) {
                $dir = Join-Path $Cache "textures\polyhaven-hdri-$id"
                if ($List) { "LIST hdris/$id"; continue }
                if (Test-Path $dir) { $skip++; continue }
                try {
                    $f = Invoke-RestMethod "https://api.polyhaven.com/files/$id" -Headers $UA
                    $u = $f.hdri.$Res.hdr.url
                    Save-Url $u (Join-Path $dir ([IO.Path]::GetFileName(([Uri]$u).AbsolutePath)))
                    Write-Source $dir "https://polyhaven.com/a/$id" 'CC0 (Poly Haven)'; $ok++
                } catch { $fail += "hdri/$id : $($_.Exception.Message)" }
            }
        } catch { $fail += "polyhaven hdris $c : $($_.Exception.Message)" }
    }
}

if ($List) { return }
"cache    $Cache"
"fetched  $ok   already there  $skip   failed  $($fail.Count)"
$fail | Select-Object -First 15 | ForEach-Object { "FAIL $_" }
