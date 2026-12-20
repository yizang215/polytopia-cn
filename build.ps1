param(
    [string]$GameDir = ""
)
$ErrorActionPreference = "Stop"

function Find-PolytopiaDir {
    $candidates = @()
    foreach ($key in @(
        "HKCU:\Software\Valve\Steam",
        "HKLM:\SOFTWARE\WOW6432Node\Valve\Steam",
        "HKLM:\SOFTWARE\Valve\Steam"
    )) {
        try {
            $p = (Get-ItemProperty -LiteralPath $key -ErrorAction Stop).SteamPath
            if (-not $p) { $p = (Get-ItemProperty -LiteralPath $key -ErrorAction Stop).InstallPath }
            if ($p) {
                $p = $p -replace '/', '\'
                $candidates += $p
                $vdf = Join-Path $p "steamapps\libraryfolders.vdf"
                if (Test-Path -LiteralPath $vdf) {
                    $raw = Get-Content -LiteralPath $vdf -Raw -Encoding UTF8
                    foreach ($m in [regex]::Matches($raw, '"path"\s+"([^"]+)"')) {
                        $candidates += ($m.Groups[1].Value -replace '\\\\', '\')
                    }
                }
            }
        } catch {}
    }
    foreach ($root in ($candidates | Select-Object -Unique)) {
        $g = Join-Path $root "steamapps\common\The Battle of Polytopia"
        if (Test-Path -LiteralPath (Join-Path $g "BepInEx\core\BepInEx.Unity.IL2CPP.dll")) {
            return $g
        }
    }
    return $null
}

if (-not $GameDir) { $GameDir = Find-PolytopiaDir }
if (-not $GameDir -or -not (Test-Path -LiteralPath $GameDir)) {
    throw "未自动探测到已安装 BepInEx 6 IL2CPP 的《低模之战》目录，请使用 -GameDir 指定。"
}

Write-Host "Using GameDir: $GameDir"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$proj = Join-Path $root "plugin\PolytopiaChinese\PolytopiaChinese.csproj"
$dist = Join-Path $root "dist\PolytopiaChinese"

$dotnet = "dotnet"
$localDotnet = Join-Path $root "tools\dotnet-sdk\dotnet.exe"
if (Test-Path -LiteralPath $localDotnet) { $dotnet = $localDotnet }

& $dotnet build $proj -c Release -p:GameDir="$GameDir" --nologo
if ($LASTEXITCODE -ne 0) { throw "dotnet build failed ($LASTEXITCODE)" }

New-Item -ItemType Directory -Force -Path $dist | Out-Null
$builtDll = Join-Path $root "plugin\PolytopiaChinese\bin\Release\PolytopiaChinese.dll"
Copy-Item -LiteralPath $builtDll -Destination (Join-Path $dist "PolytopiaChinese.dll") -Force

$tr = Join-Path $root "translation"
foreach ($f in @("zh-CN.json", "zh-CN.terms.json", "extra.zh.json", "zh-CN.rules.json", "templates.json")) {
    Copy-Item -LiteralPath (Join-Path $tr $f) -Destination (Join-Path $dist $f) -Force
}

$cfg = @'
{
  "enabled": true,
  "forceEnglish": true,
  "fontName": "",
  "fontPath": "",
  "debugMode": false
}
'@
[System.IO.File]::WriteAllText((Join-Path $dist "config.json"), $cfg, (New-Object System.Text.UTF8Encoding($false)))

Write-Host "Staged plugin bundle -> $dist"
Get-ChildItem -LiteralPath $dist | Select-Object Name, Length | Format-Table -AutoSize
