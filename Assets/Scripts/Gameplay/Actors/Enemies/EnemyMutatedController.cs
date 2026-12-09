public sealed class EnemyMutatedController : EnemyController
{
    public override EnemyType Type => EnemyType.Mutated;

    protected override ActionInstance CreatePrimaryAttack()
    {
        return new AttackJump(this, 0.9f, 0.75f);
    }
}
