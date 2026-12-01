using System;
using System.Threading.Tasks;
using UnityEngine;

public sealed class PersistentStatLevelsDebugModule
{
    private readonly PersistentStatType[] stats = (PersistentStatType[])Enum.GetValues(typeof(PersistentStatType));
    private readonly string[] names;
    private readonly string[] levelLabels;
    private PersistentStat levels;
    private bool pending;
    private string status = string.Empty;
    private Vector2 scroll;

    public PersistentStatLevelsDebugModule()
    {
        names = new string[stats.Length];
        levelLabels = new string[stats.Length];
        for (int i = 0; i < stats.Length; i++)
            names[i] = stats[i].ToString();
    }

    public void Draw(PlayerPersistentStatManager manager, PlayerAuthentication authentication)
    {
        GUILayout.BeginArea(new Rect(16f, 16f, 370f, Mathf.Max(100f, Mathf.Min(530f, Screen.height - 32f))), GUI.skin.box);
        GUILayout.Label("PERSISTENT STAT LEVELS — DEBUG");
        if (manager == null)
        {
            GUILayout.Label("Assign Persistent Stat Manager on DebugManager.");
            GUILayout.EndArea();
            return;
        }

        bool previousEnabled = GUI.enabled;
        GUI.enabled = previousEnabled && !pending && !manager.IsPending;
        if (levels == null)
        {
            GUI.enabled = GUI.enabled && authentication != null;
            if (GUILayout.Button("Load player levels"))
                RunAsync(() => LoadAsync(manager, authentication));
        }
        else
        {
            scroll = GUILayout.BeginScrollView(scroll);
            for (int i = 0; i < stats.Length; i++)
            {
                PersistentStatType stat = stats[i];
                GUILayout.BeginHorizontal();
                GUILayout.Label(names[i], GUILayout.Width(205f));
                GUILayout.Label(levelLabels[i], GUILayout.Width(50f));
                GUI.enabled = previousEnabled && !pending && !manager.IsPending;
                if (GUILayout.Button("Upgrade", GUILayout.Width(70f)))
                    RunAsync(() => UpgradeAsync(manager, stat));
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
            GUI.enabled = previousEnabled && !pending && !manager.IsPending;
            GUILayout.Label("Upgrades spend Essence through Cloud Code.");
            GUI.enabled = GUI.enabled && authentication != null;
            if (GUILayout.Button("Reload player levels"))
                RunAsync(() => LoadAsync(manager, authentication));
        }

        GUI.enabled = previousEnabled;
        GUILayout.Label(pending || manager.IsPending ? "Loading / upgrading…" : status);
        GUILayout.EndArea();
    }

    // The UI owns error reporting; storage errors must not escape an async button handler.
    private async void RunAsync(Func<Task> operation)
    {
        if (pending) return;
        pending = true;
        status = string.Empty;
        try
        {
            await operation();
            if (string.IsNullOrEmpty(status))
                status = "Done.";
        }
        catch (Exception exception)
        {
            status = exception.Message;
            Debug.LogException(exception);
        }
        finally
        {
            pending = false;
        }
    }

    private async Task LoadAsync(PlayerPersistentStatManager manager, PlayerAuthentication authentication)
    {
        await authentication.SignInAsync();
        if (manager == null)
            return;
        await manager.LoadPersistentStatsAsync();
        levels = manager.PersistentStat;
        UpdateLevelLabels();
    }

    private async Task UpgradeAsync(PlayerPersistentStatManager manager, PersistentStatType stat)
    {
        levels = await manager.LevelUpPersistentStatAsync(stat);
        UpdateLevelLabels();
        status = "Upgrade complete.";
    }

    private void UpdateLevelLabels()
    {
        levelLabels[(int)PersistentStatType.MaxHealth] = levels.MaxHealth.ToString();
        levelLabels[(int)PersistentStatType.BaseDamage] = levels.BaseDamage.ToString();
        levelLabels[(int)PersistentStatType.AttackSpeed] = levels.AttackSpeed.ToString();
        levelLabels[(int)PersistentStatType.MovementSpeed] = levels.MovementSpeed.ToString();
        levelLabels[(int)PersistentStatType.Defense] = levels.Defense.ToString();
        levelLabels[(int)PersistentStatType.CriticalChance] = levels.CriticalChance.ToString();
        levelLabels[(int)PersistentStatType.CriticalDamage] = levels.CriticalDamage.ToString();
        levelLabels[(int)PersistentStatType.MultishotChance] = levels.MultishotChance.ToString();
        levelLabels[(int)PersistentStatType.Range] = levels.Range.ToString();
        levelLabels[(int)PersistentStatType.MaxHealthPercentage] = levels.MaxHealthPercentage.ToString();
        levelLabels[(int)PersistentStatType.BaseDamagePercentage] = levels.BaseDamagePercentage.ToString();
        levelLabels[(int)PersistentStatType.AttackSpeedPercentage] = levels.AttackSpeedPercentage.ToString();
        levelLabels[(int)PersistentStatType.DefensePercentage] = levels.DefensePercentage.ToString();
    }
}
