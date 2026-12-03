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
            persistentStat = value;
            OnPersistentStatChanged?.Invoke(persistentStat);
            EntityManager.Instance.ApplyPersistentStats(playerController, persistentStat);
        }
    }
    private PlayerController playerController;
    public bool IsPending { get; private set; }

    public async Task InitializeAsync(PlayerController controller)
    {
        playerController = controller;
        await LoadPersistentStatsAsync();
    }

    public async Task LoadPersistentStatsAsync()
    {
        PersistentStat = await storage.LoadAsync();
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
