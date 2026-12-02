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
    private string? route;
    private int appliedCondition = -1;
    private bool readPrefab;

    internal ItemPreview(MelonLogger.Instance logger) => this.logger = logger;
    internal Texture2D? Icon { get; private set; }
    internal bool Loading => (prefab is { } asset && !asset.IsDone) || (texture is { } draw && !draw.IsDone);

    internal void Update(CatalogItem? item, int condition)
    {
        string? nextRoute = item == null ? null : item.Guid.Length > 0 ? item.Guid : item.AssetKey;
        if (route != nextRoute)
        {
            Clear();
            route = nextRoute;
            if (!string.IsNullOrEmpty(route))
            {
                try { prefab = Addressables.LoadAssetAsync<GameObject>((Il2CppSystem.Object)route); }
                catch (Exception error) { LogFailure(error); }
            }
        }

        try
        {
            if (prefab is { } asset && asset.IsDone && asset.Status == AsyncOperationStatus.Succeeded &&
                asset.Result != null && (!readPrefab || (item?.Primary != Category.Decor && appliedCondition != condition)))
            {
                bool first = !readPrefab;
                readPrefab = true;
                appliedCondition = condition;
                if (item?.Primary == Category.Decor)
                {
                    var decoration = asset.Result.GetComponent<DecorationItem>();
                    LoadTexture(decoration?.IconReference);
                }
                else
                {
                    var gear = asset.Result.GetComponent<GearItem>();
                    var data = gear == null ? null : gear.GearItemData;
                    var iconData = data == null ? null : data.IconData;
                    var icon = iconData == null ? null : iconData.GetInventoryIcon(condition / 100f);
                    if (icon != null)
                        Icon = icon;
                    else if (first && data != null)
                        LoadTexture(data.CoverFlowMainTexture);
                }
            }
            if (Icon == null && texture is { } draw && draw.IsDone && draw.Status == AsyncOperationStatus.Succeeded)
                Icon = draw.Result;
        }
        catch (Exception error)
        {
            string? failedRoute = route;
            Clear();
            route = failedRoute;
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
        route = null;
        readPrefab = false;
        appliedCondition = -1;
    }

    private void LogFailure(Exception error) => logger.Warning($"Could not preview {route}: {error.Message}");
}
