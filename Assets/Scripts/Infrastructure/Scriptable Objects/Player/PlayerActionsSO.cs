using UnityEngine;

[System.Serializable]
public struct ActionStats
{
    public float preparingTime;
    public float executingTime;
}

[CreateAssetMenu(fileName = "ScriptableObject", menuName = "Actions/Player")]
public class PlayerActionsSO : ScriptableObject
{
    public ActionStats Dodge = new ActionStats { preparingTime = 0f, executingTime = 0.15f };
}
