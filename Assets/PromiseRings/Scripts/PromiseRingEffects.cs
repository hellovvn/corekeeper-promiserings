using System.Collections.Generic;
using PugMod;
using QFSW.QC;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.NetCode;
using UnityEngine;
using UnityEngine.Scripting;

namespace PromiseRings
{
    /// <summary>
    /// Milestone 5: hearts and a sound when a player leaves with the ring and when they arrive.
    ///
    /// Particles and sounds only play on the computer that calls them, so the host tells
    /// everyone: it broadcasts a <see cref="PromiseRingEffectRpc"/> to every player's game,
    /// and <see cref="PromiseRingEffectsClientSystem"/> plays it there. That way both partners
    /// (and anyone else nearby) see the hearts.
    ///
    ///   - Departure: sent when the host sends the teleport, at the spot the player leaves.
    ///   - Arrival: the host watches the player until they show up near the destination
    ///     (the game's teleport takes a moment), then sends it at their new spot.
    ///
    /// The effects reuse the game's own particles (<see cref="PuffID"/>) and sounds
    /// (<see cref="SfxID"/>). To audition others in game, use the console command
    /// <c>promiseRingFx &lt;PuffID&gt; &lt;SfxID&gt;</c> (see <see cref="PromiseRingFxCommands"/>).
    /// </summary>
    public static class PromiseRingEffects
    {
        public struct Effect
        {
            public PuffID puff;
            public int particles;
            public SfxID sound;
            public float volume;
            public float pitch;
        }

        public static readonly Effect Departure = new Effect
        {
            puff = PuffID.Hearts, particles = 20, sound = SfxID.magicMirror1, volume = 1f, pitch = 1f,
        };

        public static readonly Effect Arrival = new Effect
        {
            puff = PuffID.Hearts, particles = 30, sound = SfxID.kiss, volume = 1f, pitch = 1f,
        };

        // The arrival counts once the player is this close (tiles) to where they were sent.
        public const float ArrivedWithinTiles = 3f;
        // Stop waiting for an arrival after this many seconds (e.g. the teleport was refused).
        public const double ArrivalTimeoutSeconds = 10.0;

        /// <summary>
        /// Plays an effect at a <b>world</b> position (the ECS one, e.g. LocalTransform.Position).
        /// The game draws everything relative to a moving "render origin" near the camera
        /// (CameraManager.RenderOrigo), and PlayPuff/PlaySfx expect that render position, the
        /// same as a GameObject's transform.position. So: render = world - RenderOrigo.
        /// (Passing the world position put the hearts far off screen, and the game skips
        /// sounds whose position isn't on screen.)
        /// </summary>
        public static void Play(in Effect effect, Vector3 worldPosition)
        {
            var origin = Manager.camera != null ? (Vector3)Manager.camera.RenderOrigo : Vector3.zero;
            var position = worldPosition - origin;
            Debug.Log($"[PromiseRings] Playing {effect.puff} x{effect.particles} + {effect.sound} at world {worldPosition}, render {position} " +
                      $"(effects API {(API.Effects == null ? "missing" : "ok")}, audio API {(API.Audio == null ? "missing" : "ok")})");
            try
            {
                API.Effects.PlayPuff((int)effect.puff, position, effect.particles);
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[PromiseRings] Particles failed: {e}");
            }
            try
            {
                API.Audio.PlaySfx((int)effect.sound, position, null, effect.volume, effect.pitch, (int)SfxType.EFFECTS);
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[PromiseRings] Sound failed: {e}");
            }
        }
    }

    /// <summary>Host → every player's game: "play the departure/arrival effect here".</summary>
    public struct PromiseRingEffectRpc : IRpcCommand
    {
        public enum Kind : byte { Departure, Arrival }

        public Kind kind;
        public float3 position;
    }

    /// <summary>Host side bookkeeping, driven by <see cref="PromiseRingServerSystem"/>.</summary>
    internal sealed class PromiseRingEffectsHost
    {
        struct PendingArrival
        {
            public Entity player;
            public float2 destination;
            public double deadline;
        }

        readonly List<PendingArrival> pending = new List<PendingArrival>();

        /// <summary>Call when the host sends a teleport: plays the departure, then waits for the arrival.</summary>
        public void OnTeleportSent(EntityManager em, Entity player, float3 from, float2 destination, double now)
        {
            Broadcast(em, PromiseRingEffectRpc.Kind.Departure, from);
            pending.RemoveAll(p => p.player == player);
            pending.Add(new PendingArrival
            {
                player = player,
                destination = destination,
                deadline = now + PromiseRingEffects.ArrivalTimeoutSeconds,
            });
        }

        /// <summary>Call every host tick: plays the arrival for players who have landed.</summary>
        public void Update(EntityManager em, double now)
        {
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                var p = pending[i];
                if (now > p.deadline || !em.Exists(p.player) || !em.HasComponent<Unity.Transforms.LocalTransform>(p.player))
                {
                    Debug.Log($"[PromiseRings] Host: stopped waiting for player {p.player.Index} to arrive at {p.destination}");
                    pending.RemoveAt(i);
                    continue;
                }
                var pos = em.GetComponentData<Unity.Transforms.LocalTransform>(p.player).Position;
                if (math.distance(new float2(pos.x, pos.z), p.destination) > PromiseRingEffects.ArrivedWithinTiles)
                    continue;
                Debug.Log($"[PromiseRings] Host: player {p.player.Index} arrived at {pos}");
                Broadcast(em, PromiseRingEffectRpc.Kind.Arrival, pos);
                pending.RemoveAt(i);
            }
        }

        public void Clear() => pending.Clear();

        static void Broadcast(EntityManager em, PromiseRingEffectRpc.Kind kind, float3 position)
        {
            Debug.Log($"[PromiseRings] Host: broadcasting {kind} effect at {position}");
            var rpc = em.CreateEntity();
            em.AddComponentData(rpc, new PromiseRingEffectRpc { kind = kind, position = position });
            // No target connection = send to every connected game.
            em.AddComponentData(rpc, new SendRpcCommandRequest { TargetConnection = Entity.Null });
        }
    }

    /// <summary>Player side: plays the effects the host broadcasts.</summary>
    [WorldSystemFilter(WorldSystemFilterFlags.ClientSimulation)]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    public partial class PromiseRingEffectsClientSystem : SystemBase
    {
        EntityQuery rpcQuery;

        protected override void OnCreate()
        {
            rpcQuery = GetEntityQuery(ComponentType.ReadOnly<PromiseRingEffectRpc>(), ComponentType.ReadOnly<ReceiveRpcCommandRequest>());
            RequireForUpdate(rpcQuery);
        }

        protected override void OnUpdate()
        {
            var messages = rpcQuery.ToComponentDataArray<PromiseRingEffectRpc>(Allocator.Temp);
            EntityManager.DestroyEntity(rpcQuery);
            foreach (var msg in messages)
            {
                Debug.Log($"[PromiseRings] Received {msg.kind} effect at {msg.position}");
                var effect = msg.kind == PromiseRingEffectRpc.Kind.Arrival ? PromiseRingEffects.Arrival : PromiseRingEffects.Departure;
                PromiseRingEffects.Play(effect, msg.position);
            }
            messages.Dispose();
        }
    }

    /// <summary>
    /// Console command for trying out effects in game, e.g. <c>promiseRingFx Hearts kiss</c>.
    /// Plays only on your own screen, at your position. With no arguments it plays the
    /// current departure and then the arrival effect.
    /// </summary>
    public static class PromiseRingFxCommands
    {
        [Preserve]
        [CommandWithModSupport("promiseRingFx", "Promise Rings: preview a particle + sound at your position, e.g. promiseRingFx Hearts kiss")]
        public static void Preview(PuffID puff, SfxID sound, int particles = 25, float pitch = 1f)
        {
            var player = Manager.main != null ? Manager.main.player : null;
            if (player == null)
            {
                Manager.menu.quantumConsole.LogToConsole("You must be in-game to use this command.");
                return;
            }
            PromiseRingEffects.Play(new PromiseRingEffects.Effect
            {
                puff = puff, particles = particles, sound = sound, volume = 1f, pitch = pitch,
            }, player.WorldPosition);
            Manager.menu.quantumConsole.LogToConsole($"Played {puff} x{particles} with sound {sound} (pitch {pitch})");
        }

        [Preserve]
        [CommandWithModSupport("promiseRingFxCurrent", "Promise Rings: preview the current departure (now) and arrival (after 1.5 s) effects")]
        public static void PreviewCurrent()
        {
            var player = Manager.main != null ? Manager.main.player : null;
            if (player == null)
            {
                Manager.menu.quantumConsole.LogToConsole("You must be in-game to use this command.");
                return;
            }
            PromiseRingEffects.Play(PromiseRingEffects.Departure, player.WorldPosition);
            player.StartCoroutine(PlayLater(player, 1.5f));
        }

        static System.Collections.IEnumerator PlayLater(PlayerController player, float seconds)
        {
            yield return new WaitForSeconds(seconds);
            if (player != null) PromiseRingEffects.Play(PromiseRingEffects.Arrival, player.WorldPosition);
        }
    }
}
