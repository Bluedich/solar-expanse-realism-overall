# Prepares clean copies of the Workshop mods for upload, and puts the dev copies back afterwards.
#
#   powershell -ExecutionPolicy Bypass -File tools\workshop_stage.ps1 [-Mod RealisticHolds|RealisticStorage|UpkeepTooltips|all]
#   powershell -ExecutionPolicy Bypass -File tools\workshop_stage.ps1 -Unstage [-Mod ...]
#
# Stage (the game must be closed):
#   - builds the plugin into plugins\Workshop_<Mod>\ and copies only what players need: the DLL, the Teddit data
#     (teddit.json, YAML, icons), the preview and a README.txt made from workshop\description.txt;
#   - the staged teddit.json gets the full Workshop text (Teddit's uploader sends title, description, preview and tags
#     from it on every upload) and the Workshop ID saved from earlier uploads;
#   - switches the dev copy off (DLL -> .dll.disabled, teddit.json -> teddit.json.disabled), so that only the staged
#     copy loads: two copies of a plugin must not load together (BepInEx skips one, the game's Mods window lists one).
#   Upkeep Tooltips has no Teddit data; its staged copy gets a generated teddit.json so that Teddit's uploader can
#   send it too (the game's own Mods-window upload, clicking a mod's row, did nothing, 2026-12-16).
#   Then start the game and upload all of them from Teddit's mod list (TEDDIT in the main menu, its upload button).
#
# Unstage (the game must be closed): saves the Workshop ID Teddit wrote into the staged teddit.json back into the dev
# teddit.json (Upkeep Tooltips: into workshop\workshop_id.txt), switches the staged copy off and the dev copy back on.
# The staged folder stays, switched off, for the next update.
#
# Never subscribe to your own items in this game folder: the Workshop copy (plugins\<item id>) would load beside these.
param(
    [ValidateSet("RealisticHolds", "RealisticStorage", "UpkeepTooltips", "all")][string]$Mod = "all",
    [switch]$Unstage
)
$ErrorActionPreference = "Stop"
$root = (Resolve-Path "$PSScriptRoot\..").Path
$plugins = "$root\plugins"

$defs = [ordered]@{
    RealisticHolds   = @{ Dev = "RealisticHolds"; Dll = "RealisticHolds.dll"; Data = @("teddit.json", "spacecraft.yaml", "icons") }
    RealisticStorage = @{ Dev = "ZZZ_RealisticStorage"; Dll = "RealisticStorage.dll"; Data = @("teddit.json", "facilities.yaml", "research.yaml", "icons") }
    UpkeepTooltips   = @{ Dev = "UpkeepTooltips"; Dll = "UpkeepTooltips.dll"; Data = @();
                          # No Teddit data, but a manifest so that Teddit's uploader can send it: the game's own Mods-menu
                          # upload (click a mod's row) did nothing for the user (2026-12-16).
                          Manifest = [ordered]@{ id = "bluedich.upkeep-tooltips"; name = "Upkeep Tooltips"; version = "1.0.0"; author = "Bluedich";
                                                 description = ""; workshopId = ""; preview = "preview.png"; tags = @("BepInEx", "UI", "QOL") } }
}
$names = if ($Mod -eq "all") { @($defs.Keys) } else { @($Mod) }

if (Get-Process "Solar Expanse" -ErrorAction SilentlyContinue) { throw "Close the game first: it locks the plugin DLLs, and the mods are read when it starts." }

function Disable-File([string]$path) {
    if (Test-Path -LiteralPath $path) { Move-Item -LiteralPath $path -Destination "$path.disabled" -Force; "  off: " + $path.Substring($root.Length + 1) }
}
function Enable-File([string]$path) {
    if (-not (Test-Path -LiteralPath $path) -and (Test-Path -LiteralPath "$path.disabled")) {
        Move-Item -LiteralPath "$path.disabled" -Destination $path; "  on:  " + $path.Substring($root.Length + 1)
    }
}
# The workshopId in a teddit.json (enabled or disabled), or "".
function Get-WorkshopId([string]$json) {
    foreach ($p in @($json, "$json.disabled")) {
        if (Test-Path -LiteralPath $p) {
            $m = [regex]::Match((Get-Content -LiteralPath $p -Raw), '"workshopId"\s*:\s*"?(\d*)"?')
            if ($m.Success -and $m.Groups[1].Value) { return $m.Groups[1].Value }
        }
    }
    return ""
}
# Writes the workshopId into the dev teddit.json (enabled or disabled), keeping its formatting.
function Set-WorkshopId([string]$json, [string]$id) {
    foreach ($p in @($json, "$json.disabled")) {
        if (Test-Path -LiteralPath $p) {
            $t = Get-Content -LiteralPath $p -Raw
            $t2 = [regex]::Replace($t, '"workshopId"\s*:\s*"?\d*"?', '"workshopId": "' + $id + '"')
            if ($t2 -ne $t) { [System.IO.File]::WriteAllText($p, $t2, (New-Object System.Text.UTF8Encoding $false)); "  saved workshopId $id in " + $p.Substring($root.Length + 1) }
        }
    }
}
function Strip-BBCode([string]$s) {
    $s = [regex]::Replace($s, '\[h\d\](.*?)\[/h\d\]', { param($m) "`r`n" + $m.Groups[1].Value.ToUpper() })
    $s = $s -replace '\[\*\]', '- ' -replace '\[url=[^\]]*\](.*?)\[/url\]', '$1' -replace '\[/?(list|b|i|u)\]', ''
    return $s.Trim() + "`r`n"
}

foreach ($n in $names) {
    $d = $defs[$n]
    $dev = "$plugins\$($d.Dev)"
    $stage = "$plugins\Workshop_$n"
    "== $n"
    if ($Unstage) {
        if ($d.Data -contains "teddit.json") {
            $id = Get-WorkshopId "$stage\teddit.json"
            if ($id) { Set-WorkshopId "$dev\teddit.json" $id }
        }
        else {
            $id = Get-WorkshopId "$stage\teddit.json"   # the generated manifest, as Teddit's uploader left it
            if ($id) {
                Set-Content "$dev\workshop\workshop_id.txt" $id -Encoding ASCII
                "  saved workshop id $id in $($d.Dev)\workshop\workshop_id.txt"
            }
        }
        Disable-File "$stage\$($d.Dll)"
        Disable-File "$stage\teddit.json"
        Enable-File "$dev\$($d.Dll)"
        if ($d.Data -contains "teddit.json") { Enable-File "$dev\teddit.json" }
        continue
    }

    $ws = "$dev\workshop"
    if (-not (Test-Path "$ws\preview.png")) { throw "$n has no $($d.Dev)\workshop\preview.png yet: copy the chosen preview_X.png to preview.png." }
    if ((Get-Item "$ws\preview.png").Length -gt 1MB) { throw "$n preview.png is over 1 MB (Steam's limit)." }
    if (-not (Test-Path "$ws\description.txt")) { throw "$n has no workshop\description.txt." }

    # A Workshop ID Teddit wrote into an earlier staged copy goes back to the dev manifest first.
    if ($d.Data -contains "teddit.json") {
        $old = Get-WorkshopId "$stage\teddit.json"
        if ($old -and -not (Get-WorkshopId "$dev\teddit.json")) { Set-WorkshopId "$dev\teddit.json" $old }
    }
    if (Test-Path $stage) { Get-ChildItem $stage -Force | Remove-Item -Recurse -Force }
    else { New-Item -ItemType Directory $stage | Out-Null }

    $build = "$dev\src\build.ps1"
    powershell -ExecutionPolicy Bypass -File $build "$stage\$($d.Dll)"
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path "$stage\$($d.Dll)")) { throw "Build of $n failed." }

    foreach ($item in $d.Data) {
        $src = "$dev\$item"
        if (-not (Test-Path -LiteralPath $src) -and (Test-Path -LiteralPath "$src.disabled")) { $src = "$src.disabled" }
        if (-not (Test-Path -LiteralPath $src)) { throw "$n is missing $item." }
        Copy-Item -LiteralPath $src -Destination "$stage\$item" -Recurse -Force
    }
    $desc = Get-Content "$ws\description.txt" -Raw
    if ($d.Manifest) {
        # A generated manifest; the Workshop ID from an earlier upload is kept in workshop\workshop_id.txt.
        $m = $d.Manifest
        if (Test-Path "$ws\workshop_id.txt") { $m.workshopId = (Get-Content "$ws\workshop_id.txt" -Raw).Trim() }
        $out = (New-Object PSObject -Property $m) | ConvertTo-Json -Depth 4
        [System.IO.File]::WriteAllText("$stage\teddit.json", $out, (New-Object System.Text.UTF8Encoding $false))
    }
    if ($d.Data -contains "teddit.json" -or $d.Manifest) {
        $j = Get-Content "$stage\teddit.json" -Raw | ConvertFrom-Json
        $j.description = $desc.Trim()
        $j.preview = "preview.png"
        $out = $j | ConvertTo-Json -Depth 4
        [System.IO.File]::WriteAllText("$stage\teddit.json", $out, (New-Object System.Text.UTF8Encoding $false))
        Copy-Item "$ws\preview.png" "$stage\preview.png"
        "  version $($j.version), workshopId '$($j.workshopId)'" + $(if ($j.workshopId) { " (update)" } else { " (new item)" })
    }
    [System.IO.File]::WriteAllText("$stage\README.txt", (Strip-BBCode $desc), (New-Object System.Text.UTF8Encoding $false))

    Disable-File "$dev\$($d.Dll)"
    if ($d.Data -contains "teddit.json") { Disable-File "$dev\teddit.json" }
    "  staged: " + ((Get-ChildItem $stage | ForEach-Object { $_.Name }) -join ", ")
}
if (-not $Unstage) { "Start the game and upload. Then close it and run this script with -Unstage." }
