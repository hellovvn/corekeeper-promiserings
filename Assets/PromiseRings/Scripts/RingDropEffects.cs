using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace PromiseRings
{
    /// <summary>
    /// Every Promise Ring lying on the ground gets the game's Legendary treatment: the light
    /// beam and sparkles above it, and the chime when it lands. The effect is tinted in the
    /// ring's own colour (yellow keeps the game's gold).
    ///
    /// How the game does it (Pug.Objects.dll, DroppedItem):
    ///   - UpdateAndShow(ContainedObjectsBuffer) turns the <c>LegendaryEffects</c> object on when
    ///     the item's rarity is Legendary, and off otherwise.
    ///   - DropSound() plays the chime when IsLegendary() is true.
    /// So a postfix on each makes rings count too. Dropped-item visuals are pooled and reused
    /// for other items, so the original colours are remembered and put back for those.
    /// Only visuals and sound on each player's own game; nothing is saved.
    /// </summary>
    public static class RingDropEffects
    {
        // Same order as PromiseRingsMod.RingColours. Alpha 0 = keep the game's own colour.
        // The beam is drawn additively, so any channel left on adds white: each tint keeps its
        // weakest channel near zero, like the game's gold (which has no blue at all). The
        // strongest channel sets the brightness (1 = as bright as the game's gold beam).
        public static readonly Color[] Tints =
        {
            new Color(1f, 0.08f, 0.5f, 1f),    // Rose Quartz
            new Color(0.03f, 0.25f, 1f, 1f),   // Sapphire
            new Color(0.03f, 1f, 0.4f, 1f),    // Emerald
            new Color(0f, 0f, 0f, 0f),         // Citrine: the game's gold
            new Color(0.5f, 0.05f, 1f, 1f),    // Amethyst
            new Color(0f, 1f, 0.85f, 1f),      // Turquoise
            new Color(1f, 0.05f, 0.18f, 1f),   // Ruby
            new Color(0.3f, 0.24f, 1f, 1f),    // Tanzanite (periwinkle)
            new Color(0.3f, 0.26f, 0.42f, 1f), // Onyx: a dim, smoky violet (a beam can't be black)
            new Color(1f, 0.92f, 1f, 1f),      // Pearl: white on purpose
            new Color(0.25f, 0.75f, 1f, 1f),   // Diamond: icy blue
            new Color(1f, 0.33f, 0f, 1f),      // Fire Opal
        };

        // Dropped-item visuals currently showing a ring (Unity instance IDs).
        static readonly HashSet<int> showingRing = new HashSet<int>();
        static readonly Dictionary<int, ParticleSystem.MinMaxGradient> particleDefaults = new Dictionary<int, ParticleSystem.MinMaxGradient>();
        static readonly Dictionary<int, Color> spriteDefaults = new Dictionary<int, Color>();
        static bool described;

        [HarmonyPatch(typeof(DroppedItem), "UpdateAndShow")]
        public static class ShowPatch
        {
            [HarmonyPostfix]
            public static void Postfix(DroppedItem __instance, ContainedObjectsBuffer containedObject)
            {
                if (__instance == null) return;
                int id = __instance.GetInstanceID();
                int ring = PromiseRingsMod.RingIndex(containedObject.objectID);
                bool wasRing = showingRing.Contains(id);
                if (ring < 0)
                {
                    if (wasRing)
                    {
                        showingRing.Remove(id);
                        Tint(__instance.LegendaryEffects, null); // back to the game's colours
                    }
                    return;
                }

                showingRing.Add(id);
                var effects = __instance.LegendaryEffects;
                if (effects == null) return;
                if (!effects.activeSelf) effects.SetActive(true);
                var tint = Tints[ring % Tints.Length];
                Tint(effects, tint.a > 0f ? tint : (Color?)null);
                if (!described) { described = true; Describe(effects); }
            }
        }

        // The visual is cleared (and later reused) when the item is picked up or leaves the screen.
        [HarmonyPatch(typeof(DroppedItem), "Hide")]
        public static class HidePatch
        {
            [HarmonyPostfix]
            public static void Postfix(DroppedItem __instance)
            {
                if (__instance != null && showingRing.Remove(__instance.GetInstanceID()))
                    Tint(__instance.LegendaryEffects, null);
            }
        }

        [HarmonyPatch(typeof(DroppedItem), "IsLegendary")]
        public static class SoundPatch
        {
            [HarmonyPostfix]
            public static void Postfix(DroppedItem __instance, ref bool __result)
            {
                if (__result || __instance == null) return;
                // The chime plays as the item lands, which can be before UpdateAndShow has run
                // for it, so read the dropped item straight from its entity (as IsLegendary does).
                if (showingRing.Contains(__instance.GetInstanceID())) { __result = true; return; }
                try
                {
                    var world = __instance.world;
                    var entity = __instance.entity;
                    if (world == null || !world.IsCreated) return;
                    var em = world.EntityManager;
                    if (!em.Exists(entity) || !em.HasBuffer<ContainedObjectsBuffer>(entity)) return;
                    var contents = em.GetBuffer<ContainedObjectsBuffer>(entity, true);
                    if (contents.Length > 0 && PromiseRingsMod.RingIndex(contents[0].objectID) >= 0)
                        __result = true;
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning($"[PromiseRings] Drop chime check failed: {e.Message}");
                }
            }
        }

        // Sets every particle system and sprite under the effect to colour, or back to its own
        // colour when colour is null.
        static void Tint(GameObject effects, Color? colour)
        {
            if (effects == null) return;
            foreach (var ps in effects.GetComponentsInChildren<ParticleSystem>(true))
            {
                int key = ps.GetInstanceID();
                var main = ps.main;
                if (!particleDefaults.ContainsKey(key)) particleDefaults[key] = main.startColor;
                if (colour.HasValue)
                {
                    // Keep each system's own brightness and transparency, swap the hue.
                    var c = SameBrightness(colour.Value, particleDefaults[key].color);
                    main.startColor = new ParticleSystem.MinMaxGradient(c);
                }
                else main.startColor = particleDefaults[key];
            }
            foreach (var sr in effects.GetComponentsInChildren<SpriteRenderer>(true))
            {
                int key = sr.GetInstanceID();
                if (!spriteDefaults.ContainsKey(key)) spriteDefaults[key] = sr.color;
                if (colour.HasValue)
                {
                    sr.color = SameBrightness(colour.Value, spriteDefaults[key]);
                }
                else sr.color = spriteDefaults[key];
            }
        }

        // The beam is drawn additively and the game's gold is very dark (about 0.08, 0.055, 0),
        // so a full-strength tint is far too bright. Scale the tint so a strongest channel of 1
        // matches the original's (dimmer tints stay dimmer), and keep the original alpha.
        static Color SameBrightness(Color tint, Color original)
        {
            float scale = Mathf.Max(original.r, Mathf.Max(original.g, original.b));
            return new Color(tint.r * scale, tint.g * scale, tint.b * scale, original.a);
        }

        // Once, for tuning: what the Legendary effect is made of.
        static void Describe(GameObject effects)
        {
            foreach (var ps in effects.GetComponentsInChildren<ParticleSystem>(true))
                Debug.Log($"[PromiseRings] Drop effect particles '{ps.name}', start colour {particleDefaults[ps.GetInstanceID()].color}");
            foreach (var sr in effects.GetComponentsInChildren<SpriteRenderer>(true))
                Debug.Log($"[PromiseRings] Drop effect sprite '{sr.name}', colour {spriteDefaults[sr.GetInstanceID()]}");
        }
    }
}
