using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MelonLoader;
using UnityEngine;

namespace TldItemSpawner;

internal sealed partial class SpawnerView
{
    private enum LibraryMode { Catalog, Favorites, Recent, Sets }
    private const int SetPageSize = 7;
    private LibraryMode mode;
    private string? draftId;
    private string draftName = "";
    private readonly List<SpawnLine> draftLines = new();
    private int selectedLine = -1;
    private int setPage;
    private bool confirmDeleteSet;
    private string? pendingDraftTarget;
    private string? setTransferNotice;
    private PendingSetFile? pendingSetFile;
    private float setFileFocusDeadline;

    private sealed record PendingSetFile(Task<string?> Selection, CancellationTokenSource Cancellation, SavedSet? Export);

    private bool SetFileDialogActive => pendingSetFile != null || setFileFocusDeadline > 0f;

    private void BeginSetFileDialog(SavedSet? export)
    {
        if (SetFileDialogActive)
            return;
        var cancellation = new CancellationTokenSource();
        string title = export == null ? L("匯入套組", "Import sets") : L("匯出套組", "Export set");
        string? proposed = export == null ? null : SavedItems.SuggestedExportName(export);
        var task = SetFileDialog.Show(title, saved.SetFileDirectory, proposed, cancellation.Token);
        pendingSetFile = new PendingSetFile(task, cancellation, export);
        setTransferNotice = null;
        focusedField = TextField.None;
        pendingDraftTarget = null;
    }

    internal bool UpdateSetFileDialog(MelonLogger.Instance logger)
    {
        if (pendingSetFile is not { } pending)
        {
            if (setFileFocusDeadline == 0f)
                return false;
            if (Application.isFocused || Time.realtimeSinceStartup >= setFileFocusDeadline)
                setFileFocusDeadline = 0f;
            return true;
        }
        if (!pending.Selection.IsCompleted)
            return true;

        pendingSetFile = null;
        setFileFocusDeadline = Time.realtimeSinceStartup + 1f;
        try
        {
            string? file = pending.Selection.GetAwaiter().GetResult();
            if (file != null)
                FinishSetFileDialog(file, pending.Export);
        }
        catch (Exception error)
        {
            logger.Warning($"Could not complete the set file dialog: {error.Message}");
            setTransferNotice = pending.Export == null ? L("匯入失敗", "Import failed") : L("匯出失敗", "Export failed");
        }
        finally
        {
            pending.Cancellation.Dispose();
        }
        return true;
    }

    private void FinishSetFileDialog(string file, SavedSet? export)
    {
        if (export != null)
        {
            setTransferNotice = saved.ExportSet(export, file)
                ? string.Format(L("已匯出至 {0}", "Exported to {0}"), Path.HasExtension(file) ? Path.GetFileName(file) : Path.GetFileName(file) + ".json")
                : L("匯出失敗", "Export failed");
            return;
        }

        var import = saved.ImportSet(file);
        if (import.Status is SetImportStatus.Imported or SetImportStatus.SaveFailed)
            ProfileWriteCompleted(import.Status == SetImportStatus.Imported);
        if (import.Set != null && !HasDraftChanges)
            LoadSet(import.Set);
        setTransferNotice = import.Status == SetImportStatus.SaveFailed ? L("匯入失敗", "Import failed")
            : string.Format(L("匯入 {0} · 已存在 {1} · 無效 {2}", "Imported {0} · existing {1} · invalid {2}"),
                import.Status == SetImportStatus.Imported ? 1 : 0,
                import.Status == SetImportStatus.AlreadyPresent ? 1 : 0,
                import.Status == SetImportStatus.Invalid ? 1 : 0);
    }

    private void AbandonSetFileDialog()
    {
        setFileFocusDeadline = 0f;
        if (pendingSetFile is not { } pending)
            return;
        pendingSetFile = null;
        pending.Cancellation.Cancel();
        _ = pending.Selection.ContinueWith(completed =>
        {
            _ = completed.Exception;
            pending.Cancellation.Dispose();
        }, TaskScheduler.Default);
    }

    private bool InLibraryMode(string key) => mode switch
    {
        LibraryMode.Favorites => saved.IsFavorite(key),
        LibraryMode.Recent => saved.RecentRank(key) >= 0,
        _ => true
    };

    private void ChangeMode(LibraryMode next)
    {
        if (next == mode)
            return;
        mode = next;
        category = Category.All;
        activeFilter = ItemFacet.All;
        sort = next == LibraryMode.Recent ? SortOrder.Recent : SortOrder.Name;
        page = 0;
        optionMenu = OptionMenu.None;
        focusedField = TextField.None;
        pendingDraftTarget = null;
        confirmDeleteSet = false;
        selection = null;
        preview.Clear();
        if (next == LibraryMode.Sets && selectedLine >= 0)
            SelectSetLine(selectedLine);
        RefreshResults();
    }

    private void DrawLibrary(bool spawning)
    {
        Paint(new Rect(846, 83, 243, 454), Sidebar);
        DrawModeButton(new Rect(858, 95, 105, 34), LibraryMode.Catalog, L("目錄", "Catalog"));
        DrawModeButton(new Rect(967, 95, 105, 34), LibraryMode.Favorites, L("收藏", "Favorites"));
        DrawModeButton(new Rect(858, 133, 105, 34), LibraryMode.Recent, L("最近生成", "Recent"));
        DrawModeButton(new Rect(967, 133, 105, 34), LibraryMode.Sets, L("套組", "Sets"));

        var iconArea = new Rect(863, 188, 200, 137);
        Paint(iconArea, Field);
        preview.Update(selection, condition);
        if (preview.Icon != null)
        {
            if (Event.current.type == EventType.Repaint)
                GUI.DrawTexture(new Rect(878, 195, 170, 122), preview.Icon, ScaleMode.ScaleToFit, true);
        }
        else
        {
            string hint = selection == null ? L("請先選取物品", "Select an item")
                : preview.Loading ? L("正在載入…", "Loading…") : L("無遊戲圖示", "No game icon");
            Label(iconArea, hint, buttonStyle, Muted);
        }

        if (selection == null)
            return;

        Label(new Rect(862, 329, 206, 27), selection.Name, labelStyle, Text);
        Label(new Rect(862, 357, 206, 20), selection.Key, idStyle, Muted);
        Label(new Rect(862, 379, 206, 21), SourceName(selection.Source), smallStyle, Muted);
        string metric = FormatWeight(selection);
        if (selection.Filters?.Food is { Calories: not null } food)
            metric += $" · {FormatCalories(food)}";
        Label(new Rect(862, 400, 206, 23), metric, smallStyle, Accent);

        bool favorite = saved.IsFavorite(selection.Key);
        if (Button(new Rect(858, 434, 214, 33), favorite
            ? L("移除收藏", "Remove favorite") : L("加入收藏", "Add favorite"), favorite))
        {
            if (saved.ToggleFavorite(selection.Key))
            {
                ProfileWriteCompleted(true);
                RefreshResults();
            }
            else
                ProfileWriteCompleted(false);
        }

        if (mode == LibraryMode.Sets)
            return;
        bool wasEnabled = GUI.enabled;
        GUI.enabled = wasEnabled && !spawning && selection != null && draftLines.Count < SavedItems.MaximumSetLines;
        try
        {
            if (Button(new Rect(858, 474, 214, 33), L("加入套組", "Add to set")) && selection != null)
            {
                draftLines.Add(new SpawnLine(selection.Key, quantity, condition));
                pendingDraftTarget = null;
                selectedLine = draftLines.Count - 1;
                setPage = selectedLine / SetPageSize;
                ChangeMode(LibraryMode.Sets);
            }
        }
        finally
        {
            GUI.enabled = wasEnabled;
        }
    }

    private void DrawModeButton(Rect area, LibraryMode next, string label)
    {
        if (Button(area, label, mode == next))
            ChangeMode(next);
    }

    private string ItemName(string key) => catalog.TryFind(key, out var item) && item != null ? item.Name : key;

    private string SourceName(ItemSource source) => source switch
    {
        ItemSource.BaseGame => L("遊戲本體", "Base game"),
        ItemSource.Tales => L("遠境故事 DLC", "Tales DLC"),
        ItemSource.Story => L("故事模式", "Story mode"),
        ItemSource.OtherMod => L("其他模組", "Other mod"),
        _ => L("來源未確認", "Unknown source")
    };

    private void DrawSets(bool spawning, Action<IReadOnlyList<SpawnLine>> spawn)
    {
        Label(new Rect(208, 85, 440, 24), L("自訂套組", "Saved sets"), labelStyle, Text);
        if (Button(new Rect(721, 89, 103, 25), L("新增", "New")))
            SwitchDraft(null);

        int count = saved.Sets.Count;
        int index = -1;
        for (int i = 0; i < count; i++)
        {
            if (saved.Sets[i].Id == draftId)
            {
                index = i;
                break;
            }
        }

        if (count > 0 && Button(new Rect(207, 120, 40, 31), "‹"))
            SwitchDraft(saved.Sets[index <= 0 ? count - 1 : index - 1]);
        string name = EditText(TextField.SetName, new Rect(252, 120, 518, 31), draftName,
            L("套組名稱", "Set name"), SavedItems.MaximumSetNameLength);
        if (name != draftName)
        {
            draftName = name;
            pendingDraftTarget = null;
            confirmDeleteSet = false;
        }
        if (count > 0 && Button(new Rect(775, 120, 49, 31), "›"))
            SwitchDraft(saved.Sets[(index + 1) % count]);
        string? draftNotice = pendingDraftTarget != null
            ? L("套組尚未儲存，再按一次可捨棄變更。", "Unsaved changes. Click again to discard them.") : null;
        Label(new Rect(208, 154, 618, 24), draftNotice ?? setTransferNotice ?? (
            count == 0 ? L("尚無已儲存的套組", "No saved sets")
                : $"{(index < 0 ? "—" : (index + 1).ToString())} / {count}"), smallStyle, draftNotice != null ? Warning : Muted);

        if (draftLines.Count == 0)
            Label(new Rect(208, 191, 617, 34), L("從物品目錄將物品加入套組。", "Add items from the catalog."), labelStyle, Muted);

        int first = setPage * SetPageSize;
        for (int row = 0; row < SetPageSize && first + row < draftLines.Count; row++)
        {
            int lineIndex = first + row;
            SpawnLine line = draftLines[lineIndex];
            float y = 187 + row * 36;
            if (Button(new Rect(207, y, 455, 32), ItemName(line.Key), lineIndex == selectedLine, listStyle))
                SelectSetLine(lineIndex);
            Label(new Rect(666, y, 103, 32), $"×{line.Quantity} · {line.Condition}%", buttonStyle, Accent);
            // Keep selected row controls visible when a draft entry is removed.
            if (Button(new Rect(776, y, 48, 32), "×"))
            {
                draftLines.RemoveAt(lineIndex);
                pendingDraftTarget = null;
                confirmDeleteSet = false;
                setPage = Math.Min(setPage, SetLastPage);
                if (draftLines.Count > 0)
                    SelectSetLine(Math.Min(lineIndex, draftLines.Count - 1));
                else
                    ClearSetSelection();
                break;
            }
        }

        if (Button(new Rect(207, 445, 82, 29), "‹"))
            setPage = Math.Max(0, setPage - 1);
        Label(new Rect(292, 445, 99, 29), $"{setPage + 1} / {SetLastPage + 1}", buttonStyle, Muted);
        if (Button(new Rect(394, 445, 82, 29), "›"))
            setPage = Math.Min(SetLastPage, setPage + 1);

        bool waitingForItems = catalog.HasPendingSpawnItems(draftLines);
        if (waitingForItems)
            Label(new Rect(208, 519, 617, 18), string.Format(
                L("載入物品中… 已找到 {0} 項", "Loading items… {0} found"), catalog.Count), smallStyle, Warning);

        bool enabled = GUI.enabled;
        try
        {
            var storedSet = index < 0 ? null : saved.Sets[index];
            GUI.enabled = enabled && !spawning && storedSet != null && storedSet.Name == draftName.Trim() &&
                storedSet.Items.SequenceEqual(draftLines);
            if (Button(new Rect(482, 445, 164, 29), L("匯出套組", "Export set")) && storedSet != null)
                BeginSetFileDialog(storedSet);

            GUI.enabled = enabled && !spawning;
            if (Button(new Rect(652, 445, 172, 29), L("匯入套組", "Import sets")))
                BeginSetFileDialog(null);

            GUI.enabled = enabled && !spawning && draftId != null;
            if (Button(new Rect(207, 486, 183, 34), confirmDeleteSet
                ? L("再按一次刪除", "Press again to delete") : L("刪除套組", "Delete set")))
            {
                if (confirmDeleteSet)
                {
                    bool deleted = saved.DeleteSet(draftId!);
                    ProfileWriteCompleted(deleted);
                    confirmDeleteSet = false;
                    if (deleted)
                        LoadSet(null);
                }
                else
                {
                    confirmDeleteSet = true;
                }
            }

            GUI.enabled = enabled && !spawning && draftLines.Count > 0 && !waitingForItems;
            if (Button(new Rect(396, 486, 198, 34), L("生成整個套組", "Spawn set"), true))
            {
                lastSummary = null;
                spawn(draftLines);
            }

            GUI.enabled = enabled && !spawning && draftLines.Count > 0 && !string.IsNullOrWhiteSpace(draftName);
            if (Button(new Rect(600, 486, 224, 34), L("儲存套組", "Save set")))
            {
                var stored = saved.SaveSet(draftId, draftName, draftLines);
                ProfileWriteCompleted(stored != null);
                if (stored != null)
                {
                    draftId = stored.Id;
                    draftName = stored.Name;
                    confirmDeleteSet = false;
                    pendingDraftTarget = null;
                    setTransferNotice = null;
                }
            }
        }
        finally
        {
            GUI.enabled = enabled;
        }
    }

    private int SetLastPage => Math.Max(0, (draftLines.Count - 1) / SetPageSize);

    private bool HasDraftChanges
    {
        get
        {
            var stored = draftId == null ? null : saved.Sets.FirstOrDefault(set => set.Id == draftId);
            return stored == null ? draftLines.Count > 0 || !string.IsNullOrWhiteSpace(draftName)
                : stored.Name != draftName.Trim() || !stored.Items.SequenceEqual(draftLines);
        }
    }

    private void SwitchDraft(SavedSet? target)
    {
        string targetId = target?.Id ?? "";
        confirmDeleteSet = false;
        if (HasDraftChanges && pendingDraftTarget != targetId)
        {
            pendingDraftTarget = targetId;
            return;
        }
        LoadSet(target);
    }

    private void LoadSet(SavedSet? set)
    {
        draftId = set?.Id;
        draftName = set?.Name ?? "";
        draftLines.Clear();
        if (set != null)
            draftLines.AddRange(set.Items);
        setPage = 0;
        confirmDeleteSet = false;
        pendingDraftTarget = null;
        setTransferNotice = null;
        focusedField = TextField.None;
        ClearSetSelection();
    }

    private void SelectSetLine(int index)
    {
        selectedLine = index;
        SpawnLine line = draftLines[index];
        catalog.TryFind(line.Key, out selection);
        quantity = line.Quantity;
        condition = line.Condition;
        focusedField = TextField.None;
    }

    private void UpdateSetLine()
    {
        if (selectedLine >= 0 && selectedLine < draftLines.Count)
        {
            SpawnLine line = draftLines[selectedLine];
            if (line.Quantity != quantity || line.Condition != condition)
            {
                draftLines[selectedLine] = line with { Quantity = quantity, Condition = condition };
                pendingDraftTarget = null;
                confirmDeleteSet = false;
            }
        }
    }

    private void ClearSetSelection()
    {
        selectedLine = -1;
        selection = null;
        quantity = 1;
        condition = 100;
    }

    private string FormatSummary()
    {
        if (lastUndo is { } undo)
            return string.Format(L("已撤銷 {0} 件 · 略過 {1} 件", "Undone {0} · skipped {1}"), undo.Removed, undo.Skipped);
        if (lastSummary is not { } summary)
            return "";
        if (summary.GroundObjects < summary.Placed)
        {
            string stackFormat = summary.Interrupted
                ? L("已中止 · 放置 {0}/{1} 件 · 地上 {2} 堆或件", "Interrupted · placed {0}/{1} · {2} on ground")
                : L("已放置 {0}/{1} 件 · 地上 {2} 堆或件", "Placed {0}/{1} · {2} on ground");
            return string.Format(stackFormat, summary.Placed, summary.Requested, summary.GroundObjects);
        }
        string format = summary.Interrupted ? L("已中止 · 放置 {0}/{1} 件", "Interrupted · placed {0}/{1}")
            : L("已放置 {0}/{1} 件", "Placed {0}/{1}");
        return string.Format(format, summary.Placed, summary.Requested);
    }
}
