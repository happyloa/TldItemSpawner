using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using MelonLoader;

namespace TldItemSpawner;

internal sealed record SpawnLine(string Key, int Quantity, int Condition);
internal sealed record SavedSet(string Id, string Name, List<SpawnLine> Items);
internal sealed record SpawnSummary(int Placed, int Requested, int Failed, bool Interrupted, int GroundObjects);
internal sealed record SetImportResult(SavedSet? First, int Imported, int AlreadyPresent, int Invalid, bool Failed);

internal sealed class SavedItems
{
    internal const int MaximumQuantity = 100;
    internal const int MaximumSetLines = 24;
    internal const int MaximumSetNameLength = 55;
    private const int RecentLimit = 30;
    private const int MaximumSetFileBytes = 65536;
    private static readonly JsonSerializerOptions ExportJson = new() { WriteIndented = true };
    private static readonly StringComparer Keys = StringComparer.OrdinalIgnoreCase;
    private readonly string path;
    private readonly string legacyTransferPath;
    private readonly MelonLogger.Instance logger;
    private SavedData data;

    internal SavedItems(string path, MelonLogger.Instance logger)
    {
        this.path = Path.GetFullPath(path);
        legacyTransferPath = Path.Combine(Path.GetDirectoryName(this.path)!, "TldItemSpawner.Sets");
        this.logger = logger;
        data = Read();
    }

    internal int Revision { get; private set; }
    internal IReadOnlyList<SavedSet> Sets => data.Sets;
    internal bool ProfileUnreadable { get; private set; }
    internal string SetFileDirectory => Directory.Exists(legacyTransferPath) ? legacyTransferPath : Path.GetDirectoryName(path)!;
    internal bool IsFavorite(string key) => data.Favorites.Contains(key, Keys);
    internal int RecentRank(string key) => data.Recent.FindIndex(value => Keys.Equals(value, key));

    internal bool ToggleFavorite(string key)
    {
        var favorites = data.Favorites.ToList();
        int index = favorites.FindIndex(value => Keys.Equals(value, key));
        if (index == -1)
            favorites.Add(key);
        else
            favorites.RemoveAt(index);
        return TrySave(data with { Favorites = favorites });
    }

    internal bool RecordRecent(IEnumerable<string> keys)
    {
        var recent = data.Recent.ToList();
        bool changed = false;
        foreach (string key in keys)
        {
            recent.RemoveAll(value => Keys.Equals(value, key));
            recent.Insert(0, key);
            changed = true;
        }
        if (!changed)
            return true;
        if (recent.Count > RecentLimit)
            recent.RemoveRange(RecentLimit, recent.Count - RecentLimit);
        return TrySave(data with { Recent = recent });
    }

    internal SavedSet? SaveSet(string? id, string name, IEnumerable<SpawnLine> items)
    {
        var set = new SavedSet(id ?? Guid.NewGuid().ToString("N"), name.Trim(), items.Take(MaximumSetLines).ToList());
        var sets = data.Sets.ToList();
        int index = sets.FindIndex(value => value.Id == set.Id);
        if (index == -1)
            sets.Add(set);
        else
            sets[index] = set;
        return TrySave(data with { Sets = sets }) ? set : null;
    }

    internal bool DeleteSet(string id)
    {
        var sets = data.Sets.Where(set => set.Id != id).ToList();
        return sets.Count == data.Sets.Count || TrySave(data with { Sets = sets });
    }

    internal static string SuggestedExportName(SavedSet set)
    {
        char[] invalid = Path.GetInvalidFileNameChars();
        string safeName = new(set.Name.Take(36).Select(character =>
            invalid.Contains(character) || char.IsControl(character) ? '_' : character).ToArray());
        string identifier = Guid.TryParse(set.Id, out Guid parsed) ? parsed.ToString("N")[..10] : Guid.NewGuid().ToString("N")[..10];
        return $"{safeName}-{identifier}.json";
    }

    internal bool ExportSet(SavedSet set, string filename)
    {
        try
        {
            bool hasExtension = Path.HasExtension(filename);
            if (!hasExtension)
                filename += ".json";
            filename = Path.GetFullPath(filename);
            if (string.Equals(filename, path, StringComparison.OrdinalIgnoreCase))
                return false;
            // A filename inferred from the selection might not have been covered by the overwrite prompt.
            WriteJson(filename, new TransferSet("TldItemSpawnerSet", 1, set.Name, set.Items), ExportJson, hasExtension);
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            logger.Warning($"Could not export the Item Spawner set: {error.Message}");
            return false;
        }
    }

    internal SetImportResult ImportSets(IEnumerable<string> files)
    {
        var additions = new List<SavedSet>();
        int present = 0;
        int invalid = 0;
        try
        {
            foreach (string file in files)
            {
                TransferSet? transfer;
                try
                {
                    using var stream = File.OpenRead(file);
                    transfer = stream.Length <= MaximumSetFileBytes ? JsonSerializer.Deserialize<TransferSet>(stream) : null;
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
                {
                    logger.Warning($"Could not import {Path.GetFileName(file)}: {error.Message}");
                    invalid++;
                    continue;
                }
                if (transfer is not { Format: "TldItemSpawnerSet", Version: 1, Name: { } title, Items: { } lines } ||
                    title.Trim().Length is 0 or > MaximumSetNameLength || title.Any(char.IsControl) ||
                    lines.Count is 0 or > MaximumSetLines || lines.Any(line => !IsValidImportedLine(line)))
                {
                    invalid++;
                    continue;
                }

                string name = title.Trim();
                if (data.Sets.Concat(additions).Any(set => Keys.Equals(set.Name, name) && set.Items.SequenceEqual(lines)))
                {
                    present++;
                    continue;
                }
                additions.Add(new SavedSet(Guid.NewGuid().ToString("N"), name, lines));
            }

            if (additions.Count > 0 && !TrySave(data with { Sets = data.Sets.Concat(additions).ToList() }))
                return new SetImportResult(null, 0, present, invalid, true);
            return new SetImportResult(additions.FirstOrDefault(), additions.Count, present, invalid, false);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            logger.Warning($"Could not import Item Spawner sets: {error.Message}");
            return new SetImportResult(null, 0, present, invalid, true);
        }
    }

    private static bool IsValidImportedLine(SpawnLine? line) => line != null &&
        !string.IsNullOrWhiteSpace(line.Key) && line.Key.Length <= 256 && !line.Key.Any(char.IsControl) &&
        line.Quantity is >= 1 and <= MaximumQuantity && line.Condition is >= 1 and <= 100;

    private SavedData Read()
    {
        try
        {
            using var reader = File.OpenText(path);
            var loaded = JsonSerializer.Deserialize<SavedData>(reader.ReadToEnd()) ?? throw new JsonException("The profile is empty.");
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
        catch (FileNotFoundException) { return new SavedData(); }
        catch (DirectoryNotFoundException) { return new SavedData(); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            ProfileUnreadable = true;
            logger.Warning($"Could not read saved Item Spawner lists: {error.Message}");
            return new SavedData();
        }
    }

    private static IEnumerable<string> CleanKeys(List<string>? source) =>
        (source ?? new()).Where(key => !string.IsNullOrWhiteSpace(key)).Distinct(Keys);

    private bool TrySave(SavedData next)
    {
        if (ProfileUnreadable)
            return false;
        try
        {
            WriteJson(path, next);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            logger.Warning($"Could not save Item Spawner lists: {error.Message}");
            return false;
        }
        data = next;
        Revision++;
        return true;
    }

    private static void WriteJson<T>(string file, T value, JsonSerializerOptions? options = null, bool overwrite = true)
    {
        string temporary = Path.Combine(Path.GetDirectoryName(file)!, $".tldis-{Guid.NewGuid():N}.tmp");
        try
        {
            using (var stream = File.Open(temporary, FileMode.CreateNew, FileAccess.Write))
            {
                JsonSerializer.Serialize(stream, value, options);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporary, file, overwrite);
        }
        finally
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
        }
    }

    private sealed record TransferSet(string Format, int Version, string Name, List<SpawnLine> Items);

    private sealed record SavedData
    {
        public SavedData() { }
        public List<string> Favorites { get; set; } = new();
        public List<string> Recent { get; set; } = new();
        public List<SavedSet> Sets { get; set; } = new();
    }
}
