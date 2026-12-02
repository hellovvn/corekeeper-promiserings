using System.Collections.Generic;
using HarmonyLib;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace PromiseRings
{
    /// <summary>
    /// Milestone 6: the Kindred Spirits buff. While two ring carriers are within
    /// <see cref="RangeTiles"/> of each other, both slowly heal and see a buff in their buff bar.
    ///
    /// How it fits into the game:
    ///   - Healing: the host adds a positive <see cref="HealthChange"/> to the game's health-change
    ///     list once a second, the same way the game's own heal-over-time conditions heal
    ///     (HealFromConditionsSystem). The game then clamps it to max health and syncs it.
    ///   - Buff bar: the bar shows the player's conditions, each with the icon from the game's
    ///     condition table. We use a condition slot the game leaves unused
    ///     (<see cref="BuffId"/>, no effect of its own), put our icon into that table slot, and
    ///     give it a name through a TextDataBlock (term "Conditions/AffixUnused3").
    ///     It does nothing by itself; it only shows that the buff is on.
    ///
    /// In test mode a ring lying on the ground counts as a partner here too.
    /// </summary>
    public static class KindredSpirits
    {
        public const float RangeTiles = 10f;

        // Healing per second, as a percentage of the player's max health (at least 1 health).
        public const float HealPercentPerSecond = 1f;

        // An unused slot in the game's condition table. Must match the TextDataBlock name
        // created by PromiseRingsSetupBuild.
        public const ConditionID BuffId = ConditionID.AffixUnused3;

        // The buff is refreshed every second while together, and removed as soon as you part.
        const float BuffDuration = 3f;

        // ---- client: buff bar icon -----------------------------------------------------

        internal static Sprite Icon;
        static bool iconInstalled;

        /// <summary>Called for each asset in our mod bundle; keeps the buff icon.</summary>
        internal static void OnModObjectLoaded(Object obj)
        {
            if (Icon != null || obj == null || obj.name != "KindredSpirits") return;
            if (obj is Sprite sprite) Icon = sprite;
            else if (obj is Texture2D tex)
                Icon = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 16f);
            if (Icon != null) Debug.Log($"[PromiseRings] Kindred Spirits icon loaded ({obj.GetType().Name})");
        }

        /// <summary>
        /// Puts our icon into the game's condition table slot once the UI exists.
        /// The buff bar skips conditions without an icon, so this is what makes it visible.
        /// </summary>
        internal static void TryInstallIcon()
        {
            if (iconInstalled || Icon == null || Manager.ui == null) return;
            var table = Manager.ui.conditionsIconsTable;
            if (table == null) return;
            iconInstalled = true;

            // GetConditionInfo fills the lookup list on first use.
            var vanillaIcon = table.GetConditionInfo(ConditionID.HealOverTime).icon;
            var lookup = AccessTools.Field(typeof(ConditionsTable), "_conditionsLookUp").GetValue(table) as List<ConditionInfo>;
            if (lookup == null || (int)BuffId >= lookup.Count)
            {
                Debug.LogWarning("[PromiseRings] Could not find the condition table; the buff works but has no icon");
                return;
            }
            var info = lookup[(int)BuffId];
            if (info.icon != null || info.effect != ConditionEffect.None)
                Debug.LogWarning($"[PromiseRings] Condition slot {BuffId} is in use (effect {info.effect}); overriding its icon anyway");
            info.Id = BuffId;
            info.icon = Icon;
            lookup[(int)BuffId] = info;

            if (vanillaIcon != null)
                Debug.Log($"[PromiseRings] Buff icon installed. Game buff icons are {vanillaIcon.rect.width}x{vanillaIcon.rect.height} px at {vanillaIcon.pixelsPerUnit} ppu, ours {Icon.rect.width}x{Icon.rect.height} at {Icon.pixelsPerUnit}");
            else
                Debug.Log("[PromiseRings] Buff icon installed");
        }

        // ---- host: who is together, healing and the buff -----------------------------

        internal sealed class Host
        {
            HashSet<Entity> buffed = new HashSet<Entity>();
            double nextTick;

            public void Clear()
            {
                buffed.Clear();
                nextTick = 0;
            }

            public void Update(EntityManager em, List<PromiseRingTeleport.Carrier> carriers, Entity healthChangeList, double now)
            {
                if (now < nextTick) return;
                nextTick = now + 1.0;

                // Players with another carrier (or, in test mode, a dropped ring) in range.
                var together = new HashSet<Entity>();
                const float range2 = RangeTiles * RangeTiles;
                for (int i = 0; i < carriers.Count; i++)
                {
                    var me = carriers[i];
                    if (me.player == Entity.Null) continue; // a dropped ring doesn't get buffed
                    for (int j = 0; j < carriers.Count; j++)
                    {
                        if (i == j || carriers[j].player == me.player) continue;
                        if (math.distancesq(me.position, carriers[j].position) <= range2)
                        {
                            together.Add(me.player);
                            break;
                        }
                    }
                }

                foreach (var player in together)
                {
                    if (!em.Exists(player) || !em.HasComponent<HealthCD>(player)) continue;
                    var health = em.GetComponentData<HealthCD>(player);
                    int amount = math.max(1, (int)math.round(health.maxHealth * HealPercentPerSecond / 100f));

                    if (em.HasBuffer<NewConditionsBuffer>(player))
                        em.GetBuffer<NewConditionsBuffer>(player).Add(new NewConditionsBuffer
                        {
                            conditionData = new ConditionData
                            {
                                conditionID = BuffId,
                                duration = BuffDuration,
                                value = amount,
                                valueMultiplier = 1f,
                            },
                        });

                    bool alive = health.health > 0;
                    if (alive && health.health < health.maxHealth && healthChangeList != Entity.Null)
                        em.GetBuffer<HealthChangeBuffer>(healthChangeList).Add(new HealthChangeBuffer
                        {
                            healthChange = new HealthChange { entity = player, amount = amount },
                        });

                    if (!buffed.Contains(player))
                        Debug.Log($"[PromiseRings] Kindred Spirits on for player {player.Index} (+{amount} health/s)");
                }

                // Parted: take the buff away now rather than letting it run out.
                foreach (var player in buffed)
                {
                    if (together.Contains(player)) continue;
                    Debug.Log($"[PromiseRings] Kindred Spirits off for player {player.Index}");
                    if (em.Exists(player) && em.HasBuffer<RemoveConditionsBuffer>(player))
                        em.GetBuffer<RemoveConditionsBuffer>(player).Add(new RemoveConditionsBuffer { conditionId = BuffId });
                }
                buffed = together;
            }
        }
    }
}
