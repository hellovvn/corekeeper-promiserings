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
        public const string Version = "0.6.0";

        // Must match the "Object Name" on each ring prefab's Object Authoring.
        // Any of these counts as "a Promise Ring" (pink and blue pair with each other).
        // (Internal IDs keep their original "FriendshipRing" names so existing rings stay valid.)
        public static readonly string[] RingObjectNames = { "FriendshipRingPink", "FriendshipRingBlue" };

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
            KindredSpirits.OnModObjectLoaded(obj);
        }

        public void Update()
        {
            // Milestone 6: once the game's UI exists, give the buff bar our icon.
            KindredSpirits.TryInstallIcon();
        }

        public void Shutdown()
        {
        }
    }
}
