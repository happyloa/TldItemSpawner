using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Il2Cpp;
using Il2CppInterop.Runtime;
using Il2CppTLD.AddressableAssets;
using Il2CppTLD.Gear;
using MelonLoader;
using MelonLoader.Utils;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceLocations;

namespace TldItemSpawner;

internal enum Category
{
    All, Fire, Medicine, Clothing, Food, Tools, Materials, Decor, Other,
    Plants, Hides, Weapons, Ammo, Protective, Accessories, Containers, Collectibles, Unique
}

internal sealed record CatalogItem(string Key, string Name, string EnglishName, string Guid,
    Category Primary, Category Detail, bool HasCondition, string AssetKey = "",
    float? WeightKg = null, GearFilterDetails? Filters = null, ItemSource Source = ItemSource.Unknown)
{
    private string Id => Key.ToLowerInvariant();
    internal bool IsUnique => Id is "gear_camera" or "gear_technicalbackpack" or "gear_ballisticvest" or
        "gear_riflescabbarda" or "gear_handheldshortwave" || Id.Contains("recipecard") || Id.Contains("blueprintcard");

    internal string SearchAliases => Id switch
    {
        "gear_camera" => "instant camera polaroid 拍立得 即影即有相機 即時相機",
        "gear_technicalbackpack" => "technical pack technical backpack 科技背包 技術背包",
        "gear_riflescabbarda" => "rifle holster scabbard 槍套 步槍套",
        "gear_ballisticvest" => "ballistic vest 防彈背心",
        _ when Id.Contains("recipecard") => "recipe card 食譜 食譜卡",
        _ when Id.Contains("insulatedflask") => "insulated flask thermos 保溫瓶 保溫壺",
        _ => ""
    };

    internal bool AppearsIn(Category category) => category == Category.All || category == Primary ||
        category == Detail || (category == Category.Unique && IsUnique);
}

internal sealed class ItemCatalog
{
    private enum PrefabWork { ExtraGear, Decoration, FilterDetails }
    private const int LoadConcurrency = 12;
    private static readonly string[] PlantPrefixes =
    {
        "acorn", "birchbark", "birchsapling", "burdock", "cattail", "lichen", "maplesapling",
        "oldmansbeard", "reishimushroom", "rosehip", "resin", "spruceresin"
    };
    private static readonly string[] HidePrefixes =
    {
        "bearhide", "cougarhide", "cougarpelt", "deerhide", "leather", "moosehide",
        "rabbitpelt", "wolfpelt", "ptarmiganfeather", "gut", "curedgut", "driedgut"
    };
    private static readonly string[] WeaponPrefixes =
    {
        "bearSpear", "bow", "flaregun", "hunterknife", "huntingknife", "knife", "noisemaker",
        "revolver", "rifle", "shotgun", "sportbow", "survivalbow", "woodwrightsbow"
    };

    private readonly MelonLogger.Instance logger;
    private readonly CatalogSources sources;
    private readonly Queue<IResourceLocation> pending = new();
    private readonly Queue<string> pendingDecor = new();
    private readonly Queue<(string Key, IResourceLocation Location)> pendingGearPrefabs = new();
    private readonly Queue<CatalogItem> pendingDetails = new();
    private readonly List<AsyncOperationHandle<GearItemData>> loading = new();
    private readonly List<(string Key, string AssetKey, PrefabWork Work, AsyncOperationHandle<GameObject> Handle)> loadingPrefabs = new();
    private readonly Dictionary<string, CatalogItem> items = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> unavailableDecor = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> requestedDetailItems = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> loadingDetailItems = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<Category> requestedCategories = new();
    private int failures;
    private int detailFailures;
    private int missingPrefabReferences;
    private string? language;
    private List<IntPtr> resourceLocators = new();
    private bool scanned;
    private bool hadPendingBaseWork;
    private bool hadPendingDetailWork;

    internal ItemCatalog(MelonLogger.Instance logger)
    {
        this.logger = logger;
        sources = new CatalogSources(MelonEnvironment.GameRootDirectory, Application.streamingAssetsPath, logger);
    }
    internal IEnumerable<CatalogItem> Items => items.Values;
    internal int Count => items.Count;
    internal int Revision { get; private set; }
    internal bool IsReady => scanned && pending.Count == 0 && loading.Count == 0 && pendingDecor.Count == 0 &&
        pendingGearPrefabs.Count == 0 && loadingPrefabs.All(load => load.Work == PrefabWork.FilterDetails);

    internal void Scan()
    {
        string currentLanguage = Localization.Language ?? "";
        var currentLocators = new List<IntPtr>();
        var locators = Addressables.ResourceLocators.GetEnumerator();
        try
        {
            var iterator = locators.Cast<Il2CppSystem.Collections.IEnumerator>();
            while (iterator.MoveNext())
                currentLocators.Add(locators.Current.Pointer);
        }
        finally
        {
            locators.TryCast<Il2CppSystem.IDisposable>()?.Dispose();
        }
        if (scanned && language == currentLanguage && resourceLocators.SequenceEqual(currentLocators))
        {
            RetryUnavailableDecor();
            return;
        }

        Cancel();
        items.Clear();
        requestedDetailItems.Clear();
        failures = 0;
        detailFailures = 0;
        missingPrefabReferences = 0;
        Revision++;
        language = currentLanguage;
        resourceLocators = currentLocators;

        var seenLocations = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var locations = new Il2CppSystem.Collections.Generic.List<IResourceLocation>();
        AssetHelper.FindAllAssetLocations(Il2CppType.Of<GearItemData>(), locations);
        for (int i = 0; i < locations.Count; i++)
        {
            IResourceLocation location = locations[i];
            if (seenLocations.Add(location.PrimaryKey))
                pending.Enqueue(location);
        }
        var seenGearPrefabs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var prefabs = new Il2CppSystem.Collections.Generic.List<IResourceLocation>();
        AssetHelper.FindAllAssetLocations(Il2CppType.Of<GameObject>(), prefabs);
        for (int i = 0; i < prefabs.Count; i++)
        {
            var location = prefabs[i];
            string key = Path.GetFileNameWithoutExtension(location.InternalId);
            if (!IsGearKey(key))
                key = location.PrimaryKey;
            if (IsGearKey(key) && seenGearPrefabs.Add(location.InternalId))
                pendingGearPrefabs.Enqueue((key, location));
        }
        try
        {
            var decorList = DecorationItemVerificationList.Load();
            var references = decorList?.m_DecorationPrefabs;
            if (references != null)
            {
                var seenDecor = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < references.Count; i++)
                {
                    var reference = references[i];
                    if (reference != null && reference.RuntimeKeyIsValid() && seenDecor.Add(reference.AssetGUID))
                    {
                        if (AssetHelper.ValidateKey<GameObject>(reference.AssetGUID))
                            pendingDecor.Enqueue(reference.AssetGUID);
                        else
                            unavailableDecor.Add(reference.AssetGUID);
                    }
                }
            }
        }
        catch (Exception error)
        {
            LogCatalogFailure(error);
        }
        scanned = true;
        hadPendingBaseWork |= !IsReady;
    }

    private void RetryUnavailableDecor()
    {
        if (unavailableDecor.Count == 0)
            return;
        foreach (string guid in unavailableDecor.ToArray())
        {
            if (!AssetHelper.ValidateKey<GameObject>(guid))
                continue;
            unavailableDecor.Remove(guid);
            pendingDecor.Enqueue(guid);
            hadPendingBaseWork = true;
        }
    }

    internal void RequestDetails(Category category)
    {
        if (!ItemFilters.UsesPrefab(category) || !requestedCategories.Add(category))
            return;
        foreach (var item in items.Values)
        {
            if (item.AppearsIn(category))
                QueueDetails(item);
        }
    }

    internal bool DetailsPending(Category category) => loadingDetailItems.Any(key =>
        items.TryGetValue(key, out var item) && item.AppearsIn(category));

    internal void Update()
    {
        if (!scanned || (!hadPendingBaseWork && !hadPendingDetailWork))
            return;

        for (int i = loading.Count - 1; i >= 0; i--)
        {
            var handle = loading[i];
            if (!handle.IsDone)
                continue;

            loading.RemoveAt(i);
            try
            {
                if (handle.Status == AsyncOperationStatus.Succeeded && handle.Result != null)
                    Add(handle.Result);
                else
                    failures++;
            }
            catch (Exception error)
            {
                LogCatalogFailure(error);
            }
            finally
            {
                if (handle.IsValid())
                    Addressables.Release(handle);
            }
        }
        for (int i = loadingPrefabs.Count - 1; i >= 0; i--)
        {
            var (key, assetKey, work, handle) = loadingPrefabs[i];
            if (!handle.IsDone)
                continue;

            loadingPrefabs.RemoveAt(i);
            if (work == PrefabWork.FilterDetails)
                loadingDetailItems.Remove(key);
            try
            {
                if (handle.Status != AsyncOperationStatus.Succeeded || handle.Result == null)
                    throw new InvalidOperationException($"Asset unavailable: {key}");
                if (work == PrefabWork.Decoration)
                {
                    var decor = handle.Result.GetComponent<DecorationItem>();
                    if (decor != null)
                        AddDecor(assetKey, handle.Result.name, decor);
                }
                else if (work == PrefabWork.ExtraGear)
                {
                    var gear = handle.Result.GetComponent<GearItem>();
                    if (gear != null)
                        AddPrefab(key, assetKey, gear);
                }
                else if (items.TryGetValue(key, out var item))
                {
                    items[key] = item with { Filters = ItemFilters.Read(item, handle.Result) };
                    Revision++;
                }
            }
            catch (Exception error)
            {
                if (work == PrefabWork.FilterDetails)
                    LogDetailFailure(key, error.Message);
                else
                {
                    if (work == PrefabWork.Decoration)
                        unavailableDecor.Add(assetKey);
                    LogCatalogFailure(error);
                }
            }
            finally
            {
                if (handle.IsValid())
                    Addressables.Release(handle);
            }
        }

        int starts = 0;
        while (loading.Count + loadingPrefabs.Count < LoadConcurrency && starts++ < LoadConcurrency)
        {
            try
            {
                if (pending.Count > 0)
                    loading.Add(Addressables.LoadAssetAsync<GearItemData>(pending.Dequeue()));
                else if (loading.Count > 0)
                    break;
                else if (pendingDetails.TryDequeue(out var item))
                {
                    string key = item.Guid.Length > 0 ? item.Guid : item.AssetKey;
                    try
                    {
                        loadingPrefabs.Add((item.Key, key, PrefabWork.FilterDetails,
                            Addressables.LoadAssetAsync<GameObject>((Il2CppSystem.Object)key)));
                    }
                    catch (Exception error)
                    {
                        loadingDetailItems.Remove(item.Key);
                        LogDetailFailure(item.Key, error.Message);
                    }
                }
                else if (pendingGearPrefabs.TryDequeue(out var prefab))
                {
                    if (!items.ContainsKey(prefab.Key))
                        loadingPrefabs.Add((prefab.Key, prefab.Location.PrimaryKey, PrefabWork.ExtraGear,
                            Addressables.LoadAssetAsync<GameObject>(prefab.Location)));
                }
                else if (pendingDecor.TryDequeue(out var guid))
                {
                    try
                    {
                        loadingPrefabs.Add((guid, guid, PrefabWork.Decoration, Addressables.LoadAssetAsync<GameObject>((Il2CppSystem.Object)guid)));
                    }
                    catch
                    {
                        unavailableDecor.Add(guid);
                        throw;
                    }
                }
                else
                    break;
            }
            catch (Exception error)
            {
                LogCatalogFailure(error);
            }
        }

        if (hadPendingBaseWork && IsReady)
        {
            hadPendingBaseWork = false;
            int decorations = items.Values.Count(item => item.Primary == Category.Decor);
            int recipes = items.Values.Count(item => item.Key.StartsWith("GEAR_RecipeCard", StringComparison.OrdinalIgnoreCase));
            logger.Msg($"Catalog ready: {Count - decorations} gear items, {decorations} decorations, " +
                $"{missingPrefabReferences + unavailableDecor.Count} unavailable prefab references, {failures} load failures. " +
                $"Unique item checks: camera={items.ContainsKey("GEAR_Camera")}, recipe cards={recipes}, " +
                $"technical backpack={items.ContainsKey("GEAR_TechnicalBackpack")}, rifle holster={items.ContainsKey("GEAR_RifleScabbardA")}.");
        }
        if (hadPendingDetailWork && loadingDetailItems.Count == 0)
        {
            hadPendingDetailWork = false;
            int foodsWithCalories = items.Values.Count(item => item.Filters?.Food?.Calories != null);
            int selections = items.Values.Count(item => item.Filters != null && item.Primary != Category.Decor);
            logger.Msg($"Filter details ready: {selections} gear items inspected, {foodsWithCalories} with calorie data, " +
                $"{detailFailures} filter detail load failures.");
        }
    }

    internal void Cancel()
    {
        foreach (var handle in loading)
        {
            if (handle.IsValid())
                Addressables.Release(handle);
        }
        loading.Clear();
        foreach (var (_, _, _, handle) in loadingPrefabs)
        {
            if (handle.IsValid())
                Addressables.Release(handle);
        }
        loadingPrefabs.Clear();
        pendingDecor.Clear();
        unavailableDecor.Clear();
        pendingGearPrefabs.Clear();
        pendingDetails.Clear();
        loadingDetailItems.Clear();
        pending.Clear();
        hadPendingBaseWork = false;
        hadPendingDetailWork = false;
        scanned = false;
    }

    internal bool TryFind(string key, out CatalogItem? item) => items.TryGetValue(key, out item);

    internal bool HasPendingSpawnItems(IReadOnlyList<SpawnLine> lines) =>
        !IsReady && lines.Any(line => !TryResolveSpawn(line.Key, out _));

    internal bool TryResolveSpawn(string key, out CatalogItem? item)
    {
        if (TryFind(key, out item))
            return true;
        if (!IsGearKey(key) || !sources.TryResolve(key, out var source))
            return false;
        item = new CatalogItem(key, key, key, "", Category.Other, Category.All, true, Source: source);
        return true;
    }

    internal static bool IsGearKey(string text)
    {
        if (text.Length <= 5 || !text.StartsWith("GEAR_", StringComparison.OrdinalIgnoreCase))
            return false;
        foreach (char character in text)
        {
            if (!(character is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9' or '_' or '-'))
                return false;
        }
        return true;
    }

    private void Add(GearItemData data)
    {
        var reference = data.PrefabReference;
        if (reference == null || !reference.RuntimeKeyIsValid())
            return;
        if (!sources.TryResolve(reference.AssetGUID, out var source))
        {
            missingPrefabReferences++;
            return;
        }

        string key = ConsoleManager.GetGearName(data);
        if (string.IsNullOrWhiteSpace(key))
            key = data.name;
        if (key.StartsWith("GearItemData_", StringComparison.OrdinalIgnoreCase))
            key = key[13..];
        if (key.StartsWith("Data_", StringComparison.OrdinalIgnoreCase))
            key = key[5..];
        if (!key.StartsWith("GEAR_", StringComparison.OrdinalIgnoreCase))
            key = "GEAR_" + key;

        string displayName = data.DisplayName;
        string englishName = string.IsNullOrEmpty(data.DisplayNameLocID)
            ? ""
            : Localization.GetForFallbackLanguage(data.DisplayNameLocID);
        if (string.IsNullOrWhiteSpace(displayName) || displayName == data.DisplayNameLocID)
            displayName = key;

        var item = new CatalogItem(key, displayName, englishName ?? "", reference.AssetGUID,
            GetPrimaryCategory(data), GetDetailCategory(key), data.MaxHP > 0f,
            WeightKg: data.BaseWeightKG.ToQuantity(1f), Source: source);
        if (items.TryAdd(key, item))
        {
            Revision++;
            if (requestedCategories.Any(item.AppearsIn))
                QueueDetails(item);
        }
    }

    private void AddPrefab(string key, string assetKey, GearItem gear)
    {
        var data = gear.GearItemData;
        var reference = data == null ? null : data.PrefabReference;
        string guid = reference != null && reference.RuntimeKeyIsValid() &&
            string.Equals(key, ConsoleManager.GetGearName(data), StringComparison.OrdinalIgnoreCase)
                ? reference.AssetGUID : "";
        string name = data == null ? "" : data.DisplayName;
        if (string.IsNullOrWhiteSpace(name) || name == data?.DisplayNameLocID)
            name = key;
        string locId = data == null ? "" : data.DisplayNameLocID;
        string englishName = string.IsNullOrEmpty(locId) ? "" : Localization.GetForFallbackLanguage(locId);
        sources.TryResolve(guid.Length > 0 ? guid : assetKey, out var source);
        var item = new CatalogItem(key, name, englishName ?? "", guid,
            data == null ? Category.Other : GetPrimaryCategory(data), GetDetailCategory(key), data == null || data.MaxHP > 0f,
            assetKey, data?.BaseWeightKG.ToQuantity(1f), Source: source);
        if (ItemFilters.UsesPrefab(item.Primary) || ItemFilters.UsesPrefab(item.Detail))
            item = item with { Filters = ItemFilters.Read(item, gear.gameObject) };
        if (items.TryAdd(key, item))
            Revision++;
    }

    private void AddDecor(string guid, string key, DecorationItem decor)
    {
        string name = decor.DisplayName;
        string locId = decor.DisplayNameLocId;
        string englishName = string.IsNullOrEmpty(locId) ? "" : Localization.GetForFallbackLanguage(locId);
        if (string.IsNullOrWhiteSpace(name) || name == locId)
            name = key;

        if (items.ContainsKey(key))
            key = $"{key} [{guid[..8]}]";
        sources.TryResolve(guid, out var source);
        if (items.TryAdd(key, new CatalogItem(key, name, englishName ?? "", guid, Category.Decor, Category.All, false,
            WeightKg: decor.Weight.ToQuantity(1f), Filters: ItemFilters.ReadDecor(decor), Source: source)))
            Revision++;
    }

    private static Category GetPrimaryCategory(GearItemData data)
    {
        if (data.IsGearType(GearType.Firestarting))
            return Category.Fire;
        if (data.IsGearType(GearType.FirstAid))
            return Category.Medicine;
        if (data.IsGearType(GearType.Clothing))
            return Category.Clothing;
        if (data.IsGearType(GearType.Food))
            return Category.Food;
        if (data.IsGearType(GearType.Tool))
            return Category.Tools;
        if (data.IsGearType(GearType.Material))
            return Category.Materials;
        return Category.Other;
    }

    private static Category GetDetailCategory(string key)
    {
        string id = key[5..].ToLowerInvariant().Replace("_", "");
        if (id.Contains("ballisticvest") || id.Contains("respirator") || id.Contains("gasmas"))
            return Category.Protective;
        if (id.Contains("holster") || id.Contains("riflescabbard") || id.Contains("riflesling") || id.Contains("satchel") ||
            id.Contains("technicalbackpack") ||
            id.Contains("crampon") || id.Contains("toolbelt") || id.Contains("moosehidebag") ||
            id.Contains("earwrap") || id.Contains("woolwrap") || id.Contains("technicalpack") ||
            id.Contains("insulation") || id.Contains("cougarhidewrap") || id.Contains("travois"))
            return Category.Accessories;
        if (id.Contains("insulatedflask") || id.Contains("canteen") || id is "jerrycan" or "recycledcan")
            return Category.Containers;
        if (StartsWithOneOf(id, PlantPrefixes) && !id.Contains("coffee") &&
            !id.Contains("cooked") && !id.EndsWith("tea", StringComparison.Ordinal))
            return Category.Plants;
        if (StartsWithOneOf(id, HidePrefixes))
            return Category.Hides;
        if (id.Contains("ammo") || id.Contains("cartridge") || id.Contains("filmbox") || id.Contains("gunpowder") ||
            id.StartsWith("arrow", StringComparison.Ordinal) || id.StartsWith("brokenarrow", StringComparison.Ordinal) ||
            id is "bullet")
            return Category.Ammo;
        if (StartsWithOneOf(id, WeaponPrefixes) && !id.Contains("cleaning") && !id.Contains("book"))
            return Category.Weapons;
        if (id.StartsWith("note", StringComparison.Ordinal) || id.Contains("collectible") ||
            id.EndsWith("note", StringComparison.Ordinal) || id.Contains("memento") ||
            id.StartsWith("key", StringComparison.Ordinal) || id.StartsWith("recipe", StringComparison.Ordinal) ||
            id.StartsWith("blueprintcard", StringComparison.Ordinal) || id.Contains("postcard"))
            return Category.Collectibles;
        return Category.All;
    }

    private static bool StartsWithOneOf(string value, string[] prefixes)
    {
        foreach (string prefix in prefixes)
        {
            if (value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private void LogCatalogFailure(Exception error)
    {
        failures++;
        if (failures <= 3)
            logger.Warning($"Could not read gear metadata: {error.Message}");
    }

    private void QueueDetails(CatalogItem item)
    {
        if (item.Filters != null || !requestedDetailItems.Add(item.Key) || (item.Guid.Length == 0 && item.AssetKey.Length == 0))
            return;
        pendingDetails.Enqueue(item);
        loadingDetailItems.Add(item.Key);
        hadPendingDetailWork = true;
    }

    private void LogDetailFailure(string key, string? message = null)
    {
        detailFailures++;
        if (detailFailures <= 3)
            logger.Warning($"Could not read filter details for {key}: {message ?? "prefab unavailable"}");
    }
}
