using System;
using UnityEngine;

public sealed class EssenceBalanceDebugModule
{
    private bool requested;
    private bool pending;
    private int generation;
    private string text = "Waiting for player authentication...";

    public void Draw(PlayerDataStorage<CurrencyData> storage, PlayerAuthentication authentication)
    {
        if (!requested && storage != null && authentication != null)
            LoadAsync(storage, authentication);

        GUILayout.BeginArea(new Rect(16f, Mathf.Max(16f, Screen.height - 94f), 320f, 78f), GUI.skin.box);
        GUILayout.Label(storage != null ? text : "Assign Currency Storage on DebugManager.");
        bool previousEnabled = GUI.enabled;
        GUI.enabled = previousEnabled && !pending && storage != null && authentication != null;
        if (GUILayout.Button("Refresh Essence"))
            LoadAsync(storage, authentication);
        GUI.enabled = previousEnabled;
        GUILayout.EndArea();
    }

    public void Clear()
    {
        if (!requested)
            return;
        generation++;
        requested = false;
        pending = false;
        text = "Waiting for player authentication...";
    }

    private async void LoadAsync(PlayerDataStorage<CurrencyData> storage, PlayerAuthentication authentication)
    {
        if (pending)
            return;
        requested = true;
        pending = true;
        text = "Loading cloud Essence...";
        int requestGeneration = generation;
        try
        {
            await authentication.SignInAsync();
            if (requestGeneration != generation || storage == null)
                return;
            string playerId = authentication.PlayerId;
            CurrencyData currencies = await storage.LoadAsync();
            if (requestGeneration != generation || storage == null)
                return;
            if (!authentication.IsSignedIn || authentication.PlayerId != playerId)
            {
                text = "Account changed. Refresh Essence.";
                return;
            }
            text = "Cloud Essence: " + currencies.Essence.Balance;
        }
        catch (Exception exception)
        {
            if (requestGeneration != generation)
                return;
            text = "Essence load failed. Check Console and refresh.";
            Debug.LogException(exception);
        }
        finally
        {
            if (requestGeneration == generation)
                pending = false;
        }
    }
}
