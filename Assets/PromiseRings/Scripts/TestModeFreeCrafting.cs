using HarmonyLib;

namespace PromiseRings
{
    /// <summary>
    /// TEST MODE only: every Promise Ring costs nothing to craft, so the rings can be made at
    /// the Jewelry Workbench without gathering Heart Berries and Ancient Gemstones first.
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
            if (System.Array.IndexOf(PromiseRingsMod.RingObjectNames, objectAuthoring.objectName) < 0) return;
            __result.requiredObjectsToCraft.Clear();
        }
    }
}
