using System.Threading.Tasks;
using UnityEngine;

public abstract class PlayerDataStorage<T> : MonoBehaviour
{
    public abstract Task<T> LoadAsync(string playerId);
}
