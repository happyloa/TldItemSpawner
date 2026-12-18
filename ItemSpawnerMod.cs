using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Il2Cpp;
using Il2CppInterop.Runtime.Injection;
using Il2CppTLD.AddressableAssets;
using MelonLoader;
using MelonLoader.Utils;
using ModSettings;
using UnityEngine;
using UnityEngine.AddressableAssets;
using GameInput = Il2Cpp.InputManager;
using UnityObject = UnityEngine.Object;

[assembly: MelonInfo(typeof(TldItemSpawner.ItemSpawnerMod), "Item Spawner", "1.5.3", "happyloa")]
[assembly: MelonGame("Hinterland", "TheLongDark")]

namespace TldItemSpawner;

public sealed class ItemSpawnerMod : MelonMod
{
    private readonly SpawnerSettings settings = new();
    private readonly SettingsText settingsText = new();
    private readonly SpawnUndo undo = new();
    private ItemCatalog catalog = null!;
    private SavedItems saved = null!;
    private SpawnerView view = null!;
    private GameObject? contextObject;
    private SpawnerInputContext? context;
    private PlayerManager? player;
    private PlayerControlMode previousMode;
    private bool wasCursorVisible;
    private CursorLockMode previousCursorLock;
    private SpawnBatch? request;
    private string? openScene;
    private bool open;
    private bool closeRequested;
    private bool undoRequested;
    private bool ignoreNextOpenCheck;

    public override void OnInitializeMelon()
    {
        ClassInjector.RegisterTypeInIl2Cpp<SpawnerInputContext>();
        SpawnUndo.Current = undo;
        catalog = new ItemCatalog(LoggerInstance);
        saved = new SavedItems(Path.Combine(MelonEnvironment.UserDataDirectory, "TldItemSpawner.lists.json"), message => LoggerInstance.Warning(message));
        view = new SpawnerView(catalog, saved, new ItemPreview(LoggerInstance));
        settings.AddToModSettings("Item Spawner / 物品生成器");
        LoggerInstance.Msg("Ready. Open the item spawner in gameplay with the key set in Mod Settings (default P).");
    }

    public override void OnUpdate()
    {
        if (catalog is null || view is null)
            return;

        try
        {
            settingsText.AddToGameTable();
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
            view.Draw(settings, request != null, () => closeRequested = true, BeginSpawn,
                undo.Available, () => undoRequested = true);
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
        undo.Clear();
    }

    public override void OnDeinitializeMelon()
    {
        Close();
        undo.Clear();
        SpawnUndo.Current = null;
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
        if (closeRequested || player == null || player.PlayerIsDead() ||
            openScene != GameManager.m_ActiveScene || GameManager.IsMainMenuActive())
        {
            Close();
            return;
        }

        // The system dialog takes focus from Unity until the player finishes choosing a file.
        if (view.UpdateSetFileDialog(LoggerInstance))
            return;

        if (!Application.isFocused || Input.GetKeyDown(KeyCode.Escape) ||
            (!view.TextInputFocused && settings.OpenKey != KeyCode.None && Input.GetKeyDown(settings.OpenKey)) ||
            player.GetControlMode() != PlayerControlMode.Locked || InterfaceManager.IsPanelLoadingEnabledOrLoading() ||
            GameInput.m_CurrentContext != context)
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
        else if (undoRequested)
        {
            undoRequested = false;
            UndoSummary result = undo.Apply(LoggerInstance);
            view.UndoFinished(result);
            LoggerInstance.Msg($"Undo spawn: removed {result.Removed}, skipped {result.Skipped} units.");
        }
    }

    private void Close()
    {
        if (!open)
            return;

        open = false;
        closeRequested = false;
        undoRequested = false;
        ignoreNextOpenCheck = true;
        try
        {
            try
            {
                if (request != null)
                    FinishSpawn(request, true);
            }
            finally
            {
                view.Close();
            }
        }
        catch (Exception error)
        {
            LoggerInstance.Error(error);
        }
        finally
        {
            RestoreGameplayInput();
        }
    }

    private void RestoreGameplayInput()
    {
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
                try
                {
                    GameInput.ShowCursor(wasCursorVisible);
                }
                finally
                {
                    Cursor.lockState = previousCursorLock;
                    Cursor.visible = wasCursorVisible;
                }
            }
        }
    }

    private void BeginSpawn(IReadOnlyList<SpawnLine> lines)
    {
        if (request != null || undoRequested || lines.Count == 0 || catalog.HasPendingSpawnItems(lines))
            return;
        var transform = GameManager.GetPlayerTransform();
        if (transform != null)
            request = new SpawnBatch(lines, transform);
    }

    private static readonly long SpawnBudgetTicks = System.Diagnostics.Stopwatch.Frequency * 2 / 1000;

    private void ContinueSpawn(SpawnBatch job)
    {
        if (player == null)
        {
            FinishSpawn(job, true);
            return;
        }

        // Always try one placement. Yield after expensive prefabs without increasing the six-object ceiling.
        long started = System.Diagnostics.Stopwatch.GetTimestamp();
        for (int attempt = 0; attempt < 6 && job.Index < job.Lines.Length; attempt++)
        {
            if (attempt > 0 && System.Diagnostics.Stopwatch.GetTimestamp() - started >= SpawnBudgetTicks)
                break;
            var line = job.Lines[job.Index];
            try
            {
                if (job.CurrentItem == null && !catalog.TryResolveSpawn(line.Key, out job.CurrentItem))
                    throw new InvalidOperationException("This item is unavailable in the current game.");
                var item = job.CurrentItem!;
                int created = item.Primary == Category.Decor
                    ? SpawnDecoration(item, job)
                    : SpawnGear(player, item, line, job);
                job.Placed += created;
                job.LinePlaced += created;
                if (job.LinePlaced == line.Quantity)
                    FinishLine(job, line);
            }
            catch (Exception error)
            {
                LoggerInstance.Warning($"Stopped placing {line.Key} after {job.LinePlaced}/{line.Quantity}: {error.Message}");
                FinishLine(job, line);
            }
        }
        if (job.Index == job.Lines.Length)
            FinishSpawn(job, false);
    }

    private void FinishLine(SpawnBatch job, SpawnLine line)
    {
        if (job.LinePlaced > 0)
        {
            job.Recent.Add(line.Key);
            string curing = job.LineInitialCure is float initial ? $"; initial curing {initial:P0}" : "";
            LoggerInstance.Msg($"Placed {job.LinePlaced}/{line.Quantity} × {line.Key} ({job.LineObjects} ground objects{curing}).");
        }
        job.Index++;
        job.LinePlaced = 0;
        job.LineObjects = 0;
        job.LineInitialCure = null;
        job.CurrentItem = null;
        job.Radius = 0f;
    }

    private void FinishSpawn(SpawnBatch job, bool interrupted)
    {
        request = null;
        if (interrupted && job.Index < job.Lines.Length && job.LinePlaced > 0)
            FinishLine(job, job.Lines[job.Index]);
        if (job.Recent.Count > 0)
            view.ProfileWriteCompleted(saved.RecordRecent(job.Recent));
        int remaining = job.Requested - job.Placed;
        undo.Remember(job.Objects);
        view.SpawnFinished(new SpawnSummary(job.Placed, job.Requested, remaining, interrupted, job.Objects.Count));
        LoggerInstance.Msg($"{(interrupted ? "Spawn interrupted" : "Spawn finished")}: {job.Placed}/{job.Requested} units placed as {job.Objects.Count} ground objects.");
    }

    private static int SpawnGear(PlayerManager player, CatalogItem entry, SpawnLine line, SpawnBatch job)
    {
        var instance = entry.Guid.Length > 0
            ? GearItem.InstantiateGearItem(new AssetReferenceGearItem(entry.Guid))
            : GearItem.InstantiateGearItem(entry.AssetKey.Length > 0 ? entry.AssetKey : entry.Key);
        if (instance == null)
            throw new InvalidOperationException("This gear prefab is unavailable in the current game.");

        try
        {
            instance.SkipSpawnChanceRollInitialDecayAndAutoEvolve();
            bool evolves = PrepareFreshItem(instance);
            Vector3 position = FindPosition(instance.gameObject, job, evolves && entry.Detail == Category.Hides);
            var item = player.FinishInstantiateItemAtLocation(instance, 1, position, true);
            if (item == null)
                throw new InvalidOperationException("The game could not place this item on the ground.");

            if (evolves && !PrepareFreshItem(item))
                throw new InvalidOperationException("The game replaced the fresh item during placement.");

            var stack = item.GetStackableItem();
            // Each evolving object needs its own curing progress and its own ground placement.
            int created = stack != null && !evolves ? line.Quantity - job.LinePlaced : 1;
            if (stack != null)
                stack.m_Units = created;
            if (entry.HasCondition)
                item.SetNormalizedHP(line.Condition / 100f, false);
            if (evolves)
                job.LineInitialCure = Math.Max(job.LineInitialCure ?? 0f, item.m_EvolveItem.GetEvolveProgressValue());
            job.Placement.Reserve(item.transform.position, job.Radius);
            job.Objects.Add(new SpawnUndo.PlacedItem(item, created));
            job.LineObjects++;
            return created;
        }
        catch
        {
            if (instance != null)
                GearManager.DestroyGearObject(instance);
            throw;
        }
    }

    private static bool PrepareFreshItem(GearItem item)
    {
        var evolve = item.m_EvolveItem;
        if (evolve == null)
            return false;
        evolve.m_ForceNoAutoEvolve = true;
        evolve.SetEvolveProgressValue(0f);
        return true;
    }

    private static int SpawnDecoration(CatalogItem item, SpawnBatch job)
    {
        if (!AssetHelper.TryInstantiateAsset(item.Guid, out DecorationItem decor, null, false, true) || decor == null)
            throw new InvalidOperationException("This decoration prefab is unavailable in the current game.");
        try
        {
            Vector3 position = FindPosition(decor.gameObject, job);
            decor.transform.SetPositionAndRotation(position + Vector3.up * 0.15f, Quaternion.Euler(0f, job.Heading, 0f));
            decor.DropToReferencePosition(position);
            job.Placement.Reserve(decor.transform.position, job.Radius);
            job.Objects.Add(new SpawnUndo.PlacedItem(decor));
            job.LineObjects++;
        }
        catch
        {
            if (!Addressables.ReleaseInstance(decor.gameObject))
                UnityObject.Destroy(decor.gameObject);
            throw;
        }
        return 1;
    }

    private static Vector3 FindPosition(GameObject instance, SpawnBatch job, bool flatMaterial = false)
    {
        if (job.Radius == 0f)
        {
            job.Radius = SpawnPlacement.Radius(instance);
            if (flatMaterial)
                job.Radius = Math.Min(job.Radius, 0.26f);
        }
        if (job.Placement.TryFind(job.Radius, out var position))
            return position;
        throw new InvalidOperationException("No open ground near the player for this item.");
    }

    private sealed class SpawnBatch
    {
        internal readonly SpawnLine[] Lines;
        internal readonly SpawnPlacement Placement;
        internal readonly float Heading;
        internal readonly int Requested;
        internal readonly List<string> Recent = new();
        internal readonly List<SpawnUndo.PlacedItem> Objects = new();
        internal int Index;
        internal int LinePlaced;
        internal int LineObjects;
        internal float? LineInitialCure;
        internal int Placed;
        internal float Radius;
        internal CatalogItem? CurrentItem;

        internal SpawnBatch(IReadOnlyList<SpawnLine> lines, Transform player)
        {
            Lines = lines.ToArray();
            Placement = new SpawnPlacement(player);
            Heading = player.eulerAngles.y;
            Requested = Lines.Sum(line => line.Quantity);
        }
    }
}

public sealed class SpawnerInputContext : MonoBehaviour
{
    public SpawnerInputContext(IntPtr pointer) : base(pointer) { }
}

internal enum SpawnerLanguage
{
    Auto, TraditionalChinese, English, German, Russian, French, Japanese, Korean, SimplifiedChinese, Swedish,
    Turkish, Norwegian, Spanish, PortuguesePortugal, PortugueseBrazil, Dutch, Finnish, Italian, Polish, Ukrainian
}

internal sealed class SpawnerSettings : JsonModSettings
{
    internal const int MinimumScalePercent = 70;
    internal const int MaximumScalePercent = 130;
    internal const int ScaleStepPercent = 5;

    [Name(SettingsText.Open, Localize = true)]
    [Description(SettingsText.OpenHelp, Localize = true)]
    public KeyCode OpenKey = KeyCode.P;

    [Name(SettingsText.Language, Localize = true)]
    [Description(SettingsText.LanguageHelp, Localize = true)]
    [Choice("Auto / 自動", "繁體中文", "English", "Deutsch", "Русский", "Français", "日本語", "한국어", "简体中文",
        "Svenska", "Türkçe", "Norsk", "Español", "Português (Portugal)", "Português (Brasil)", "Nederlands",
        "Suomi", "Italiano", "Polski", "Українська")]
    public SpawnerLanguage Language = SpawnerLanguage.Auto;

    [Section(SettingsText.Interface, Localize = true)]
    [Name(SettingsText.Panel, Localize = true)]
    [Description(SettingsText.PanelHelp, Localize = true)]
    [Slider(MinimumScalePercent, MaximumScalePercent, NumberFormat = "{0:0}%")]
    public int PanelScalePercent = 100;

    [Name(SettingsText.Text, Localize = true)]
    [Description(SettingsText.TextHelp, Localize = true)]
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
