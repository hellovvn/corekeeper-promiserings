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
    ///      ring anywhere in their inventory, and where they stand.
    ///   2. A player right-clicks a held ring. <see cref="PromiseRingLogic"/> (on the host) picks
    ///      the nearest other ring carrier, starts the 5-minute cooldown and queues a request.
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
        public const float AlreadyTogetherTiles = 2f;

        // How often (seconds) a player is told "no partner" while holding right-click.
        const double NoPartnerMessageInterval = 2.0;

        public struct Carrier
        {
            public Entity player;
            public float2 position; // world x, z (tiles)
            public FixedString32Bytes name;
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

        internal static void Reset()
        {
            carriers = Array.Empty<Carrier>();
            while (Requests.TryDequeue(out _)) { }
            lock (lastNoPartnerMessage) lastNoPartnerMessage.Clear();
        }

        /// <summary>Nearest ring carrier other than <paramref name="self"/>. Host only.</summary>
        public static bool TryFindPartner(Entity self, float2 from, out Carrier partner)
        {
            partner = default;
            float best = float.MaxValue;
            foreach (var c in carriers)
            {
                if (c.player == self) continue;
                float d = math.distancesq(c.position, from);
                if (d < best) { best = d; partner = c; }
            }
            return best < float.MaxValue;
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
        internal static void QueueNotice(Entity player, PromiseRingTeleportRpc.Result result, FixedString32Bytes partnerName = default)
        {
            var now = DateTime.UtcNow;
            lock (lastNoPartnerMessage)
            {
                if (lastNoPartnerMessage.TryGetValue(player, out var last) &&
                    (now - last).TotalSeconds < NoPartnerMessageInterval) return;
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
        public enum Result : byte { Teleport, NoPartner, AlreadyTogether }

        public Result result;
        public float2 position;
        public FixedString32Bytes partnerName;
    }

    /// <summary>Host side: tracks ring carriers and sends queued teleports to the right player.</summary>
    [WorldSystemFilter(WorldSystemFilterFlags.ServerSimulation)]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    public partial class PromiseRingServerSystem : SystemBase
    {
        readonly List<ObjectID> ringIds = new List<ObjectID>();
        readonly PromiseRingEffectsHost effects = new PromiseRingEffectsHost();
        readonly Sweethearts.Host sweethearts = new Sweethearts.Host();

        // Plain EntityQuery, not SystemAPI.Query: the game's mod loader only rewrites SystemAPI
        // calls inside OnUpdate itself, and they throw anywhere else.
        EntityQuery playerQuery;
        EntityQuery worldObjectQuery;
        EntityQuery healthChangeQuery; // the game's single list of pending damage/heals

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
            PromiseRingTeleport.Reset();
        }

        protected override void OnDestroy()
        {
            PromiseRingTeleport.Reset();
            effects.Clear();
            sweethearts.Clear();
        }

        protected override void OnUpdate()
        {
            // Mod item IDs are assigned at load, so look them up once they exist.
            if (ringIds.Count < PromiseRingsMod.RingObjectNames.Length)
            {
                ringIds.Clear();
                foreach (var name in PromiseRingsMod.RingObjectNames)
                {
                    var id = PugMod.API.Authoring.GetObjectID(name);
                    if (id != ObjectID.None) ringIds.Add(id);
                }
            }

            // 1. Who is carrying a ring, and where.
            var list = new List<PromiseRingTeleport.Carrier>();
            playerQuery.CompleteDependency();
            var players = playerQuery.ToEntityArray(Allocator.Temp);
            foreach (var entity in players)
            {
                if (!HasRing(EntityManager.GetBuffer<ContainedObjectsBuffer>(entity, true))) continue;
                var p = EntityManager.GetComponentData<LocalTransform>(entity).Position;
                list.Add(new PromiseRingTeleport.Carrier
                {
                    player = entity,
                    position = new float2(p.x, p.z),
                    name = EntityManager.GetComponentData<PlayerGhost>(entity).onlineName,
                });
            }
            players.Dispose();
            if (PromiseRingTeleport.TestMode) AddDroppedRings(list);
            PromiseRingTeleport.SetCarriers(list.ToArray());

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
            sweethearts.Update(EntityManager, list, HealthChangeList(), World.Time.ElapsedTime);
        }

        // Test mode: rings lying in the world. A dropped item is an object of type
        // ObjectID.DroppedItem that holds the actual item in its ContainedObjectsBuffer (that's
        // what the game's DroppedItem visual reads). Scanning every object is slow-ish, so only
        // do it twice a second and reuse the result in between.
        readonly List<PromiseRingTeleport.Carrier> droppedRings = new List<PromiseRingTeleport.Carrier>();
        double nextDroppedScan;

        void AddDroppedRings(List<PromiseRingTeleport.Carrier> list)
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
                    if (!HasRing(EntityManager.GetBuffer<ContainedObjectsBuffer>(entities[i], true))) continue;
                    var p = EntityManager.GetComponentData<LocalTransform>(entities[i]).Position;
                    droppedRings.Add(new PromiseRingTeleport.Carrier
                    {
                        player = Entity.Null,
                        position = new float2(p.x, p.z),
                        name = "a dropped ring (test)",
                    });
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

        bool HasRing(DynamicBuffer<ContainedObjectsBuffer> inventory)
        {
            for (int i = 0; i < inventory.Length; i++)
            {
                var id = inventory[i].objectID;
                if (id != ObjectID.None && ringIds.Contains(id)) return true;
            }
            return false;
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
        }

        protected override void OnUpdate()
        {
            var messages = rpcQuery.ToComponentDataArray<PromiseRingTeleportRpc>(Allocator.Temp);
            EntityManager.DestroyEntity(rpcQuery);

            foreach (var msg in messages)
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
                        Debug.Log("[PromiseRings] Nobody else is carrying a Promise Ring");
                        break;
                    case PromiseRingTeleportRpc.Result.AlreadyTogether:
                        Debug.Log($"[PromiseRings] Already next to {msg.partnerName}");
                        break;
                }
            }
            messages.Dispose();
        }
    }
}
