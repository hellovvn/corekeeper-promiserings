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
            public Color32 tint; // our particles are recoloured to this (alpha 0 = keep the game's colours)
        }

        // The ring's pink (same as the icon's heart).
        public static readonly Color32 RingPink = new Color32(255, 112, 166, 255);

        public static readonly Effect Departure = new Effect
        {
            puff = PuffID.Hearts, particles = 20, sound = SfxID.sparkle, volume = 1f, pitch = 1f, tint = RingPink,
        };

        // Same hearts as the departure.
        public static readonly Effect Arrival = new Effect
        {
            puff = PuffID.Hearts, particles = 20, sound = SfxID.sparkle, volume = 1f, pitch = 1f, tint = RingPink,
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

        public static string FadeState() =>
            Manager.load != null ? $"fade {Manager.load.GetFadeValue():0.00} {Manager.load.GetFadeDirection()}" : "no fade info";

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
            Debug.Log($"[PromiseRings] Playing {effect.puff} x{effect.particles} + {effect.sound} at world {worldPosition}, render {position} " +
                      $"(effects API {(API.Effects == null ? "missing" : "ok")}, audio API {(API.Audio == null ? "missing" : "ok")})");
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

        static readonly HashSet<ParticleSystem> described = new HashSet<ParticleSystem>();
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
            ParticleSystem system = null;
            float best = 1f; // must be within 1 tile of where we played it
            foreach (var ps in UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
            {
                var n = ps.gameObject.name;
                if (n != name && n != name + "(Clone)") continue;
                float d = Vector3.Distance(ps.transform.position, renderPosition);
                if (d < best) { best = d; system = ps; }
            }
            if (system == null)
            {
                Debug.LogWarning($"[PromiseRings] Couldn't find the {name} particle system to tint");
                return;
            }
            Describe(system);

            int total = system.particleCount;
            if (particleBuffer.Length < total) particleBuffer = new ParticleSystem.Particle[total];
            int got = system.GetParticles(particleBuffer, total);
            for (int i = Mathf.Max(0, got - count); i < got; i++)
                particleBuffer[i].startColor = color;
            system.SetParticles(particleBuffer, got);
        }

        // Logs how the game's puff is set up (once), so its colours can be checked in Player.log.
        static void Describe(ParticleSystem ps)
        {
            if (!described.Add(ps)) return;
            var main = ps.main;
            var col = ps.colorOverLifetime;
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            Debug.Log($"[PromiseRings] Puff '{ps.gameObject.name}': startColor mode {main.startColor.mode} " +
                      $"({main.startColor.colorMin} / {main.startColor.colorMax} / {main.startColor.color}), " +
                      $"colorOverLifetime {(col.enabled ? col.color.mode.ToString() : "off")}, " +
                      $"subEmitters {ps.subEmitters.subEmittersCount}, child systems {ps.GetComponentsInChildren<ParticleSystem>().Length - 1}, " +
                      $"shader {(renderer != null && renderer.sharedMaterial != null ? renderer.sharedMaterial.shader.name : "?")}");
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
                    Debug.Log($"[PromiseRings] Received {msg.kind} effect at {msg.position} ({PromiseRingEffects.FadeState()})");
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
                        PromiseRingEffects.RememberVisibleFade();
                        PromiseRingEffects.Play(PromiseRingEffects.Departure, msg.position);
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
                Debug.Log($"[PromiseRings] Arrival hearts after {now - arrival.earliest + 0.25:0.00}s ({PromiseRingEffects.FadeState()}" +
                          $"{(ready ? "" : ", gave up waiting for the screen")})");
                PromiseRingEffects.Play(PromiseRingEffects.Arrival, arrival.position);
                waitingArrivals.RemoveAt(i);
            }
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
                tint = PromiseRingEffects.RingPink,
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
