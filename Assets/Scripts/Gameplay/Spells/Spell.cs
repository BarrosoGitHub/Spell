using UnityEngine;

public enum SpellType
{
    Passive,
    Active
}

public abstract class Spell : ScriptableObject
{
    public int Level { get; private set; } = 1;
    public abstract SpellType Type { get; }

    public abstract void Enable(Controller controller);

    public abstract void Disable(Controller controller);
}
