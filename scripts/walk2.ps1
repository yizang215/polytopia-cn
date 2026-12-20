param(
    [string]$name = "dump",
    [int]$x = 0,
    [int]$y = 0,
    [switch]$esc,
    [switch]$none
)
$ErrorActionPreference = "Continue"
$game = "D:\steam\steamapps\common\The Battle of Polytopia"
$data = "$game\BepInEx\plugins\PolytopiaChinese"
$base = "D:\mwj\polytopia-cn\shots"
$click = "D:\mwj\polytopia-cn\scripts\click.ps1"
$shot = "D:\mwj\polytopia-cn\scripts\shotgame.ps1"

if ($esc) {
    & powershell -ExecutionPolicy Bypass -File $click -key -keys "ESC" -delayMs 2500 | Out-Null
} elseif (-not $none) {
    & powershell -ExecutionPolicy Bypass -File $click -x $x -y $y -delayMs 2500 | Out-Null
}
Start-Sleep -Milliseconds 700

# ask the plugin for a fresh dump
Set-Content -Path "$data\dump_now.txt" -Value "1" -Encoding ASCII
for ($i = 0; $i -lt 20; $i++) {
    Start-Sleep -Milliseconds 250
    if (-not (Test-Path "$data\dump_now.txt")) { break }
}
Start-Sleep -Milliseconds 400
if (Test-Path "$data\screen_dump.txt") {
    Copy-Item "$data\screen_dump.txt" "$base\$name.txt" -Force
}
& powershell -ExecutionPolicy Bypass -File $shot -out "$base\$name.png" | Out-Null
Write-Output "dumped: $name"
