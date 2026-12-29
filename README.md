# CMZ Mod Loader

A mod loader for CastleMiner Z on Steam, with two mods. Made by **Beans**.

Unofficial: not made or supported by DigitalDNA Games. You need your own copy of the game. No game files are in here.

**New here? Just follow [Play](#play).** You don't need any of the files above, and you don't need to know how to code.

| | Version | What it is |
| --- | --- | --- |
| **CMZ Mod Loader** | 0.6.1 | Runs the game with mods, with a Mods menu in the game. It never changes the game's own files. |
| **CMZ Vanilla +** | 1.1.5 | New land with lakes and ruins, more blocks, plants, skies, light and reflections, far view, a new crafting screen and hotbar. Each part has its own switch. |
| **Mystical Farming** | 0.6.2 | Grow coal, metals, diamonds and more from seeds, with machines, altars, armor, bows and guns. Single-player only. See the [full guide](docs/Mystical-Farming.md). |

## Screenshots

Real pictures from the game, with both mods on. Click one to see it large.

| Mystical Farming | CMZ Vanilla + |
| --- | --- |
| [![A farm with crops, machines and an altar](docs/pictures/farm.jpg)](docs/pictures/farm.jpg)<br>A farm with machines | [![A lake with islands and water lilies](docs/pictures/lake.jpg)](docs/pictures/lake.jpg)<br>Lakes and islands |
| [![An infusion altar at night](docs/pictures/altar.jpg)](docs/pictures/altar.jpg)<br>An altar at night | [![An old stone tower in a meadow](docs/pictures/tower.jpg)](docs/pictures/tower.jpg)<br>A tower to explore |
| [![A bow in the hand in front of the farm](docs/pictures/hotbar.jpg)](docs/pictures/hotbar.jpg)<br>An essence bow, and the new hotbar | [![The crafting screen with the machines of Mystical Farming](docs/pictures/crafting.jpg)](docs/pictures/crafting.jpg)<br>The new crafting screen |

**The new blocks, stairs and slabs** of CMZ Vanilla +, lined up in the game.

<a href="docs/pictures/blocks.jpg"><img src="docs/pictures/blocks.jpg" width="560" alt="14 stone blocks, 16 stairs and 16 slabs in rows on a meadow"></a>

**All 419 new items and blocks**, with their names. Click it to see it large. The game drew every icon, and they are put together in one picture.

<a href="docs/pictures/all-items.jpg"><img src="docs/pictures/all-items.jpg" width="560" alt="All 419 items and blocks of CMZ Vanilla + and Mystical Farming, in groups with their names"></a>

## Play

Download the Mod Loader and the mods you want from the [Releases](../../releases) page. Don't use the green **Code** button: that is only the source code.

1. Own CastleMiner Z on Steam, and start it once from Steam.
2. **Copy your worlds somewhere safe.** They are in `%LocalAppData%\CastleMinerZ`.
3. Unzip the Mod Loader into a new, empty folder, not into the game's folder.
4. Drop mod zips into its `Mods` folder. Don't unzip them.
5. Start Steam, open `CMZModLauncher.exe` and press **Play modded**.

Turn mods on or off in the launcher, or in the game under **Mods**. If you add one while playing, press **Reload mods** there.

Mystical Farming brings CMZ Vanilla + with it. Worlds made with the new land or blocks of CMZ Vanilla + need it, so keep it on for them.

A mod is a program with full access to your PC, so only install mods from people you trust. Windows may warn about the launcher, because it has no paid signature. The log can contain the name of your Windows user, so look before you post it.

More: [loader](READ-ME-loader.txt), [CMZ Vanilla +](READ-ME-VanillaPlus.txt), [Mystical Farming](READ-ME-MysticalFarming.txt)

**That's all you need to play.** Everything below is for people who make mods.

---

# For mod makers

## Make a mod

[`modding/READ-ME.txt`](modding/READ-ME.txt) goes from nothing to a mod that you can share, and lists everything the loader offers. [`modding/RubyExample`](modding/RubyExample) is a whole mod to start from. You don't need the rest of this code for it.

## Build it yourself

You need Windows and the game. In PowerShell, in this folder:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

This builds the loader and all mods into `dist`. Add `-GameDir "D:\...\CastleMiner Z"` if the game is somewhere else. `package.ps1` builds everything fresh and makes the zips for a release in `release`. It uploads nothing.

| Folder | What is in it |
| --- | --- |
| `src/CMZLoader` | The loader, the mod API, the Mods menu and the crafting menu |
| `src/Launcher` | The launcher |
| `mods/VanillaPlus` | CMZ Vanilla +, with each part in `Parts` |
| `mods/MysticalFarming` | Mystical Farming |
| `modding` | The guide and the example for people who make mods |
| `tools` | Compiles the shaders (`.fx`) into the `*Shader.cs` files, on Linux |
| `lib/Harmony` | Harmony, with its licenses |

The code is C# 5, for the compiler that comes with Windows.

---

## Thanks

- Mystical Farming is inspired by the Minecraft mods [Mystical Agriculture](https://www.curseforge.com/minecraft/mc-mods/mystical-agriculture), Mystical Agradditions and Mystical Automation by **BlakeBr0**. The ideas and many names come from there. No files of those mods are used. It is not made or approved by BlakeBr0 or Mojang.
- [Harmony](https://github.com/pardeike/Harmony) by Andreas Pardeike, under the [MIT license](lib/Harmony/LICENSE.txt).

## License

[MIT](LICENSE): you may use, change and share this code, also in your own mods, if you keep the license text with it. It covers Beans' own work. CastleMiner Z and everything that comes from it belong to its makers, and Harmony has its own license.
