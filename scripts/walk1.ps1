param([string]$tag = "run")
$ErrorActionPreference = "Continue"
$base = "D:\mwj\polytopia-cn\shots"
$click = "D:\mwj\polytopia-cn\scripts\click.ps1"
$shot = "D:\mwj\polytopia-cn\scripts\shotgame.ps1"

Start-Sleep -Seconds 3
& powershell -ExecutionPolicy Bypass -File $shot -out "$base\${tag}_1_menu.png" | Out-Null
Start-Sleep -Milliseconds 500

& powershell -ExecutionPolicy Bypass -File $click -x 960 -y 457 -delayMs 2500 | Out-Null
& powershell -ExecutionPolicy Bypass -File $shot -out "$base\${tag}_2_gamemode.png" | Out-Null

& powershell -ExecutionPolicy Bypass -File $click -x 640 -y 497 -delayMs 2500 | Out-Null
& powershell -ExecutionPolicy Bypass -File $shot -out "$base\${tag}_3_tribepicker.png" | Out-Null
Write-Output "captured $tag"
