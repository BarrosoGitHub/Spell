using System.Threading.Tasks;
using UnityEngine;

public abstract class PlayerDataStorage<T> : MonoBehaviour
{
    public abstract Task<T> LoadAsync();

    protected static string GetAuthenticatedPlayerId()
    {
        return PlayerAuthentication.RequirePlayerId("Sign in before loading player data.");
    }
}
