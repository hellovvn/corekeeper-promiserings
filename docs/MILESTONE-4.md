# Milestone 4: the ring teleports you to your partner

Goal: right-click a held Promise Ring and you're carried to the nearest other player who
has a ring anywhere in their inventory. Then the 5-minute rest from milestone 3 starts.

## How it works

The **host** (the game that runs the world) decides everything, so nobody can teleport
without the host agreeing:

| Step | Where | What happens |
|---|---|---|
| 1 | `PromiseRingServerSystem` (host, every tick) | lists every player who has a ring in their inventory, and where they stand |
| 2 | `PromiseRingLogic.Update` (host) | on right-click, picks the **nearest** other ring carrier, starts the cooldown, queues a teleport |
| 3 | `PromiseRingServerSystem` | sends that player's game a `PromiseRingTeleportRpc` (a network message) with the destination |
| 4 | `PromiseRingClientSystem` (the player's game) | asks the game to teleport there: `UIInputAction.Teleport`, the same request the map sends when you click a waypoint |

The game's own teleport then runs (the host moves the player and syncs it to everyone).

## When nothing happens

The cooldown only starts if a teleport actually happens. Otherwise the ring stays ready
and `Player.log` says why:

- `Nobody else is carrying a Promise Ring`: no other player has a ring.
- `Already next to <name>`: the nearest partner is less than 2 tiles away.

## Testing (in game, needs two players)

1. Both players: `spawnByName FriendshipRingPink 1` / `spawnByName FriendshipRingBlue 1`.
2. Walk apart. One player holds their ring and right-clicks: they land next to the other.
   The hotbar shows the cooldown sweep.
3. Try it from the other side (separate cooldown), and from the host and a joined player.
4. Alone, or with the partner's ring out of their inventory: nothing happens, no cooldown,
   and the log line above.
5. `Player.log` lines: `[PromiseRings] Host: sending player … to …` on the host and
   `[PromiseRings] Teleporting to …` on the player who used the ring.
