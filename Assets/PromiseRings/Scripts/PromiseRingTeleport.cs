using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.NetCode;
using Unity.Transforms;
using UnityEngine;

namespace PromiseRings
{
    /// <summary>
    /// Milestone 4: the teleport.
    ///
    /// The host decides everything (who is a valid partner, where to go, the cooldown), so a
    /// client can't teleport on its own. It goes like this:
    ///
    ///   1. <see cref="PromiseRingServerSystem"/> (host) keeps a list of every player carrying a
    ///      ring anywhere in their inventory, where they stand, and which bonds they carry.
    ///   2. A player right-clicks a held ring. <see cref="PromiseRingLogic"/> (on the host) checks
    ///      that it's their own bonded ring (milestone 7), finds the player wearing its match,
    ///      starts the 5-minute cooldown and queues a request.
    ///   3. The host system sends that player's game a <see cref="PromiseRingTeleportRpc"/> with
    ///      the destination.
    ///   4. <see cref="PromiseRingClientSystem"/> (on that player's game) asks the game to
    ///      teleport, the same way clicking a waypoint on the map does
    ///      (<c>UIInputAction.Teleport</c>, as in the SDK example TeleportAfterEating.cs).
    /// </summary>
    public static class PromiseRingTeleport
    {
        // TEST MODE, for testing alone: a Promise Ring lying on the ground also counts as a
        // partner, so dropping one ring and using the other teleports you to it. Rings are
        // also free to craft (TestModeFreeCrafting.cs).
        // Kept ON during development (see CLAUDE.md); set to false only for the Workshop release.
        public const bool TestMode = true;

        // Closer than this (in tiles) counts as "already together": no teleport, no cooldown.
        // Same as the Sweethearts range, so the ring only works once you're out of healing range.
        public const float AlreadyTogetherTiles = Sweethearts.RangeTiles;

        // How often (seconds) a player is told "no partner" while holding right-click.
        const double NoPartnerMessageInterval = 2.0;

        public struct Carrier
        {
            public Entity player;      // Entity.Null for a ring lying on the ground (test mode)
            public Entity holder;      // whose inventory holds the ring in hand (the player, or the dropped item)
            public float2 position;    // world x, z (tiles)
            public float3 position3;   // world position
            public FixedString32Bytes name;

            // Milestone 7. key = this player's key (a dropped ring: its owner's key).
            // partners = partner keys of the bonded rings this player owns and carries.
            public uint key;
            public FixedList32Bytes<uint> partners;

            // The ring in hand, if any.
            public bool holdsRing;
            public ObjectID heldObject;
            public int heldSlot;
            public int heldBond; // 0 = not bonded

            public bool HoldsUnbondedRing => holdsRing && heldBond == 0;
        }

        public struct Request
        {
            public Entity player;
            public PromiseRingTeleportRpc message;
        }

        // Written by the host system on the main thread, read by the ring logic (which CoreLib runs
        // in a job). Each update swaps in a new array, so readers always see a complete list.
        static volatile Carrier[] carriers = Array.Empty<Carrier>();
        internal static readonly ConcurrentQueue<Request> Requests = new ConcurrentQueue<Request>();
        static readonly Dictionary<Entity, DateTime> lastNoPartnerMessage = new Dictionary<Entity, DateTime>();

        internal static void SetCarriers(Carrier[] list) => carriers = list;

        // Players who left keep an entry until the world closes; drop the old ones now and then.
        const int PruneNoticesAbove = 32;

        static void PruneNotices(DateTime now)
        {
            var old = new List<Entity>();
            foreach (var kv in lastNoPartnerMessage)
                if ((now - kv.Value).TotalSeconds >= NoPartnerMessageInterval) old.Add(kv.Key);
            foreach (var e in old) lastNoPartnerMessage.Remove(e);
        }

        internal static void Reset()
        {
            carriers = Array.Empty<Carrier>();
            PromiseRingBond.Reset();
            while (Requests.TryDequeue(out _)) { }
            lock (lastNoPartnerMessage) lastNoPartnerMessage.Clear();
        }

        /// <summary>This player's entry in the carrier list (as of the host's last update).</summary>
        public static bool TryGetCarrier(Entity player, out Carrier carrier)
        {
            foreach (var c in carriers)
                if (c.player == player) { carrier = c; return true; }
            carrier = default;
            return false;
        }

        /// <summary>
        /// The one wearing the match of <paramref name="me"/>'s held, bonded ring: the carrier
        /// with the ring's partner key who carries their own ring bonded back to us. Host only.
        /// </summary>
        public static bool TryFindPartner(in Carrier me, out Carrier partner)
        {
            uint partnerKey = PromiseRingBond.Partner(me.heldBond);
            foreach (var c in carriers)
            {
                if (c.player == me.player) continue;
                if (c.key == partnerKey && Has(c.partners, me.key)) { partner = c; return true; }
            }
            partner = default;
            return false;
        }

        /// <summary>Whether two carriers wear each other's bonded rings.</summary>
        public static bool AreBonded(in Carrier a, in Carrier b) =>
            a.key != 0 && b.key != 0 && Has(a.partners, b.key) && Has(b.partners, a.key);

        // FixedList.Contains needs a writable list; this takes a copy.
        static bool Has(FixedList32Bytes<uint> list, uint value)
        {
            for (int i = 0; i < list.Length; i++)
                if (list[i] == value) return true;
            return false;
        }

        internal static void QueueTeleport(Entity player, Carrier partner) =>
            Requests.Enqueue(new Request
            {
                player = player,
                message = new PromiseRingTeleportRpc
                {
                    result = PromiseRingTeleportRpc.Result.Teleport,
                    position = partner.position,
                    partnerName = partner.name,
                },
            });

        /// <summary>Tells the player why nothing happened (rate-limited, as right-click repeats every tick).</summary>
        internal static void QueueNotice(Entity player, PromiseRingTeleportRpc.Result result, FixedString32Bytes partnerName = default, bool force = false)
        {
            var now = DateTime.UtcNow;
            lock (lastNoPartnerMessage)
            {
                if (!force && lastNoPartnerMessage.TryGetValue(player, out var last) &&
                    (now - last).TotalSeconds < NoPartnerMessageInterval) return;
                if (lastNoPartnerMessage.Count >= PruneNoticesAbove) PruneNotices(now);
                lastNoPartnerMessage[player] = now;
            }
            Requests.Enqueue(new Request
            {
                player = player,
                message = new PromiseRingTeleportRpc { result = result, partnerName = partnerName },
            });
        }
    }

    /// <summary>Host → one player's game: "teleport here" (or why not).</summary>
    public struct PromiseRingTeleportRpc : IRpcCommand
    {
        public enum Result : byte { Teleport, NoPartner, AlreadyTogether, BondWaiting, BondTooFar, Bonded, NotYourRing }

        public Result result;
        public float2 position;
        public FixedString32Bytes partnerName;
    }

    /// <summary>Host side: tracks ring carriers and sends queued teleports to the right player.</summary>
    [WorldSystemFilter(WorldSystemFilterFlags.ServerSimulation)]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    public partial class PromiseRingServerSystem : SystemBase
    {
        bool loggedBenchIds;
        readonly PromiseRingEffectsHost effects = new PromiseRingEffectsHost();
        readonly Sweethearts.Host sweethearts = new Sweethearts.Host();
        readonly PromiseRingBond.Host bonds = new PromiseRingBond.Host();
        InventoryAuxDataSystem auxSystem; // the game's per-item extra data (milestone 7)

        // Plain EntityQuery, not SystemAPI.Query: the game's mod loader only rewrites SystemAPI
        // calls inside OnUpdate itself, and they throw anywhere else.
        EntityQuery playerQuery;
        EntityQuery worldObjectQuery;
        EntityQuery healthChangeQuery; // the game's single list of pending damage/heals
        System.Func<Entity> getHealthChangeList; // made once, so it isn't allocated every frame

        // The host system that owns the shared static state (carriers, request queues). When a
        // world closes after the next one has started, its OnDestroy must not wipe the new one's.
        static PromiseRingServerSystem active;

        // Player keys we've already warned about carrying more bonded rings than we track.
        readonly HashSet<uint> warnedTooManyBonds = new HashSet<uint>();

        protected override void OnCreate()
        {
            playerQuery = GetEntityQuery(
                ComponentType.ReadOnly<PlayerGhost>(),
                ComponentType.ReadOnly<LocalTransform>(),
                ComponentType.ReadOnly<ContainedObjectsBuffer>());
            worldObjectQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[]
                {
                    ComponentType.ReadOnly<ObjectDataCD>(),
                    ComponentType.ReadOnly<LocalTransform>(),
                    ComponentType.ReadOnly<ContainedObjectsBuffer>(),
                },
                None = new[] { ComponentType.ReadOnly<PlayerGhost>() },
            });
            healthChangeQuery = GetEntityQuery(ComponentType.ReadWrite<HealthChangeBuffer>());
            getHealthChangeList = HealthChangeList;
            active = this;
            PromiseRingTeleport.Reset();
            Debug.Log($"[PromiseRings] Host system created in {World.Name}");
        }

        protected override void OnDestroy()
        {
            if (active == this)
            {
                active = null;
                PromiseRingTeleport.Reset();
            }
            effects.Clear();
            sweethearts.Clear();
            bonds.Clear();
        }

        protected override void OnUpdate()
        {
            if (!loggedBenchIds) { loggedBenchIds = true; PromiseRingsMod.LogKeepsakeBenchState(); }

            if (auxSystem == null) auxSystem = World.GetExistingSystemManaged<InventoryAuxDataSystem>();
            if (auxSystem == null) return;
            var aux = auxSystem.SystemData;

            // 1. Who is carrying a ring, where, and which bonds they carry.
            var list = new List<PromiseRingTeleport.Carrier>();
            playerQuery.CompleteDependency();
            var players = playerQuery.ToEntityArray(Allocator.Temp);
            foreach (var entity in players)
            {
                var ghost = EntityManager.GetComponentData<PlayerGhost>(entity);
                var carrier = new PromiseRingTeleport.Carrier
                {
                    player = entity,
                    holder = entity,
                    name = PlayerName(entity, ghost),
                    key = PromiseRingBond.PlayerKey(ghost.playerGuid),
                    heldSlot = -1,
                };
                var inventory = EntityManager.GetBuffer<ContainedObjectsBuffer>(entity, true);
                bool hasRing = false;
                for (int i = 0; i < inventory.Length; i++)
                {
                    if (!IsRing(inventory[i].objectID)) continue;
                    hasRing = true;
                    int bond = PromiseRingBond.Read(EntityManager, aux, inventory[i]);
                    if (bond == 0 || PromiseRingBond.Owner(bond) != carrier.key) continue;
                    if (carrier.partners.Length < carrier.partners.Capacity)
                        carrier.partners.Add(PromiseRingBond.Partner(bond));
                    else if (warnedTooManyBonds.Add(carrier.key))
                        Debug.LogWarning($"[PromiseRings] {carrier.name} carries more than {carrier.partners.Capacity} of their own bonded rings; the extra ones are ignored");
                }
                if (!hasRing) continue;

                // The ring in hand: the hotbar slot the player has selected.
                if (EntityManager.HasComponent<EquippedObjectCD>(entity))
                {
                    int slot = EntityManager.GetComponentData<EquippedObjectCD>(entity).equippedSlotIndex;
                    if (slot >= 0 && slot < inventory.Length && IsRing(inventory[slot].objectID))
                    {
                        carrier.holdsRing = true;
                        carrier.heldSlot = slot;
                        carrier.heldObject = inventory[slot].objectID;
                        carrier.heldBond = PromiseRingBond.Read(EntityManager, aux, inventory[slot]);
                    }
                }

                var p = EntityManager.GetComponentData<LocalTransform>(entity).Position;
                carrier.position = new float2(p.x, p.z);
                carrier.position3 = p;
                list.Add(carrier);
            }
            players.Dispose();
            if (PromiseRingTeleport.TestMode) AddDroppedRings(list, aux);
            PromiseRingTeleport.SetCarriers(list.ToArray());

            // 1b. Milestone 7: bond players who used unbonded rings together.
            bonds.Update(EntityManager, aux, list, effects, World.Time.ElapsedTime);
            bonds.RefreshNames(EntityManager, aux, list, IsRing, World.Time.ElapsedTime);

            // 2. Send queued teleports / notices to the player who used the ring.
            while (PromiseRingTeleport.Requests.TryDequeue(out var request))
            {
                if (!EntityManager.Exists(request.player) || !EntityManager.HasComponent<PlayerGhost>(request.player))
                    continue;
                var connection = EntityManager.GetComponentData<PlayerGhost>(request.player).connection;
                if (!EntityManager.Exists(connection)) continue;

                var rpc = EntityManager.CreateEntity();
                EntityManager.AddComponentData(rpc, request.message);
                EntityManager.AddComponentData(rpc, new SendRpcCommandRequest { TargetConnection = connection });

                if (request.message.result == PromiseRingTeleportRpc.Result.Teleport)
                {
                    Debug.Log($"[PromiseRings] Host: sending player {request.player.Index} to {request.message.partnerName} at {request.message.position}");
                    // Milestone 5: hearts where they leave, and (once they land) where they arrive.
                    var from = EntityManager.GetComponentData<LocalTransform>(request.player).Position;
                    effects.OnTeleportSent(EntityManager, request.player, from, request.message.position, World.Time.ElapsedTime);
                }
            }

            // 3. Arrival effects for players who have landed.
            effects.Update(EntityManager, World.Time.ElapsedTime);

            // 4. Milestone 6: Sweethearts for carriers close to each other.
            sweethearts.Update(EntityManager, list, getHealthChangeList, World.Time.ElapsedTime);
        }

        // Test mode: rings lying in the world. A dropped item is an object of type
        // ObjectID.DroppedItem that holds the actual item in its ContainedObjectsBuffer (that's
        // what the game's DroppedItem visual reads). Scanning every object is slow-ish, so only
        // do it twice a second and reuse the result in between.
        // Milestone 7: a dropped ring stands in for a partner. An unbonded one can be bonded with
        // (as if its owner used it at the same time); a bonded one acts as the player it belongs to.
        readonly List<PromiseRingTeleport.Carrier> droppedRings = new List<PromiseRingTeleport.Carrier>();
        double nextDroppedScan;

        void AddDroppedRings(List<PromiseRingTeleport.Carrier> list, InventoryAuxDataSystemDataCD aux)
        {
            var now = World.Time.ElapsedTime;
            if (now >= nextDroppedScan)
            {
                nextDroppedScan = now + 0.5;
                droppedRings.Clear();
                worldObjectQuery.CompleteDependency();
                var entities = worldObjectQuery.ToEntityArray(Allocator.Temp);
                var objects = worldObjectQuery.ToComponentDataArray<ObjectDataCD>(Allocator.Temp);
                for (int i = 0; i < objects.Length; i++)
                {
                    if (objects[i].objectID != ObjectID.DroppedItem) continue;
                    var contents = EntityManager.GetBuffer<ContainedObjectsBuffer>(entities[i], true);
                    for (int slot = 0; slot < contents.Length; slot++)
                    {
                        if (!IsRing(contents[slot].objectID)) continue;
                        int bond = PromiseRingBond.Read(EntityManager, aux, contents[slot]);
                        var p = EntityManager.GetComponentData<LocalTransform>(entities[i]).Position;
                        var ring = new PromiseRingTeleport.Carrier
                        {
                            player = Entity.Null,
                            holder = entities[i],
                            position = new float2(p.x, p.z),
                            position3 = p,
                            name = "a dropped ring (test)",
                            key = PromiseRingBond.Owner(bond),
                            holdsRing = true,
                            heldObject = contents[slot].objectID,
                            heldSlot = slot,
                            heldBond = bond,
                        };
                        if (bond != 0) ring.partners.Add(PromiseRingBond.Partner(bond));
                        droppedRings.Add(ring);
                        break;
                    }
                }
                entities.Dispose();
                objects.Dispose();
            }
            list.AddRange(droppedRings);
        }

        Entity HealthChangeList()
        {
            healthChangeQuery.CompleteDependency();
            var entities = healthChangeQuery.ToEntityArray(Allocator.Temp);
            var e = entities.Length > 0 ? entities[0] : Entity.Null;
            entities.Dispose();
            return e;
        }

        static bool IsRing(ObjectID id) => PromiseRingsMod.RingIndex(id) >= 0;

        // The character's name (PlayerCustomizationCD). PlayerGhost.onlineName is empty in a
        // solo world, so it's only the fallback.
        FixedString32Bytes PlayerName(Entity player, in PlayerGhost ghost)
        {
            if (EntityManager.HasComponent<PlayerCustomizationCD>(player))
            {
                var name = EntityManager.GetComponentData<PlayerCustomizationCD>(player).customization.name;
                if (name.Length > 0) return name;
            }
            if (ghost.onlineName.Length > 0) return ghost.onlineName;
            return "Player";
        }
    }

    /// <summary>Player side: receives the host's answer and starts the teleport.</summary>
    [WorldSystemFilter(WorldSystemFilterFlags.ClientSimulation)]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    public partial class PromiseRingClientSystem : SystemBase
    {
        EntityQuery rpcQuery;

        protected override void OnCreate()
        {
            rpcQuery = GetEntityQuery(ComponentType.ReadOnly<PromiseRingTeleportRpc>(), ComponentType.ReadOnly<ReceiveRpcCommandRequest>());
            RequireForUpdate(rpcQuery);
            Debug.Log($"[PromiseRings] Client system created in {World.Name}");
        }

        protected override void OnUpdate()
        {
            var messages = rpcQuery.ToComponentDataArray<PromiseRingTeleportRpc>(Allocator.Temp);
            EntityManager.DestroyEntity(rpcQuery);

            foreach (var msg in messages)
            {
                try { Handle(msg); }
                catch (Exception e) { Debug.LogError($"[PromiseRings] Client failed to handle {msg.result}: {e}"); }
            }
            messages.Dispose();
        }

        static void Handle(PromiseRingTeleportRpc msg)
        {
            {
                switch (msg.result)
                {
                    case PromiseRingTeleportRpc.Result.Teleport:
                        var player = Manager.main != null ? Manager.main.player : null;
                        if (player == null)
                        {
                            Debug.LogWarning("[PromiseRings] Teleport received but there is no local player");
                            break;
                        }
                        Debug.Log($"[PromiseRings] Teleporting to {msg.partnerName} at {msg.position}");
                        // Same call the map uses for waypoints; the host then moves us there.
                        player.QueueInputAction(new UIInputActionData
                        {
                            action = UIInputAction.Teleport,
                            position = msg.position,
                        });
                        break;
                    case PromiseRingTeleportRpc.Result.NoPartner:
                        Say("Your partner isn't carrying their ring");
                        break;
                    case PromiseRingTeleportRpc.Result.AlreadyTogether:
                        Say("Already close to your partner");
                        break;
                    case PromiseRingTeleportRpc.Result.BondWaiting:
                        Say("Use your rings together to bond them");
                        break;
                    case PromiseRingTeleportRpc.Result.BondTooFar:
                        Say($"Partner not within {PromiseRingBond.RangeTiles:0} tiles for bonding");
                        break;
                    case PromiseRingTeleportRpc.Result.Bonded:
                        Say($"Bonded to {msg.partnerName}!");
                        break;
                    case PromiseRingTeleportRpc.Result.NotYourRing:
                        Say("This ring is bonded to someone else");
                        break;
                }
            }
        }

        // Milestone 7: a short pink text that floats up a little from the player and fades.
        // Same call as the game's achievement popups (TextManager.SpawnAchievementText), but with
        // the small bold font and a slow, short rise so it stays near the middle of the screen.
        static void Say(string text)
        {
            Debug.Log($"[PromiseRings] {text}");
            var player = Manager.main != null ? Manager.main.player : null;
            if (player == null || Manager.text == null)
            {
                Debug.LogWarning("[PromiseRings] No local player or text manager to show the message");
                return;
            }
            try
            {
                Manager.text.SpawnCoolText(text, player.center, PromiseRingEffects.RingPink, TextManager.FontFace.boldSmall,
                    gravity: -3f, initialVelocity: 3f, lifetime: 2.5f, fadeInTime: 0.12f, fadeOutTime: 0.8f,
                    bounceIntensity: 1.5f, blinkFrequency: 25f, blinkSmoothness: 0.3f, minBlinkTransparency: 0.2f,
                    minVelocity: 0.2f, maxVelocity: 100f);
            }
            catch (Exception e)
            {
                Debug.LogError($"[PromiseRings] Small text failed, using the achievement text: {e}");
                Manager.text.SpawnAchievementText(text, player.center, PromiseRingEffects.RingPink);
            }
        }
    }
}
