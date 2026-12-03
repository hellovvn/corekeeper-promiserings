# Milestone 8: a Promise Ring workbench (to do)

Goal: a placeable workbench of its own where the rings are crafted.

## Options

- **CoreLib's `WorkbenchDefinition`** (suggested; CoreLib is already a dependency): a
  ScriptableObject with the bench's item ID, rarity, icons, sprite skin (target: CoreLib's
  `Workbench.asset`), its own recipe, what it can craft, related workbenches and window titles.
  CoreLib builds a normal workbench from it. Source:
  `Library/PackageCache/ck.modding.corelib@*/CoreLib/Entity/`.
- **The SDK example** `Examples/ContentCreation/Workbench` (in `Assets/Examples.zip`): a logic
  prefab + graphics prefab, sprites for down/up/side views with gradient maps. More flexible,
  more work.

## To decide

- Art: icon and placed bench (down / up / side views). Show mock-ups first.
- Name, rarity, and the bench's own recipe (and at which workbench it's built).
- Whether the rings move to the new bench or stay at the Jewelry Workbench too.

## To check before building

- The sprite format CoreLib's workbench skin expects.
- That `WorkbenchDefinition` works with CoreLib 5.0.1 on game 1.3.1.
- Add the bench to `PromiseRingsSetup` so it's created headless like the rings.
