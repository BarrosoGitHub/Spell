public sealed class ShatterSpell : PassiveSpell
{
    public BuffDefinition shatterBuff;

    public override void Enable(Controller controller)
    {
        controller.OnHit += ApplyShatter;
    }

    public override void Disable(Controller controller)
    {
        controller.OnHit -= ApplyShatter;
    }

    private void ApplyShatter(Controller target, InteractionContext context)
    {
        int stackCount = EntityManager.Instance.AddBuff(target, shatterBuff);

        if (stackCount >= 3)
        {
            Shatter(target, context);
        }
    }

    private void Shatter(Controller target, InteractionContext shot)
    {
        if (target == null || shot?.Source == null) return;

        shot.Source.AttackController(target, new InteractionContext
        {
            Type = InteractionType.Attack,
            ApplyOnHitEffects = false,
            FinalValuePercentage = shot.FinalValuePercentage //Spell damage
        });
    }
}
