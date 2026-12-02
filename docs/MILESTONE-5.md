# Milestone 5: hearts and a sound on departure and arrival

Goal: when a ring carries you to your partner, hearts burst where you leave and where you
land, each with a sound, and everyone nearby sees and hears it.

## How it works

Particles and sounds only play on the computer that asks for them, so the **host** tells
every player's game when to play them (`Scripts/PromiseRingEffects.cs`):

| When | Where | Effect (default) |
|---|---|---|
| The host sends the teleport | the spot the player leaves | pink `Hearts` particles x20 + `sparkle` sound |
| The player shows up within 3 tiles of the destination (waits up to 10 s) | where they landed | pink `Hearts` particles x20 + `sparkle` sound |

Details that took some finding:

- **Render position.** `PlayPuff`/`PlaySfx` take the position relative to the camera's moving
  render origin (`world - Manager.camera.RenderOrigo`), not the world position.
- **Pink.** The game's `Hearts` puff is white with a colour gradient and a lit shader, so it
  looks grey in the dark. We recolour just the particles we emit to the ring's pink.
- **Arrival timing.** The game's teleport fades the screen out and back in (`Manager.load`),
  and the camera jumps while it's black. Each player's game holds the arrival hearts until
  the spot is on screen, the camera has settled and the fade is done (at most 4 s).
- **Sound.** That fade also turns down effect sounds, so a sound within 3 tiles of you plays
  as a UI sound (`AudioManager.SfxUI`); farther ones stay positional.

The host broadcasts a `PromiseRingEffectRpc` to every connected game, and
`PromiseRingEffectsClientSystem` plays it there with the mod API's `API.Effects.PlayPuff`
and `API.Audio.PlaySfx`. They are the game's own particles (`PuffID`) and sounds (`SfxID`),
so no new art or audio files are needed.

## Trying other effects

Two console commands play effects on your own screen, at your position:

- `promiseRingFxCurrent`: the current departure effect, then the arrival 1.5 s later.
- `promiseRingFx <PuffID> <SfxID> [particles] [pitch]`: any combination, e.g.
  `promiseRingFx Hearts kiss`, `promiseRingFx HeartsLingering charm 40`,
  `promiseRingFx Hearts skillPointChime1 25 1.2`.

Candidates found in the game: particles `Hearts`, `HeartsLingering`; sounds `kiss`,
`charm`, `heal`, `magicMirror1`, `sparkle`, `Bell`, `catBell1`, `skillPointChime1`,
`skillPointBellShort`, `maxHealthUp1`, `teleportationRod`. To change the defaults, edit
`PromiseRingEffects.Departure` / `Arrival` and rebuild.

## Testing (in game)

1. Restart the game (mods load at startup).
2. Console: `promiseRingFxCurrent`. You see hearts and hear both sounds.
3. Teleport as in milestone 4 (with a second player, or `TestMode` and a dropped ring):
   hearts and a sound where you leave, and again where you land.
4. With a second player: the partner sees and hears your arrival next to them.
