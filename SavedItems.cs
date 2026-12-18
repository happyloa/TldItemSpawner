using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace TldItemSpawner;

internal sealed record SpawnLine(string Key, int Quantity, int Condition);
internal sealed record SavedSet(string Id, string Name, List<SpawnLine> Items);
internal sealed record SpawnSummary(int Placed, int Requested, int Failed, bool Interrupted, int GroundObjects);
internal enum SetImportStatus { Imported, AlreadyPresent, Invalid, SaveFailed }
internal readonly record struct SetImportResult(SetImportStatus Status, SavedSet? Set = null);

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
    private readonly string lockPath;
    private readonly string legacyTransferPath;
    private readonly Action<string> warn;
    private readonly HashSet<string> favoritesIndex = new(Keys);
    private readonly Dictionary<string, int> recentRanks = new(Keys);
    private SavedData data;
    private byte[]? profileBytes;

    internal SavedItems(string path, Action<string> warn)
    {
        this.path = Path.GetFullPath(path);
        lockPath = this.path + ".lock";
        legacyTransferPath = Path.Combine(Path.GetDirectoryName(this.path)!, "TldItemSpawner.Sets");
        this.warn = warn;
        data = Read();
        UpdateIndexes(null);
    }

    internal int Revision { get; private set; }
    internal IReadOnlyList<SavedSet> Sets => data.Sets;
    internal bool ProfileUnreadable { get; private set; }
    internal bool ProfileChanged { get; private set; }
    internal string SetFileDirectory => Directory.Exists(legacyTransferPath) ? legacyTransferPath : Path.GetDirectoryName(path)!;
    internal bool IsFavorite(string key) => favoritesIndex.Contains(key);
    internal int RecentRank(string key) => recentRanks.GetValueOrDefault(key, -1);

    private void UpdateIndexes(SavedData? previous)
    {
        if (previous?.Favorites != data.Favorites)
        {
            favoritesIndex.Clear();
            favoritesIndex.UnionWith(data.Favorites);
        }
        if (previous?.Recent != data.Recent)
        {
            recentRanks.Clear();
            for (int i = 0; i < data.Recent.Count; i++)
                recentRanks[data.Recent[i]] = i;
        }
    }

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
        foreach (string key in keys)
        {
            recent.RemoveAll(value => Keys.Equals(value, key));
            recent.Insert(0, key);
        }
        if (recent.Count > RecentLimit)
            recent.RemoveRange(RecentLimit, recent.Count - RecentLimit);
        if (recent.SequenceEqual(data.Recent, Keys))
            return !ProfileUnreadable && !ProfileChanged;
        return TrySave(data with { Recent = recent });
    }

    internal SavedSet? SaveSet(string? id, string name, IEnumerable<SpawnLine> items)
    {
        string? title = NormalizeSetName(name);
        var lines = items.Take(MaximumSetLines).ToList();
        if (title == null || !AreValidSetLines(lines))
            return null;
        var set = new SavedSet(id ?? Guid.NewGuid().ToString("N"), title, lines);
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

    internal static string LimitText(string value, int limit)
    {
        if (value.Length <= limit)
            return value;
        int end = 0;
        while (end < limit)
        {
            int next = end + StringInfo.GetNextTextElementLength(value, end);
            if (next > limit)
                break;
            end = next;
        }
        return value[..end];
    }

    internal static string RemoveLast(string value) =>
        value.Length == 0 ? value : value[..StringInfo.ParseCombiningCharacters(value)[^1]];

    internal static string SuggestedExportName(SavedSet set)
    {
        char[] invalid = Path.GetInvalidFileNameChars();
        string safeName = new(LimitText(set.Name, 36).Select(character =>
            invalid.Contains(character) || char.IsControl(character) ? '_' : character).ToArray());
        string identifier = Guid.TryParse(set.Id, out Guid parsed) ? parsed.ToString("N")[..10] : Guid.NewGuid().ToString("N")[..10];
        return $"{safeName}-{identifier}.json";
    }

    internal bool ExportSet(SavedSet set, string filename)
    {
        string? title = NormalizeSetName(set.Name);
        if (title == null || !AreValidSetLines(set.Items))
            return false;
        try
        {
            bool hasExtension = Path.HasExtension(filename);
            if (!hasExtension)
                filename += ".json";
            filename = Path.GetFullPath(filename);
            if (Keys.Equals(filename, path) || Keys.Equals(filename, lockPath))
                return false;
            // A filename inferred from the selection might not have been covered by the overwrite prompt.
            return WriteFile(filename, JsonSerializer.SerializeToUtf8Bytes(
                new TransferSet("TldItemSpawnerSet", 1, title, set.Items), ExportJson), hasExtension);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            warn($"Could not export the Item Spawner set: {error.Message}");
            return false;
        }
    }

    internal SetImportResult ImportSet(string file)
    {
        TransferSet? transfer;
        try
        {
            using var stream = File.OpenRead(file);
            transfer = stream.Length <= MaximumSetFileBytes ? JsonSerializer.Deserialize<TransferSet>(stream) : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            warn($"Could not import {Path.GetFileName(file)}: {error.Message}");
            return new SetImportResult(SetImportStatus.Invalid);
        }

        if (transfer is not { Format: "TldItemSpawnerSet", Version: 1, Name: { } title, Items: { } lines } ||
            NormalizeSetName(title) is not { } name || !AreValidSetLines(lines))
            return new SetImportResult(SetImportStatus.Invalid);
        if (data.Sets.Any(set => Keys.Equals(set.Name, name) && set.Items.SequenceEqual(lines)))
            return new SetImportResult(SetImportStatus.AlreadyPresent);

        var imported = SaveSet(null, name, lines);
        return imported != null ? new SetImportResult(SetImportStatus.Imported, imported)
            : new SetImportResult(SetImportStatus.SaveFailed);
    }

    internal static string ReplaceSetNameControls(string name) => name.Any(char.IsControl)
        ? new string(name.Select(character => char.IsControl(character) ? ' ' : character).ToArray()) : name;

    private static string? NormalizeSetName(string name)
    {
        string normalized = ReplaceSetNameControls(name).Trim();
        return normalized.Length is > 0 and <= MaximumSetNameLength ? normalized : null;
    }

    private static bool AreValidSetLines(List<SpawnLine> lines) => lines.Count is > 0 and <= MaximumSetLines &&
        lines.All(line => line != null && !string.IsNullOrWhiteSpace(line.Key) && line.Key.Length <= 256 &&
            !line.Key.Any(char.IsControl) && line.Quantity is >= 1 and <= MaximumQuantity && line.Condition is >= 1 and <= 100);

    private byte[]? ReadProfileBytes()
    {
        try { return File.ReadAllBytes(path); }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
    }

    private SavedData Read()
    {
        try
        {
            profileBytes = ReadProfileBytes();
            if (profileBytes == null)
                return new SavedData();
            using var reader = new StreamReader(new MemoryStream(profileBytes));
            var loaded = JsonSerializer.Deserialize<SavedData>(reader.ReadToEnd()) ?? throw new JsonException("The profile is empty.");
            loaded.Favorites = CleanKeys(loaded.Favorites).ToList();
            loaded.Recent = CleanKeys(loaded.Recent).Take(RecentLimit).ToList();
            loaded.Sets = (loaded.Sets ?? new()).Where(set => set != null &&
                !string.IsNullOrWhiteSpace(set.Id) && !string.IsNullOrWhiteSpace(set.Name))
                .Select(set => set with
                {
                    Name = NormalizeSetName(set.Name) ?? set.Name,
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
            ProfileUnreadable = true;
            warn($"Could not read saved Item Spawner lists: {error.Message}");
            return new SavedData();
        }
    }

    private static IEnumerable<string> CleanKeys(List<string>? source) =>
        (source ?? new()).Where(key => !string.IsNullOrWhiteSpace(key)).Distinct(Keys);

    private bool TrySave(SavedData next)
    {
        if (ProfileUnreadable || ProfileChanged)
            return false;
        byte[] nextBytes = JsonSerializer.SerializeToUtf8Bytes(next);
        try
        {
            // Keep the lock file in place so every instance locks the same file, including on Unix.
            using var profileLock = File.Open(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            if (!WriteFile(path, nextBytes, profileBytes != null, ProfileIsCurrent))
                return false;
            profileBytes = nextBytes;
            var previous = data;
            data = next;
            UpdateIndexes(previous);
            Revision++;
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            warn($"Could not save Item Spawner lists: {error.Message}");
            return false;
        }
    }

    private bool ProfileIsCurrent()
    {
        byte[]? current = ReadProfileBytes();
        if (profileBytes == null ? current == null : current != null && profileBytes.AsSpan().SequenceEqual(current))
            return true;
        ProfileChanged = true;
        warn("Item Spawner lists changed on disk. Restart the game to reload them before saving.");
        return false;
    }

    private static bool WriteFile(string file, byte[] bytes, bool overwrite, Func<bool>? canReplace = null)
    {
        string temporary = Path.Combine(Path.GetDirectoryName(file)!, $".tldis-{Guid.NewGuid():N}.tmp");
        try
        {
            using (var stream = File.Open(temporary, FileMode.CreateNew, FileAccess.Write))
            {
                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }
            if (canReplace != null && !canReplace())
                return false;
            File.Move(temporary, file, overwrite);
            return true;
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
