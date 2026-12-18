# Item Spawner for The Long Dark

![Item Spawner cover with survival gear in a snowy forest](assets/item-spawner-thumbnail.jpg)

Install [MelonLoader](https://github.com/LavaGang/MelonLoader) and [ModSettings](https://github.com/DigitalzombieTLD/ModSettings/releases), then place [TldItemSpawner.dll](https://github.com/happyloa/TldItemSpawner/releases/latest) in the game's `Mods` directory. Built against the Windows Steam Survival build 2.61, MelonLoader 0.7.3, and ModSettings 2.2.6.

In Survival Mode, press **P** to open the item spawner. Choose an item, set the quantity and condition, then click **Spawn at feet**. Each time the menu opens, quantity starts at **1** and condition starts at **100%**. Press **Esc** or click **×** to close it. The keyboard shortcut and menu language are configurable under **Options → Mod Settings → Item Spawner**.

The panel automatically scales with the game resolution. The **Panel −/+** and **Text −/+** buttons above the item list adjust the panel and its text independently, from 70% to 130%. The changes are saved immediately and can also be made in Mod Settings.

Select an item to preview its original in-game icon, see its content source, and add it to **Favorites**. Source labels identify the base game, Tales DLC, story content, and other mods when the loaded assets identify their origin. **Recent** lists the latest items you placed. Both are stored together with your saved sets in `UserData/TldItemSpawner.lists.json`.

If Item Spawner detects that another instance or an external edit changed this file while the game was open, it preserves the file on disk. Restart the game to load the current lists, then repeat the change you wanted to save.

Click the quantity to type or paste a value from 1 to 100, or use the quantity buttons.

To make a set, select an item and its quantity and condition, then select **Add to set**. Return to **Catalog** to add more items. Give the set a name and select **Save set** to reuse it later. In **Sets**, edits to an item's quantity or condition apply to the current draft immediately. Save the set to keep the changes, or select **Spawn set** to place the current draft. If an item in the set is still being indexed, the button waits for the catalog and shows the loading status. Switching away from an unsaved draft asks for a second click to discard it.

Select a saved set and click **Export set** to choose a folder and filename for its JSON file. Click **Import sets** to choose one JSON file. Files exported by older versions from `UserData/TldItemSpawner.Sets` still work. Import skips an identical set and adds a different set alongside your existing ones. Tabs in pasted set names become spaces.

The file chooser uses the Windows dialog on Windows and when running the Windows game through Proton. On macOS it uses the system Open and Save panels. Native Linux uses either `zenity` or `kdialog` from the desktop session. macOS and native Linux still require a working The Long Dark installation with MelonLoader and ModSettings.

Batch placement looks for clear ground near the player. Fresh hides and other items that cure on the ground start at zero curing progress and are placed individually. For stackable gear, the result shows the number of units and how many objects or stacks are on the ground. **Undo last spawn** removes the latest batch's untouched items in the current scene and reports how many it skipped.

The menu supports all 19 languages listed in the game's settings. Auto follows the game's current language, and Mod Settings also lets you choose a menu language. Item names always come from the game.

The list is built from the equipment and decoration assets available to the running game. The main filters follow the inventory tabs, with additional filters for plants, hides, weapons, ammunition, protective gear, wearable accessories, flasks, collectibles, and unique items. Search by the game's translated name, English name, or exact `GEAR_` identifier.

Each category has its own **Filter** menu. For example, clothing can be filtered by equipment slot, ammunition by weapon type, and decor by placement category. The **Sort** menu can order by name or base weight. Food also supports sorting by calories in either direction. The food filters use the game's natural and packaged flags, with separate options for drinks and raw meat or fish. Fixed portions show the game's total calories. For variable-weight portions, the menu shows the calorie range and sorts by its midpoint.

Supported item assets include the Instant Camera, recipe cards, Technical Backpack, Ballistic Vest, Rifle Holster, and Insulated Flask variants when their game content is loaded. One-time pickup effects follow the game's rules. For example, picking up another Technical Backpack does not grant another permanent capacity increase. The condition slider is available for items with condition.

## 繁體中文

先安裝 [MelonLoader](https://github.com/LavaGang/MelonLoader) 與 [ModSettings](https://github.com/DigitalzombieTLD/ModSettings/releases)，再將 [TldItemSpawner.dll](https://github.com/happyloa/TldItemSpawner/releases/latest) 放進遊戲的 `Mods` 資料夾。模組以 Windows Steam 生存版 2.61、MelonLoader 0.7.3 和 ModSettings 2.2.6 編譯。

在生存模式中按 **P**，選取物品及數量、狀況，再按 **生成到腳邊**。每次開啟選單時預設為 **1 件、100% 狀況**。按 **Esc** 或右上角 **×** 關閉。可在 **選項 → Mod Settings → Item Spawner / 物品生成器** 更改按鍵及選單語言。

面板會依遊戲解析度自動調整大小。選單上方的 **介面 −/+** 和 **文字 −/+** 可以分別調整面板與文字，範圍為 70%～130%。調整會立即儲存，也可在 Mod Settings 更改。

選取物品會顯示原版圖示和物品來源，也可以**加入收藏**。可確認來源時，會標出遊戲本體、遠境故事 DLC、故事模式或其他模組。**最近生成**會保留最近放置過的物品。收藏、最近生成和已儲存的套組都存在 `UserData/TldItemSpawner.lists.json`。

如果模組偵測到這份檔案在遊戲中被其他實例或外部程式改過，會保留磁碟上的檔案。重新啟動遊戲載入目前的清單，再重做剛才要儲存的變更。

點數量欄可以直接輸入或貼上 1 到 100，也可以繼續用數量按鈕調整。

要做套組時，先選好物品、數量與狀況，再按**加入套組**。可回到**目錄**繼續加入其他物品，最後替套組命名並按**儲存套組**。在**套組**頁改數量或狀況會立即更新草稿。按**儲存套組**即可保留變更，也可以按**生成整個套組**直接生成草稿裡的物品。若套組中有物品尚未完成索引，按鈕會暫停生成並顯示載入進度。切換時若有未儲存的草稿，介面會提示再按一次才捨棄。

選擇已儲存的套組後，按**匯出套組**即可選擇 JSON 的儲存位置與檔名。按**匯入套組**可選取一個 JSON 檔，舊版存在 `UserData/TldItemSpawner.Sets` 的檔案也可選取。匯入會略過已有的相同套組，內容不同的套組會各自保留。貼上的套組名稱若含 Tab，會轉成空格。

Windows 和透過 Proton 執行的 Windows 版遊戲使用 Windows 選檔視窗。macOS 使用系統的開啟和儲存視窗。原生 Linux 版使用桌面環境裡的 `zenity` 或 `kdialog`。macOS 和原生 Linux 需先能透過 MelonLoader 和 ModSettings 執行模組。

批量生成會在玩家附近尋找空地。會在地面乾化的物品，例如新鮮毛皮，會逐件放置，從 0% 開始乾化。可堆疊物品會分別顯示生成件數和地面堆數。按**撤銷上次生成**可收回目前場景中上一批仍在原處的物品，介面也會顯示略過件數。

介面支援遊戲選單中的全部 19 種語系。選擇「自動」會跟隨遊戲語言，也可以在 Mod Settings 指定介面語言。物品名稱一律由遊戲動態提供。

選單沿用遊戲的背包分類，再加上植物、毛皮、武器、彈藥、防護裝備、穿戴配件、保溫瓶、收藏品、獨特物品等篩選。可用遊戲翻譯的物品名稱、英文名稱或 `GEAR_` ID 搜尋。拍立得、食譜卡、科技背包、防彈背心、槍套和保溫瓶都會在其遊戲資產載入時列出。一次性效果遵守遊戲既有規則，例如再拾取一個科技背包不會再增加負重上限。

每個分類各有一組**篩選**，例如服裝按穿戴部位、彈藥按適用武器、裝飾按擺放種類。各分類可按名稱或基礎重量排序。食物依遊戲設定區分天然、人造和包裝食品，也可以篩選飲品、生肉與生魚，並依卡路里雙向排序。固定份量顯示整份卡路里，重量浮動的食物顯示範圍，排序時用範圍中點。

## Build

Use a .NET SDK with the .NET 6 targeting pack. Launch the modded game once to generate the IL2CPP interop assemblies and ensure that ModSettings is installed. Set `TLD_PATH` to the game folder and build:

```powershell
$env:TLD_PATH = 'D:\steam\steamapps\common\TheLongDark'
dotnet build TldItemSpawner.csproj -c Release
```

The compiled mod is in `bin/Release/net6.0/TldItemSpawner.dll`. The project references the local game, loader, and ModSettings assemblies. The release contains just the mod DLL.

Run the profile, set transfer, and Unicode checks with the .NET 10 SDK. These checks run without the game.

```powershell
dotnet run -c Release --project tests/ItemSpawner.Tests.csproj
```
