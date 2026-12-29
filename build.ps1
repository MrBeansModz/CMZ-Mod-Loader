# Builds the loader, the launcher and every mod in .\mods into .\dist
param([string]$GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\CastleMiner Z',
    [string]$ModSource = "$PSScriptRoot\mods",
    [string]$OutDir = "$PSScriptRoot\dist",
    # Folder names. Without this, every mod in $ModSource is built.
    [string[]]$Only = @())
$ErrorActionPreference = 'Stop'

$csc = "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
$dist = $OutDir
if (-not (Test-Path "$GameDir\CastleMinerZ.exe")) { throw "CastleMinerZ.exe not found in $GameDir. Pass -GameDir." }
New-Item -ItemType Directory -Force "$dist\Mods" | Out-Null

Copy-Item "$PSScriptRoot\lib\Harmony\0Harmony.dll" $dist -Force
Copy-Item "$PSScriptRoot\lib\Harmony\LICENSE.txt" "$dist\0Harmony-LICENSE.txt" -Force
Copy-Item "$PSScriptRoot\lib\Harmony\LICENSES-INSIDE-HARMONY.txt" "$dist\0Harmony-LICENSES-INSIDE.txt" -Force
$refs = @("$GameDir\CastleMinerZ.exe", "$GameDir\DNA.Common.dll", "$dist\0Harmony.dll")
foreach ($n in 'Microsoft.Xna.Framework', 'Microsoft.Xna.Framework.Game', 'Microsoft.Xna.Framework.Graphics', 'Microsoft.Xna.Framework.Xact') {
    $f = Get-ChildItem "$env:WINDIR\Microsoft.NET\assembly\GAC_32\$n" -Recurse -Filter "$n.dll" | Select-Object -First 1
    if (-not $f) { throw "$n is missing. Run CastleMiner Z once from Steam to install XNA." }
    $refs += $f.FullName
}
$refArgs = $refs | ForEach-Object { "/reference:$_" }

function Invoke-Csc([string]$what, [string[]]$arguments) {
    & $csc /nologo /platform:x86 /optimize+ /warn:4 @arguments
    if ($LASTEXITCODE -ne 0) { throw "$what did not compile." }
    "Built $what"
}

# Lets the 32-bit game use 4 GB of memory instead of 2, like the original CastleMinerZ.exe.
# This compiler has no option for it, so it sets the flag in the finished exe. Run it after the last step that writes the exe.
function Set-LargeAddressAware([string]$exe) {
    $path = (Resolve-Path -LiteralPath $exe).ProviderPath
    $bytes = [IO.File]::ReadAllBytes($path)
    if ($bytes.Length -lt 0x40) { throw "$path is not a program." }
    $pe = [BitConverter]::ToInt32($bytes, 0x3C)
    if ($pe -lt 0x40 -or $pe + 24 -gt $bytes.Length -or [BitConverter]::ToUInt32($bytes, $pe) -ne 0x00004550) { throw "$path has no PE signature." }
    if ([BitConverter]::ToUInt16($bytes, $pe + 4) -ne 0x014C) { throw "$path is not a 32-bit x86 program." }
    $bytes[$pe + 22] = $bytes[$pe + 22] -bor 0x20
    [IO.File]::WriteAllBytes($path, $bytes)
    if (-not ([BitConverter]::ToUInt16([IO.File]::ReadAllBytes($path), $pe + 22) -band 0x0020)) { throw "$path is still limited to 2 GB of memory." }
    "Large address aware: $(Split-Path $path -Leaf)"
}

Invoke-Csc 'CMZLoader.dll' (@('/target:library', "/out:$dist\CMZLoader.dll", "/recurse:$PSScriptRoot\src\CMZLoader\*.cs") + $refArgs)
Invoke-Csc 'CMZModLauncher.exe' @('/target:winexe', "/out:$dist\CMZModLauncher.exe", "/reference:$dist\CMZLoader.dll", "/recurse:$PSScriptRoot\src\Launcher\*.cs")
Set-LargeAddressAware "$dist\CMZModLauncher.exe"
Copy-Item "$PSScriptRoot\src\Launcher\CMZModLauncher.exe.config" $dist -Force

# A mod is a folder with a mod.txt. It can have parts: folders like it in a folder Parts, each with its own dll.
function Build-Mod([IO.DirectoryInfo]$mod, [string]$out) {
    New-Item -ItemType Directory -Force $out | Out-Null
    $partsDir = Join-Path $mod.FullName 'Parts'
    $hasParts = Test-Path $partsDir
    $files = @(Get-ChildItem $mod.FullName -Recurse -File)
    $sources = "/recurse:$($mod.FullName)\*.cs"
    if ($hasParts) {
        $inParts = Join-Path $partsDir ''
        $files = @($files | Where-Object { -not $_.FullName.StartsWith($inParts, [StringComparison]::OrdinalIgnoreCase) })
        $sources = $files | Where-Object { $_.Extension -eq '.cs' } | ForEach-Object { $_.FullName }
    }
    if ($files | Where-Object { $_.Extension -eq '.cs' }) {
        Invoke-Csc "mod $($mod.Name)" (@('/target:library', "/out:$out\$($mod.Name).dll", "/reference:$dist\CMZLoader.dll") + $refArgs + $sources)
    }
    # Pictures and the like come along. The settings a player has made stay as they are.
    foreach ($file in $files | Where-Object { '.cs', '.fx' -notcontains $_.Extension }) {
        $to = Join-Path $out $file.FullName.Substring($mod.FullName.Length + 1)
        if ($file.Name -eq 'settings.txt' -and (Test-Path $to)) { continue }
        New-Item -ItemType Directory -Force (Split-Path $to) | Out-Null
        Copy-Item $file.FullName $to -Force
    }
    if ($hasParts) { foreach ($part in Get-ChildItem $partsDir -Directory) { Build-Mod $part "$out\Parts\$($part.Name)" } }
}

foreach ($name in $Only) { if (-not (Test-Path "$ModSource\$name\mod.txt")) { throw "There is no mod $name in $ModSource." } }
foreach ($mod in Get-ChildItem $ModSource -Directory | Where-Object { -not $Only.Count -or $Only -contains $_.Name }) { Build-Mod $mod "$dist\Mods\$($mod.Name)" }
