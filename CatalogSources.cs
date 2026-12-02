using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Il2CppTLD.AddressableAssets;
using MelonLoader;
using UnityEngine;
using UnityEngine.ResourceManagement.ResourceLocations;

namespace TldItemSpawner;

internal enum ItemSource { Unknown, BaseGame, Tales, Story, OtherMod }

internal sealed class CatalogSources
{
    private readonly Dictionary<string, ItemSource> content = new(StringComparer.OrdinalIgnoreCase);
    private Il2CppSystem.Collections.Generic.List<IResourceLocation>? locations;

    internal CatalogSources(string gameRoot, string streamingAssetsPath, MelonLogger.Instance logger)
    {
        Read(Path.Combine(streamingAssetsPath, "aa", "catalog.json"), ItemSource.BaseGame, logger);
        Read(Path.Combine(gameRoot, "tld_dlc", "TFTFT", "DLC01.json"), ItemSource.Tales, logger);
        Read(Path.Combine(streamingAssetsPath, "aa_ep5", "catalog.json"), ItemSource.Story, logger);
        Read(Path.Combine(gameRoot, "tld_dlc", "episode5", "tld_Data", "StreamingAssets", "aa_ep5", "catalog.json"),
            ItemSource.Story, logger);
    }

    private void Read(string file, ItemSource source, MelonLogger.Instance logger)
    {
        try
        {
            if (!File.Exists(file))
                return;
            using var stream = File.OpenRead(file);
            using var catalog = JsonDocument.Parse(stream);
            if (!catalog.RootElement.TryGetProperty("m_InternalIds", out var ids))
                return;
            foreach (var id in ids.EnumerateArray())
            {
                if (id.GetString() is string path && path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                    content.TryAdd(Normalize(path), source);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            logger.Warning($"Could not read item sources from {Path.GetFileName(file)}: {error.Message}");
        }
    }

    internal bool TryResolve(string address, out ItemSource source)
    {
        source = ItemSource.Unknown;
        locations ??= new();
        locations.Clear();
        if (!AssetHelper.ValidateKey<GameObject>(address, locations))
            return false;
        if (locations.Count > 0)
            source = Classify(locations[0]);
        return true;
    }

    internal ItemSource Classify(IResourceLocation location)
    {
        string path = Normalize(location.InternalId ?? "");
        if (IsModPath(path))
            return ItemSource.OtherMod;
        var dependencies = location.Dependencies;
        if (location.HasDependencies && dependencies != null && IsModPath(Normalize(dependencies[0].InternalId ?? "")))
            return ItemSource.OtherMod;
        return ClassifyPath(path);
    }

    internal ItemSource ClassifyPath(string path)
    {
        path = Normalize(path);
        if (path.Contains("/wintermute/", StringComparison.OrdinalIgnoreCase) ||
            path.Contains("/episode5/", StringComparison.OrdinalIgnoreCase) ||
            path.EndsWith("Story.prefab", StringComparison.OrdinalIgnoreCase))
            return ItemSource.Story;
        if (path.Contains("/tftft/", StringComparison.OrdinalIgnoreCase))
            return ItemSource.Tales;
        if (IsModPath(path))
            return ItemSource.OtherMod;
        return content.TryGetValue(path, out ItemSource source) ? source : ItemSource.Unknown;
    }

    private static string Normalize(string path) => path.Replace('\\', '/');

    private static bool IsModPath(string path) => path.Contains("/Mods/", StringComparison.OrdinalIgnoreCase) ||
        path.Contains("/UserLibs/", StringComparison.OrdinalIgnoreCase) || path.StartsWith("Mods/", StringComparison.OrdinalIgnoreCase) ||
        path.Contains(".modcomponent", StringComparison.OrdinalIgnoreCase);
}
