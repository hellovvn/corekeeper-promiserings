# CLAUDE.md

Guidance for Claude when working on **Promise Rings**, a Core Keeper mod (Unity 6000.0.59f2,
official Core Keeper Mod SDK, CoreLib from milestone 3). Public overview and build steps:
[.github/README.md](.github/README.md).

## Two git repos in one folder: read this first

This folder is a Core Keeper Mod SDK checkout with this mod's files laid over it.

- `.git` is **this mod's repo** (public on GitHub). Its `.gitignore` is an allow-list: only
  `Assets/PromiseRings*`, `docs/`, `tools/`, `.github/README.md`, `CLAUDE.md` and
  `.gitignore` can be committed.
- `.git-sdk` is Pugstorm's SDK history, used only for SDK updates:
  `git --git-dir=.git-sdk --work-tree=. pull`.
- **Never commit** SDK files, anything in `Assets/Plugins/CoreKeeper` (the game's own
  DLLs, imported by the SDK), game assets, logs, or personal information (names, emails,
  absolute user paths). Don't widen the allow-list for those.

## Git workflow: every change is a pull request

- **Never commit straight to `main`.** For each change, create a branch from an
  up-to-date `main` (`feat/…`, `fix/…`, `docs/…`, `chore/…`), commit there, push, and open
  a PR with `gh pr create`. Keep it to one logical change per PR, e.g. a milestone or a fix.
- PR title = short summary of the change (same style as the commit subject).
- **After opening a PR, rename the Claude chat/session to `#<PR number> <PR title>`**,
  e.g. `#1 Add pull request workflow to CLAUDE.md`. If a later PR is opened in the same
  chat, rename it again to the newest PR.
- Merge only when the user says to. Then switch back to `main` and pull.
- Commits use the repo-local git identity (GitHub username + noreply email); don't change
  it or use the global identity.

## Build and test

Unity must be closed (one Editor per project). Logs go wherever `-logFile` points.

```powershell
$unity = "C:\Program Files\Unity\Hub\Editor\6000.0.59f2\Editor\Unity.exe"
& $unity -batchmode -projectPath . -executeMethod PromiseRingsSetup.Import.UpdateGameFiles -quit -logFile import.log   # after a game update
& $unity -batchmode -projectPath . -executeMethod PromiseRingsSetup.Setup.CreateModAndItem -quit -logFile create.log   # prefabs, DataBlocks, text
& $unity -batchmode -projectPath . -executeMethod PromiseRingsSetup.Setup.BuildAndInstall -quit -logFile build.log     # into the game's Mods folder
```

- Item definitions (names, rarity, light colour, tooltip) live in
  `Assets/PromiseRingsSetup/Editor/Build/PromiseRingsSetupBuild.cs`. Change them there and
  re-run `CreateModAndItem` rather than hand-editing prefabs or DataBlock YAML.
- Icons come from `python tools/make_ring_perspective.py --install` (silver J2 band, 5 shapes x
  12 gemstone colours). It also writes Unity `.meta` files for new sprites.
- `BuildAndInstall` must run in a Unity session that compiles the mod's scripts: the RPC code
  Unity generates lives in `Temp/` only until Unity quits, and without it messages and teleports
  silently stop working. So don't run it right after another headless run with no script
  change in between; it now fails with "No generated RPC code" instead of shipping a broken mod.
  After data changes use `PromiseRingsSetup.Setup.CreateAndBuild`, which runs both steps in one session.
- `CreateAndBuild` runs the editor tests (`Assets/PromiseRingsSetup/Editor/Tests`) between the two
  steps and stops before installing if one fails (`TEST FAILED` in the log); `Setup.RunTests` runs
  only them. When adding a colour, shape or item, update the tests' expectations if needed.
  In-game checks: [docs/TESTING.md](docs/TESTING.md).
- Success = `Successfully built mod at ...` and no `error CS` in the log. Harmony/MonoMod
  "Failed to resolve" lines come from the SDK and are noise.
- Core Keeper only loads mods at startup. After installing, the game must be restarted.
  Testing in-game is done by the user. In the game console:
  `spawnByName PromiseRingHeartRoseQuartz 1`. Mod log lines are tagged `[PromiseRings]` in
  `%USERPROFILE%\AppData\LocalLow\Pugstorm\Core Keeper\Player.log`.

## Test mode is off: the mod is on the Steam Workshop

`PromiseRingTeleport.TestMode` (`Assets/PromiseRings/Scripts/PromiseRingTeleport.cs`) lets the
user test alone: a dropped ring counts as a teleport partner, the cooldown is 10 seconds
instead of 5 minutes, and the rings are free to craft (`TestModeFreeCrafting.cs`).

- It is **off (`false`) on `main` and in every commit**, because a Workshop upload ships
  whatever was built last. The editor test `TestModeIsOff` enforces this, so
  `CreateAndBuild` stops if it is on.
- To test a change alone, turn it on in the working copy only, build with
  `CreateModAndItem` + `BuildAndInstall`, and turn it off again before committing. Then
  rebuild with `CreateAndBuild` before any Workshop upload.
- The Workshop item is **3850143284** (https://steamcommunity.com/sharedfiles/filedetails/?id=3850143284). Updates must go to
  this ID, never a new item. Upload with the SDK's `PugModUploader/dist/win/PugModUploader.exe <config.json>`
  (what Unity's Steam Workshop tab runs; `FileId` = the ID above, Steam must be running) or in
  Unity (Mod SDK window, Steam Workshop tab, File ID field), from the mod built into the game's
  Mods folder. Uploading publishes, so only when the user says to.
- Workshop tags must include the **game version** (e.g. `1.3.1`, from the game's
  `globalgamemanagers`): the game's `ModVersion.IsCompatible` (PugMod.Loader) matches tags against
  `^(\d+)\.(\d+)\.(\d+)` and, without one, shows "A mod is not compatible with this version".
  Unity adds it from `Assets/ModSDK/GameVersionRegistry.asset` `currentVersion`, which this project's
  copy lacks, so add it by hand. Plus `Item`, `Script`, `Client`, `Server`.
- The description comes from
  `Assets/PromiseRings/description.txt` (Steam BBCode); the thumbnail is
  `tools/WorkshopPreview.png` (`python tools/make_workshop_preview.py <option>`).
- GitHub images: `python tools/make_github_art.py S1 L4` writes `tools/GitHubLogo.png` (top of the README)
  and `tools/GitHubSocial.png` (the user uploads it by hand: repo Settings > General > Social preview).

## Rules

- **Don't guess game or SDK APIs.** Verify against the SDK source (`Packages/dev.pugstorm.mod`),
  the SDK examples, CoreLib's source, or the game DLLs via `tools/dotnet/` (`typedump.cs`
  lists types/fields, `ildump.cs` shows a method's strings/fields/calls, `cmddump.cs` lists
  console commands; run with `dotnet run <file>.cs -- ...`). Ignore old BepInEx/IL2CPP/Thunderstore
  tutorials; they don't apply to the current game.
- The mod ships **C# source that the game compiles at load**. Never use editor-only
  `#if` defines (e.g. `USE_PUG_OTHER`) in `Assets/PromiseRings/Scripts`.
- Item IDs are `PromiseRing<Shape><Colour>` (objectName, termKey, file names), e.g.
  `PromiseRingHeartRoseQuartz`; players see "<Colour> <Shape> Promise Ring" ("Rose Quartz Heart
  Promise Ring"). Colours are gemstone names. They **must never
  change** once the mod is on the Workshop, because saves reference them. (Before release the
  old `FriendshipRingPink` / `FriendshipRingBlue` were renamed to `PromiseRingHeartPink` /
  `PromiseRingHeartBlue`, and later the plain colours (Pink, Blue, ...) became gemstones; the setup
  script deletes the old assets.) New files, labels and
  previews say "Promise Ring", not "Friendship Ring".
- Keep `Assets/PromiseRingsSetup` editor-only and outside the mod folder; it must never ship.

## Verified engine facts (don't re-derive)

- Item = prefab (`ObjectAuthoring`, `InventoryItemAuthoring`, `LocalizationAuthoring`) +
  `EntityAuthoringDataBlock` + `TextDataBlock` under header `Items`, named after the termKey.
- `InventoryItemAuthoring.icon` = inventory/hotbar sprite; `smallIcon` = held/dropped sprite.
  Held items are drawn without partial alpha, so drawn auras only go on `icon`.
- Name colour comes from rarity: Epic = pink/purple, Rare = blue. Legendary items can never be
  trashed (UI `InventorySlotUI.TryingToPlaceItemShouldShowError` and host `InventoryUtility.CanIncinerate`),
  so every ring is Epic. A dropped item's beam + chime is `DroppedItem.LegendaryEffects` / `IsLegendary`.
- `LightSourceAuthoring.glowsWhenHeldInHand` becomes `ActAsLightSourceWhenHeldInHandCD` with
  `range = round(intensity)`, a radius in **tiles**. It's merged with the player's other glow
  sources, weighted by range². Other accessories can override it, which is accepted.
- The TextDataBlock language addresses are copied from the SDK example; the game's
  LanguageDataBlocks aren't in the project until game assets are imported (AssetRipper 1.2.1).
- Recipes (milestone 2): ingredients = `InventoryItemAuthoring.requiredObjectsToCraft` by
  name (vanilla names are the `ObjectID` enum names, resolved via `API.Authoring.GetObjectID`).
  A workbench's list is `CraftingAuthoring.canCraftObjects` (`moddedObjectID` for mod items),
  read in `InventoryConverter.Convert(GameObject)`, which also stores the list the
  DLC/boss-unlock filter rebuilds from. So vanilla workbenches are extended by a Harmony
  prefix on that method, not by editing the entity buffer. Game assets aren't needed.
- Mod `[HarmonyPatch]` classes are applied automatically by the game's mod loader
  (`ModAPIModLoader.ApplyHarmonyPatches`); no `PatchAll` needed.
- Teleport (milestone 4): `player.QueueInputAction(new UIInputActionData { action = UIInputAction.Teleport, position = ... })`
  as in the SDK example `TeleportAfterEating.cs`. RPCs use `IRpcCommand`.
- The game's mod loader only rewrites `SystemAPI` calls inside a system's `OnUpdate`; anywhere else
  they throw `No suitable code replacement generated` at runtime. Use `EntityQuery`/`EntityManager` in helpers.
  The host doesn't validate `UIInputAction.Teleport` (`TriggerUIActionsSystem`).
- CoreLib 5.0.1 `WorkbenchDefinition` benches never get an ObjectID unless some mod binds an item to
  CoreLib's root workbench (`InitializeModdedEntities` returns early). So the Keepsake Bench pages are
  edit-time prefabs copied from CoreLib's `TemplateWorkbenchEntity.prefab` (setup script); CoreLib's
  `EntityModule` still finds them by `SupportsCoreLib`. `ModReskinCondition` is added at load, because
  its `OnValidate` empties its list in the Editor.
- CoreLib 5: the held-item module is `EquipmentSlotModule` (its docs call it EquipmentModule).
- CoreLib (milestone 3) is a Unity git package in `Packages/manifest.json`
  (`…CoreLib.git?path=/Package#5.0.1`) and a required mod dependency named `CoreLib`. The
  game's mod loader sorts mods by dependency, so our `EarlyInit` runs after CoreLib's.
  CoreLib 5.0.1 targets game 1.3.1 and only compiles against matching game DLLs.
- Item cooldown: `EquipmentSlot.StartCooldownForItem(in aspect, shared, lookup, seconds)`.
  Timers are per player and per `SyncedSharedCooldownType`; CoreLib object types fall into
  `NonUsableSlot`. CoreLib's `ModEquipmentSystem` skips our logic while on cooldown.
- Effects (milestone 5): `API.Effects.PlayPuff` / `API.Audio.PlaySfx` take a **render** position
  (`world - Manager.camera.RenderOrigo`, like `transform.position` or `RenderPosition`), not the
  ECS/world one (`LocalTransform.Position`, `WorldPosition`). Sounds off screen are skipped.
  They play only locally, so the host broadcasts an RPC (`SendRpcCommandRequest` with
  `TargetConnection = Entity.Null`).
- The game's mod loader runs a code security check: **no `System.Reflection`** (incl. `AccessTools.Field`,
  `GetType().Name`), or the mod fails to load (`has failed code security verification` in Player.log).
  Use a Harmony patch on a public method instead (e.g. buff icon via `ConditionsTable.GetConditionInfo` postfix).
- A mod slot type gets no held sprite from the game; `IModEquipmentSlot.UpdateSlotVisuals`
  draws it (`carryablePlaceItemSprite` = `smallIcon`, as `ActivatePlaceItemSprite` does).
- Per-item data (milestone 7): `InventoryAuxDataSystem` (`World.GetExistingSystemManaged`, `.SystemData`)
  with `InventoryAuxDataSystemExtensions.TryGetExtraInventoryData` / `SetOrAllocateComponentData(aux, em, ref index, data)`
  on `ContainedObjectsBuffer.auxDataIndex` (0 = none; allocating creates entities, so re-fetch buffers).
  Saved with the world and the character's inventory. A ring uses `MealsEatenCD` (bond) and `NameCD`
  (`FixedString64Bytes`, shown instead of the item name by `PlayerController.GetObjectName`).
- `PlayerGhost.playerGuid` is the character's GUID (`SaveManager.GetCharacterGuid` in `StartGameRPC`).
  `PlayerGhost.onlineName` is empty in a solo world; the character name is
  `PlayerCustomizationCD.customization.name`. Held slot: `EquippedObjectCD.equippedSlotIndex`.
- Floating text: `Manager.text.SpawnCoolText(..., TextManager.FontFace.boldSmall, ...)` at
  `player.center`. `SpawnAchievementText` ignores the colour and is large.
  Tooltip description lines: Harmony postfix on `InventorySlotUI.GetHoverDescription`
  (one colour per line). The inventory trash slot deletes items.

## Working with the user

- They're new to Core Keeper modding: explain what each step does and why, in plain words.
- Work in the milestones listed in the README, and stop after each so they can test in game.
- Before changing art, show visual mock-ups (preview sheets in `tools/`) and let them pick.
- Prefer doing Unity Editor work headlessly through the setup scripts instead of writing
  click-by-click guides.
- Commit messages and PR descriptions: short and descriptive, about the change itself.
  Don't describe how much of the work was AI-assisted.
