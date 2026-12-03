# Milestone 8: the Keepsake Bench

A placeable bench of its own, and the only place where the Promise Rings are crafted.

## What it is

- **Name:** Keepsake Bench, white name (Common). Tooltip: "A velvet-lined bench where Promise
  Rings are made." Internal ID `PromiseRingsKeepsakeBench` (must never change, saves use it).
- **Size and look:** 1 tile, like the game's own benches. Design 6F: dark wood, gold trim and
  corners, red velvet cushion with the pink and blue rings side by side. Four rotation views
  plus a 16x16 inventory icon, drawn by `tools/make_keepsake_bench.py`
  (`--install` writes them to `Assets/PromiseRings/Art`). Earlier concept sheets:
  `tools/make_bench_options.py`.
- **Recipe:** 8 Wood + 3 Copper Bar + 5 Fiber at the **Basic Workbench**.
  **Free while `PromiseRingTeleport.TestMode` is on**, so it's quick to test.
- **Crafts:** Pink and Blue Promise Ring (5 Heart Berry + 1 Ancient Gemstone each). They're no
  longer made at the Jewelry Workbenches. Their tooltip now ends with "Made at the Keepsake Bench."

## How it's built

- **One prefab per page, made ahead of time (milestone 9).** `PromiseRingsSetup.Setup.CreateModAndItem`
  copies CoreLib's workbench template (`TemplateWorkbenchEntity.prefab`) the same way CoreLib's
  `EntityModule.AddWorkbenchDefinition` does at load, and saves it as a normal item prefab with an
  `EntityAuthoringDataBlock`, like the rings: `PromiseRingsKeepsakeBench` (Hearts, the bench you
  build) and `PromiseRingsKeepsakeBench2`..`5` (Stars, Moons, Bows, Music Notes; nobody can craft
  these, the window's arrows switch to them). Each has CoreLib's `ModCraftingAuthoring` (its 7
  rings), `ModCraftingUISetting` (window title, e.g. "Heart Rings"),
  `ModRefreshCraftingBuildingTitles` and `SupportsCoreLib`.
- **Why not CoreLib's `WorkbenchDefinition`:** CoreLib 5.0.1 builds those benches but only
  registers them with the game when some mod binds an item to its root workbench
  (`InitializeModdedEntities` returns early otherwise), so the bench got no ObjectID: it couldn't be
  crafted or spawned. The old `Workbenches/` assets are deleted by the setup script.
- **Sprites:** a `SpriteAssetSkin` DataBlock `KeepsakeBenchSkin` targets CoreLib's own workbench
  sprite and swaps its four views for ours (down, then side2 / up / side, the same order as
  CoreLib's `WorkbenchRootSkin`), each with its bottom pixel on the tile. At load,
  `PromiseRingsMod.SkinKeepsakeBenches` adds a `ModReskinCondition` pointing at it to each page
  (in the Editor that component empties its own list). CoreLib's `EntityModule` (loaded in
  `EarlyInit`) applies it when the bench is placed.
- **Test mode:** `TestModeFreeCrafting` empties the bench's recipe, like the rings'.
- **Name and tooltip:** a TextDataBlock `Items/PromiseRingsKeepsakeBench`, like the rings.
- **Basic Workbench:** `Scripts/KeepsakeBenchRecipes.cs` (replaces `JewelryWorkbenchRecipes.cs`)
  is the same Harmony prefix on `InventoryConverter.Convert`, now adding the bench to
  `WoodenWorkBench` instead of the rings to the jewelry benches.

## To check in game (not built yet)

The code was written without a Unity build, so the first build and play-test should confirm:

1. `CreateModAndItem` and `BuildAndInstall` run without `error CS`.
2. Player.log shows CoreLib's `Found: ... 1 Workbenches` and `Created new Workbench: PromiseRingsKeepsakeBench`.
3. The Basic Workbench lists the Keepsake Bench, free in test mode. If an empty recipe turns
   out not to work, change `MakeKeepsakeBenchFree` to leave 1 Wood.
4. Placed, it shows our sprites in all four rotations (not CoreLib's plain bench), and the
   side views face the right way (swap `side`/`side2` if not).
5. It opens with the title "Keepsake Bench" and lists both rings; the Jewelry Workbenches don't.
6. Picking it up / breaking it gives the bench back.
