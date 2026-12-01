using System;
using Il2Cpp;
using Il2CppInterop.Runtime.Injection;
using Il2CppTLD.AddressableAssets;
using MelonLoader;
using ModSettings;
using UnityEngine;
using UnityEngine.AddressableAssets;
using GameInput = Il2Cpp.InputManager;
using UnityObject = UnityEngine.Object;

[assembly: MelonInfo(typeof(TldItemSpawner.ItemSpawnerMod), "Item Spawner", "1.2.1", "happyloa")]
[assembly: MelonGame("Hinterland", "TheLongDark")]

namespace TldItemSpawner;

public sealed class ItemSpawnerMod : MelonMod
{
    private readonly SpawnerSettings settings = new();
    private ItemCatalog catalog = null!;
    private SpawnerView view = null!;
    private GameObject? contextObject;
    private SpawnerInputContext? context;
    private PlayerManager? player;
    private PlayerControlMode previousMode;
    private bool wasCursorVisible;
    private CursorLockMode previousCursorLock;
    private SpawnRequest? request;
    private string? openScene;
    private bool open;
    private bool closeRequested;
    private bool ignoreNextOpenCheck;

    public override void OnInitializeMelon()
    {
        ClassInjector.RegisterTypeInIl2Cpp<SpawnerInputContext>();
        catalog = new ItemCatalog(LoggerInstance);
        view = new SpawnerView(catalog);
        settings.AddToModSettings("Item Spawner / 物品生成器");
        LoggerInstance.Msg("Ready. Open the item spawner in gameplay with the key set in Mod Settings (default P).");
    }

    public override void OnUpdate()
    {
        if (catalog is null || view is null)
            return;

        try
        {
            catalog.Update();
            if (open)
            {
                UpdateOpenWindow();
                return;
            }

            if (ignoreNextOpenCheck)
            {
                ignoreNextOpenCheck = false;
                return;
            }

            if (settings.OpenKey != KeyCode.None && Application.isFocused && Input.GetKeyDown(settings.OpenKey) &&
                GameManager.HasPlayerObject() && !GameManager.IsMainMenuActive() &&
                !InterfaceManager.IsOverlayActiveCached() && !InterfaceManager.IsPanelLoadingEnabledOrLoading() &&
                !uConsole.IsOn())
            {
                var currentPlayer = GameManager.GetPlayerManagerComponent();
                if (currentPlayer != null && currentPlayer.GetControlMode() == PlayerControlMode.Normal &&
                    !currentPlayer.PlayerIsDead() && !currentPlayer.IsActionInProgress)
                    Open(currentPlayer);
            }
        }
        catch (Exception error)
        {
            LoggerInstance.Error(error);
            if (open)
                Close();
        }
    }

    public override void OnGUI()
    {
        if (!open)
            return;
        try
        {
            view.Draw(settings, request != null, () => closeRequested = true, BeginSpawn);
        }
        catch (Exception error)
        {
            LoggerInstance.Error(error);
            closeRequested = true;
        }
    }

    public override void OnSceneWasInitialized(int buildIndex, string sceneName)
    {
        if (open)
            Close();
    }

    public override void OnDeinitializeMelon()
    {
        Close();
        catalog?.Cancel();
        if (contextObject != null)
            UnityObject.Destroy(contextObject);
    }

    private void Open(PlayerManager currentPlayer)
    {
        catalog.Scan();
        if (contextObject == null)
        {
            contextObject = new GameObject("Item Spawner Input");
            UnityObject.DontDestroyOnLoad(contextObject);
            context = contextObject.AddComponent<SpawnerInputContext>();
        }
        if (context == null)
            throw new InvalidOperationException("Could not create the menu input context.");

        player = currentPlayer;
        previousMode = currentPlayer.GetControlMode();
        previousCursorLock = Cursor.lockState;
        wasCursorVisible = Cursor.visible;
        openScene = GameManager.m_ActiveScene;
        open = true;
        view.Open(settings.Language);
        GameInput.PushContext(context);
        currentPlayer.SetControlMode(PlayerControlMode.Locked);
        GameInput.ShowCursor(true);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void UpdateOpenWindow()
    {
        if (closeRequested || !Application.isFocused || Input.GetKeyDown(KeyCode.Escape) ||
            (!view.SearchFocused && settings.OpenKey != KeyCode.None && Input.GetKeyDown(settings.OpenKey)) ||
            player == null || player.PlayerIsDead() || player.GetControlMode() != PlayerControlMode.Locked ||
            openScene != GameManager.m_ActiveScene || GameManager.IsMainMenuActive() ||
            InterfaceManager.IsPanelLoadingEnabledOrLoading() || GameInput.m_CurrentContext != context)
        {
            Close();
            return;
        }

        if (Cursor.lockState != CursorLockMode.None || !Cursor.visible)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        if (request != null)
            ContinueSpawn(request);
    }

    private void Close()
    {
        if (!open)
            return;

        open = false;
        closeRequested = false;
        ignoreNextOpenCheck = true;
        request = null;
        try
        {
            if (context != null && GameInput.HasContext(context))
                GameInput.PopContext(context);
        }
        finally
        {
            try
            {
                if (player != null && player.GetControlMode() == PlayerControlMode.Locked && !player.PlayerIsDead())
                    player.SetControlMode(previousMode);
            }
            finally
            {
                player = null;
                GameInput.ShowCursor(wasCursorVisible);
                Cursor.lockState = previousCursorLock;
                Cursor.visible = wasCursorVisible;
            }
        }
    }

    private void BeginSpawn(CatalogItem item, int quantity, int condition)
    {
        if (request == null)
            request = new SpawnRequest(item, quantity, condition);
    }

    private void ContinueSpawn(SpawnRequest job)
    {
        var transform = GameManager.GetPlayerTransform();
        if (player == null || transform == null)
        {
            request = null;
            return;
        }

        try
        {
            for (int i = 0; i < 6 && job.Spawned < job.Quantity; i++)
            {
                Vector3 position = GetDropPoint(transform, job.Spawned);
                job.Spawned += job.Item.Primary == Category.Decor
                    ? SpawnDecoration(job.Item, position, transform.eulerAngles.y)
                    : SpawnGear(player, job, position);
            }

            if (job.Spawned < job.Quantity)
                return;

            LoggerInstance.Msg($"Placed {job.Spawned} × {job.Item.Key} at player feet (condition {job.Condition}%, if applicable).");
            view.SpawnFinished(job.Item, job.Spawned, job.Quantity, job.Condition, null);
            request = null;
        }
        catch (Exception error)
        {
            LoggerInstance.Warning($"Spawn failed for {job.Item.Key} after {job.Spawned} units: {error}");
            view.SpawnFinished(job.Item, job.Spawned, job.Quantity, job.Condition, error.Message);
            request = null;
        }
    }

    private static Vector3 GetDropPoint(Transform transform, int index)
    {
        var camera = GameManager.GetMainCamera();
        Vector3 forward = camera != null ? camera.transform.forward : transform.forward;
        forward.y = 0f;
        forward = forward.sqrMagnitude > 0.01f ? forward.normalized : transform.forward;
        var side = new Vector3(forward.z, 0f, -forward.x);
        float sideOffset = (index % 5 - 2) * 0.19f;
        float distance = 0.68f + index / 5 % 5 * 0.17f;
        Vector3 foot = transform.position;
        Vector3 offset = forward * distance + side * sideOffset;
        int layers = PlayerManager.GetLayerMaskForPlacementPosition();
        if (Physics.Linecast(foot + Vector3.up * 0.75f, foot + offset + Vector3.up * 0.75f,
            layers, QueryTriggerInteraction.Ignore))
            offset = Vector3.zero;
        return foot + offset;
    }

    private static int SpawnGear(PlayerManager player, SpawnRequest job, Vector3 position)
    {
        var instance = job.Reference != null
            ? GearItem.InstantiateGearItem(job.Reference)
            : GearItem.InstantiateGearItem(job.Item.AssetKey.Length > 0 ? job.Item.AssetKey : job.Item.Key);
        if (instance == null)
            throw new InvalidOperationException("This gear prefab is unavailable in the current game.");

        try
        {
            var item = player.FinishInstantiateItemAtLocation(instance, 1, position, true);
            if (item == null)
                throw new InvalidOperationException("The game could not place this item on the ground.");

            var stack = item.GetStackableItem();
            int created = stack != null ? job.Quantity - job.Spawned : 1;
            if (stack != null)
                stack.m_Units = created;
            if (job.Item.HasCondition)
                item.SetNormalizedHP(job.Condition / 100f, false);
            return created;
        }
        catch
        {
            if (instance != null)
                GearManager.DestroyGearObject(instance);
            throw;
        }
    }

    private static int SpawnDecoration(CatalogItem item, Vector3 position, float heading)
    {
        if (!AssetHelper.TryInstantiateAsset(item.Guid, out DecorationItem decor, null, false, true) || decor == null)
            throw new InvalidOperationException("This decoration prefab is unavailable in the current game.");
        try
        {
            decor.transform.SetPositionAndRotation(position + Vector3.up * 0.15f, Quaternion.Euler(0f, heading, 0f));
            decor.DropToReferencePosition(position);
        }
        catch
        {
            if (!Addressables.ReleaseInstance(decor.gameObject))
                UnityObject.Destroy(decor.gameObject);
            throw;
        }
        return 1;
    }

    private sealed class SpawnRequest
    {
        internal readonly CatalogItem Item;
        internal readonly int Quantity;
        internal readonly int Condition;
        internal readonly AssetReferenceGearItem? Reference;
        internal int Spawned;

        internal SpawnRequest(CatalogItem item, int quantity, int condition)
        {
            Item = item;
            Quantity = quantity;
            Condition = condition;
            if (item.Primary != Category.Decor && item.Guid.Length != 0)
                Reference = new AssetReferenceGearItem(item.Guid);
        }
    }
}

public sealed class SpawnerInputContext : MonoBehaviour
{
    public SpawnerInputContext(IntPtr pointer) : base(pointer) { }
}

internal enum SpawnerLanguage { Auto, TraditionalChinese, English }

internal sealed class SpawnerSettings : JsonModSettings
{
    internal const int MinimumScalePercent = 70;
    internal const int MaximumScalePercent = 130;
    internal const int ScaleStepPercent = 5;

    [Name("Open item spawner / 開啟物品生成器")]
    [Description("Keyboard shortcut used during gameplay. / 遊戲中的開啟按鍵。")]
    public KeyCode OpenKey = KeyCode.P;

    [Name("Menu language / 選單語言")]
    [Description("Auto follows the game language. Item names use the game's translation. / 自動跟隨遊戲語言，物品名稱使用遊戲翻譯。")]
    [Choice("Auto / 自動", "繁體中文", "English")]
    public SpawnerLanguage Language = SpawnerLanguage.Auto;

    [Section("Interface / 介面")]
    [Name("Panel scale / 介面縮放")]
    [Description("Relative to the size chosen for the current resolution. / 以目前解析度的自動大小為基準。")]
    [Slider(MinimumScalePercent, MaximumScalePercent, NumberFormat = "{0:0}%")]
    public int PanelScalePercent = 100;

    [Name("Text scale / 文字縮放")]
    [Description("Adjusts the text inside the panel. / 調整面板內的文字大小。")]
    [Slider(MinimumScalePercent, MaximumScalePercent, NumberFormat = "{0:0}%")]
    public int TextScalePercent = 100;

    internal int PanelScale => ClampScale(PanelScalePercent);
    internal int TextScale => ClampScale(TextScalePercent);

    internal void AdjustPanelScale(int change) => AdjustScale(ref PanelScalePercent, change);
    internal void AdjustTextScale(int change) => AdjustScale(ref TextScalePercent, change);

    internal static int ClampScale(int percent) => Math.Clamp(percent, MinimumScalePercent, MaximumScalePercent);

    private void AdjustScale(ref int percent, int change)
    {
        int updated = ClampScale(ClampScale(percent) + change);
        if (updated == percent)
            return;

        percent = updated;
        Save();
        RefreshGUI();
    }
}
