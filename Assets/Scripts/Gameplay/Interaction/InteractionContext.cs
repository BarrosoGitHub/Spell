public enum InteractionType
{
    Attack,
    Heal
}

public class InteractionContext
{
    public Controller Source { get; set; }
    public InteractionType Type { get; set; }
    public float Value { get; set; }
    public bool IsCritical { get; set; }
    public bool ApplyOnHitEffects { get; set; } = true;
    public float FinalValuePercentage { get; set; } = 1f;
}
