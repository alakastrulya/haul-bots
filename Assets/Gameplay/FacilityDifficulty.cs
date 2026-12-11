using UnityEngine;

namespace HaulBots.Gameplay
{
    [CreateAssetMenu(menuName = "Haul Bots/Facility Difficulty")]
    public sealed class FacilityDifficulty : ScriptableObject
    {
        [SerializeField] private Vector2Int openingRooms = new Vector2Int(2, 2);
        [SerializeField] private Vector2Int maximumRooms = new Vector2Int(7, 6);
        [SerializeField, Min(1)] private int floorsPerExpansion = 2;
        [SerializeField, Min(1)] private int openingEnemies = 1;
        [SerializeField, Min(1)] private int maximumEnemies = 24;
        [SerializeField, Min(1)] private int firstPitFloor = 3;
        [SerializeField, Range(0f, 1f)] private float extraDoorChance = 0.24f;
        [SerializeField, Range(0f, 1f)] private float openingQuotaShare = 0.2f;
        [SerializeField, Range(0f, 1f)] private float maximumQuotaShare = 0.85f;
        [SerializeField, Min(1)] private int floorsToMaximumQuota = 6;
        [SerializeField, Min(1)] private int openingEnemyHull = 60;
        [SerializeField, Min(0)] private int extraHullPerFloor = 4;
        [SerializeField, Min(0.1f)] private float patrolSpeed = 1.35f;
        [SerializeField, Min(0.1f)] private float skullChaseSpeed = 2.4f;
        [SerializeField, Min(0.1f)] private float chargerChaseSpeed = 3.6f;
        [SerializeField, Min(0.1f)] private float bangerChaseSpeed = 4.3f;
        [SerializeField, Min(0.1f)] private float stealerChaseSpeed = 4.7f;
        [SerializeField, Min(0f)] private float chaseSpeedGainPerFloor = 0.035f;
        [SerializeField, Min(1f)] private float maximumChaseMultiplier = 1.45f;
        [SerializeField, Min(0.1f)] private float sightRange = 7f;
        [SerializeField, Min(0.1f)] private float chargeWindupSeconds = 0.7f;
        [SerializeField, Min(0.1f)] private float bangerFuseSeconds = 3f;
        [Min(0f)] public float pursuitMemorySeconds = 3f;
        [Min(0f)] public float oldManSenseRange = 1.15f;
        [Min(0f)] public float oldManFootstepRange = 6f;
        [Min(0f)] public float oldManMuffledFootstepRange = 2.3f;
        [Min(0f)] public float oldManAimSeconds = 0.35f;
        [Min(0f)] public float oldManRecoverySeconds = 1.1f;
        [Min(1)] public int oldManDamage = 30;
        [Min(0f)] public float skullAttackRange = 0.9f;
        [Min(0f)] public float skullAttackCooldown = 1f;
        [Min(1)] public int skullDamage = 100;
        [Min(0f)] public float chargeTriggerRange = 5.5f;
        [Min(0f)] public float chargeSeconds = 0.7f;
        [Min(0f)] public float chargeSpeed = 12f;
        [Min(0f)] public float chargeHitRadius = 0.78f;
        [Min(0f)] public float chargeRecoverySeconds = 1f;
        [Min(1)] public int chargeDamage = 65;
        [Min(0f)] public float chargeNoiseRadius = 7f;
        [Min(0f)] public float bangerBlastRadius = 2.5f;
        [Min(1)] public int bangerBlastDamage = 100;
        [Min(0f)] public float bangerFuseNoiseRadius = 6f;
        [Min(0f)] public float bangerBlastNoiseRadius = 9f;
        [Min(0f)] public float stealRange = 1f;
        [Min(0f)] public float stealerEscapeSeconds = 8f;
        [Min(0f)] public float stealerEscapeSpeed = 4.5f;
        [Min(0f)] public float stealerRecoverySeconds = 2f;
        [SerializeField] private EnemyKind[] introductionOrder =
        {
            EnemyKind.Skull, EnemyKind.Stealer, EnemyKind.OldMan, EnemyKind.Charger, EnemyKind.Banger
        };

        internal int EnemyTypeCount => introductionOrder.Length;
        internal EnemyKind EnemyType(int index) => introductionOrder[index];
        internal float PatrolSpeed => patrolSpeed;
        internal float SightRange => sightRange;
        internal float ChargeWindupSeconds => chargeWindupSeconds;
        internal float BangerFuseSeconds => bangerFuseSeconds;

        internal FacilityLayout LoadLayout(int floor, int seed)
        {
            int growth = (floor - 1) / Mathf.Max(1, floorsPerExpansion);
            int columns = Mathf.Clamp(openingRooms.x + Mathf.Min(growth / 2 + growth % 2, 12), 2, Mathf.Clamp(maximumRooms.x, 2, 12));
            int rows = Mathf.Clamp(openingRooms.y + Mathf.Min(growth / 2, 12), 2, Mathf.Clamp(maximumRooms.y, 2, 12));
            return new FacilityLayout(seed, columns, rows, floor >= firstPitFloor, extraDoorChance);
        }

        internal int EnemyCount(int floor, int availableRooms) =>
            Mathf.Min(availableRooms, Mathf.Max(1, maximumEnemies), openingEnemies + Mathf.Min(floor - 1, availableRooms));

        internal int EnemyHull(int floor) =>
            (int)System.Math.Min(int.MaxValue, openingEnemyHull + (long)(floor - 1) * extraHullPerFloor);

        internal float ChaseSpeed(EnemyKind kind, int floor)
        {
            float speed = kind switch
            {
                EnemyKind.Skull => skullChaseSpeed,
                EnemyKind.Banger => bangerChaseSpeed,
                EnemyKind.Stealer => stealerChaseSpeed,
                _ => chargerChaseSpeed
            };
            return speed * Mathf.Min(maximumChaseMultiplier, 1f + (floor - 1) * chaseSpeedGainPerFloor);
        }

        internal float QuotaShare(int floor) => Mathf.Lerp(openingQuotaShare, maximumQuotaShare,
            Mathf.Clamp01((floor - 1) / (float)Mathf.Max(1, floorsToMaximumQuota)));
    }
}
