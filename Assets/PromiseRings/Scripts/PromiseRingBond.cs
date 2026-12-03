using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace PromiseRings
{
    /// <summary>
    /// Milestone 7: bonded pairs. A ring is bonded to one owner and one partner, so several
    /// couples can play in one world and each ring only answers to its owner and only leads
    /// to its partner.
    ///
    /// Where the bond lives: on the ring item itself, in the game's per-item extra data
    /// (the "inventory aux data" system pets use for their name). That data is saved with the
    /// world and travels with the item between inventories, chests and the ground.
    ///   - <c>MealsEatenCD.Value</c> (a plain int) holds the bond: owner key in the high 16 bits,
    ///     partner key in the low 16 bits. 0 = not bonded yet.
    ///   - <c>NameCD.Value</c> holds both names, "Alex &amp; Sam" (owner first). The game shows an
    ///     item's NameCD in place of its normal name (PlayerController.GetObjectName), the same
    ///     way it shows a pet's name; <see cref="PromiseRingNames"/> turns it into
    ///     "Alex's Pink Promise Ring" and a "bonded to Sam" line in the description.
    ///
    /// How to bond: both players hold an unbonded ring, stand within <see cref="RangeTiles"/>
    /// of each other and use (right-click) their rings at the same time (within
    /// <see cref="WindowSeconds"/> of each other). The host does it all.
    /// </summary>
    public static class PromiseRingBond
    {
        // How close the two players must stand to bond (tiles).
        public const float RangeTiles = 5f;

        // How close in time the two clicks must be (seconds). Holding right-click counts as
        // clicking every moment it is held.
        public const double WindowSeconds = 1.5;

        // Partner key used for a dropped ring in test mode (no real player has it).
        public const uint TestKey = 0xFFFF;

        /// <summary>A player's 16-bit key, from their character's saved GUID. Never 0 or <see cref="TestKey"/>.</summary>
        public static uint PlayerKey(Unity.Entities.Hash128 guid) => math.hash(guid.Value) % 0xFFFDu + 1u;

        public static int Pack(uint owner, uint partner) => (int)((owner << 16) | (partner & 0xFFFF));
        public static uint Owner(int bond) => ((uint)bond >> 16) & 0xFFFF;
        public static uint Partner(int bond) => (uint)bond & 0xFFFF;

        /// <summary>The ring's bond, or 0 if it has none. Host only (main thread).</summary>
        public static int Read(EntityManager em, in InventoryAuxDataSystemDataCD aux, in ContainedObjectsBuffer item)
        {
            if (item.auxDataIndex <= 0) return 0;
            return InventoryAuxDataSystemExtensions.TryGetExtraInventoryData(aux, em, item.auxDataIndex, out MealsEatenCD bond)
                ? bond.Value
                : 0;
        }

        /// <summary>Bonds the ring at <paramref name="slot"/> of <paramref name="holder"/>'s inventory. Host only (main thread).</summary>
        public static bool Write(EntityManager em, InventoryAuxDataSystemDataCD aux, Entity holder, int slot,
            ObjectID expected, uint owner, uint partner, string displayName)
        {
            if (!em.Exists(holder) || !em.HasBuffer<ContainedObjectsBuffer>(holder)) return false;
            var buffer = em.GetBuffer<ContainedObjectsBuffer>(holder);
            if (slot < 0 || slot >= buffer.Length || buffer[slot].objectID != expected) return false;
            int index = buffer[slot].auxDataIndex;

            var name = new FixedString64Bytes();
            name.CopyFromTruncated(displayName);
            InventoryAuxDataSystemExtensions.SetOrAllocateComponentData(aux, em, ref index, new MealsEatenCD { Value = Pack(owner, partner) });
            InventoryAuxDataSystemExtensions.SetOrAllocateComponentData(aux, em, ref index, new NameCD { Value = name });

            // Allocating may have created entities, which invalidates the buffer: fetch it again.
            buffer = em.GetBuffer<ContainedObjectsBuffer>(holder);
            var item = buffer[slot];
            item.auxDataIndex = index;
            buffer[slot] = item;
            return true;
        }

        // ---- requests from the ring logic (which CoreLib may run in a job) --------------

        internal static readonly ConcurrentQueue<Entity> Requests = new ConcurrentQueue<Entity>();

        internal static void Reset()
        {
            while (Requests.TryDequeue(out _)) { }
        }

        /// <summary>Host side: pairs up players who use unbonded rings together.</summary>
        internal sealed class Host
        {
            readonly Dictionary<Entity, double> lastUse = new Dictionary<Entity, double>();

            public void Clear() => lastUse.Clear();

            public void Update(EntityManager em, InventoryAuxDataSystemDataCD aux, List<PromiseRingTeleport.Carrier> carriers,
                PromiseRingEffectsHost effects, double now)
            {
                var users = new HashSet<Entity>();
                while (Requests.TryDequeue(out var player)) users.Add(player);
                foreach (var player in users) lastUse[player] = now;

                var bonded = new HashSet<Entity>();
                foreach (var player in users)
                {
                    if (bonded.Contains(player)) continue;
                    int me = Find(carriers, player);
                    if (me < 0 || !carriers[me].HoldsUnbondedRing) continue;
                    var a = carriers[me];

                    // Someone else holding an unbonded ring who used it just now (or, in test
                    // mode, an unbonded ring lying on the ground).
                    int best = -1;
                    float bestDistance = float.MaxValue;
                    bool someoneTooFar = false;
                    for (int i = 0; i < carriers.Count; i++)
                    {
                        var b = carriers[i];
                        if (i == me || !b.HoldsUnbondedRing || bonded.Contains(b.player)) continue;
                        bool isDropped = b.player == Entity.Null;
                        if (!isDropped && !(lastUse.TryGetValue(b.player, out var t) && now - t <= WindowSeconds)) continue;
                        float d = math.distance(a.position, b.position);
                        if (d > RangeTiles) { someoneTooFar = true; continue; }
                        if (d < bestDistance) { bestDistance = d; best = i; }
                    }

                    if (best < 0)
                    {
                        PromiseRingTeleport.QueueNotice(player, someoneTooFar
                            ? PromiseRingTeleportRpc.Result.BondTooFar
                            : PromiseRingTeleportRpc.Result.BondWaiting);
                        continue;
                    }

                    var other = carriers[best];
                    if (!Bond(em, aux, a, other)) continue;
                    bonded.Add(player);
                    lastUse.Remove(player);
                    if (other.player != Entity.Null)
                    {
                        bonded.Add(other.player);
                        lastUse.Remove(other.player);
                    }
                    effects.OnBonded(em, a.position3, other.position3);
                }

                // Forget old clicks.
                var stale = new List<Entity>();
                foreach (var kv in lastUse)
                    if (now - kv.Value > WindowSeconds) stale.Add(kv.Key);
                foreach (var e in stale) lastUse.Remove(e);
            }

            double nextNameRefresh;

            /// <summary>
            /// Once a second: keeps the names on bonded rings up to date (a renamed character, or
            /// rings bonded before names were read correctly). A ring's owner name comes from the
            /// player carrying it; the partner name from the partner if they're in the world.
            /// </summary>
            public void RefreshNames(EntityManager em, InventoryAuxDataSystemDataCD aux, List<PromiseRingTeleport.Carrier> carriers,
                Func<ObjectID, bool> isRing, double now)
            {
                if (now < nextNameRefresh) return;
                nextNameRefresh = now + 1.0;

                foreach (var c in carriers)
                {
                    if (!em.Exists(c.holder) || !em.HasBuffer<ContainedObjectsBuffer>(c.holder)) continue;
                    var inventory = em.GetBuffer<ContainedObjectsBuffer>(c.holder, true);
                    for (int i = 0; i < inventory.Length; i++)
                    {
                        var item = inventory[i];
                        if (!isRing(item.objectID) || item.auxDataIndex <= 0) continue;
                        int bond = Read(em, aux, item);
                        if (bond == 0 || Owner(bond) != c.key) continue; // only the owner's own rings
                        if (!InventoryAuxDataSystemExtensions.TryGetExtraInventoryData(aux, em, item.auxDataIndex, out NameCD stored)) continue;

                        TryParseNames(stored.Value.ToString(), out var ownerName, out var partnerName);
                        // The owner's name comes from the owner carrying it. A ring on the ground
                        // keeps its stored name (unless it's the test partner's).
                        if (c.key == TestKey) ownerName = "Test";
                        else if (c.player != Entity.Null) ownerName = c.name.ToString();
                        else if (ownerName == null) continue;
                        uint partnerKey = Partner(bond);
                        if (partnerKey == TestKey) partnerName = "Test";
                        else
                            foreach (var p in carriers)
                                if (p.player != Entity.Null && p.key == partnerKey) { partnerName = p.name.ToString(); break; }

                        string wanted = NamesText(ownerName, partnerName ?? "Player");
                        if (wanted == stored.Value.ToString()) continue;
                        var name = new FixedString64Bytes();
                        name.CopyFromTruncated(wanted);
                        int index = item.auxDataIndex; // already allocated, so no new entities
                        InventoryAuxDataSystemExtensions.SetOrAllocateComponentData(aux, em, ref index, new NameCD { Value = name });
                        Debug.Log($"[PromiseRings] Ring name updated to \"{wanted}\"");
                        inventory = em.GetBuffer<ContainedObjectsBuffer>(c.holder, true);
                    }
                }
            }

            static int Find(List<PromiseRingTeleport.Carrier> carriers, Entity player)
            {
                for (int i = 0; i < carriers.Count; i++)
                    if (carriers[i].player == player) return i;
                return -1;
            }

            static bool Bond(EntityManager em, InventoryAuxDataSystemDataCD aux, PromiseRingTeleport.Carrier a, PromiseRingTeleport.Carrier b)
            {
                uint keyA = a.key, keyB = b.player == Entity.Null ? TestKey : b.key;
                string nameA = a.name.ToString(), nameB = b.player == Entity.Null ? "Test" : b.name.ToString();

                // Stored as "<owner> & <partner>"; shown as "<owner>'s Pink Promise Ring" plus a
                // "bonded to" line in the description (PromiseRingNames).
                if (!Write(em, aux, a.holder, a.heldSlot, a.heldObject, keyA, keyB, NamesText(nameA, nameB)))
                {
                    Debug.LogWarning($"[PromiseRings] Bond: couldn't write {nameA}'s ring (slot {a.heldSlot})");
                    return false;
                }
                if (!Write(em, aux, b.holder, b.heldSlot, b.heldObject, keyB, keyA, NamesText(nameB, nameA)))
                {
                    Debug.LogWarning($"[PromiseRings] Bond: couldn't write {nameB}'s ring (slot {b.heldSlot})");
                    return false;
                }

                Debug.Log($"[PromiseRings] Bonded {nameA} (key {keyA}) and {nameB} (key {keyB})");
                PromiseRingTeleport.QueueNotice(a.player, PromiseRingTeleportRpc.Result.Bonded, b.player == Entity.Null ? (FixedString32Bytes)nameB : b.name, force: true);
                if (b.player != Entity.Null)
                    PromiseRingTeleport.QueueNotice(b.player, PromiseRingTeleportRpc.Result.Bonded, a.name, force: true);
                return true;
            }
        }

        // ---- the names stored on a bonded ring ------------------------------------------

        // Online names are at most 29 bytes, so "<owner> & <partner>" always fits the 61 bytes of NameCD.
        const string NameSeparator = " & ";

        public static string NamesText(string owner, string partner) => owner + NameSeparator + partner;

        public static bool TryParseNames(string text, out string owner, out string partner)
        {
            owner = partner = null;
            if (string.IsNullOrEmpty(text)) return false;
            int at = text.IndexOf(NameSeparator, System.StringComparison.Ordinal);
            if (at < 0) return false;
            owner = text.Substring(0, at);
            partner = text.Substring(at + NameSeparator.Length);
            // Rings bonded by the first build in a solo world have an empty name.
            if (owner.Length == 0) owner = "Player";
            if (partner.Length == 0) partner = "Player";
            return true;
        }
    }
}
