using System;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using UnityEngine;

public sealed class PlayerPersistentStatManager : MonoBehaviour
{
    [SerializeField] private CloudSavePersistentStatStorage storage;

    public Action<PersistentStat> OnPersistentStatChanged;
    private PersistentStat persistentStat;
    public PersistentStat PersistentStat
    {
        get => persistentStat;
        private set
        {
            if (playerController != null && playerController.entity != null && persistentStat != null)
                playerController.entity.RemoveStatModifier(persistentStat);
            persistentStat = value;
            EntityManager.Instance.ApplyPersistentStats(playerController, persistentStat);
            OnPersistentStatChanged?.Invoke(persistentStat);
        }
    }
    private PlayerController playerController;
    public bool IsPending { get; private set; }

    public void Initialize(CloudSavePersistentStatStorage statStorage)
    {
        if (storage == null) storage = statStorage;
    }

    public async Task InitializeAsync(PlayerController controller)
    {
        if (playerController != controller && playerController != null && playerController.entity != null && persistentStat != null)
            playerController.entity.RemoveStatModifier(persistentStat);
        playerController = controller;
        await LoadPersistentStatsAsync();
    }

    public async Task LoadPersistentStatsAsync()
    {
        PlayerController controller = playerController;
        string playerId = AuthenticationService.Instance.PlayerId;
        PersistentStat loaded = await storage.LoadAsync();
        if (this != null && isActiveAndEnabled && playerController == controller &&
            AuthenticationService.Instance.PlayerId == playerId)
            PersistentStat = loaded;
    }

    public async Task<PersistentStat> LevelUpPersistentStatAsync(PersistentStatType stat)
    {
        string playerId = AuthenticationService.Instance.PlayerId;
        string statName = stat.ToString();
        string statKey = char.ToLowerInvariant(statName[0]) + statName.Substring(1);
        var transactions = new TransactionManager();

        IsPending = true;
        try
        {
            PersistentStat updated = await transactions.SubmitPersistentStatLevelUpAsync(statKey);
            if (this != null && isActiveAndEnabled && AuthenticationService.Instance.PlayerId == playerId)
                PersistentStat = updated;
            return updated;
        }
        finally
        {
            IsPending = false;
        }
    }
}
