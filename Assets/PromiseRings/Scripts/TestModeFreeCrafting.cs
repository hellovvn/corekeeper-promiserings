using HarmonyLib;

namespace PromiseRings
{
    /// <summary>
    /// TEST MODE only: every Promise Ring and the Keepsake Bench cost nothing to craft, so they
    /// can be made without gathering Heart Berries, Ancient Gemstones, wood and copper first.
    ///
    /// The game copies an item's ingredients (<c>InventoryItemAuthoring.requiredObjectsToCraft</c>)
    /// into a new list on its database entry (<see cref="ObjectInfo"/>) in
    /// <c>ObjectAuthoring.ObjectAuthoringToObjectInfo</c>, which runs every time the entry is
    /// built (the <c>ObjectAuthoring.ObjectInfo</c> property). Emptying that list afterwards makes
    /// the recipe free everywhere the game reads it. The prefabs keep their real recipe, so
    /// turning <see cref="PromiseRingTeleport.TestMode"/> off brings the cost back.
    /// The game's mod loader applies [HarmonyPatch] classes automatically.
    /// </summary>
    [HarmonyPatch(typeof(ObjectAuthoring), "ObjectAuthoringToObjectInfo")]
    public static class TestModeFreeCrafting
    {
        [HarmonyPostfix]
        public static void Postfix(ObjectAuthoring objectAuthoring, ObjectInfo __result)
        {
            if (!PromiseRingTeleport.TestMode) return;
            if (objectAuthoring == null || __result == null || __result.requiredObjectsToCraft == null) return;
            var name = objectAuthoring.objectName;
            if (name != PromiseRingsMod.KeepsakeBenchId &&
                System.Array.IndexOf(PromiseRingsMod.RingObjectNames, name) < 0) return;
            __result.requiredObjectsToCraft.Clear();
        }
    }
}
