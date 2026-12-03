using CoreLib;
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
        public const string Version = "0.7.0";

        // Every stone shape comes in every colour (30 rings). Must match the setup script
        // (PromiseRingsSetup.Setup.ItemName) and the sprite names from
        // tools/make_ring_perspective.py --install.
        public static readonly string[] RingShapes = { "Heart", "Star", "Moon", "Bow", "Note" };
        public static readonly string[] RingColours = { "Pink", "Blue", "Green", "Yellow", "Purple", "Teal" };

        // The "Object Name" on a ring prefab's Object Authoring. The pink and blue hearts keep
        // their original "FriendshipRing" IDs so rings already in saves stay valid.
        public static string RingObjectName(string shape, string colour) =>
            shape == "Heart" && (colour == "Pink" || colour == "Blue")
                ? "FriendshipRing" + colour
                : "PromiseRing" + shape + colour;

        // Any of these counts as "a Promise Ring"; any ring pairs with any other.
        public static readonly string[] RingObjectNames = AllRingObjectNames();

        static string[] AllRingObjectNames()
        {
            var names = new string[RingShapes.Length * RingColours.Length];
            int i = 0;
            foreach (var shape in RingShapes)
                foreach (var colour in RingColours)
                    names[i++] = RingObjectName(shape, colour);
            return names;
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
