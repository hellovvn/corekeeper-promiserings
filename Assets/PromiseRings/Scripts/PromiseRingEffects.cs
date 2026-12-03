using System.Collections.Generic;
using PugMod;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.NetCode;
using UnityEngine;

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
    /// (<see cref="SfxID"/>), so no new art or audio files are needed.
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
            public Color32 tint; // our particles are recoloured to this (alpha 0 = keep the game's colours)
        }

        // The ring's pink (same as the icon's heart).
        public static readonly Color32 RingPink = new Color32(255, 112, 166, 255);

        public static readonly Effect Departure = new Effect
        {
            puff = PuffID.Hearts, particles = 20, sound = SfxID.heal, volume = 1f, pitch = 1f, tint = RingPink,
        };

        // Same hearts as the departure.
        public static readonly Effect Arrival = new Effect
        {
            puff = PuffID.Hearts, particles = 20, sound = SfxID.heal, volume = 1f, pitch = 1f, tint = RingPink,
        };

        // On arrival the camera is still at the old spot for a moment, so the client waits until
        // the landing spot is on screen (at most this long) before playing the arrival hearts.
        public const float ArrivalMaxWaitSeconds = 4f;

        // Sounds closer than this (tiles) to the local player play as UI sounds (see Play).
        public const float NearMeTiles = 3f;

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
        public static Vector3 ToRender(Vector3 worldPosition) =>
            worldPosition - (Manager.camera != null ? (Vector3)Manager.camera.RenderOrigo : Vector3.zero);

        public static bool IsOnScreen(Vector3 worldPosition) =>
            Manager.camera != null && Manager.camera.IsPointInViewport(ToRender(worldPosition), 0f);

        /// <summary>
        /// True once the camera has finished sliding to where it's heading (after a teleport it
        /// glides over from the old spot; a spot can be "on screen" at the edge while it moves).
        /// </summary>
        public static bool CameraSettled() =>
            Manager.camera != null &&
            Vector3.Distance(Manager.camera.GetCameraCurrentPosition(), Manager.camera.GetCameraTargetPosition()) < 0.5f;

        // The game's teleport fades the screen (and sound effects) out and back in through
        // LoadManager. Fade value while the screen is normal, taken when the departure plays.
        static float visibleFadeValue = float.NaN;

        public static float FadeValue() => Manager.load != null ? Manager.load.GetFadeValue() : float.NaN;

        public static void RememberVisibleFade() => visibleFadeValue = FadeValue();

        /// <summary>True when the screen isn't faded (same fade value as before the teleport).</summary>
        public static bool ScreenVisible()
        {
            if (Manager.load == null || float.IsNaN(visibleFadeValue)) return true;
            return Manager.load.GetFadeDirection() != Pug.UnityExtensions.Fader.FadeDirection.Out &&
                   Mathf.Abs(Manager.load.GetFadeValue() - visibleFadeValue) < 0.02f;
        }

        public static void Play(in Effect effect, Vector3 worldPosition)
        {
            var position = ToRender(worldPosition);
            try
            {
                API.Effects.PlayPuff((int)effect.puff, position, effect.particles);
                if (effect.tint.a > 0) Tint(effect.puff, position, effect.particles, effect.tint);
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[PromiseRings] Particles failed: {e}");
            }
            try
            {
                // The teleport's fade also turns down the game's effect sounds, so a sound right
                // where we are (our own departure/arrival, or our partner landing next to us)
                // plays as a non-positional UI sound, which the fade leaves alone. Sounds farther
                // away stay positional.
                var player = Manager.main != null ? Manager.main.player : null;
                bool nearMe = player != null && Vector3.Distance(player.WorldPosition, worldPosition) < NearMeTiles;
                if (nearMe)
                    AudioManager.SfxUI(effect.sound, effect.pitch, false, effect.volume, 0f, false, false, 0f);
                else
                    API.Audio.PlaySfx((int)effect.sound, position, null, effect.volume, effect.pitch, (int)SfxType.EFFECTS);
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[PromiseRings] Sound failed: {e}");
            }
        }

        static ParticleSystem.Particle[] particleBuffer = new ParticleSystem.Particle[256];

        /// <summary>
        /// Recolours the particles we just emitted. The game keeps a shared particle system
        /// per puff type (named after its PuffID) and moves it to where the puff plays, so we
        /// find the one at our position and change only its newest <paramref name="count"/>
        /// particles. The game's other uses of the same puff (e.g. pets) keep their colours.
        /// </summary>
        static void Tint(PuffID puff, Vector3 renderPosition, int count, Color32 color)
        {
            string name = puff.ToString();
            // Searching every particle system in the scene is slow, so the ones named after this
            // puff are remembered; the scene is only searched again when none of them is here.
            var system = Closest(PuffSystems(name, false), renderPosition);
            if (system == null) system = Closest(PuffSystems(name, true), renderPosition);
            if (system == null)
            {
                Debug.LogWarning($"[PromiseRings] Couldn't find the {name} particle system to tint");
                return;
            }

            int total = system.particleCount;
            if (particleBuffer.Length < total) particleBuffer = new ParticleSystem.Particle[total];
            int got = system.GetParticles(particleBuffer, total);
            for (int i = Mathf.Max(0, got - count); i < got; i++)
                particleBuffer[i].startColor = color;
            system.SetParticles(particleBuffer, got);
        }

        static readonly Dictionary<string, List<ParticleSystem>> puffSystems = new Dictionary<string, List<ParticleSystem>>();

        static List<ParticleSystem> PuffSystems(string name, bool search)
        {
            if (!puffSystems.TryGetValue(name, out var list)) puffSystems[name] = list = new List<ParticleSystem>();
            list.RemoveAll(ps => ps == null); // destroyed with a scene
            if (!search) return list;
            list.Clear();
            foreach (var ps in UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
            {
                var n = ps.gameObject.name;
                if (n == name || n == name + "(Clone)") list.Add(ps);
            }
            return list;
        }

        // The one within 1 tile of where we played the puff, or null.
        static ParticleSystem Closest(List<ParticleSystem> systems, Vector3 renderPosition)
        {
            ParticleSystem system = null;
            float best = 1f;
            foreach (var ps in systems)
            {
                float d = Vector3.Distance(ps.transform.position, renderPosition);
                if (d < best) { best = d; system = ps; }
            }
            return system;
        }
    }

    /// <summary>Host → every player's game: "play the departure/arrival effect here".</summary>
    public struct PromiseRingEffectRpc : IRpcCommand
    {
        public enum Kind : byte { Departure, Arrival, Bond }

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
                    pending.RemoveAt(i);
                    continue;
                }
                var pos = em.GetComponentData<Unity.Transforms.LocalTransform>(p.player).Position;
                if (math.distance(new float2(pos.x, pos.z), p.destination) > PromiseRingEffects.ArrivedWithinTiles)
                    continue;
                Broadcast(em, PromiseRingEffectRpc.Kind.Arrival, pos);
                pending.RemoveAt(i);
            }
        }

        /// <summary>Milestone 7: hearts and a chime on both rings when a pair is bonded.</summary>
        public void OnBonded(EntityManager em, float3 a, float3 b)
        {
            Broadcast(em, PromiseRingEffectRpc.Kind.Bond, a);
            Broadcast(em, PromiseRingEffectRpc.Kind.Bond, b);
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

        struct WaitingArrival
        {
            public Vector3 position; // world
            public double earliest;
            public double deadline;
        }

        // Arrivals waiting for their spot to come on screen.
        readonly List<WaitingArrival> waitingArrivals = new List<WaitingArrival>();

        protected override void OnCreate()
        {
            rpcQuery = GetEntityQuery(ComponentType.ReadOnly<PromiseRingEffectRpc>(), ComponentType.ReadOnly<ReceiveRpcCommandRequest>());
            Debug.Log($"[PromiseRings] Effects client system created in {World.Name}");
        }

        protected override void OnUpdate()
        {
            double now = UnityEngine.Time.realtimeSinceStartupAsDouble;
            if (!rpcQuery.IsEmpty)
            {
                var messages = rpcQuery.ToComponentDataArray<PromiseRingEffectRpc>(Allocator.Temp);
                EntityManager.DestroyEntity(rpcQuery);
                foreach (var msg in messages)
                {
                    if (msg.kind == PromiseRingEffectRpc.Kind.Arrival)
                    {
                        waitingArrivals.Add(new WaitingArrival
                        {
                            position = msg.position,
                            earliest = now + 0.25,
                            deadline = now + PromiseRingEffects.ArrivalMaxWaitSeconds,
                        });
                    }
                    else
                    {
                        // Only a departure starts a teleport fade; a bond can happen while
                        // someone else's fade is running, which would be the wrong baseline.
                        if (msg.kind == PromiseRingEffectRpc.Kind.Departure) PromiseRingEffects.RememberVisibleFade();
                        PromiseRingEffects.Play(PromiseRingEffects.Departure, msg.position); // a bond uses the same hearts
                    }
                }
                messages.Dispose();
            }

            for (int i = waitingArrivals.Count - 1; i >= 0; i--)
            {
                var arrival = waitingArrivals[i];
                bool ready = now >= arrival.earliest &&
                             PromiseRingEffects.IsOnScreen(arrival.position) &&
                             PromiseRingEffects.CameraSettled() &&
                             PromiseRingEffects.ScreenVisible();
                if (!ready && now < arrival.deadline) continue;
                PromiseRingEffects.Play(PromiseRingEffects.Arrival, arrival.position);
                waitingArrivals.RemoveAt(i);
            }
        }
    }
}
