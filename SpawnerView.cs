using System;
using System.Collections.Generic;
using System.Linq;
using Il2Cpp;
using UnityEngine;

namespace TldItemSpawner;

internal sealed class SpawnerView
{
    private const int PageSize = 8;
    private const float Width = 848f;
    private const float Height = 628f;
    private const float CategoryRowHeight = 27f;
    private const float CategorySectionHeight = 27f;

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
    private readonly List<CatalogItem> results = new();
    private Category category;
    private CatalogItem? selection;
    private GUIStyle? titleStyle;
    private GUIStyle labelStyle = null!;
    private GUIStyle smallStyle = null!;
    private GUIStyle idStyle = null!;
    private GUIStyle buttonStyle = null!;
    private GUIStyle listStyle = null!;
    private Font? font;
    private bool chinese;
    private string search = "";
    private bool searchSelectAll;
    private float categoryOffset;
    private bool draggingCategoryScrollbar;
    private float categoryDragDelta;
    private int catalogRevision = -1;
    private bool wasReady;
    private int page;
    private int quantity = 1;
    private int condition = 100;
    private string status = "";
    private bool statusIsError;

    internal SpawnerView(ItemCatalog catalog) => this.catalog = catalog;
    internal bool SearchFocused { get; private set; }

    internal void Open(SpawnerLanguage language)
    {
        string gameLanguage = Localization.Language ?? "";
        chinese = language == SpawnerLanguage.TraditionalChinese ||
            (language == SpawnerLanguage.Auto &&
                (gameLanguage.Contains("Chinese", StringComparison.OrdinalIgnoreCase) || gameLanguage.Contains("中文")));
        status = "";
        quantity = 1;
        condition = 100;
        SearchFocused = false;
        searchSelectAll = false;
        draggingCategoryScrollbar = false;
        catalogRevision = -1;
    }

    internal void SpawnFinished(CatalogItem item, int amount, int requested, int actualCondition, string? error)
    {
        statusIsError = error != null;
        if (statusIsError)
            status = L($"已放置 {amount}/{requested} 件。其餘無法放置。", $"Placed {amount}/{requested}. The rest could not be placed.");
        else
            status = L($"已放置 {amount} 件 {item.Name}", $"Placed {amount} × {item.Name}");
        if (amount > 0 && item.HasCondition && !statusIsError)
            status += L($"（狀況 {actualCondition}%）", $" ({actualCondition}% condition)");
    }

    internal void Draw(KeyCode openKey, bool spawning, Action close, Action<CatalogItem, int, int> spawn)
    {
        EnsureStyles();
        if (catalogRevision != catalog.Revision || wasReady != catalog.IsReady)
            RefreshResults();

        var oldMatrix = GUI.matrix;
        var oldColor = GUI.color;
        var oldContentColor = GUI.contentColor;
        var oldBackgroundColor = GUI.backgroundColor;
        var oldDepth = GUI.depth;
        float scale = Mathf.Min(1.25f, (Screen.width - 28f) / Width, (Screen.height - 28f) / Height);
        if (scale <= 0f)
            return;
        try
        {
            GUI.depth = -1000;
            GUI.color = Color.white;
            GUI.contentColor = Color.white;
            GUI.backgroundColor = Color.white;
            Paint(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, 0.45f));
            GUI.matrix = Matrix4x4.TRS(
                new Vector3((Screen.width - Width * scale) / 2f, (Screen.height - Height * scale) / 2f, 0f),
                Quaternion.identity, new Vector3(scale, scale, 1f));
            DrawHeader(openKey, close);
            DrawCategories();
            DrawResults(spawning);
            DrawControls(spawning, spawn);
        }
        finally
        {
            GUI.depth = oldDepth;
            GUI.matrix = oldMatrix;
            GUI.color = oldColor;
            GUI.contentColor = oldContentColor;
            GUI.backgroundColor = oldBackgroundColor;
        }
    }

    private void DrawHeader(KeyCode openKey, Action close)
    {
        Paint(new Rect(0, 0, Width, Height), Background);
        Paint(new Rect(0, 0, Width, 3), Accent);
        Label(new Rect(24, 16, 470, 34), L("物品生成器", "Item Spawner"), titleStyle!, Text);
        Label(new Rect(24, 50, 460, 20), L("將選取的物品放到角色腳邊", "Place selected items at your feet"), smallStyle, Muted);
        string shortcut = openKey == KeyCode.None ? "Esc" : $"{openKey} / Esc";
        Label(new Rect(678, 27, 96, 34), shortcut, buttonStyle, Muted);
        if (Button(new Rect(782, 26, 42, 36), "×"))
            close();
        Paint(new Rect(0, 82, Width, 1), Line);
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
                    category = id;
                    page = 0;
                    SearchFocused = false;
                    RefreshResults();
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

    private void DrawResults(bool spawning)
    {
        var searchRect = new Rect(207, 93, 551, 36);
        string input = EditSearch(searchRect);
        if (Button(new Rect(767, 93, 57, 36), L("清除", "Clear")))
            input = "";
        if (input != search)
        {
            search = input;
            page = 0;
            RefreshResults();
        }

        string indexText = catalog.IsReady
            ? L($"{results.Count} 項結果 · 共 {catalog.Count} 項", $"{results.Count} results · {catalog.Count} total")
            : L($"載入物品中… 已找到 {catalog.Count} 項", $"Loading items… {catalog.Count} found");
        Label(new Rect(208, 134, 615, 20), indexText, smallStyle, Muted);

        if (Event.current.type == EventType.ScrollWheel && new Rect(204, 157, 620, 326).Contains(Event.current.mousePosition))
        {
            page = Mathf.Clamp(page + Math.Sign(Event.current.delta.y), 0, LastPage);
            Event.current.Use();
        }

        if (results.Count == 0)
            Label(new Rect(215, 170, 602, 30), L("找不到符合的物品。", "No matching items."), labelStyle, Muted);
        int first = page * PageSize;
        for (int i = 0; i < PageSize && first + i < results.Count; i++)
        {
            var item = results[first + i];
            var row = new Rect(207, 157 + i * 41, 617, 37);
            var color = selection?.Key == item.Key ? Selected : Field;
            if (row.Contains(Event.current.mousePosition))
                color = Hover;
            Paint(row, color);
            var (primaryChinese, primaryEnglish) = CategoryNames(item.Primary);
            if (GUI.Button(row, "", buttonStyle) && !spawning)
            {
                selection = item;
                SearchFocused = false;
                status = "";
            }
            Label(new Rect(row.x + 10, row.y + 1, row.width - 152, 18), item.Name, labelStyle, Text);
            Label(new Rect(row.x + 10, row.y + 20, row.width - 152, 13), item.Key, idStyle, Muted);
            Label(new Rect(row.xMax - 133, row.y, 122, row.height), L(primaryChinese, primaryEnglish), buttonStyle, Accent);
        }

        if (Button(new Rect(207, 490, 92, 31), L("上一頁", "‹ Previous")))
            page = Math.Max(0, page - 1);
        Label(new Rect(305, 490, 100, 31), $"{page + 1} / {LastPage + 1}", buttonStyle, Muted);
        if (Button(new Rect(409, 490, 92, 31), L("下一頁", "Next ›")))
            page = Math.Min(LastPage, page + 1);
    }

    private string EditSearch(Rect rect)
    {
        var current = Event.current;
        if (current.type == EventType.MouseDown && current.button == 0)
        {
            SearchFocused = rect.Contains(current.mousePosition);
            searchSelectAll = false;
            if (SearchFocused)
                current.Use();
        }

        Paint(rect, SearchFocused ? Selected : Field);
        string value = search;
        if (SearchFocused && current.type == EventType.KeyDown)
        {
            if (current.control && current.keyCode == KeyCode.A)
                searchSelectAll = true;
            else if (current.control && current.keyCode == KeyCode.V)
                value = (searchSelectAll ? "" : search) + (GUIUtility.systemCopyBuffer ?? "").Split('\r', '\n')[0];
            else if (current.keyCode == KeyCode.Backspace || current.keyCode == KeyCode.Delete)
                value = searchSelectAll || search.Length == 0 ? "" : search[..^1];
            else if (current.keyCode == KeyCode.Return || current.keyCode == KeyCode.KeypadEnter || current.keyCode == KeyCode.Tab)
                SearchFocused = false;
            else if (!current.control && !current.alt && current.character != '\0' && !char.IsControl(current.character))
                value = (searchSelectAll ? "" : search) + current.character;

            if (value != search)
                searchSelectAll = false;
            if (current.keyCode != KeyCode.Escape)
                current.Use();
        }

        if (value.Length > 90)
            value = value[..90];
        var textRect = new Rect(rect.x + 10, rect.y, rect.width - 20, rect.height);
        if (value.Length == 0 && !SearchFocused)
            Label(textRect, L("搜尋品名、英文名或 GEAR_ ID", "Search a name or GEAR_ ID"), smallStyle, Muted);
        else
            Label(textRect, value + (SearchFocused && !searchSelectAll ? "|" : ""), labelStyle, searchSelectAll ? Accent : Text);
        return value;
    }

    private void DrawControls(bool spawning, Action<CatalogItem, int, int> spawn)
    {
        Paint(new Rect(0, 537, Width, 1), Line);
        string selectedName = selection?.Name ?? L("請先選取物品", "Select an item");
        Label(new Rect(21, 546, 420, 23), selectedName, labelStyle, Text);
        string notice = spawning ? L("正在放置物品…", "Placing items…") : status;
        Label(new Rect(449, 546, 375, 23), notice, smallStyle, statusIsError ? Warning : Accent);

        Label(new Rect(21, 574, 66, 36), L("數量", "Quantity"), labelStyle, Muted);
        if (Button(new Rect(91, 574, 34, 36), "−"))
            quantity = Math.Max(1, quantity - (Event.current.shift ? 10 : 1));
        Label(new Rect(125, 574, 48, 36), quantity.ToString(), buttonStyle, Text);
        if (Button(new Rect(173, 574, 34, 36), "+"))
            quantity = Math.Min(100, quantity + (Event.current.shift ? 10 : 1));
        if (Button(new Rect(214, 574, 45, 36), "+10"))
            quantity = Math.Min(100, quantity + 10);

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

        bool priorEnabled = GUI.enabled;
        GUI.enabled = priorEnabled && selection != null && !spawning;
        try
        {
            if (Button(new Rect(664, 572, 160, 40), L("生成到腳邊", "Spawn at feet"), true) && selection != null)
                spawn(selection, quantity, condition);
        }
        finally
        {
            GUI.enabled = priorEnabled;
        }
    }

    private void RefreshResults()
    {
        catalogRevision = catalog.Revision;
        wasReady = catalog.IsReady;
        string query = search.Trim();
        results.Clear();
        results.AddRange(catalog.Items.Where(item =>
            (category == Category.All || item.Primary == category || item.Detail == category ||
                (category == Category.Unique && item.IsUnique)) &&
            (query.Length == 0 || item.Key.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                item.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                item.EnglishName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                item.SearchAliases.Contains(query, StringComparison.OrdinalIgnoreCase))));
        results.Sort((left, right) =>
        {
            int compared = StringComparer.OrdinalIgnoreCase.Compare(left.Name, right.Name);
            return compared == 0 ? StringComparer.OrdinalIgnoreCase.Compare(left.Key, right.Key) : compared;
        });

        if (results.Count == 0 && catalog.IsReady && category == Category.All && ItemCatalog.IsGearKey(query) &&
            !catalog.TryFind(query, out _))
            results.Add(new CatalogItem(query, L("依物品 ID 生成", "Spawn by exact ID"), query, "",
                Category.Other, Category.All, true));

        if (selection != null)
            selection = results.Find(item => item.Key == selection.Key);
        page = Math.Min(page, LastPage);
    }

    private int LastPage => Math.Max(0, (results.Count - 1) / PageSize);
    private string L(string chineseText, string englishText) => chinese ? chineseText : englishText;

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

    private void EnsureStyles()
    {
        if (titleStyle != null)
            return;
        font = Font.CreateDynamicFontFromOSFont("Microsoft JhengHei", 16);
        if (font != null && !font.HasCharacter('物'))
            font = Font.CreateDynamicFontFromOSFont("Noto Sans CJK TC", 16);
        if (font != null && !font.HasCharacter('物'))
            font = null;

        titleStyle = MakeStyle(28, TextAnchor.MiddleLeft, FontStyle.Bold);
        labelStyle = MakeStyle(15, TextAnchor.MiddleLeft);
        smallStyle = MakeStyle(13, TextAnchor.MiddleLeft);
        idStyle = MakeStyle(11, TextAnchor.MiddleLeft);
        buttonStyle = MakeStyle(14, TextAnchor.MiddleCenter);
        listStyle = MakeStyle(14, TextAnchor.MiddleLeft);
        listStyle.padding = new RectOffset(8, 2, 0, 0);
    }

    private GUIStyle MakeStyle(int size, TextAnchor anchor, FontStyle weight = FontStyle.Normal)
    {
        var style = new GUIStyle
        {
            font = font,
            fontSize = size,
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
