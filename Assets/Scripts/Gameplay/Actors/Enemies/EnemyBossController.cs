public sealed class EnemyBossController : EnemyController
{
    public override EnemyType Type => EnemyType.Boss;

    protected override ActionInstance CreatePrimaryAttack()
    {
        return new AttackSummonSpike(this, GetComponent<BossSpikeEffect>());
    }
}
