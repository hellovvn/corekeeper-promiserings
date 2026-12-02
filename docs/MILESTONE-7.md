# Milestone 7: bonded pairs (to do)

Goal: when several couples play in one world, each ring only teleports to, and only gives
Sweethearts with, its own partner's ring. Right now any ring pairs with any other.

## Idea

Every item in an inventory carries a few numbers of its own (`ObjectDataCD`: `amount`,
`variation`, `variationUpdateCount`). `variation` is a plain `int` that is saved with the
item, so it can hold a **bond number**:

- `0` = not bonded yet (a freshly crafted ring).
- Two rings with the same non-zero number belong together.
- The teleport (`PromiseRingServerSystem`) and Sweethearts only look for carriers of a ring
  with *your* bond number. In test mode a dropped ring with your number still counts.

## How rings get bonded (to decide)

- **Bond in person (suggested):** two players with unbonded rings stand next to each other
  and both use them. Both rings get a new random bond number; a burst of hearts shows it.
- **Bond on first teleport:** an unbonded ring pairs with the nearest other unbonded ring.
  Simpler, but can pair the wrong people when two new couples play at once.
- **Fixed colour sets:** more ring colours, each only pairing with its match. No bonding
  step, but limited to the colours drawn and needs new art.

## To check before building

- The game doesn't use `variation` for these rings for anything else (e.g. sprite choice).
- The bond number survives saving and reloading the world, and moving the ring between
  inventories and chests.
- Whether the tooltip can show "Bonded" (optional).
