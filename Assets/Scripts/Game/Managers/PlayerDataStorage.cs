using System;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using UnityEngine;

public abstract class PlayerDataStorage<T> : MonoBehaviour
{
    public abstract Task<T> LoadAsync();

    protected static string GetAuthenticatedPlayerId()
    {
        if (UnityServices.State != ServicesInitializationState.Initialized ||
            !AuthenticationService.Instance.IsSignedIn)
            throw new InvalidOperationException("Sign in before loading player data.");
        return AuthenticationService.Instance.PlayerId;
    }
}
