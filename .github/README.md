# Promise Rings: a Core Keeper mod

A matching pair of rings for two co-op players. Bond your rings together in person, then
hold yours and use it to be carried to the side of whoever wears its match, and get a small
**Sweethearts** buff while you're close to each other. Every ring comes in five stone
shapes (heart, star, moon, bow, music note) and twelve gemstone colours.

<img src="../tools/PromiseRings_icons_8x.png" width="424" alt="All 60 Promise Ring icons: five stone shapes in rose quartz, sapphire, emerald, citrine, amethyst, turquoise, ruby, tanzanite, onyx, pearl, diamond and fire opal">

> Fan-made mod, not affiliated with Pugstorm. This repo contains only the mod's own files.
> It does **not** include the Core Keeper Mod SDK or any game files. You get those yourself
> (see *Building*).

## Status

| Milestone | What | Status |
|---|---|---|
| 1 | **Promise Ring** items (at first one pink and one blue): icons, name, tooltip, soft coloured light while held | ✅ done |
| 2 | Crafting recipe per colour: 5 Heart Berry + 1 Ancient Gemstone (made at the Keepsake Bench since milestone 8) | ✅ done |
| 3 | Hold + right-click to use, per-player 5-minute cooldown | ✅ done |
| 4 | Host-authoritative teleport to the nearest player carrying a ring | ✅ done |
| 5 | Pink hearts + a sound when you leave and land | ✅ done |
| 6 | Sweethearts buff: both slowly heal while within 10 tiles, with a buff-bar icon | ✅ done |
| 7 | Bonded pairs: bond two rings in person; each ring answers only to its owner and leads only to their partner ([notes](../docs/MILESTONE-7.md)) | ✅ done |
| 8 | **Keepsake Bench**: a placeable bench of its own, the only place to craft the rings; built at the Basic Workbench from 8 Wood + 3 Copper Bar + 5 Fiber ([notes](../docs/MILESTONE-8.md)) | ✅ done |
| 9 | New silver-band art; five stone shapes in twelve gemstone colours (60 rings), each glowing its own colour and sparkling in it when dropped | ✅ done |

For quick testing you can also spawn the rings with the game's console:
`spawnByName PromiseRing<Shape><Colour> 1`, e.g. `spawnByName PromiseRingStarCitrine 1`, and
the bench with `spawnByName PromiseRingsKeepsakeBench 1`.
Shapes: `Heart`, `Star`, `Moon`, `Bow`, `Note`; colours: `RoseQuartz`, `Sapphire`, `Emerald`,
`Citrine`, `Amethyst`, `Turquoise`, `Ruby`, `Tanzanite`, `Onyx`, `Pearl`, `Diamond`, `FireOpal`. While the mod is in development (test mode) the rings and the bench are
also free to craft.

The mod is marked **required for multiplayer**: everyone in the world needs it.
It needs **[CoreLib](https://github.com/CoreKeeperMods/CoreLib) 5.0.1+**, installed from the
in-game Mods menu (mod.io).

## Building

Requirements: Core Keeper (Steam), **Unity 6000.0.59f2** with **Linux Build Support (Mono)**,
and Git.

The mod lives *inside* the official [Core Keeper Mod SDK](https://github.com/Pugstorm/CoreKeeperModSDK)
Unity project. This repo's files are laid over an SDK checkout. The SDK keeps its own git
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

Then build headless (no Editor clicking needed; Unity must be closed and signed in to a
licence):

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
between ([docs/TESTING.md](../docs/TESTING.md), which also has the in-game checklist).

Set `CK_GAME_PATH` if Core Keeper isn't in the default Steam folder. Restart the game after
installing; mods are only loaded at startup.

Pull SDK updates with `git --git-dir=.git-sdk --work-tree=. pull` (add `--unshallow` the
first time if the clone was shallow).

## Layout

```
Assets/PromiseRings/        the mod (everything that ships)
  Art/                      icons: <Item>.png = inventory icon,
                            <Item>Held.png = held/dropped sprite
  Prefabs/                  the 60 ring items and the Keepsake Bench pages
  Data/                     DataBlocks: entity registration + name/tooltip text
  Scripts/                  C# (shipped as source; the game compiles it at load)
  PromiseRings.asset        mod build settings
Assets/PromiseRingsSetup/   editor-only automation used by the commands above (never ships)
docs/                       per-milestone notes
tools/                      sprite generators (pure-stdlib Python) and .NET DLL inspectors
```

## Design notes

- **60 items, one per shape and colour:** "<Colour> <Shape> Promise Ring", e.g. "Citrine
  Star Promise Ring" (`PromiseRingStarCitrine`). The colours are named after gemstones. Every ring is Epic, so the name shows in pink (Legendary items can't be trashed). Dropped rings get the game's Legendary beam and chime, tinted in the ring's colour. A recipe makes one kind
  of item, so each ring has its own recipe. Any ring can bond with any other.
- **Bonded pairs:** two players bond their rings by using them at the same time, within 5
  tiles. The bond and both names ("Alex's Rose Quartz Heart Promise Ring, bonded to Sam") are stored on the ring item
  in the game's per-item extra data, the same place a pet keeps its name, so they're saved
  with the world. A bonded ring only works for its owner. Details:
  [docs/MILESTONE-7.md](../docs/MILESTONE-7.md).
- **Keepsake Bench:** each ring lists its ingredients on its prefab. The rings are crafted
  only at the mod's own Keepsake Bench (`PromiseRingsKeepsakeBench`, 1 tile). The setup script
  builds it from CoreLib's workbench template as a normal item prefab, like the rings. A crafting
  screen fits 18 recipes, so the 60 rings get one page per shape (Hearts, Stars, Moons, Bows,
  Music Notes) that the window's arrows switch between. A small Harmony patch
  (`Scripts/KeepsakeBenchRecipes.cs`) adds the bench to the Basic Workbench's recipe list just
  before the game reads it. While TestMode is on, the bench costs nothing. Details:
  [docs/MILESTONE-8.md](../docs/MILESTONE-8.md).
- **Held item, not worn:** select it on the hotbar and use it (right-click). The rings
  get their own object type and equipment slot through CoreLib's EquipmentSlot module
  (`ModObjectTypeAuthoring` on the prefabs, `Scripts/PromiseRingSlot.cs`), the same
  mechanism modded tools use, which runs in the game's own equipment system on client and
  host. The 5-minute rest is the game's own per-player item cooldown, so the hotbar shows
  the usual cooldown sweep. Details: [docs/MILESTONE-3.md](../docs/MILESTONE-3.md).
- **Glow:** the held light is the game's `LightSourceAuthoring` "glows when held in hand",
  in a soft version of each ring's stone colour. Its intensity is rounded and used as the
  light radius in tiles (currently 3). Other glow accessories can override it. The sprites
  have no drawn aura or see-through pixels, because the game draws held items without
  partial transparency.
- **Your partner only needs their bonded ring somewhere in their inventory** to be
  teleported to. The ring only teleports you when they're more than 10 tiles away (the
  Sweethearts range); closer, it says "Already close to your partner" and uses no cooldown. Sweethearts applies when both carry their bonded rings and are within
  ~10 tiles.

Icons are generated by `tools/make_ring_perspective.py` (silver band, seen at an angle);
`python tools/make_ring_perspective.py --install` re-exports all 60.
The Keepsake Bench sprites come from `python tools/make_keepsake_bench.py --install` (design 6F).
