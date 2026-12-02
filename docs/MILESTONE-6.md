# Milestone 6: the Kindred Spirits buff

Goal: while two ring carriers are within 10 tiles of each other, both slowly heal, and a
two-hearts icon in the buff bar shows that the buff is on.

## How it works

All of it is in `Scripts/KindredSpirits.cs`, run by the host's `PromiseRingServerSystem`,
which already knows where every ring carrier is (milestone 4).

- **Who gets it.** Once a second, every player carrying a ring who has another carrier
  within `RangeTiles` (10) gets the buff. In test mode a ring lying on the ground counts as
  a carrier, so you can test alone.
- **Healing.** `HealPercentPerSecond` (1% of max health a second, at least 1) is added to
  the game's health-change list, the same way the game's own heal-over-time conditions heal
  (`HealFromConditionsSystem`). The game caps it at max health and shows it like any heal.
- **Buff bar.** The bar shows a player's *conditions*, using the icon in the game's condition
  table. Mods can't add new condition types, so the buff uses a slot the game leaves unused
  (`ConditionID.AffixUnused3`, no effect of its own). The host gives the player that
  condition for 3 seconds and refreshes it every second, and removes it as soon as you part.
  A Harmony patch on `ConditionsTable.GetConditionInfo` gives that slot our icon
  (`Art/KindredSpirits.png`; the game's mod security check forbids reflection), and a
  TextDataBlock under header `Conditions` (term `Conditions/AffixUnused3`) gives it the text
  "Kindred Spirits: {0} health per second".

The icon (14x14, like the game's buff icons) is design 3 of `tools/KindredSpirits_options3_8x.png`, made by
`python tools/make_buff_icons.py --install`.

## Testing alone (test mode)

1. Restart the game (mods load at startup).
2. `spawnByName FriendshipRingPink 1` and `spawnByName FriendshipRingBlue 1`.
3. Drop the Blue ring on the floor and stand next to it (keep the Pink ring).
   Within a second the two-hearts icon appears in your buff bar. Hover it to read
   "Kindred Spirits: +N health per second".
4. Take some damage: your health climbs back by about 1% of max health per second.
5. Walk more than 10 tiles away: the icon disappears. Walk back: it returns.
6. `Player.log` lines: `Kindred Spirits on/off for player ...` and, once at start,
   `Game buff icons are WxH px ...` (to check our icon's size).

## Testing (in game, needs two players)

Both carry a ring and stand close: both see the icon and heal; walk apart and it goes.
