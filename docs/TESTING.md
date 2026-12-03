# Testing Promise Rings

Two kinds of testing:

1. **Automated editor tests** check everything that can be checked without the game running.
   They run inside every `PromiseRingsSetup.Setup.CreateAndBuild`, which stops before
   installing if one fails (look for `TEST FAILED` in the build log). To run only the tests:

   ```powershell
   $unity = "C:\Program Files\Unity\Hub\Editor\6000.0.59f2\Editor\Unity.exe"
   & $unity -batchmode -projectPath . -executeMethod PromiseRingsSetup.Setup.RunTests -quit -logFile tests.log
   ```

   They live in `Assets/PromiseRingsSetup/Editor/Tests` (editor-only, never shipped) and check:
   - the colours and shapes are the same, in the same order, in the mod code, the setup
     script, the art script and the drop-beam tints;
   - every ring has its prefab, game registration, both icons, recipe, held glow, Epic rarity,
     usable object type, name and tooltip, and no old rings are left over;
   - the Keepsake Bench has one page per shape with that shape's rings (at most 18), its
     window titles, and the recipe and page links on page 1 only;
   - the mod scripts pass the game's load-time code check (no `System.Reflection`,
     `AccessTools`, `GetType()` or `#if`);
   - test mode is off (it must never ship on);
   - item IDs and names follow the naming rules, and nothing says "Friendship Ring";
   - the bond names stored on a ring ("Alex & Sam") and the bond keys read back correctly.

2. **In-game checks** for everything that needs a running world: the list below. Restart
   Core Keeper after installing (mods load at startup). The console opens with the console
   key; mod log lines are tagged `[PromiseRings]` in
   `%USERPROFILE%\AppData\LocalLow\Pugstorm\Core Keeper\Player.log`.

## In-game checklist

Test mode makes this possible alone: a dropped ring counts as your partner, the cooldown is
10 seconds, and the rings and bench are free to craft. It's off in released versions: set
`PromiseRingTeleport.TestMode = true` for a local test build only, and back to `false`
before committing (see CLAUDE.md).

### Loading
- [ ] Player.log shows `EarlyInit v<version>`, `Registered ring equipment slot` and
      `Keepsake Bench skin set on 5 page(s)`, and no `failed code security verification`.

### Keepsake Bench
- [ ] The Basic Workbench lists the Keepsake Bench; it costs 8 Wood, 3 Copper Bar and 5 Fiber
      (free in test mode).
- [ ] `spawnByName PromiseRingsKeepsakeBench 1` also gives one.
- [ ] Placed, it shows the Keepsake Bench sprites (not CoreLib's plain workbench) in all four
      rotations; picking it up gives it back.
- [ ] Opening it shows "Heart Rings" with all 12 colours; the arrows go through Star, Moon,
      Bow and Music Note Rings, each with 12 rings and its own title.
- [ ] The Jewelry Workbenches don't list any ring.

### Rings
- [ ] A ring costs 5 Heart Berry and 1 Ancient Gemstone (free in test mode).
- [ ] Crafting a ring gives that ring; its name is "<Colour> <Shape> Promise Ring" in pink
      (Epic), and the tooltip ends with "Made at the Keepsake Bench." and "Not bonded yet".
- [ ] Held, each ring glows its own colour.
- [ ] Dropped, a ring shows the beam in its colour (Citrine = the game's gold, Pearl = white,
      Onyx = faint smoky violet) and plays the chime; none look washed-out white.
- [ ] Any ring can be put in the trash slot.

### Bonding (pop-ups)
- [ ] Use an unbonded ring alone: "Use your rings together to bond them".
- [ ] Drop an unbonded ring more than 5 tiles away and use yours: "Partner not within 5 tiles
      for bonding".
- [ ] Drop it within 5 tiles and use yours: "Bonded to Test!"; the name becomes
      "<you>'s <ring name>" and the tooltip says "<you>'s ring, bonded to Test".
- [ ] Pick up the partner ring and use it: "This ring is bonded to someone else".

### Teleport (bonded ring)
- [ ] Partner ring dropped within 10 tiles: "Already close to your partner", no cooldown.
- [ ] More than 10 tiles away: hearts and a sound, you land next to it, and the hotbar shows
      the cooldown.
- [ ] Partner ring not anywhere (e.g. in a chest): "Your partner isn't carrying their ring".

### Sweethearts
- [ ] Within 10 tiles of the bonded partner ring: the Sweethearts buff icon appears and you
      slowly heal; it goes away when you walk off.

### Saving
- [ ] Leave and reload the world: bonded rings keep their names and bond; the placed bench
      is still there.

### Two players (when possible)
- [ ] Both have the mod; bond two rings standing together; both see "Bonded to <name>!".
- [ ] Each can teleport to the other from far away; the other player sees the hearts too.
