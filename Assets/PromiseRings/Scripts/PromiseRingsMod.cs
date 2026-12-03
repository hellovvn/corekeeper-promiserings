using System.Linq;
using CoreLib;
using CoreLib.Submodule.Entity;
using CoreLib.Submodule.Entity.Component;
using CoreLib.Submodule.EquipmentSlot;
using PugMod;
using UnityEngine;

namespace PromiseRings
{
    /// <summary>
    /// Entry point of the mod. The game finds any class implementing IMod in our
    /// assembly and calls these methods. (Same pattern as the SDK's
    /// Examples/ModUtilities/EnableConsole.cs.)
    ///
    /// Milestone 1: the ring itself is pure data (prefab + DataBlocks), so this
    /// class only proves our code is loaded. Later milestones hook in here.
    /// </summary>
    public class PromiseRingsMod : IMod
    {
        public const string Version = "0.9.0";

        // Every stone shape comes in every colour (35 rings). Must match the setup script
        // (PromiseRingsSetup.Setup.ItemName) and the sprite names from
        // tools/make_ring_perspective.py --install.
        public static readonly string[] RingShapes = { "Heart", "Star", "Moon", "Bow", "Note" };
        // How each shape is written in the ring's name ("Pink Music Note Promise Ring").
        static readonly string[] RingShapeTitles = { "Heart", "Star", "Moon", "Bow", "Music Note" };
        public static readonly string[] RingColours = { "Pink", "Blue", "Green", "Yellow", "Purple", "Teal", "Red" };

        // The "Object Name" on a ring prefab's Object Authoring, e.g. PromiseRingStarYellow.
        // Must never change once the mod is released: saves reference these names.
        public static string RingObjectName(string shape, string colour) =>
            "PromiseRing" + shape + colour;

        // Any of these counts as "a Promise Ring"; any ring pairs with any other.
        public static readonly string[] RingObjectNames = AllRings(false);

        // Display names, in the same order (a bonded ring is shown as "<owner>'s <name>").
        // Must match the item titles in the setup script: "<Colour> <Shape> Promise Ring".
        public static readonly string[] RingDisplayNames = AllRings(true);

        static string[] AllRings(bool displayNames)
        {
            var names = new string[RingShapes.Length * RingColours.Length];
            int i = 0;
            for (int s = 0; s < RingShapes.Length; s++)
                foreach (var colour in RingColours)
                    names[i++] = displayNames
                        ? colour + " " + RingShapeTitles[s] + " Promise Ring"
                        : RingObjectName(RingShapes[s], colour);
            return names;
        }

        // Milestone 8: internal name of the Keepsake Bench (the WorkbenchDefinition's itemID).
        // Must never change once people have the bench in saves.
        public const string KeepsakeBenchId = "PromiseRingsKeepsakeBench";

        /// <summary>Index of <paramref name="id"/> in <see cref="RingObjectNames"/>, or -1 if it isn't a ring.</summary>
        public static int RingIndex(ObjectID id)
        {
            if (id == ObjectID.None) return -1;
            for (int i = 0; i < RingObjectNames.Length; i++)
                if (API.Authoring.GetObjectID(RingObjectNames[i]) == id) return i;
            return -1;
        }

        // Runs very early, before game content is set up.
        public void EarlyInit()
        {
            Debug.Log($"[PromiseRings] EarlyInit v{Version}");

            // Turns on the game's built-in Quantum Console (opened in game with the
            // console key). Handy for reading our log lines while testing.
            Manager.enableConsole = true;

            // Milestone 3: make the rings usable. CoreLib (a dependency, loaded before us)
            // gives our ring object type its own equipment slot, like a modded tool.
            // EMPTY_PREFAB = CoreLib's plain slot prefab (no placement cursor).
            CoreLibMod.LoadSubmodule(typeof(EquipmentSlotModule));
            EquipmentSlotModule.RegisterEquipmentSlot<PromiseRingSlot>(
                PromiseRingSlot.ObjectTypeId, EquipmentSlotModule.EMPTY_PREFAB, new PromiseRingLogic());
            Debug.Log("[PromiseRings] Registered ring equipment slot");
            if (PromiseRingTeleport.TestMode)
                Debug.LogWarning("[PromiseRings] TEST MODE: dropped rings count as teleport partners, rings are free to craft");

            // Milestone 8: the Keepsake Bench. CoreLib's entity module builds a workbench from
            // every WorkbenchDefinition asset in the mods that depend on it (ours is
            // Workbenches/KeepsakeBench.asset), using the recipe that's in it at that moment.
            if (PromiseRingTeleport.TestMode) MakeKeepsakeBenchFree();
            CoreLibMod.LoadSubmodule(typeof(EntityModule));
            Debug.Log("[PromiseRings] Loaded CoreLib entity module (Keepsake Bench)");
            RegisterKeepsakeBenches();
        }

        // CoreLib 5.0.1 builds our workbenches (EntityModule.AddWorkbenchDefinition) but only
        // registers them with the game when some mod binds an entity to CoreLib's root workbench
        // (InitializeModdedEntities returns before RegisterAuthoringGameObject otherwise). Without
        // that, the bench has no ObjectID: it can't be crafted or spawned. So register our own
        // bench pages here, unless CoreLib already did (it registers all of them in that case).
        // The module builds them synchronously inside LoadSubmodule, as hidden copies of its
        // template prefab, which Resources.FindObjectsOfTypeAll finds.
        // Diagnostic (the bench couldn't be spawned): once the world runs, does the game know the
        // bench, and is it in the game's list of item definitions (EntityAuthoringDataBlocks)?
        public static void LogKeepsakeBenchState()
        {
            Debug.Log($"[PromiseRings] Check: {RingObjectNames[0]} has ObjectID {API.Authoring.GetObjectID(RingObjectNames[0])}, " +
                      $"{KeepsakeBenchId} has ObjectID {API.Authoring.GetObjectID(KeepsakeBenchId)}");
            int blocks = 0;
            foreach (var block in ScriptableData.GetDataBlocks<EntityAuthoringDataBlock>())
            {
                if (block == null) continue;
                var authoring = block.prefab != null ? block.prefab.GetComponent<ObjectAuthoring>() : null;
                var name = authoring != null ? authoring.objectName : null;
                if (name == null || !name.StartsWith(KeepsakeBenchId)) continue;
                blocks++;
                Debug.Log($"[PromiseRings] Check: data block '{block.name}' -> {name}, prefab active {block.prefab.activeSelf}");
            }
            Debug.Log($"[PromiseRings] Check: {blocks} Keepsake Bench data block(s)");
        }

        static void RegisterKeepsakeBenches()
        {
            var all = Resources.FindObjectsOfTypeAll<SupportsCoreLib>();
            if (all.Any(s => s.bindToRootWorkbench))
            {
                Debug.Log("[PromiseRings] CoreLib registers the workbenches itself");
                return;
            }
            foreach (var s in all)
            {
                var authoring = s.GetComponent<ObjectAuthoring>();
                if (authoring == null || authoring.objectName == null || !authoring.objectName.StartsWith(KeepsakeBenchId)) continue;
                API.Authoring.RegisterAuthoringGameObject(s.gameObject);
                Debug.Log($"[PromiseRings] Registered workbench {authoring.objectName}");
            }
        }

        // Test mode: crafting the Keepsake Bench costs nothing (empty ingredient list).
        static void MakeKeepsakeBenchFree()
        {
            foreach (var mod in API.ModLoader.LoadedMods)
            foreach (var bench in mod.Assets.OfType<WorkbenchDefinition>())
            {
                if (bench.itemID != KeepsakeBenchId) continue;
                bench.recipe.Clear();
                Debug.LogWarning("[PromiseRings] TEST MODE: the Keepsake Bench is free to craft");
            }
        }

        // Runs once all mods are loaded.
        public void Init()
        {
            Debug.Log("[PromiseRings] Init - mod loaded");
        }

        // Called for every asset in our mod's bundle as it's loaded.
        public void ModObjectLoaded(Object obj)
        {
            Sweethearts.OnModObjectLoaded(obj);
        }

        public void Update()
        {
        }

        public void Shutdown()
        {
        }
    }
}
