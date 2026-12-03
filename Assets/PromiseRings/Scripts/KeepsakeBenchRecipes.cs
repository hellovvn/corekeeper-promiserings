using HarmonyLib;
using UnityEngine;

namespace PromiseRings
{
    /// <summary>
    /// Milestone 8: the Basic Workbench can craft the Keepsake Bench.
    ///
    /// The Keepsake Bench itself (and its list: every ring, one page per shape) is built by CoreLib from our
    /// WorkbenchDefinition asset, see <see cref="PromiseRingsMod.EarlyInit"/>. The rings are no
    /// longer added to the Jewelry Workbenches, so the Keepsake Bench is the only place to make them.
    ///
    /// A workbench's recipe list is its <see cref="CraftingAuthoring.canCraftObjects"/> list.
    /// The game reads that list in <c>InventoryConverter.Convert</c> when it loads each object,
    /// and turns it into the workbench's recipes (also the copy it re-filters for DLC/boss
    /// unlocks). So we add our bench to the list just before the game reads it, and the game
    /// does everything else itself.
    ///
    /// Entries use <c>moddedObjectID</c> (our item's name). The game resolves it with
    /// API.Authoring.GetObjectID, the same way the SDK's own modded workbench example does.
    /// The game's mod loader applies [HarmonyPatch] classes automatically.
    /// </summary>
    [HarmonyPatch(typeof(InventoryConverter), "Convert")]
    public static class KeepsakeBenchRecipes
    {
        // The game's workbench that crafts the Keepsake Bench ("Basic Workbench" in game).
        const ObjectID CraftedAt = ObjectID.WoodenWorkBench;

        [HarmonyPrefix]
        public static void Prefix(GameObject authoring)
        {
            if (authoring == null) return;
            var crafting = authoring.GetComponent<CraftingAuthoring>();
            if (crafting == null || crafting.canCraftObjects == null) return;
            if (!IsTargetWorkbench(authoring)) return;

            var bench = PromiseRingsMod.KeepsakeBenchId;
            if (Contains(crafting, bench)) return;
            crafting.canCraftObjects.Add(new CraftingAuthoring.CraftableObject
            {
                moddedObjectID = bench,
                amount = 1,
            });
            Debug.Log($"[PromiseRings] Added {bench} to {CraftedAt}");
        }

        // Runs after the game built the recipes: logs whether the bench resolved to a real ID,
        // so a broken recipe is easy to spot in Player.log.
        [HarmonyPostfix]
        public static void Postfix(GameObject authoring)
        {
            if (authoring == null || authoring.GetComponent<CraftingAuthoring>() == null) return;
            if (!IsTargetWorkbench(authoring)) return;
            if (PugMod.API.Authoring.GetObjectID(PromiseRingsMod.KeepsakeBenchId) == ObjectID.None)
                Debug.LogWarning($"[PromiseRings] {CraftedAt}: {PromiseRingsMod.KeepsakeBenchId} has no ObjectID yet, its recipe won't show");
        }

        static bool IsTargetWorkbench(GameObject authoring)
        {
            // The game's own objects carry their ID here (ObjectAuthoring is for modded ones).
            var data = authoring.GetComponent<EntityMonoBehaviourData>();
            return data != null && data.objectInfo != null && data.objectInfo.objectID == CraftedAt;
        }

        static bool Contains(CraftingAuthoring crafting, string name)
        {
            foreach (var entry in crafting.canCraftObjects)
                if (entry.moddedObjectID == name) return true;
            return false;
        }
    }
}
