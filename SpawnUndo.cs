using System;
using System.Collections.Generic;
using HarmonyLib;
using Il2Cpp;
using Il2CppTLD.Placement;
using MelonLoader;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace TldItemSpawner;

internal sealed class SpawnUndo
{
    private IReadOnlyList<PlacedItem> lastBatch = Array.Empty<PlacedItem>();

    internal static SpawnUndo? Current { get; set; }
    internal bool Available => lastBatch.Count > 0;

    internal void Remember(IReadOnlyList<PlacedItem> items)
    {
        if (items.Count > 0)
            lastBatch = items;
    }

    internal void Clear() => lastBatch = Array.Empty<PlacedItem>();

    internal UndoSummary Apply(MelonLogger.Instance logger)
    {
        var batch = lastBatch;
        Clear();
        int removed = 0;
        int total = 0;
        for (int i = batch.Count - 1; i >= 0; i--)
        {
            var entry = batch[i];
            total += entry.Units;
            try
            {
                if (entry.TryRemove())
                    removed += entry.Units;
            }
            catch (Exception error)
            {
                logger.Warning($"Could not undo a spawned item: {error.Message}");
            }
        }
        return new UndoSummary(removed, total - removed);
    }

    private void MarkHandled(GameObject? item)
    {
        if (item == null)
            return;
        foreach (var entry in lastBatch)
        {
            if (entry.Object == item)
                entry.Handled = true;
        }
    }

    [HarmonyPatch(typeof(Inventory), nameof(Inventory.AddGear), typeof(GearItem), typeof(bool))]
    private static class GearPickup
    {
        private static void Prefix(GearItem __0) => Current?.MarkHandled(__0?.gameObject);
    }

    [HarmonyPatch(typeof(DecorationItem), nameof(DecorationItem.OnPickup))]
    private static class DecorationPickup
    {
        private static void Prefix(DecorationItem __instance) => Current?.MarkHandled(__instance.gameObject);
    }

    [HarmonyPatch(typeof(PlayerManager), nameof(PlayerManager.StartPlaceMesh), typeof(GameObject), typeof(float),
        typeof(PlaceMeshFlags), typeof(PlaceMeshRules))]
    private static class PlacementStarted
    {
        private static void Postfix(GameObject __0, bool __result)
        {
            if (__result)
                Current?.MarkHandled(__0);
        }
    }

    internal sealed class PlacedItem
    {
        private readonly GearItem? gear;
        private readonly DecorationItem? decoration;
        private readonly Transform parent;
        private readonly Vector3 position;
        private readonly Quaternion rotation;
        private readonly int childCount;
        private readonly bool wasPickedUp;
        private readonly bool wasInContainer;

        internal PlacedItem(GearItem item, int units) : this(item.gameObject, units)
        {
            gear = item;
            wasPickedUp = item.m_BeenInPlayerInventory;
            wasInContainer = item.m_BeenInContainer;
        }

        internal PlacedItem(DecorationItem item) : this(item.gameObject, 1) => decoration = item;

        private PlacedItem(GameObject item, int units)
        {
            Object = item;
            Units = units;
            var transform = item.transform;
            parent = transform.parent;
            position = transform.position;
            rotation = transform.rotation;
            childCount = transform.childCount;
        }

        internal GameObject Object { get; }
        internal int Units { get; }
        internal bool Handled { get; set; }

        internal bool TryRemove()
        {
            if (Handled || Object == null || !Object.activeInHierarchy)
                return false;
            var transform = Object.transform;
            if (transform.parent != parent || transform.childCount != childCount ||
                (transform.position - position).sqrMagnitude > 0.0016f || Quaternion.Angle(rotation, transform.rotation) > 4f)
                return false;

            var inventory = GameManager.GetInventoryComponent();
            if (inventory == null || Object.GetComponentInChildren<Container>(true) is { } container && !container.IsEmpty())
                return false;

            if (gear != null && !gear.m_InPlayerInventory && !gear.IsInsideContainer() &&
                gear.m_BeenInPlayerInventory == wasPickedUp && gear.m_BeenInContainer == wasInContainer &&
                !gear.IsAttachedToPlacePoint() && !inventory.GameObjectInInventory(Object) &&
                (gear.GetStackableItem()?.m_Units ?? 1) == Units)
            {
                GearManager.DestroyGearObject(gear);
                return true;
            }

            if (decoration == null || decoration.HasChildren() || inventory.DecorationInInventory(decoration))
                return false;
            if (!Addressables.ReleaseInstance(Object))
                UnityEngine.Object.Destroy(Object);
            return true;
        }
    }
}

internal sealed record UndoSummary(int Removed, int Skipped);
