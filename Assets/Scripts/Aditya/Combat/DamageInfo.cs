using UnityEngine;

namespace StealMan.Combat
{
    public enum CombatTeam
    {
        Player,
        Enemy,
        Neutral,
        Environmental
    }

    [System.Serializable]
    public struct DamageInfo
    {
        public CombatTeam AttackerTeam;
        public float Amount;
        public GameObject Instigator;
        public Vector3 ImpactPoint;
        public Vector3 ImpactDirection;

        public DamageInfo(float amount, CombatTeam team, GameObject instigator, Vector3 impactPoint, Vector3 impactDirection)
        {
            Amount = amount;
            AttackerTeam = team;
            Instigator = instigator;
            ImpactPoint = impactPoint;
            ImpactDirection = impactDirection;
        }
    }
}
