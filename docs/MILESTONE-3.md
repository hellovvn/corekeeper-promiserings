# Milestone 3: hold the ring and right-click to use it

Goal: a held Promise Ring reacts to right-click and then rests for 5 minutes (per
player). Nothing else happens yet. Milestone 4 adds the teleport at the same spot in the
code.

## How it works

Every tool in Core Keeper has an **equipment slot**: a small piece of game code that
decides what using the held item does (swing a sword, eat food, place a block). The
game picks the slot from the item's **object type**. Until now the rings used the type
`NonUsable`, which ignores clicks.

**CoreLib** (a shared modding library, version 5.0.1) lets a mod add its own object
type and slot:

| Piece | Where | What it does |
|---|---|---|
| `ModObjectTypeAuthoring` (`objectTypeId = PromiseRings:PromiseRing`) | both ring prefabs, added by `CreateModAndItem` | CoreLib swaps the ring's object type for our own when the game loads it |
| `PromiseRingSlot` | `Scripts/PromiseRingSlot.cs` | client side: draws the held ring (its `smallIcon` in hand, like before) |
| `PromiseRingLogic` | same file | runs every tick on the host and on the holder's client; on right-click it starts the cooldown and returns `true` to use up the click |
| Registration | `PromiseRingsMod.EarlyInit` | `CoreLibMod.LoadSubmodule(EquipmentSlotModule)` + `EquipmentSlotModule.RegisterEquipmentSlot<PromiseRingSlot>(...)` |
| Dependency | `PromiseRings.asset` (set by `CreateModAndItem`) | the game loads CoreLib before us, and won't load us without it |

## The cooldown

The ring uses the game's own item cooldown, `EquipmentSlot.StartCooldownForItem(in aspect, …, 300 seconds)`.
It's the same cooldown system the game's own usable items use. What you get from it:

- It's stored **per player** in a synced buffer (`SyncedPlayerSharedCooldownTimersCD`),
  so each player has their own 5 minutes.
- The hotbar draws the usual **cooldown sweep** over the ring, and clicks do nothing
  until it's over. CoreLib skips our logic while the item is on cooldown.
- The buffer has one timer per *cooldown channel*. A CoreLib object type falls into
  the `NonUsableSlot` channel. Vanilla non-usable items can't be used anyway, so the
  ring's cooldown blocks nothing else, except tools from other CoreLib mods that
  have no cooldown channel of their own.

## Testing (in game)

1. Install **CoreLib** from the in-game **Mods** menu (mod.io); it must be version
   **5.0.1** or newer. Restart the game.
2. `spawnByName FriendshipRingPink 1`, put it on the hotbar, select it.
3. Right-click: the slot shows the cooldown sweep. `Player.log` shows
   `[PromiseRings] Ring used by player entity … (host)` (and a `(client)` line).
4. Right-click again: nothing happens until the 5 minutes are over.
5. The held ring still looks and glows as before.

## Gotcha found on the way

CoreLib 5.0.1 is built for game **1.3.1** and won't compile against older game DLLs. After
a game update, `Import.UpdateGameFiles` has to run first. But Unity can't run any setup
method while CoreLib fails to compile. If that happens, remove the `ck.modding.corelib`
line from `Packages/manifest.json`, run the import, then put the line back.
