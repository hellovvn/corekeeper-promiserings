using CoreLib.Submodule.EquipmentSlot;
using CoreLib.Submodule.EquipmentSlot.Interface;
using PlayerEquipment;
using Unity.Entities;
using UnityEngine;

namespace PromiseRings
{
    /// <summary>
    /// Milestone 3: what happens while a Promise Ring is selected on the hotbar.
    ///
    /// Every tool in Core Keeper has an "equipment slot" that decides what using it does.
    /// The rings get their own slot through CoreLib's EquipmentSlot module: the ring prefabs
    /// carry a <c>ModObjectTypeAuthoring</c> with <see cref="ObjectTypeId"/>, and
    /// <see cref="PromiseRingsMod.EarlyInit"/> registers this slot for that object type.
    ///
    /// This class is the client-side part (how the held ring looks). The behaviour is in
    /// <see cref="PromiseRingLogic"/>, which runs on both the client and the host.
    /// </summary>
    public class PromiseRingSlot : global::EquipmentSlot, IModEquipmentSlot
    {
        // Unique name of the rings' object type. Both rings use it. Must stay the same.
        public const string ObjectTypeId = "PromiseRings:PromiseRing";

        protected override EquipmentSlotType slotType => EquipmentSlotModule.GetEquipmentSlotType<PromiseRingSlot>();

        public ObjectType GetSlotObjectType() => EquipmentSlotModule.GetObjectType(ObjectTypeId);

        // The game only draws held items for its own slot types, so we draw it the same way
        // it draws a plain non-usable item: the item's smallIcon (the held sprite) in hand.
        // (Copied from PlayerController.ActivatePlaceItemSprite, which is private.)
        public void UpdateSlotVisuals(PlayerController controller)
        {
            var held = controller.visuallyEquippedContainedObject;
            var info = PugDatabase.GetObjectInfo(held.objectID, held.variation);
            controller.carryablePlaceItemSprite.gameObject.SetActive(true);
            controller.carryablePlaceItemSprite.sprite = info?.smallIcon;
        }
    }

    /// <summary>
    /// What using (right-clicking) a held Promise Ring does. Runs every tick for every player
    /// holding a ring, on the host and (as prediction) on that player's own client.
    /// CoreLib only calls it while the ring is NOT on cooldown, so we don't check that here.
    /// </summary>
    public class PromiseRingLogic : IEquipmentLogic
    {
        // 5 minutes, per player. Uses the game's own item cooldown, which is saved per player,
        // synced to clients and drawn as the cooldown sweep on the hotbar slot.
        public const float CooldownSeconds = 5 * 60;

        public bool CanUseWhileSitting => false;
        public bool CanUseWhileOnBoat => false;

        public void CreateLookups(ref SystemState state) { }

        public bool Update(
            EquipmentUpdateAspect equipmentAspect,
            EquipmentUpdateSharedData sharedData,
            LookupEquipmentUpdateData lookupData,
            bool interactHeld,
            bool secondInteractHeld,
            bool hasItemInMouse)
        {
            // Right-click = "second interact" (the same button that eats food).
            if (!secondInteractHeld || hasItemInMouse) return false;

            global::EquipmentSlot.StartCooldownForItem(ref equipmentAspect, sharedData, lookupData, CooldownSeconds);

            // Milestone 4 teleports here. For now: just log, once per side.
            // (The client re-runs predicted ticks, so only log the first time it sees this one.)
            if (sharedData.isServer)
                Debug.Log($"[PromiseRings] Ring used by player entity {equipmentAspect.entity.Index} (host); cooldown {CooldownSeconds}s");
            else if (sharedData.isFirstTimeFullyPredictingTick)
                Debug.Log("[PromiseRings] Ring used (client)");

            return true; // consume the click
        }
    }
}
