using UnityEngine;

public enum SpellType
{
    Passive,
    Active,
    Weapon
}

public abstract class Spell : ScriptableObject
{
    [SerializeField] private Sprite icon;

    public Sprite Icon => icon;

    public int Level { get; private set; } = 1;
    public abstract SpellType Type { get; }
}
