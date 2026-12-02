using CoreLib.Submodule.EquipmentSlot;
using CoreLib.Submodule.EquipmentSlot.Interface;
using PlayerEquipment;
using Unity.Entities;
using Unity.Mathematics;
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
        // 5 minutes; only 10 seconds while TestMode is on, for quicker testing.
        public const float CooldownSeconds = PromiseRingTeleport.TestMode ? 10f : 5 * 60;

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

            // Only the host decides whether the ring fires, because only the host knows who
            // carries the other rings. The cooldown it starts is synced to the player's game.
            if (!sharedData.isServer) return true;

            var self = equipmentAspect.entity;
            if (!lookupData.localTransformLookup.TryGetComponent(self, out var transform)) return true;
            var here = new float2(transform.Position.x, transform.Position.z);

            // Milestone 7: the host's view of this player and the ring in their hand.
            if (!PromiseRingTeleport.TryGetCarrier(self, out var me) || !me.holdsRing) return true;

            // Not bonded yet: this use asks to bond with whoever uses theirs at the same time.
            if (me.heldBond == 0)
            {
                PromiseRingBond.Requests.Enqueue(self);
                return true;
            }

            // Someone else's ring: it only answers to its owner.
            if (PromiseRingBond.Owner(me.heldBond) != me.key)
            {
                PromiseRingTeleport.QueueNotice(self, PromiseRingTeleportRpc.Result.NotYourRing);
                return true;
            }

            if (!PromiseRingTeleport.TryFindPartner(me, out var partner))
            {
                // Partner not here or not carrying their ring: keep the ring ready instead of wasting the cooldown.
                PromiseRingTeleport.QueueNotice(self, PromiseRingTeleportRpc.Result.NoPartner);
                return true;
            }
            if (math.distance(partner.position, here) < PromiseRingTeleport.AlreadyTogetherTiles)
            {
                PromiseRingTeleport.QueueNotice(self, PromiseRingTeleportRpc.Result.AlreadyTogether, partner.name);
                return true;
            }

            global::EquipmentSlot.StartCooldownForItem(in equipmentAspect, sharedData, lookupData, CooldownSeconds);
            PromiseRingTeleport.QueueTeleport(self, partner);
            Debug.Log($"[PromiseRings] Ring used by player entity {self.Index}; going to {partner.name}; cooldown {CooldownSeconds}s");

            return true; // consume the click
        }
    }
}
