# Milestone 7: bonded pairs

Goal: when several couples play in one world, each ring belongs to one player and leads only
to that player's partner. Right now any ring pairs with any other.

## How it plays

- A freshly crafted ring is **unbonded**.
- **Bonding:** both players hold an unbonded ring, stand within **5 tiles** of each other and
  use (right-click) them **at the same time** (within 1.5 s; holding right-click counts).
  Hearts and a chime play on both, and each ring shows whose it is: the title becomes
  "Alex's Pink Promise Ring" and the description says "Alex's ring, bonded to Sam", so a
  dropped ring can be handed back to the right person. An unbonded ring says "Not bonded yet".
  - Only one of you using it: "Use your rings together to bond them".
  - Both using them but too far apart: "Partner not within 5 tiles for bonding".
- **A bonded ring only answers to its owner.** Using someone else's ring says
  "This ring is bonded to someone else". You can't swap rings.
- **Teleport** goes only to your own partner, and only if they carry their matching ring
  ("Your partner isn't carrying their ring" otherwise).
- **Sweethearts** only applies between bonded partners.

Messages float up from the player in pink, like the game's achievement popups.

## How it works

All of it is in `Scripts/PromiseRingBond.cs`, run by the host's `PromiseRingServerSystem`.

- **Where the bond is stored.** The game can attach extra data to a single item and saves it
  with the world (`InventoryAuxDataSystem`, the same system that stores a pet's name). The
  item keeps it when moved between inventories, chests and the ground. A bonded ring gets:
  - `MealsEatenCD.Value` (a plain int): owner key in the high 16 bits, partner key in the
    low 16 bits. 0 or missing = unbonded.
  - `NameCD.Value`: both names, "Alex & Sam" (owner first). The game shows an item's
    `NameCD` in place of its normal name (`PlayerController.GetObjectName`), as it does for
    pets. `Scripts/PromiseRingNames.cs` (Harmony postfixes on `GetObjectName` and
    `InventorySlotUI.GetHoverDescription`) turns that into the title and description line.
- **Player keys.** A 16-bit number from the character's saved GUID (`PlayerGhost.playerGuid`,
  which the client fills from `SaveManager.GetCharacterGuid()` in its `StartGameRPC`), so it
  belongs to the character: it stays the same between sessions, worlds and name changes,
  another character on the same PC is someone else, and it survives a reinstall as long as
  the character's save file is kept (e.g. by Steam Cloud).
- **Other worlds.** A character's inventory is saved with each item's extra data
  (`SaveManager.SetInventory`, `CharacterInventoryAuxData`), so a ring stays bonded in any
  world, like a pet keeps its name.
- **Names** are refreshed once a second by the host from whoever carries the ring (and the
  partner, if they're in the world), so a renamed character shows up on the ring.
- **Which ring is in hand.** `EquippedObjectCD.equippedSlotIndex` on the player.
- **Messages.** `Manager.text.SpawnAchievementText` on the player's own game, sent by the host
  with the existing `PromiseRingTeleportRpc`.

## Test mode

A ring lying on the ground stands in for a partner:

1. Drop one unbonded ring, hold the other next to it (within 5 tiles) and use it: both rings
   bond. Yours says "bonded to Test", the dropped one "Test's … Promise Ring".
2. Walk away and use your ring: you teleport to the dropped one. Sweethearts works near it.
3. Pick up the dropped ring and use it: "This ring is bonded to someone else".

## Tested

Solo in game with test mode: bonding (hearts and "Bonded to Test!"), the floating messages,
teleport to the bonded ring, the names in the tooltip, names kept after save and reload,
another character on the same PC is refused, and the trash slot deletes a ring.

## Still to check

- With two players: bonding, the too-far message, teleport and Sweethearts only with your
  partner, a swapped ring refuses, and the names show on the other player's game.
- Reinstall (or a new PC with the same character from Steam Cloud): the ring should still
  work for its owner.
- Taking the character to another world (with the mod): the ring stays bonded.
- In two early sessions the player's side handled none of the host's messages (no text,
  hearts or teleport) while the host sent them. Not reproduced since. The client systems
  log "created in ClientWorld0" at startup; if it happens again, check for those lines.

## Not doing

- Limiting each couple to one bonded pair: the host only sees rings people carry, so a ring
  left in a chest would slip past the check. Without the mod having its own save data it
  can't be airtight, and a spare pair does no harm (each ring only works for its owner).
