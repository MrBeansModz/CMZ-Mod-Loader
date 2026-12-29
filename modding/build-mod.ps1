# Builds one mod folder and puts it into the Mods folder of the launcher.
# Close the game first. Then, in PowerShell:   powershell -ExecutionPolicy Bypass -File .\build-mod.ps1 RubyExample
param([Parameter(Mandatory = $true)][string]$Mod,
    # The folder with CMZModLauncher.exe. Without this, it is looked for beside and around this folder.
    [string]$Launcher = '',
    [string]$GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\CastleMiner Z')
$ErrorActionPreference = 'Stop'

if (-not $Launcher) {
    # Unzipping can put each download into one more folder, so that is tried too.
    $near = foreach ($up in "$PSScriptRoot\..", "$PSScriptRoot\..\..") {
        $up; foreach ($dir in Get-ChildItem -LiteralPath $up -Directory -ErrorAction SilentlyContinue) { $dir.FullName; "$($dir.FullName)\CMZ Mod Loader" }
    }
    $Launcher = $near | Where-Object { Test-Path -LiteralPath "$_\CMZModLauncher.exe" } | Select-Object -First 1
    if (-not $Launcher) { throw "The CMZ Mod Loader is not beside this folder. Give its folder with -Launcher." }
}
$from = Get-Item -LiteralPath $Mod.TrimEnd('\', '/')
$Launcher = (Get-Item -LiteralPath $Launcher).FullName
$name = $from.Name
if (-not (Test-Path -LiteralPath "$($from.FullName)\mod.txt")) { throw "There is no mod.txt in $($from.FullName)." }
if (-not (Test-Path -LiteralPath "$Launcher\CMZLoader.dll")) { throw "CMZLoader.dll is not in $Launcher. Give the folder with CMZModLauncher.exe." }
if (-not (Test-Path -LiteralPath "$GameDir\CastleMinerZ.exe")) { throw "CastleMinerZ.exe is not in $GameDir. Give the right folder with -GameDir." }

$refs = @("$Launcher\CMZLoader.dll", "$Launcher\0Harmony.dll", "$GameDir\CastleMinerZ.exe", "$GameDir\DNA.Common.dll")
foreach ($n in 'Microsoft.Xna.Framework', 'Microsoft.Xna.Framework.Game', 'Microsoft.Xna.Framework.Graphics', 'Microsoft.Xna.Framework.Xact') {
    $f = Get-ChildItem "$env:WINDIR\Microsoft.NET\assembly\GAC_32\$n" -Recurse -Filter "$n.dll" | Select-Object -First 1
    if (-not $f) { throw "$n is missing. Run CastleMiner Z once from Steam to install XNA." }
    $refs += $f.FullName
}

$out = "$Launcher\Mods\$name"
New-Item -ItemType Directory -Force $out | Out-Null
& "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe" /nologo /target:library /platform:x86 /optimize+ "/out:$out\$name.dll" ($refs | ForEach-Object { "/reference:$_" }) "/recurse:$($from.FullName)\*.cs"
if ($LASTEXITCODE -ne 0) { throw "$name did not compile. The lines above say where." }

# Everything but the code comes along. Settings that a player has made stay as they are.
foreach ($file in Get-ChildItem -LiteralPath $from.FullName -Recurse -File | Where-Object { $_.Extension -ne '.cs' }) {
    $to = Join-Path $out $file.FullName.Substring($from.FullName.Length + 1)
    if ($file.Name -eq 'settings.txt' -and (Test-Path -LiteralPath $to)) { continue }
    New-Item -ItemType Directory -Force (Split-Path $to) | Out-Null
    Copy-Item -LiteralPath $file.FullName $to -Force
}
"Built $name into $out"
