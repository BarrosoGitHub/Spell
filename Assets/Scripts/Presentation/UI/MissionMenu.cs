using System;
using UnityEngine;
using Unity.Services.CloudCode;

public sealed class MissionMenu : MonoBehaviour
{
    private GameManager game;
    private MissionManager missions;
    private Mission selected;
    private MissionMenuView view;
    private PlayerController blockedPlayer;
    private bool saving;

    private void Awake()
    {
        view = new MissionMenuView(transform, StartSelected, OpenInventory, CloseInventory, ApplyInventory);
    }

    private void Start()
    {
        UpdateMenu();
    }

    private void OnEnable()
    {
        game.OnGameStateChanged += GameStateChanged;
        missions.OnMissionSelected += MissionSelected;
        MissionSelected(missions.selectedMission);
    }

    private void OnDisable()
    {
        game.OnGameStateChanged -= GameStateChanged;
        missions.OnMissionSelected -= MissionSelected;
        if (selected != null) selected.OnStateChanged -= MissionStateChanged;
        selected = null;
        view.Hide();
        RestoreInput();
    }

    public void Initialize(GameManager owner, MissionManager manager)
    {
        game = owner;
        missions = manager;
    }

    private void UpdateMenu()
    {
        if ((selected != null && selected.State == selected.RunningState) || game.GameState == GameState.Paused)
        {
            view.Hide();
            RestoreInput();
            return;
        }

        BlockInput();
        bool ready = game.GameState == GameState.Playing && selected != null;
        string title = ready ? MissionMenuView.DisplayName(selected.GetType().Name) : "Loading...";
        view.ShowMenu(title, ready, ready && game.Inventory != null && game.Equipped != null && !saving);
    }

    private void BlockInput()
    {
        if (blockedPlayer != null || !game.playerController || !game.playerController.InputActions.enabled) return;

        blockedPlayer = game.playerController;
        blockedPlayer.InputActions.Disable();
    }

    private void RestoreInput()
    {
        if (blockedPlayer != null && blockedPlayer.isActiveAndEnabled)
            blockedPlayer.InputActions.Enable();

        blockedPlayer = null;
    }

    private void GameStateChanged(GameState state) => UpdateMenu();

    private void MissionSelected(Mission mission)
    {
        if (selected != null) selected.OnStateChanged -= MissionStateChanged;
        selected = mission;
        if (selected != null) selected.OnStateChanged += MissionStateChanged;
        UpdateMenu();
    }

    private void MissionStateChanged(MissionState state) => UpdateMenu();

    private void StartSelected()
    {
        if (!selected || saving || selected.State == selected.RunningState) return;
        if (!game.playerController || game.playerController.entity == null)
        {
            view.SetMessage("Waiting for player");
            return;
        }

        if (selected.State != selected.ReadyState) missions.ResetMission();
        if (!missions.StartMission() || selected.State != selected.RunningState)
            view.SetMessage("Mission unavailable");
    }

    private void OpenInventory()
    {
        if (saving || !game.Inventory || !game.Equipped) return;

        view.ShowInventory(
            game.Inventory,
            game.Equipped.Equipped,
            game.Equipped.CanEquipOffline,
            game.playerController ? game.playerController.entity : null
        );
    }

    private void CloseInventory()
    {
        if (!saving) UpdateMenu();
    }

    private async void ApplyInventory()
    {
        if (saving || !game.Equipped) return;

        saving = true;
        view.SetSaving(true);
        bool applied = false;
        try
        {
            EquippedData choice = view.ReadSelection();
            applied = game.Equipped.CanEquipOffline
                ? game.Equipped.TryEquipOffline(choice)
                : await game.Equipped.SetEquippedAsync(choice);
        }
        catch (CloudCodeException exception) when (exception.Reason == CloudCodeExceptionReason.NotFound)
        {
            if (this != null)
            {
                Debug.LogWarning("SetEquipped was not found. Publish CloudCode/SetEquipped.js in the active Unity environment.", this);
                view.SetInventoryMessage("Cloud saving unavailable. SetEquipped is missing.");
            }
            return;
        }
        catch (Exception exception)
        {
            if (this != null) Debug.LogException(exception, this);
        }
        finally
        {
            saving = false;
            if (this != null) view.SetSaving(false);
        }

        if (!this || !isActiveAndEnabled) return;
        if (applied) UpdateMenu();
        else if (game.Inventory.MissingInventoryPlayerId != null || !game.Equipped.IsLoaded)
            view.SetInventoryMessage("Loadout unavailable. Check cloud setup and restart.");
        else view.SetInventoryMessage("Could not save. Check your connection and try again.");
    }
}
