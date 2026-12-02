using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using MelonLoader;

namespace TldItemSpawner;

internal sealed record SpawnLine(string Key, int Quantity, int Condition);
internal sealed record SavedSet(string Id, string Name, List<SpawnLine> Items);
internal sealed record SpawnSummary(int Placed, int Requested, int Failed, bool Interrupted);

internal sealed class SavedItems
{
    internal const int MaximumQuantity = 100;
    internal const int MaximumSetLines = 24;
    private const int RecentLimit = 30;
    private static readonly StringComparer Keys = StringComparer.OrdinalIgnoreCase;
    private readonly string path;
    private readonly MelonLogger.Instance logger;
    private readonly SavedData data;

    internal SavedItems(string path, MelonLogger.Instance logger)
    {
        this.path = path;
        this.logger = logger;
        data = Read();
    }

    internal int Revision { get; private set; }
    internal IReadOnlyList<string> Recent => data.Recent;
    internal IReadOnlyList<SavedSet> Sets => data.Sets;
    internal bool IsFavorite(string key) => data.Favorites.Contains(key, Keys);
    internal int RecentRank(string key) => data.Recent.FindIndex(value => Keys.Equals(value, key));

    internal void ToggleFavorite(string key)
    {
        int index = data.Favorites.FindIndex(value => Keys.Equals(value, key));
        if (index == -1)
            data.Favorites.Add(key);
        else
            data.Favorites.RemoveAt(index);
        Save();
    }

    internal void RecordRecent(IEnumerable<string> keys)
    {
        bool changed = false;
        foreach (string key in keys)
        {
            data.Recent.RemoveAll(value => Keys.Equals(value, key));
            data.Recent.Insert(0, key);
            changed = true;
        }
        if (!changed)
            return;
        if (data.Recent.Count > RecentLimit)
            data.Recent.RemoveRange(RecentLimit, data.Recent.Count - RecentLimit);
        Save();
    }

    internal SavedSet SaveSet(string? id, string name, IEnumerable<SpawnLine> items)
    {
        var set = new SavedSet(id ?? Guid.NewGuid().ToString("N"), name.Trim(), items.Take(MaximumSetLines).ToList());
        int index = data.Sets.FindIndex(value => value.Id == set.Id);
        if (index == -1)
            data.Sets.Add(set);
        else
            data.Sets[index] = set;
        Save();
        return set;
    }

    internal void DeleteSet(string id)
    {
        if (data.Sets.RemoveAll(set => set.Id == id) > 0)
            Save();
    }

    private SavedData Read()
    {
        try
        {
            if (!File.Exists(path))
                return new SavedData();
            var loaded = JsonSerializer.Deserialize<SavedData>(File.ReadAllText(path)) ?? new SavedData();
            loaded.Favorites = CleanKeys(loaded.Favorites).ToList();
            loaded.Recent = CleanKeys(loaded.Recent).Take(RecentLimit).ToList();
            loaded.Sets = (loaded.Sets ?? new()).Where(set => set != null &&
                !string.IsNullOrWhiteSpace(set.Id) && !string.IsNullOrWhiteSpace(set.Name))
                .Select(set => set with
                {
                    Items = (set.Items ?? new()).Where(line => line != null && !string.IsNullOrWhiteSpace(line.Key))
                        .Take(MaximumSetLines).Select(line => line with
                        {
                            Quantity = Math.Clamp(line.Quantity, 1, MaximumQuantity),
                            Condition = Math.Clamp(line.Condition, 1, 100)
                        }).ToList()
                }).ToList();
            return loaded;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            logger.Warning($"Could not read saved Item Spawner lists: {error.Message}");
            return new SavedData();
        }
    }

    private static IEnumerable<string> CleanKeys(List<string>? source) =>
        (source ?? new()).Where(key => !string.IsNullOrWhiteSpace(key)).Distinct(Keys);

    private void Save()
    {
        Revision++;
        try
        {
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(data));
            File.Move(temporary, path, true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            logger.Warning($"Could not save Item Spawner lists: {error.Message}");
        }
    }

    private sealed class SavedData
    {
        public SavedData() { }
        public List<string> Favorites { get; set; } = new();
        public List<string> Recent { get; set; } = new();
        public List<SavedSet> Sets { get; set; } = new();
    }
}
