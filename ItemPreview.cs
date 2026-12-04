using System;
using Il2Cpp;
using MelonLoader;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace TldItemSpawner;

internal sealed class ItemPreview
{
    private readonly MelonLogger.Instance logger;
    private AsyncOperationHandle<GameObject>? prefab;
    private AsyncOperationHandle<Texture2D>? texture;
    private string? selectedKey;
    private string? route;
    private int appliedCondition = -1;
    private bool readPrefab;

    internal ItemPreview(MelonLogger.Instance logger) => this.logger = logger;
    internal Texture2D? Icon { get; private set; }
    internal bool Loading => (prefab is { } asset && !asset.IsDone) || (texture is { } draw && !draw.IsDone);

    internal void Update(CatalogItem? item, int condition)
    {
        if (item is null)
        {
            if (selectedKey is not null || route is not null)
                Clear();
            return;
        }

        string nextRoute = item.Guid.Length > 0 ? item.Guid : item.AssetKey.Length > 0 ? item.AssetKey : item.Key;
        if (selectedKey != item.Key || route != nextRoute)
        {
            Clear();
            selectedKey = item.Key;
            route = nextRoute;
            if (!string.IsNullOrEmpty(route))
            {
                try { prefab = Addressables.LoadAssetAsync<GameObject>((Il2CppSystem.Object)route); }
                catch (Exception error) { LogFailure(error); }
            }
        }

        try
        {
            if ((prefab is not { } asset || asset.IsDone) &&
                (!readPrefab || (item.Primary != Category.Decor && appliedCondition != condition)))
            {
                bool first = !readPrefab;
                readPrefab = true;
                appliedCondition = condition;
                var source = prefab is { Status: AsyncOperationStatus.Succeeded } loaded ? loaded.Result : null;
                if (item.Primary == Category.Decor)
                {
                    var decoration = source == null ? null : source.GetComponent<DecorationItem>();
                    LoadTexture(decoration?.IconReference);
                }
                else
                {
                    var gear = source == null ? null : source.GetComponent<GearItem>();
                    // The game resolves the normal inventory texture even for gear without explicit icon data.
                    Icon = gear == null ? null : Utils.GetInventoryIconTexture(gear, condition);
                    if (Icon == null)
                        Icon = Utils.GetInventoryIconTextureFromPrefabName(item.Key, false);
                    if (Icon == null && first && gear != null)
                        LoadTexture(gear.GearItemData?.CoverFlowMainTexture);
                }
            }
            if (Icon == null && texture is { } draw && draw.IsDone && draw.Status == AsyncOperationStatus.Succeeded)
                Icon = draw.Result;
        }
        catch (Exception error)
        {
            LogFailure(error);
        }
    }

    private void LoadTexture(AssetReferenceTexture2D? reference)
    {
        if (reference != null && reference.RuntimeKeyIsValid())
            texture = Addressables.LoadAssetAsync<Texture2D>(reference.RuntimeKey);
    }

    internal void Clear()
    {
        Icon = null;
        if (texture is { } draw && draw.IsValid())
            Addressables.Release(draw);
        if (prefab is { } asset && asset.IsValid())
            Addressables.Release(asset);
        texture = null;
        prefab = null;
        selectedKey = null;
        route = null;
        readPrefab = false;
        appliedCondition = -1;
    }

    private void LogFailure(Exception error) => logger.Warning($"Could not preview {route}: {error.Message}");
}
