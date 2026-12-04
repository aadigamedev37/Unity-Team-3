namespace StealMan.Combat
{
    public interface IDamageable
    {
        CombatTeam Team { get; }
        bool IsDead { get; }
        void TakeDamage(DamageInfo damageInfo);
    }
}
