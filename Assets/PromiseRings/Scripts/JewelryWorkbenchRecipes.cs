using HarmonyLib;
using UnityEngine;

namespace PromiseRings
{
    /// <summary>
    /// Milestone 2: the Jewelry Workbench (and its upgraded version) can craft every ring.
    ///
    /// A workbench's recipe list is its <see cref="CraftingAuthoring.canCraftObjects"/> list.
    /// The game reads that list in <c>InventoryConverter.Convert</c> when it loads each object,
    /// and turns it into the workbench's recipes (also the copy it re-filters for DLC/boss
    /// unlocks). So we add our rings to the list just before the game reads it, and the game
    /// does everything else itself.
    ///
    /// Entries use <c>moddedObjectID</c> (our item's name). The game resolves it with
    /// API.Authoring.GetObjectID, the same way the SDK's own modded workbench example does.
    /// The game's mod loader applies [HarmonyPatch] classes automatically.
    /// </summary>
    [HarmonyPatch(typeof(InventoryConverter), "Convert")]
    public static class JewelryWorkbenchRecipes
    {
        // Workbenches that get the rings. The advanced one usually includes the basic one's
        // recipes already, which AlreadyListed() checks so the ring isn't shown twice.
        static readonly ObjectID[] Workbenches = { ObjectID.JewelryWorkBench, ObjectID.AdvancedJewelryWorkBench };

        [HarmonyPrefix]
        public static void Prefix(GameObject authoring)
        {
            if (authoring == null) return;
            var crafting = authoring.GetComponent<CraftingAuthoring>();
            if (crafting == null || crafting.canCraftObjects == null) return;
            if (!IsTargetWorkbench(authoring, out var workbench)) return;

            foreach (var ring in PromiseRingsMod.RingObjectNames)
            {
                if (AlreadyListed(crafting, ring)) continue;
                crafting.canCraftObjects.Add(new CraftingAuthoring.CraftableObject
                {
                    moddedObjectID = ring,
                    amount = 1,
                });
                Debug.Log($"[PromiseRings] Added {ring} to {workbench}");
            }
        }

        // Runs after the game built the recipes: logs whether our rings resolved to real IDs,
        // so a broken recipe is easy to spot in Player.log.
        [HarmonyPostfix]
        public static void Postfix(GameObject authoring)
        {
            if (authoring == null || authoring.GetComponent<CraftingAuthoring>() == null) return;
            if (!IsTargetWorkbench(authoring, out var workbench)) return;
            foreach (var ring in PromiseRingsMod.RingObjectNames)
            {
                var id = PugMod.API.Authoring.GetObjectID(ring);
                if (id == ObjectID.None)
                    Debug.LogWarning($"[PromiseRings] {workbench}: {ring} has no ObjectID yet, its recipe won't show");
            }
        }

        static bool IsTargetWorkbench(GameObject authoring, out ObjectID workbench)
        {
            workbench = ObjectID.None;
            // The game's own objects carry their ID here (ObjectAuthoring is for modded ones).
            var data = authoring.GetComponent<EntityMonoBehaviourData>();
            if (data != null && data.objectInfo != null) workbench = data.objectInfo.objectID;
            return System.Array.IndexOf(Workbenches, workbench) >= 0;
        }

        static bool AlreadyListed(CraftingAuthoring crafting, string ring)
        {
            if (Contains(crafting, ring)) return true;
            if (crafting.includeCraftedObjectsFromBuildings == null) return false;
            foreach (var included in crafting.includeCraftedObjectsFromBuildings)
                if (included != null && Contains(included, ring)) return true;
            return false;
        }

        static bool Contains(CraftingAuthoring crafting, string ring)
        {
            if (crafting.canCraftObjects == null) return false;
            foreach (var entry in crafting.canCraftObjects)
                if (entry.moddedObjectID == ring) return true;
            return false;
        }
    }
}
