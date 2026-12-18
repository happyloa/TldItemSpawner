using System;
using System.IO;
using System.Linq;
using TldItemSpawner;

namespace ItemSpawner.Tests;

public static class Checks
{
    public static void Main()
    {
        string directory = Directory.CreateTempSubdirectory("spawner-check-").FullName;
        try
        {
            CheckLists(Path.Combine(directory, "profile.json"));
            CheckSets(directory);
            CheckText();
            Console.WriteLine("Item Spawner checks passed.");
        }
        finally
        {
            foreach (string file in Directory.EnumerateFiles(directory))
                File.Delete(file);
            Directory.Delete(directory);
        }
    }

    private static void CheckLists(string path)
    {
        var profile = new SavedItems(path, _ => { });
        Require(profile.ToggleFavorite("Bear") && profile.IsFavorite("BEAR"), "Favorite lookup");
        Require(profile.RecordRecent(Enumerable.Range(0, 31).Select(i => "key" + i)), "Initial history");
        Require(profile.RecentRank("KEY30") == 0 && profile.RecentRank("key0") == -1, "History limit");
        int revision = profile.Revision;
        using (File.Open(path + ".lock", FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Require(profile.RecordRecent(new[] { "KEY29", "key30" }) && profile.Revision == revision, "Repeated batch wrote to disk");
            Require(!profile.ToggleFavorite("Bear") && profile.IsFavorite("Bear"), "Failed write changed favorites");
            Require(!profile.RecordRecent(new[] { "new" }) && profile.RecentRank("new") == -1, "Failed write changed ranks");
        }
        var other = new SavedItems(path, _ => { });
        Require(other.IsFavorite("bear") && other.RecentRank("key29") == 1, "Reload");
        Require(other.ToggleFavorite("bear") && !other.IsFavorite("Bear"), "Unfavorite");
        Require(!profile.ToggleFavorite("new") && profile.ProfileChanged, "Stale writer");
        Require(!new SavedItems(path, _ => { }).IsFavorite("new"), "Stale write replaced profile");
    }

    private static void CheckSets(string directory)
    {
        string file = Path.Combine(directory, "set.json");
        var profile = new SavedItems(Path.Combine(directory, "sets.json"), _ => { });
        var lines = new[] { new SpawnLine("GEAR_Test", 30, 100) };
        var set = profile.SaveSet(null, new string('A', 35) + "🐻", lines)!;
        Require(SavedItems.SuggestedExportName(set)[35] == '-', "Split emoji in suggested filename");
        Require(profile.ExportSet(set, file), "Export");
        var target = new SavedItems(Path.Combine(directory, "import.json"), _ => { });
        Require(target.ImportSet(file).Status == SetImportStatus.Imported &&
            target.Sets.Single().Items.SequenceEqual(lines) && target.Sets.Single().Name == set.Name, "Round trip");
        Require(target.ImportSet(file).Status == SetImportStatus.AlreadyPresent, "Duplicate import");
        File.WriteAllText(file, "{");
        Require(target.ImportSet(file).Status == SetImportStatus.Invalid && target.Sets.Count == 1, "Malformed import");
    }

    private static void CheckText()
    {
        foreach (string symbol in new[] { "🐻", "𠮷", "e\u0301", "👨‍👧" })
        {
            Require(SavedItems.RemoveLast("皮" + symbol) == "皮", "Partial deletion");
            Require(SavedItems.LimitText("皮" + symbol, 2) == "皮", "Partial paste");
            Require(SavedItems.LimitText(symbol + "皮", symbol.Length) == symbol, "Exact fit");
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
