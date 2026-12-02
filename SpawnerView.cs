using System;
using System.Collections.Generic;
using System.Linq;
using Il2Cpp;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace TldItemSpawner;

internal sealed partial class SpawnerView
{
    private enum OptionMenu { None, Filter, Sort }
    private enum SortOrder { Name, CaloriesHigh, CaloriesLow, WeightHigh, WeightLow, Recent }
    private enum TextField { None, Search, SetName, Quantity }
    private const int StandardPageSize = 7;
    private const int LargeTextPageSize = 6;
    private const float Width = 1090f;
    private const float Height = 628f;
    private const float CategoryRowHeight = 27f;
    private const float CategorySectionHeight = 27f;
    private static readonly Rect FilterButton = new(207, 135, 302, 32);
    private static readonly Rect SortButton = new(517, 135, 307, 32);
    private static readonly Rect QuantityField = new(125, 574, 48, 36);

    private static readonly Color Background = new(0.065f, 0.09f, 0.105f, 0.985f);
    private static readonly Color Sidebar = new(0.09f, 0.12f, 0.135f);
    private static readonly Color Field = new(0.12f, 0.16f, 0.18f);
    private static readonly Color Hover = new(0.17f, 0.24f, 0.27f);
    private static readonly Color Selected = new(0.16f, 0.29f, 0.33f);
    private static readonly Color Line = new(0.23f, 0.32f, 0.34f);
    private static readonly Color Accent = new(0.64f, 0.88f, 0.88f);
    private static readonly Color Text = new(0.93f, 0.97f, 0.97f);
    private static readonly Color Muted = new(0.66f, 0.75f, 0.78f);
    private static readonly Color Warning = new(1f, 0.72f, 0.48f);

    private static readonly (Category Category, string Chinese, string English)[] Categories =
    {
        (Category.All, "全部物品", "All items"),
        (Category.Fire, "生火", "Fire starting"),
        (Category.Medicine, "急救與藥品", "First aid"),
        (Category.Clothing, "服裝", "Clothing"),
        (Category.Food, "食物與飲品", "Food & drink"),
        (Category.Tools, "工具", "Tools"),
        (Category.Materials, "材料", "Materials"),
        (Category.Decor, "家具與裝飾", "Decor"),
        (Category.Other, "其他", "Other"),
        (Category.Plants, "植物", "Plants"),
        (Category.Hides, "毛皮與動物材料", "Hides & animal parts"),
        (Category.Weapons, "武器", "Weapons"),
        (Category.Ammo, "彈藥與箭矢", "Ammo & arrows"),
        (Category.Protective, "防護裝備", "Protective gear"),
        (Category.Accessories, "穿戴配件與攜行", "Accessories & carry"),
        (Category.Containers, "容器與保溫瓶", "Flasks & containers"),
        (Category.Collectibles, "鑰匙與收藏品", "Keys & collectibles"),
        (Category.Unique, "獨特物品", "Unique items"),
    };

    private readonly ItemCatalog catalog;
    private readonly SavedItems saved;
    private readonly ItemPreview preview;
    private readonly List<CatalogItem> results = new();
    private Category category;
    private ItemFacet activeFilter;
    private SortOrder sort;
    private OptionMenu optionMenu;
    private CatalogItem? selection;
    private GUIStyle? titleStyle;
    private GUIStyle labelStyle = null!;
    private GUIStyle smallStyle = null!;
    private GUIStyle profileNoticeStyle = null!;
    private GUIStyle idStyle = null!;
    private GUIStyle buttonStyle = null!;
    private GUIStyle listStyle = null!;
    private Font? font;
    private SpawnerLanguage uiLanguage;
    private SpawnerLanguage itemLanguage;
    private SpawnerLanguage fontLanguage;
    private SpawnerLanguage fontItemLanguage;
    private string search = "";
    private bool searchSelectAll;
    private TextField focusedField;
    private Rect focusedRect;
    private string quantityInput = "";
    private bool profileWriteFailed;
    private float categoryOffset;
    private bool draggingCategoryScrollbar;
    private float categoryDragDelta;
    private int catalogRevision = -1;
    private int savedRevision = -1;
    private bool wasReady;
    private int page;
    private int pageSize = StandardPageSize;
    private int appliedTextScale;
    private int quantity = 1;
    private int condition = 100;
    private SpawnSummary? lastSummary;
    private UndoSummary? lastUndo;

    internal SpawnerView(ItemCatalog catalog, SavedItems saved, ItemPreview preview)
    {
        this.catalog = catalog;
        this.saved = saved;
        this.preview = preview;
    }
    internal bool TextInputFocused => focusedField != TextField.None;

    internal void Open(SpawnerLanguage language)
    {
        string gameLanguage = Localization.Language ?? "";
        itemLanguage = UiText.FromGameLanguage(gameLanguage);
        uiLanguage = language == SpawnerLanguage.Auto ? itemLanguage : language;
        quantity = 1;
        condition = 100;
        focusedField = TextField.None;
        optionMenu = OptionMenu.None;
        searchSelectAll = false;
        draggingCategoryScrollbar = false;
        catalogRevision = -1;
        if (mode == LibraryMode.Sets && selectedLine >= 0)
            SelectSetLine(selectedLine);
    }

    internal void SpawnFinished(SpawnSummary result)
    {
        lastSummary = result;
        lastUndo = null;
    }

    internal void UndoFinished(UndoSummary result)
    {
        lastSummary = null;
        lastUndo = result;
    }

    internal void ProfileWriteCompleted(bool succeeded) => profileWriteFailed = !succeeded;

    internal void Close()
    {
        AbandonSetFileDialog();
        preview.Clear();
        focusedField = TextField.None;
        pendingDraftTarget = null;
    }

    internal void Draw(SpawnerSettings settings, bool spawning, Action close, Action<IReadOnlyList<SpawnLine>> spawn,
        bool canUndo, Action undo)
    {
        int screenWidth = Screen.width;
        int screenHeight = Screen.height;
        float scale = PanelScaleForScreen(screenWidth, screenHeight, settings.PanelScale);
        if (scale <= 0f)
            return;

        EnsureStyles(settings.TextScale);
        if (catalogRevision != catalog.Revision || savedRevision != saved.Revision || wasReady != catalog.IsReady)
            RefreshResults();

        var oldMatrix = GUI.matrix;
        var oldColor = GUI.color;
        var oldContentColor = GUI.contentColor;
        var oldBackgroundColor = GUI.backgroundColor;
        var oldEnabled = GUI.enabled;
        var oldDepth = GUI.depth;
        try
        {
            GUI.depth = -1000;
            GUI.color = Color.white;
            GUI.contentColor = Color.white;
            GUI.backgroundColor = Color.white;
            if (SetFileDialogActive)
            {
                GUI.enabled = false;
                var input = Event.current;
                if (input.isKey || input.isMouse || input.type == EventType.ScrollWheel)
                    input.Use();
            }
            Paint(new Rect(0, 0, screenWidth, screenHeight), new Color(0, 0, 0, 0.45f));
            GUI.matrix = Matrix4x4.TRS(
                new Vector3((screenWidth - Width * scale) / 2f, (screenHeight - Height * scale) / 2f, 0f),
                Quaternion.identity, new Vector3(scale, scale, 1f));
            var current = Event.current;
            if (TextInputFocused && current.type == EventType.MouseDown && current.button == 0 &&
                !focusedRect.Contains(current.mousePosition))
                focusedField = TextField.None;
            if (mode != LibraryMode.Sets)
                DismissOptionMenuOnOutsideClick();
            DrawHeader(settings, close);
            DrawCategories();
            if (mode == LibraryMode.Sets)
                DrawSets(spawning, spawn);
            else
                DrawResults(spawning);
            DrawLibrary(spawning);
            DrawControls(spawning, spawn, canUndo, undo);
            DrawOptionMenu();
        }
        finally
        {
            GUI.depth = oldDepth;
            GUI.matrix = oldMatrix;
            GUI.color = oldColor;
            GUI.contentColor = oldContentColor;
            GUI.backgroundColor = oldBackgroundColor;
            GUI.enabled = oldEnabled;
        }
    }

    private static float PanelScaleForScreen(int screenWidth, int screenHeight, int percent)
    {
        const float referenceHeight = 1080f;
        const float referenceScale = 1.25f;
        float proportionalScale = referenceScale * (screenHeight / referenceHeight) * (percent / 100f);
        float margin = Math.Max(14f, 28f * screenHeight / referenceHeight);
        float availableScale = Math.Min((screenWidth - margin) / Width, (screenHeight - margin) / Height);
        return Math.Min(proportionalScale, availableScale);
    }

    private void DrawHeader(SpawnerSettings settings, Action close)
    {
        Paint(new Rect(0, 0, Width, Height), Background);
        Paint(new Rect(0, 0, Width, 3), Accent);
        Label(new Rect(24, 9, 400, 46), L("物品生成器", "Item Spawner"), titleStyle!, Text);
        Label(new Rect(24, 54, 385, 23), L("將選取的物品放到角色腳邊", "Place selected items at your feet"), smallStyle, Muted);
        DrawScaleControl(416, L("介面", "Panel"), settings.PanelScale, settings.AdjustPanelScale);
        DrawScaleControl(550, L("文字", "Text"), settings.TextScale, settings.AdjustTextScale);
        if (saved.ProfileChanged || saved.ProfileUnreadable || profileWriteFailed)
            Label(new Rect(687, 18, 226, 48), saved.ProfileUnreadable
                ? L("設定檔唯讀", "Profile is read-only")
                : saved.ProfileChanged ? L("設定檔已變更，請重啟遊戲。", "Profile changed. Restart the game.")
                : L("未能儲存變更", "Changes could not be saved"), profileNoticeStyle, Warning);
        string shortcut = settings.OpenKey == KeyCode.None ? "Esc" : $"{settings.OpenKey} / Esc";
        Label(new Rect(923, 26, 92, 36), shortcut, buttonStyle, Muted);
        if (Button(new Rect(1024, 26, 42, 36), "×"))
            close();
        Paint(new Rect(0, 82, Width, 1), Line);
    }

    private void DrawScaleControl(float x, string name, int percent, Action<int> adjust)
    {
        Label(new Rect(x, 10, 118, 23), name, buttonStyle, Muted);
        Label(new Rect(x + 31, 36, 56, 29), $"{percent}%", buttonStyle, Text);

        bool enabled = GUI.enabled;
        try
        {
            GUI.enabled = enabled && percent > SpawnerSettings.MinimumScalePercent;
            if (Button(new Rect(x, 36, 31, 29), "−"))
                adjust(-SpawnerSettings.ScaleStepPercent);

            GUI.enabled = enabled && percent < SpawnerSettings.MaximumScalePercent;
            if (Button(new Rect(x + 87, 36, 31, 29), "+"))
                adjust(SpawnerSettings.ScaleStepPercent);
        }
        finally
        {
            GUI.enabled = enabled;
        }
    }

    private void DrawCategories()
    {
        Paint(new Rect(1, 83, 186, 454), Sidebar);
        Label(new Rect(21, 92, 160, 20), L("背包分類", "Inventory"), smallStyle, Accent);
        var viewport = new Rect(12, 116, 159, 409);
        var sidebarArea = new Rect(1, 83, 186, 454);
        var scrollTrack = new Rect(175, viewport.y, 5, viewport.height);
        float contentHeight = Categories.Length * CategoryRowHeight + CategorySectionHeight;
        float maxOffset = contentHeight - viewport.height;
        UpdateCategoryScroll(sidebarArea, scrollTrack, contentHeight, maxOffset);

        GUI.BeginGroup(viewport);
        try
        {
            float y = -categoryOffset;
            for (int i = 0; i < Categories.Length; i++)
            {
                if (i == 9)
                {
                    Label(new Rect(9, y + 2, 146, 21), L("細分類", "Subcategories"), smallStyle, Accent);
                    y += CategorySectionHeight;
                }
                var (id, chineseLabel, englishLabel) = Categories[i];
                if (Button(new Rect(0, y, viewport.width, CategoryRowHeight - 2), L(chineseLabel, englishLabel),
                    id == category, listStyle))
                {
                    ChangeCategory(id);
                }
                y += CategoryRowHeight;
            }
        }
        finally
        {
            GUI.EndGroup();
        }
    }

    private void UpdateCategoryScroll(Rect area, Rect track, float contentHeight, float maxOffset)
    {
        var current = Event.current;
        if (current.type == EventType.ScrollWheel && area.Contains(current.mousePosition))
        {
            categoryOffset = Mathf.Clamp(categoryOffset + current.delta.y * 20f, 0f, maxOffset);
            current.Use();
        }

        float thumbHeight = track.height * track.height / contentHeight;
        float travel = track.height - thumbHeight;
        float thumbY = track.y + travel * categoryOffset / maxOffset;
        Rect hitArea = new(track.x - 3, track.y, track.width + 9, track.height);
        if (current.type == EventType.MouseDown && current.button == 0 && hitArea.Contains(current.mousePosition))
        {
            draggingCategoryScrollbar = true;
            categoryDragDelta = current.mousePosition.y >= thumbY && current.mousePosition.y < thumbY + thumbHeight
                ? current.mousePosition.y - thumbY : thumbHeight / 2f;
            current.Use();
        }
        if (draggingCategoryScrollbar && current.rawType is EventType.MouseDown or EventType.MouseDrag)
        {
            categoryOffset = Mathf.Clamp01((current.mousePosition.y - track.y - categoryDragDelta) / travel) * maxOffset;
            if (current.type != EventType.Used)
                current.Use();
        }
        if (draggingCategoryScrollbar && current.type == EventType.MouseUp)
        {
            draggingCategoryScrollbar = false;
            current.Use();
        }
        Paint(track, Field);
        Paint(new Rect(track.x, track.y + travel * categoryOffset / maxOffset, track.width, thumbHeight),
            draggingCategoryScrollbar ? Accent : Line);
    }

    private void ChangeCategory(Category next)
    {
        if (mode == LibraryMode.Sets)
            ChangeMode(LibraryMode.Catalog);
        if (next != category)
        {
            category = next;
            activeFilter = ItemFacet.All;
            sort = SortOrder.Name;
            page = 0;
            optionMenu = OptionMenu.None;
            catalog.RequestDetails(category);
            RefreshResults();
        }
        focusedField = TextField.None;
    }

    private void DrawResults(bool spawning)
    {
        var searchRect = new Rect(207, 93, 551, 36);
        string input = EditText(TextField.Search, searchRect, search, L("搜尋品名、英文名或 GEAR_ ID", "Search name or GEAR_ ID"), 90);
        if (Button(new Rect(767, 93, 57, 36), L("清除", "Clear")))
            input = "";
        if (input != search)
        {
            search = input;
            page = 0;
            RefreshResults();
        }

        if (Button(FilterButton, L("篩選 · ", "Filter · ") + FilterName(activeFilter) + "  ▾",
            optionMenu == OptionMenu.Filter, listStyle))
            ToggleOptions(OptionMenu.Filter);

        if (Button(SortButton, SortName(sort) + "  ▾", optionMenu == OptionMenu.Sort, listStyle))
            ToggleOptions(OptionMenu.Sort);

        string indexText = catalog.DetailsPending(category)
            ? string.Format(L("讀取分類資料中… · {0} 項結果", "Reading filters… · {0} results"), results.Count)
            : catalog.IsReady
            ? string.Format(L("{0} 項結果 · 共 {1} 項", "{0} results · {1} total"), results.Count, catalog.Count)
            : string.Format(L("載入物品中… 已找到 {0} 項", "Loading items… {0} found"), catalog.Count);
        Label(new Rect(208, 172, 615, 20), indexText, smallStyle, Muted);

        if (optionMenu == OptionMenu.None && Event.current.type == EventType.ScrollWheel &&
            new Rect(204, 195, 620, 285).Contains(Event.current.mousePosition))
        {
            page = Mathf.Clamp(page + Math.Sign(Event.current.delta.y), 0, LastPage);
            Event.current.Use();
        }

        if (results.Count == 0)
            Label(new Rect(215, 207, 602, 30), L("找不到符合的物品。", "No matching items."), labelStyle, Muted);
        int first = page * pageSize;
        float rowPitch = pageSize == LargeTextPageSize ? 47f : 41f;
        for (int i = 0; i < pageSize && first + i < results.Count; i++)
        {
            var item = results[first + i];
            var row = new Rect(207, 195 + i * rowPitch, 617, rowPitch - 4);
            var color = selection?.Key == item.Key ? Selected : Field;
            if (optionMenu == OptionMenu.None && row.Contains(Event.current.mousePosition))
                color = Hover;
            Paint(row, color);
            if (optionMenu == OptionMenu.None && GUI.Button(row, "", buttonStyle) && !spawning)
            {
                selection = item;
                focusedField = TextField.None;
                lastSummary = null;
            }
            float middle = row.height * 0.55f;
            Label(new Rect(row.x + 10, row.y + 1, row.width - 152, middle - 1), item.Name, labelStyle, Text);
            Label(new Rect(row.x + 10, row.y + middle, row.width - 152, row.height - middle - 1), item.Key, idStyle, Muted);
            DrawResultMetric(row, item);
        }

        if (optionMenu == OptionMenu.None && Button(new Rect(207, 490, 92, 31), L("上一頁", "‹ Previous")))
            page = Math.Max(0, page - 1);
        Label(new Rect(305, 490, 100, 31), $"{page + 1} / {LastPage + 1}", buttonStyle, Muted);
        if (optionMenu == OptionMenu.None && Button(new Rect(409, 490, 92, 31), L("下一頁", "Next ›")))
            page = Math.Min(LastPage, page + 1);
    }

    private void DrawResultMetric(Rect row, CatalogItem item)
    {
        var metricRect = new Rect(row.xMax - 149, row.y, 140, row.height);
        var facts = item.Filters?.Food;
        if (category == Category.Food && facts is { } food)
        {
            ItemFacet origin = food.IsNatural ? ItemFacet.Natural : food.IsPackaged ? ItemFacet.Packaged : ItemFacet.Prepared;
            float middle = row.height * 0.52f;
            Label(new Rect(metricRect.x, row.y + 1, metricRect.width, middle - 1), FormatCalories(food), buttonStyle, Accent);
            string detail = sort is SortOrder.WeightHigh or SortOrder.WeightLow
                ? FormatWeight(item) : FilterName(origin, true);
            Label(new Rect(metricRect.x, row.y + middle, metricRect.width, row.height - middle - 1), detail, buttonStyle, Muted);
            return;
        }

        if (sort is SortOrder.WeightHigh or SortOrder.WeightLow)
        {
            Label(metricRect, FormatWeight(item), buttonStyle, Accent);
            return;
        }
        if (category == Category.Food)
        {
            Label(metricRect, "— kcal", buttonStyle, Muted);
            return;
        }
        var (primaryChinese, primaryEnglish) = CategoryNames(item.Primary);
        Label(metricRect, L(primaryChinese, primaryEnglish), buttonStyle, Accent);
    }

    private static string FormatWeight(CatalogItem item) =>
        item.WeightKg is float weight && float.IsFinite(weight) ? $"{weight:0.##} kg" : "— kg";

    private static string FormatCalories(FoodFacts food)
    {
        if (food.MinimumCalories is float min && food.MaximumCalories is float max && max - min >= 1f)
            return $"{min:0}–{max:0} kcal";
        return food.Calories is float value ? $"{value:0} kcal" : "— kcal";
    }

    private void ToggleOptions(OptionMenu next)
    {
        optionMenu = optionMenu == next ? OptionMenu.None : next;
        focusedField = TextField.None;
    }

    private void DismissOptionMenuOnOutsideClick()
    {
        var current = Event.current;
        if (optionMenu == OptionMenu.None || current.type != EventType.MouseDown)
            return;
        if (GetOptionMenuArea().Contains(current.mousePosition) || FilterButton.Contains(current.mousePosition) ||
            SortButton.Contains(current.mousePosition))
            return;

        optionMenu = OptionMenu.None;
        current.Use();
    }

    private Rect GetOptionMenuArea()
    {
        bool filter = optionMenu == OptionMenu.Filter;
        var anchor = filter ? FilterButton : SortButton;
        int rows = filter ? 1 + ItemFilters.For(category).Count + (category == Category.All ? 0 : 1)
            : 3 + (category == Category.Food ? 2 : 0) + (mode == LibraryMode.Recent ? 1 : 0);
        return new Rect(anchor.x, anchor.yMax + 4f, anchor.width, rows * 26f + 8f);
    }

    private void DrawOptionMenu()
    {
        if (optionMenu == OptionMenu.None)
            return;
        var area = GetOptionMenuArea();
        Paint(area, Line);
        Paint(new Rect(area.x + 1, area.y + 1, area.width - 2, area.height - 2), Background);
        if (optionMenu == OptionMenu.Filter)
        {
            int row = 0;
            DrawFilterChoice(area, row++, ItemFacet.All);
            foreach (var choice in ItemFilters.For(category))
                DrawFilterChoice(area, row++, choice.Facet);
            if (category != Category.All)
                DrawFilterChoice(area, row, ItemFacet.Other);
        }
        else
        {
            int row = 0;
            if (mode == LibraryMode.Recent)
                DrawSortChoice(area, row++, SortOrder.Recent);
            DrawSortChoice(area, row++, SortOrder.Name);
            if (category == Category.Food)
            {
                DrawSortChoice(area, row++, SortOrder.CaloriesHigh);
                DrawSortChoice(area, row++, SortOrder.CaloriesLow);
            }
            DrawSortChoice(area, row++, SortOrder.WeightHigh);
            DrawSortChoice(area, row, SortOrder.WeightLow);
        }
    }

    private void DrawFilterChoice(Rect area, int row, ItemFacet choice)
    {
        if (Button(OptionRow(area, row), FilterName(choice), activeFilter == choice, listStyle))
        {
            activeFilter = choice;
            ApplyOptions();
        }
    }

    private void DrawSortChoice(Rect area, int row, SortOrder choice)
    {
        if (Button(OptionRow(area, row), SortName(choice), sort == choice, listStyle))
        {
            sort = choice;
            ApplyOptions();
        }
    }

    private void ApplyOptions()
    {
        optionMenu = OptionMenu.None;
        page = 0;
        RefreshResults();
    }

    private static Rect OptionRow(Rect area, int row) => new(area.x + 4, area.y + 4 + row * 26, area.width - 8, 25);

    private string FilterName(ItemFacet facet, bool shortLabel = false)
    {
        if (facet == ItemFacet.All)
            return L("全部", "All");
        if (facet == ItemFacet.Other)
            return L("其他／未分類", "Other / uncategorized");
        if (shortLabel && facet == ItemFacet.Prepared)
            return L("非包裝加工", "Prepared");
        foreach (var option in ItemFilters.For(category))
        {
            if (option.Facet == facet)
                return L(option.Chinese, option.English);
        }
        return "";
    }

    private string SortName(SortOrder order) => order switch
    {
        SortOrder.CaloriesHigh => L("卡路里 · 高到低", "Calories · high to low"),
        SortOrder.CaloriesLow => L("卡路里 · 低到高", "Calories · low to high"),
        SortOrder.WeightHigh => L("重量 · 重到輕", "Weight · heavy to light"),
        SortOrder.WeightLow => L("重量 · 輕到重", "Weight · light to heavy"),
        SortOrder.Recent => L("最近生成", "Recent"),
        _ => L("依名稱排序", "Sort by name")
    };

    private string EditText(TextField field, Rect rect, string original, string placeholder, int limit)
    {
        var current = Event.current;
        bool numeric = field == TextField.Quantity;
        if (GUI.enabled && current.type == EventType.MouseDown && current.button == 0 && rect.Contains(current.mousePosition))
        {
            focusedField = field;
            focusedRect = rect;
            searchSelectAll = numeric;
            current.Use();
        }

        string value = original;
        if (GUI.enabled && focusedField == field && current.type == EventType.KeyDown)
        {
            bool shortcut = current.control || current.command;
            if (shortcut && current.keyCode == KeyCode.A)
                searchSelectAll = true;
            else if (shortcut && current.keyCode == KeyCode.V)
            {
                string pasted = (GUIUtility.systemCopyBuffer ?? "").Split('\r', '\n')[0];
                if (numeric)
                    pasted = pasted.Trim();
                else if (field == TextField.SetName)
                    pasted = SavedItems.ReplaceSetNameControls(pasted);
                if (!numeric || (pasted.Length > 0 && pasted.All(IsQuantityDigit)))
                    value = (searchSelectAll ? "" : original) + pasted;
            }
            else if (current.keyCode == KeyCode.Backspace || current.keyCode == KeyCode.Delete)
                value = searchSelectAll || original.Length == 0 ? "" : original[..^1];
            else if (current.keyCode == KeyCode.Return || current.keyCode == KeyCode.KeypadEnter || current.keyCode == KeyCode.Tab)
                focusedField = TextField.None;
            else if (!shortcut && !current.alt && current.character != '\0' && !char.IsControl(current.character) &&
                (!numeric || IsQuantityDigit(current.character)))
                value = (searchSelectAll ? "" : original) + current.character;

            if (value != original)
                searchSelectAll = false;
            if (current.keyCode != KeyCode.Escape)
                current.Use();
        }

        if (value.Length > limit)
            value = value[..limit];
        bool focused = focusedField == field;
        Paint(rect, focused ? Selected : Field);
        float padding = numeric ? 2 : 10;
        var textRect = new Rect(rect.x + padding, rect.y, rect.width - padding * 2, rect.height);
        if (value.Length == 0 && !focused)
            Label(textRect, placeholder, smallStyle, Muted);
        else
            Label(textRect, value + (focused && !searchSelectAll ? "|" : ""), numeric ? buttonStyle : labelStyle,
                focused && searchSelectAll ? Accent : Text);
        return value;
    }

    private static bool IsQuantityDigit(char value) => value is >= '0' and <= '9';

    private static int ReadQuantity(string input, int previous) => int.TryParse(input, out int value)
        ? Math.Clamp(value, 1, SavedItems.MaximumQuantity) : previous;

    private void DrawControls(bool spawning, Action<IReadOnlyList<SpawnLine>> spawn, bool canUndo, Action undo)
    {
        Paint(new Rect(0, 537, Width, 1), Line);
        string selectedName = mode == LibraryMode.Sets && selectedLine >= 0 && selectedLine < draftLines.Count
            ? ItemName(draftLines[selectedLine].Key) : selection?.Name ?? L("請先選取物品", "Select an item");
        Label(new Rect(21, 546, 420, 23), selectedName, labelStyle, Text);
        string notice = spawning ? L("正在放置物品…", "Placing items…") : FormatSummary();
        Label(new Rect(449, 546, 617, 23), notice, smallStyle,
            lastSummary?.Failed > 0 || lastUndo?.Skipped > 0 ? Warning : Accent);

        Label(new Rect(21, 574, 66, 36), L("數量", "Quantity"), labelStyle, Muted);
        if (Button(new Rect(91, 574, 34, 36), "−"))
            quantity = Math.Max(1, quantity - (Event.current.shift ? 10 : 1));
        if (focusedField != TextField.Quantity)
            quantityInput = quantity.ToString();
        quantityInput = EditText(TextField.Quantity, QuantityField, quantityInput, "", 3);
        quantity = ReadQuantity(quantityInput, quantity);
        if (Button(new Rect(173, 574, 34, 36), "+"))
            quantity = Math.Min(SavedItems.MaximumQuantity, quantity + (Event.current.shift ? 10 : 1));
        if (Button(new Rect(214, 574, 45, 36), "+10"))
            quantity = Math.Min(SavedItems.MaximumQuantity, quantity + 10);

        Label(new Rect(288, 574, 81, 36), L("狀況", "Condition"), labelStyle, Muted);
        bool useCondition = selection?.HasCondition ?? false;
        if (useCondition)
        {
            condition = Mathf.Clamp(Mathf.RoundToInt(GUI.HorizontalSlider(new Rect(370, 586, 161, 18), condition, 1, 100)), 1, 100);
            Label(new Rect(538, 574, 50, 36), $"{condition}%", buttonStyle, Accent);
            if (Button(new Rect(591, 574, 51, 36), "100%"))
                condition = 100;
        }
        else
        {
            Label(new Rect(370, 574, 177, 36), L("不適用", "Unavailable"), labelStyle, Muted);
        }

        if (mode == LibraryMode.Sets)
            UpdateSetLine();

        bool priorEnabled = GUI.enabled;
        GUI.enabled = priorEnabled && !spawning && selection != null;
        try
        {
            if (mode != LibraryMode.Sets && Button(new Rect(664, 572, 160, 40), L("生成到腳邊", "Spawn at feet"), true) &&
                selection != null)
            {
                lastSummary = null;
                spawn(new[] { new SpawnLine(selection.Key, quantity, condition) });
            }
        }
        finally
        {
            GUI.enabled = priorEnabled;
        }

        GUI.enabled = priorEnabled && !spawning && canUndo;
        try
        {
            if (Button(new Rect(835, 572, 233, 40), L("撤銷上次生成", "Undo last spawn")))
                undo();
        }
        finally
        {
            GUI.enabled = priorEnabled;
        }
    }

    private void RefreshResults()
    {
        catalogRevision = catalog.Revision;
        savedRevision = saved.Revision;
        wasReady = catalog.IsReady;
        string query = search.Trim();
        results.Clear();
        results.AddRange(catalog.Items.Where(item =>
            item.AppearsIn(category) && ItemFilters.Matches(item, category, activeFilter) && InLibraryMode(item.Key) &&
            (query.Length == 0 || item.Key.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                item.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                item.EnglishName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                item.SearchAliases.Contains(query, StringComparison.OrdinalIgnoreCase))));
        results.Sort(CompareResults);

        if (results.Count == 0 && catalog.IsReady && category == Category.All && activeFilter == ItemFacet.All &&
            mode == LibraryMode.Catalog && catalog.TryResolveSpawn(query, out var typed) && typed != null)
            results.Add(typed);

        if (mode == LibraryMode.Sets && selectedLine >= 0 && selectedLine < draftLines.Count)
            catalog.TryFind(draftLines[selectedLine].Key, out selection);
        else if (selection != null)
            selection = results.Find(item => item.Key == selection.Key);
        page = Math.Min(page, LastPage);
    }

    private int CompareResults(CatalogItem left, CatalogItem right)
    {
        if (mode == LibraryMode.Recent && sort == SortOrder.Recent)
            return saved.RecentRank(left.Key).CompareTo(saved.RecentRank(right.Key));
        int comparison = sort switch
        {
            SortOrder.CaloriesHigh => CompareNumber(left.Filters?.Food?.Calories, right.Filters?.Food?.Calories, true),
            SortOrder.CaloriesLow => CompareNumber(left.Filters?.Food?.Calories, right.Filters?.Food?.Calories, false),
            SortOrder.WeightHigh => CompareNumber(left.WeightKg, right.WeightKg, true),
            SortOrder.WeightLow => CompareNumber(left.WeightKg, right.WeightKg, false),
            _ => 0
        };
        if (comparison == 0)
            comparison = StringComparer.OrdinalIgnoreCase.Compare(left.Name, right.Name);
        return comparison == 0 ? StringComparer.OrdinalIgnoreCase.Compare(left.Key, right.Key) : comparison;
    }

    private static int CompareNumber(float? left, float? right, bool descending)
    {
        if (left is not float a || !float.IsFinite(a))
            return right is float b && float.IsFinite(b) ? 1 : 0;
        if (right is not float other || !float.IsFinite(other))
            return -1;
        return descending ? other.CompareTo(a) : a.CompareTo(other);
    }

    private int LastPage => Math.Max(0, (results.Count - 1) / pageSize);
    private string L(string chineseText, string englishText) => UiText.Get(uiLanguage, englishText, chineseText);

    private static (string Chinese, string English) CategoryNames(Category category)
    {
        foreach (var (id, chineseText, englishText) in Categories)
        {
            if (id == category)
                return (chineseText, englishText);
        }
        return ("其他", "Other");
    }

    private bool Button(Rect area, string text, bool selected = false, GUIStyle? style = null)
    {
        bool enabled = GUI.enabled;
        var color = area.Contains(Event.current.mousePosition) && enabled ? Hover : selected && enabled ? Selected : Field;
        Paint(area, color);
        Label(area, text, style ?? buttonStyle, !enabled ? Muted : selected ? Accent : Text);
        return GUI.Button(area, "", buttonStyle);
    }

    private static void Paint(Rect rect, Color color)
    {
        if (Event.current.type == EventType.Repaint)
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, 0f, 0f);
    }

    private static void Label(Rect rect, string text, GUIStyle style, Color color)
    {
        if (Event.current.type == EventType.Repaint)
        {
            style.normal.textColor = color;
            GUI.Label(rect, text, style);
        }
    }

    private void EnsureStyles(int textScale)
    {
        if (titleStyle == null || fontLanguage != uiLanguage || fontItemLanguage != itemLanguage)
        {
            if (font != null)
                UnityEngine.Object.Destroy(font);
            var faces = new[] { FontFor(uiLanguage), FontFor(itemLanguage), "Segoe UI", "Microsoft JhengHei", "Microsoft YaHei", "Yu Gothic", "Malgun Gothic" }
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            font = Font.CreateDynamicFontFromOSFont(new Il2CppStringArray(faces), 16);
            fontLanguage = uiLanguage;
            fontItemLanguage = itemLanguage;
            appliedTextScale = 0;

            titleStyle = MakeStyle(TextAnchor.MiddleLeft, FontStyle.Bold);
            labelStyle = MakeStyle(TextAnchor.MiddleLeft);
            smallStyle = MakeStyle(TextAnchor.MiddleLeft);
            profileNoticeStyle = MakeStyle(TextAnchor.MiddleLeft);
            profileNoticeStyle.wordWrap = true;
            idStyle = MakeStyle(TextAnchor.MiddleLeft);
            buttonStyle = MakeStyle(TextAnchor.MiddleCenter);
            listStyle = MakeStyle(TextAnchor.MiddleLeft);
            listStyle.padding = new RectOffset(8, 2, 0, 0);
        }
        if (appliedTextScale == textScale)
            return;

        appliedTextScale = textScale;
        float factor = textScale / 100f;
        titleStyle.fontSize = Mathf.RoundToInt(28 * factor);
        labelStyle.fontSize = Mathf.RoundToInt(15 * factor);
        smallStyle.fontSize = Mathf.RoundToInt(13 * factor);
        profileNoticeStyle.fontSize = smallStyle.fontSize;
        idStyle.fontSize = Mathf.RoundToInt(11 * factor);
        buttonStyle.fontSize = Mathf.RoundToInt(14 * factor);
        listStyle.fontSize = buttonStyle.fontSize;

        int firstVisible = page * pageSize;
        pageSize = textScale > 115 ? LargeTextPageSize : StandardPageSize;
        page = Math.Min(firstVisible / pageSize, LastPage);
    }

    private static string FontFor(SpawnerLanguage language) => language switch
    {
        SpawnerLanguage.TraditionalChinese => "Microsoft JhengHei",
        SpawnerLanguage.SimplifiedChinese => "Microsoft YaHei",
        SpawnerLanguage.Japanese => "Yu Gothic",
        SpawnerLanguage.Korean => "Malgun Gothic",
        _ => "Segoe UI"
    };

    private GUIStyle MakeStyle(TextAnchor anchor, FontStyle weight = FontStyle.Normal)
    {
        var style = new GUIStyle
        {
            font = font,
            fontStyle = weight,
            alignment = anchor,
            clipping = TextClipping.Clip
        };
        style.normal.textColor = Text;
        style.focused.textColor = Text;
        style.hover.textColor = Text;
        style.active.textColor = Text;
        return style;
    }
}
