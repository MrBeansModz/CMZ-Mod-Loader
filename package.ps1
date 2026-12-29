# Makes the zips for other players in .\release: the loader without mods, CMZ Vanilla +, each mod in $Extra with CMZ Vanilla +
# in it, and the guide with the example for people who want to make mods. The zips of mods go into the Mods folder of the loader.
# Everything is built fresh, so nothing of your own worlds, settings or logs can get in. It uploads nothing.
param([string]$GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\CastleMiner Z',
    [string]$ModSource = "$PSScriptRoot\mods",
    [string]$ReleaseDir = "$PSScriptRoot\release",
    [string[]]$Extra = @('MysticalFarming'),
    # Words that must not be in any file, besides the name of this PC and its user.
    [string[]]$Private = @())
$ErrorActionPreference = 'Stop'
$work = Join-Path $ReleaseDir 'work'
if (Test-Path $work) { Remove-Item $work -Recurse -Force }
$Extra = @($Extra | Where-Object { $_ -and (Test-Path "$ModSource\$_\mod.txt") })
& "$PSScriptRoot\build.ps1" -GameDir $GameDir -ModSource $ModSource -OutDir "$work\all" -Only (@('VanillaPlus') + $Extra)

function Test-Package([string]$dir, [string[]]$types) {
    $game = @{}
    foreach ($f in Get-ChildItem $GameDir -Recurse -File) { $game[$f.Name.ToLowerInvariant()] = $true }
    $words = @(@($env:USERNAME, $env:COMPUTERNAME) + $Private | Where-Object { $_ -and $_.Length -gt 2 })
    if (Get-ChildItem $dir -Recurse -Directory | Where-Object { $_.Name -eq 'worlds' }) { throw 'A folder with saved farms should not be in the package.' }
    foreach ($f in Get-ChildItem $dir -Recurse -File) {
        if ($types -notcontains $f.Extension) { throw "$($f.Name) should not be in the package." }
        if ('settings.txt', 'disabled.txt', 'gamepath.txt' -contains $f.Name) { throw "$($f.Name) is made by the player's own game and should not be in the package." }
        if ($game.ContainsKey($f.Name.ToLowerInvariant())) { throw "$($f.Name) has the name of a file of the game." }
        $bytes = [IO.File]::ReadAllBytes($f.FullName)
        $texts = [Text.Encoding]::UTF8.GetString($bytes), [Text.Encoding]::Unicode.GetString($bytes), [Text.Encoding]::Unicode.GetString($bytes, 1, $bytes.Length - 1)
        foreach ($word in $words) { foreach ($text in $texts) {
            if ($text.IndexOf($word, [StringComparison]::OrdinalIgnoreCase) -ge 0) { throw "$($f.Name) contains a private word." }
        } }
    }
}

function Get-ModVersion([string]$name) {
    $line = Get-Content "$ModSource\$name\mod.txt" | Where-Object { $_ -match '^\s*version\s*=' } | Select-Object -First 1
    ($line -replace '^[^=]*=', '').Trim()
}

function New-Zip([string]$dir, [string]$name, [string[]]$types = @('.dll', '.exe', '.config', '.txt', '.png')) {
    Test-Package $dir $types
    $zip = Join-Path $ReleaseDir "$name.zip"
    if (Test-Path $zip) { Remove-Item $zip }
    Compress-Archive -Path "$dir\*" -DestinationPath $zip
    "Made $name.zip"
}

# The loader, without any mod.
$main = "$work\main\CMZ Mod Loader"
New-Item -ItemType Directory -Force "$main\Mods" | Out-Null
Get-ChildItem "$work\all" -File | Copy-Item -Destination $main
Copy-Item "$PSScriptRoot\READ-ME-loader.txt" "$main\READ-ME.txt"
Set-Content "$main\Mods\Drop mods in here.txt" 'Drop mods into this folder, as a zip or unpacked. Then start the launcher.'
$loader = (Select-String -Path "$PSScriptRoot\src\CMZLoader\Common.cs" -Pattern 'const string Version = "([^"]+)"').Matches[0].Groups[1].Value
New-Zip "$work\main" "CMZ-Mod-Loader-$loader"

# The mods. Each zip holds the folder of the mod, for the Mods folder.
function Copy-Mod([string]$name, [string]$to) {
    New-Item -ItemType Directory -Force $to | Out-Null
    Copy-Item "$work\all\Mods\$name" $to -Recurse
    if (Test-Path "$PSScriptRoot\READ-ME-$name.txt") { Copy-Item "$PSScriptRoot\READ-ME-$name.txt" "$to\$name\READ-ME.txt" }
}
Copy-Mod 'VanillaPlus' "$work\one"
New-Zip "$work\one" "CMZ-Vanilla-Plus-$(Get-ModVersion 'VanillaPlus')"
foreach ($name in $Extra) {
    Copy-Mod $name "$work\with-$name"
    # The loader moves what is in With to its place in Mods, unless the same or a newer version is there.
    Copy-Mod 'VanillaPlus' "$work\with-$name\$name\With"
    New-Zip "$work\with-$name" "$name-$(Get-ModVersion $name)"
}
New-Item -ItemType Directory -Force "$work\modding" | Out-Null
Copy-Item "$PSScriptRoot\modding" "$work\modding\Make a mod" -Recurse
New-Zip "$work\modding" "CMZ-Make-a-mod-$loader" @('.md', '.cs', '.ps1', '.txt', '.png')
Remove-Item $work -Recurse -Force
