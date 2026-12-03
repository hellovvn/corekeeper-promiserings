using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace PromiseRings
{
    /// <summary>
    /// Milestone 7: how a bonded ring is named, so a lost or dropped ring can be handed back to
    /// the right person. A bonded ring stores "Alex &amp; Sam" (owner first) as its item name
    /// (see <see cref="PromiseRingBond"/>), and these patches show it as:
    ///   - title: "Alex's Rose Quartz Heart Promise Ring"
    ///   - an extra description line: "Alex's ring, bonded to Sam" (or "Not bonded yet").
    /// Runs on each player's own game (it's only display).
    /// </summary>
    public static class PromiseRingNames
    {
        public static readonly Color LineColor = new Color(1f, 0.55f, 0.75f, 1f);

        [ThreadStatic] static bool raw;

        /// <summary>The owner and partner stored on a ring, if it's bonded.</summary>
        public static bool TryGetNames(ContainedObjectsBuffer item, out string owner, out string partner)
        {
            owner = partner = null;
            raw = true; // read the stored text, not our rewritten title
            try
            {
                var name = PlayerController.GetObjectName(item, false);
                return name != null && PromiseRingBond.TryParseNames(name.text, out owner, out partner);
            }
            finally
            {
                raw = false;
            }
        }

        /// <summary>Title: "Alex's Rose Quartz Heart Promise Ring".</summary>
        [HarmonyPatch(typeof(PlayerController), "GetObjectName")]
        public static class TitlePatch
        {
            [HarmonyPostfix]
            public static void Postfix(ContainedObjectsBuffer containedObject, ref TextAndFormatFields __result)
            {
                if (raw || __result == null) return;
                int ring = PromiseRingsMod.RingIndex(containedObject.objectID);
                if (ring < 0 || !PromiseRingBond.TryParseNames(__result.text, out var owner, out _)) return;
                __result.text = $"{owner}'s {PromiseRingsMod.RingDisplayNames[ring]}";
                __result.dontLocalize = true;
            }
        }

        /// <summary>Description: who the ring belongs to and who it's bonded to.</summary>
        [HarmonyPatch(typeof(InventorySlotUI), "GetHoverDescription")]
        public static class DescriptionPatch
        {
            [HarmonyPostfix]
            public static void Postfix(InventorySlotUI __instance, ref List<TextAndFormatFields> __result)
            {
                if (__instance == null) return;
                var item = __instance.GetContainedObjectData();
                if (PromiseRingsMod.RingIndex(item.objectID) < 0) return;

                string line = TryGetNames(item, out var owner, out var partner)
                    ? $"{owner}'s ring, bonded to {partner}"
                    : "Not bonded yet";
                if (__result == null) __result = new List<TextAndFormatFields>();
                __result.Add(new TextAndFormatFields { text = line, dontLocalize = true, color = LineColor });
            }
        }
    }
}
