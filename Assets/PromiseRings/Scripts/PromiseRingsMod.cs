using System.Linq;
using CoreLib;
using CoreLib.Submodule.Entity;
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
        public const string Version = "0.8.0";

        // Must match the "Object Name" on each ring prefab's Object Authoring.
        // Any of these counts as "a Promise Ring" (pink and blue pair with each other).
        // (Internal IDs keep their original "FriendshipRing" names so existing rings stay valid.)
        public static readonly string[] RingObjectNames = { "FriendshipRingPink", "FriendshipRingBlue" };

        // Display names, in the same order (a bonded ring is shown as "<owner>'s <name>").
        public static readonly string[] RingDisplayNames = { "Pink Promise Ring", "Blue Promise Ring" };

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
                Debug.LogWarning("[PromiseRings] TEST MODE: dropped rings count as teleport partners");

            // Milestone 8: the Keepsake Bench. CoreLib's entity module builds a workbench from
            // every WorkbenchDefinition asset in the mods that depend on it (ours is
            // Workbenches/KeepsakeBench.asset), using the recipe that's in it at that moment.
            if (PromiseRingTeleport.TestMode) MakeKeepsakeBenchFree();
            CoreLibMod.LoadSubmodule(typeof(EntityModule));
            Debug.Log("[PromiseRings] Loaded CoreLib entity module (Keepsake Bench)");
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
