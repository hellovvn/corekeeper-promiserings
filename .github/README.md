<div align="center">

<img src="../tools/GitHubLogo.png" width="208" alt="Promise Rings logo: a rose quartz and a sapphire heart ring side by side under a pink heart">

# Promise Rings

**A Core Keeper mod for two co-op players who'd rather not be apart.**

Craft a pair of matching rings, bond them together, and you can always find your way back
to each other.

![Core Keeper mod](https://img.shields.io/badge/Core%20Keeper-mod-c9813b)
![Requires CoreLib](https://img.shields.io/badge/requires-CoreLib%205.0.1%2B-8a5cf6)
![Multiplayer](https://img.shields.io/badge/multiplayer-required%20for%20all%20players-e05297)
![Status](https://img.shields.io/badge/status-released-4caf50)
[![Steam Workshop](https://img.shields.io/badge/Steam-Workshop-1b2838?logo=steam)](https://steamcommunity.com/sharedfiles/filedetails/?id=3850143284)

<img src="../tools/PromiseRings_icons_8x.png" width="560" alt="All 60 Promise Ring icons: five stone shapes in ruby, fire opal, citrine, rose quartz, pearl, diamond, emerald, turquoise, sapphire, amethyst, tanzanite and onyx">

*60 rings: five stone shapes × twelve gemstones, each set on a silver band.*

</div>

> [!NOTE]
> Fan-made mod, not affiliated with Pugstorm. This repo contains only the mod's own files.
> It does **not** include the Core Keeper Mod SDK or any game files (see
> [Building from source](#-building-from-source)).

---

## ✨ Features

<table>
<tr><td>💞 <b>Bonded pairs</b></td><td>Two players use their rings at the same time, within 5 tiles, and the rings remember each other, for good. Each ring is named after both of you, e.g. <i>"Alex's Rose Quartz Heart Promise Ring, bonded to Sam"</i>.</td></tr>
<tr><td>🌀 <b>Teleport to your partner</b></td><td>Hold your ring and right-click: you're carried to the side of whoever wears its match, wherever they are in the world. 5-minute cooldown, shown on the hotbar.</td></tr>
<tr><td>💗 <b>Sweethearts buff</b></td><td>While you're both carrying your bonded rings within 10 tiles of each other, you both slowly heal, with a buff icon to show it.</td></tr>
<tr><td>✨ <b>Little touches</b></td><td>Pink hearts and a chime when you leave and land. The held ring glows softly in its stone's colour, and a dropped ring gets a beam of light tinted to match.</td></tr>
<tr><td>🪑 <b>Keepsake Bench</b></td><td>A small bench of its own, where all the rings are made.</td></tr>
</table>

## 📦 Install

Subscribe to **[Promise Rings on the Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3850143284)**, along with
**[CoreLib](https://github.com/CoreKeeperMods/CoreLib)** (5.0.1 or newer), which it needs.
Everyone in the world needs both mods. Mods load when the game starts, so restart Core Keeper
after subscribing.

## 💍 How to use it

1. **Build a Keepsake Bench** at the Basic Workbench: 8 Wood, 3 Copper Bar, 5 Fiber.
2. **Craft two rings** at the bench, one for each of you. Each costs 5 Heart Berry and
   1 Ancient Gemstone. Pick any shape and colour; they don't have to match.
3. **Bond them.** Stand within 5 tiles of each other, both select your ring on the hotbar,
   and right-click at the same time.
4. **Use it to find each other.** When your partner is more than 10 tiles away, hold your ring
   and right-click to teleport to them. If you're already close, it just tells you so and
   doesn't use the cooldown.

Your partner doesn't have to hold their ring; it only needs to be somewhere in their
inventory. A bonded ring only works for the player it was bonded to.

## 🎨 The rings

<div align="center">
<img src="../tools/KeepsakeBench_preview_8x.png" width="560" alt="The Keepsake Bench from each side: a small wooden bench with a red cloth and golden trim">

*The Keepsake Bench. Its crafting window has one page per shape.*
</div>

| Shapes | Gemstones |
|---|---|
| Heart · Star · Moon · Bow · Music Note | Ruby · Fire Opal · Citrine · Rose Quartz · Pearl · Diamond · Emerald · Turquoise · Sapphire · Amethyst · Tanzanite · Onyx |

Any ring can bond with any other, so you can each pick your own.
Rings are Epic, so their names show in pink and they can be thrown away like any other item.

## 🗺️ Milestones

The mod was built in milestones, each one tested in game. All of them are done, and the mod
is on the Steam Workshop.

| # | Milestone | |
|:-:|---|:-:|
| 1 | **Promise Ring** items: icons, name, tooltip, soft coloured light while held | ✅ |
| 2 | A crafting recipe for every ring | ✅ |
| 3 | Hold + right-click to use, per-player 5-minute cooldown | ✅ |
| 4 | Teleport to your partner (decided by the host) | ✅ |
| 5 | Hearts and a sound when you leave and land | ✅ |
| 6 | **Sweethearts** buff: heal slowly together, with a buff-bar icon ([notes](../docs/MILESTONE-6.md)) | ✅ |
| 7 | **Bonded pairs**: each ring answers only to its owner and leads only to their partner ([notes](../docs/MILESTONE-7.md)) | ✅ |
| 8 | **Keepsake Bench**, the only place to craft the rings ([notes](../docs/MILESTONE-8.md)) | ✅ |
| 9 | Silver-band art; five shapes in twelve gemstones (60 rings), each glowing and sparkling in its own colour | ✅ |

**Ideas for later**

- Recipes that match each ring's gemstone colour, so a Ruby ring needs something red, a
  Sapphire ring something blue, and so on, instead of the same Ancient Gemstone for every ring.
  Existing rings and saves wouldn't be affected; only the crafting cost would change.

<details>
<summary><b>🧪 Console commands for testing</b></summary>

<br>

Spawn a ring with `spawnByName PromiseRing<Shape><Colour> 1`, e.g.

```
spawnByName PromiseRingStarCitrine 1
spawnByName PromiseRingsKeepsakeBench 1
```

- Shapes: `Heart`, `Star`, `Moon`, `Bow`, `Note`
- Colours: `Ruby`, `FireOpal`, `Citrine`, `RoseQuartz`, `Pearl`, `Diamond`, `Emerald`,
  `Turquoise`, `Sapphire`, `Amethyst`, `Tanzanite`, `Onyx`

For testing alone, a developer build can turn on **test mode** (`PromiseRingTeleport.TestMode`
in `Scripts/PromiseRingTeleport.cs`): the rings and the bench are free to craft, the cooldown
is 10 seconds, and a dropped ring counts as your partner. It's off in the released mod. The
full in-game checklist is in [docs/TESTING.md](../docs/TESTING.md).

</details>

---

## 🔨 Building from source

<details>
<summary><b>Requirements and setup</b></summary>

<br>

You need Core Keeper (Steam), **Unity 6000.0.59f2** with **Linux Build Support (Mono)**, and Git.

The mod lives *inside* the official [Core Keeper Mod SDK](https://github.com/Pugstorm/CoreKeeperModSDK)
Unity project: this repo's files are laid over an SDK checkout. The SDK keeps its own git
history in `.git-sdk`, so the two don't mix:

```powershell
git clone https://github.com/Pugstorm/CoreKeeperModSDK.git corekeeper-promiserings
cd corekeeper-promiserings
Rename-Item .git .git-sdk                     # keep the SDK's history for SDK updates
git init -b main
git remote add origin https://github.com/hellovvn/corekeeper-promiserings.git
git fetch origin
git checkout -f -B main --track origin/main
```

Add CoreLib (the modding library the ring's right-click use is built on) as a Unity
package: put this line at the top of `"dependencies"` in `Packages/manifest.json`. Unity
downloads it with git on the next start.

```json
"ck.modding.corelib": "https://github.com/CoreKeeperMods/CoreLib.git?path=/Package#5.0.1",
```

</details>

<details>
<summary><b>Build and install (headless, no Editor clicking)</b></summary>

<br>

Unity must be closed and signed in to a licence.

```powershell
$unity = "C:\Program Files\Unity\Hub\Editor\6000.0.59f2\Editor\Unity.exe"
# 1. Import the game's DLLs into the SDK (re-run after a Core Keeper update; if CoreLib
#    fails to compile against the old DLLs, remove its manifest line for this step)
& $unity -batchmode -projectPath . -executeMethod PromiseRingsSetup.Import.UpdateGameFiles -quit -logFile import.log
# 2. Create/refresh the mod, ring prefabs, DataBlocks and text (safe to re-run)
& $unity -batchmode -projectPath . -executeMethod PromiseRingsSetup.Setup.CreateModAndItem -quit -logFile create.log
# 3. Build and install into Core Keeper's Mods folder
& $unity -batchmode -projectPath . -executeMethod PromiseRingsSetup.Setup.BuildAndInstall -quit -logFile build.log
```

`PromiseRingsSetup.Setup.CreateAndBuild` does steps 2 and 3 in one go, with the editor tests in
between ([docs/TESTING.md](../docs/TESTING.md)).

- Set `CK_GAME_PATH` if Core Keeper isn't in the default Steam folder.
- Restart the game after installing; mods are only loaded at startup.
- Pull SDK updates with `git --git-dir=.git-sdk --work-tree=. pull` (add `--unshallow` the
  first time if the clone was shallow).

</details>

<details>
<summary><b>Project layout</b></summary>

<br>

```
Assets/PromiseRings/        the mod (everything that ships)
  Art/                      icons: <Item>.png = inventory icon,
                            <Item>Held.png = held/dropped sprite
  Prefabs/                  the 60 ring items and the Keepsake Bench pages
  Data/                     DataBlocks: entity registration + name/tooltip text
  Scripts/                  C# (shipped as source; the game compiles it at load)
  PromiseRings.asset        mod build settings
Assets/PromiseRingsSetup/   editor-only automation used by the commands above (never ships)
docs/                       per-milestone notes and the testing checklist
tools/                      sprite generators (pure-stdlib Python) and .NET DLL inspectors
```

Icons are generated by `python tools/make_ring_perspective.py --install` (all 60 rings) and
`python tools/make_keepsake_bench.py --install` (the bench).

</details>

<details>
<summary><b>How it works under the hood</b></summary>

<br>

- **60 items, one per shape and colour:** "<Colour> <Shape> Promise Ring", e.g. "Citrine
  Star Promise Ring" (`PromiseRingStarCitrine`). Every ring is Epic (Legendary items can't
  be trashed). Dropped rings get the game's Legendary beam and chime, tinted in the ring's
  colour. A recipe makes one kind of item, so each ring has its own recipe.
- **Bonded pairs:** the bond and both names are stored on the ring item in the game's
  per-item extra data, the same place a pet keeps its name, so they're saved with the
  world. Details: [docs/MILESTONE-7.md](../docs/MILESTONE-7.md).
- **Keepsake Bench:** the setup script builds it from CoreLib's workbench template as a
  normal item prefab. A crafting screen fits 18 recipes, so the 60 rings get one page per
  shape that the window's arrows switch between. A small Harmony patch
  (`Scripts/KeepsakeBenchRecipes.cs`) adds the bench to the Basic Workbench's recipe list
  just before the game reads it. Details: [docs/MILESTONE-8.md](../docs/MILESTONE-8.md).
- **Held item, not worn:** the rings get their own object type and equipment slot through
  CoreLib's EquipmentSlot module (`Scripts/PromiseRingSlot.cs`), the same mechanism modded
  tools use. The 5-minute rest is the game's own per-player item cooldown, so the hotbar
  shows the usual cooldown sweep. Details: [docs/MILESTONE-3.md](../docs/MILESTONE-3.md).
- **Glow:** the game's "glows when held in hand" light, in a soft version of each stone's
  colour, with a radius of 3 tiles. Other glow accessories can override it. The sprites
  have no drawn aura, because the game draws held items without partial transparency.

</details>
