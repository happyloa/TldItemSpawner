# Item Spawner for The Long Dark

In Survival Mode, press **P** to open the item spawner. Choose an item, set the quantity and condition, then click **Spawn at feet**. Each time the menu opens, quantity starts at **1** and condition starts at **100%**. Press **Esc** or click **×** to close it. The keyboard shortcut and menu language are configurable under **Options → Mod Settings → Item Spawner**.

The panel automatically scales with the game resolution. The **Panel −/+** and **Text −/+** buttons above the item list adjust the panel and its text independently, from 70% to 130%. The changes are saved immediately and can also be made in Mod Settings.

The list is built from the equipment and decoration assets available to the running game. The main filters follow the inventory tabs, with additional filters for plants, hides, weapons, ammunition, protective gear, wearable accessories, flasks, collectibles, and unique items. Search by the game's translated name, English name, or exact `GEAR_` identifier.

Each category has its own **Filter** menu. For example, clothing can be filtered by equipment slot, ammunition by weapon type, and decor by placement category. The **Sort** menu can order by name or base weight. Food also supports sorting by calories in either direction. The food filters use the game's natural and packaged flags, with separate options for drinks and raw meat or fish. Fixed portions show the game's total calories. For variable-weight portions, the menu shows the calorie range and sorts by its midpoint.

Supported item assets include the Instant Camera, recipe cards, Technical Backpack, Ballistic Vest, Rifle Holster, and Insulated Flask variants when their game content is loaded. One-time pickup effects follow the game's rules. For example, picking up another Technical Backpack does not grant another permanent capacity increase. The condition slider is available for items with condition.

Install [MelonLoader](https://github.com/LavaGang/MelonLoader), [ModSettings](https://github.com/DigitalzombieTLD/ModSettings/releases), and place [TldItemSpawner.dll](https://github.com/happyloa/TldItemSpawner/releases) in the game's `Mods` directory. Built against the Windows Steam Survival build 2.60, MelonLoader 0.7.3, and ModSettings 2.2.5. Content availability depends on the game mode and the mounted DLC catalogs.

## 繁體中文

在生存模式中按 **P**，選取物品及數量、狀況，再按 **生成到腳邊**。每次開啟選單時預設為 **1 件、100% 狀況**。按 **Esc** 或右上角 **×** 關閉。可在 **選項 → Mod Settings → Item Spawner / 物品生成器** 更改按鍵及選單語言。

面板會依遊戲解析度自動調整大小。選單上方的 **介面 −/+** 和 **文字 −/+** 可以分別調整面板與文字，範圍為 70%～130%。調整會立即儲存，也可在 Mod Settings 更改。

選單沿用遊戲的背包分類，再加上植物、毛皮、武器、彈藥、防護裝備、穿戴配件、保溫瓶、收藏品、獨特物品等篩選。可用遊戲翻譯的物品名稱、英文名稱或 `GEAR_` ID 搜尋。拍立得、食譜卡、科技背包、防彈背心、槍套和保溫瓶都會在其遊戲資產載入時列出。一次性效果遵守遊戲既有規則，例如再拾取一個科技背包不會再增加負重上限。

每個分類各有一組**篩選**，例如服裝按穿戴部位、彈藥按適用武器、裝飾按擺放種類。各分類可按名稱或基礎重量排序。食物依遊戲設定區分天然、人造和包裝食品，也可以篩選飲品、生肉與生魚，並依卡路里雙向排序。固定份量顯示整份卡路里，重量浮動的食物顯示範圍，排序時用範圍中點。

將 [TldItemSpawner.dll](https://github.com/happyloa/TldItemSpawner/releases) 放進遊戲的 `Mods` 資料夾，需要 MelonLoader 與 ModSettings。

## Build

Use a .NET SDK with the .NET 6 targeting pack. Launch the modded game once to generate the IL2CPP interop assemblies and ensure that ModSettings is installed. Set `TLD_PATH` to the game folder and build:

```powershell
$env:TLD_PATH = 'D:\steam\steamapps\common\TheLongDark'
dotnet build TldItemSpawner.csproj -c Release
```

The compiled mod is in `bin/Release/net6.0/TldItemSpawner.dll`. The project references the local game, loader, and ModSettings assemblies. The release contains just the mod DLL.
