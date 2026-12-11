using System.Collections.Generic;
using UnityEngine;

namespace HaulBots.Gameplay
{
    [CreateAssetMenu(menuName = "Haul Bots/Facility Difficulty")]
    public sealed class FacilityDifficulty : ScriptableObject
    {
        private const int MaximumGridAxis = 12;

        [System.Serializable]
        private struct EnemyUnlock
        {
            public EnemyKind kind;
            [Min(1)] public int firstFloor;

            public EnemyUnlock(EnemyKind kind, int firstFloor)
            {
                this.kind = kind;
                this.firstFloor = firstFloor;
            }
        }

        [Header("Layout")]
        [SerializeField] private Vector2Int openingRooms = new Vector2Int(2, 2);
        [SerializeField] private Vector2Int maximumRooms = new Vector2Int(7, 6);
        [SerializeField, Min(1)] private int floorsPerExpansion = 2;
        [SerializeField] private int seedStepPerFloor = 7919;
        [SerializeField, Min(1)] private int firstPitFloor = 3;
        [Tooltip("Use 0 to disable pits or 1 for every non-truck room. For values of 2 or more, larger intervals make safe rooms less frequent.")]
        [SerializeField, Min(0)] private int pitPatternInterval = 3;
        [SerializeField, Range(0f, 1f)] private float extraDoorChance = 0.24f;
        [Header("Quota")]
        [SerializeField, Range(0f, 1f)] private float openingQuotaShare = 0.2f;
        [SerializeField, Range(0f, 1f)] private float maximumQuotaShare = 0.85f;
        [SerializeField, Min(1)] private int floorsToMaximumQuota = 6;
        [Header("Enemy progression")]
        [SerializeField, Min(0)] private int openingEnemies = 1;
        [SerializeField, Min(0)] private int extraEnemiesPerFloor = 1;
        [SerializeField, Min(0)] private int maximumEnemies = 24;
        [SerializeField, Min(0)] private int extraHullPerFloor = 4;
        [SerializeField, Min(0f)] private float chaseSpeedGainPerFloor = 0.035f;
        [SerializeField, Min(1f)] private float maximumChaseMultiplier = 1.45f;
        [SerializeField] private EnemyUnlock[] enemyUnlocks =
        {
            new EnemyUnlock(EnemyKind.Skull, 1),
            new EnemyUnlock(EnemyKind.Stealer, 2),
            new EnemyUnlock(EnemyKind.OldMan, 3),
            new EnemyUnlock(EnemyKind.Charger, 4),
            new EnemyUnlock(EnemyKind.Banger, 5)
        };

        internal int FloorSeed(int baseSeed, int floor) => unchecked(baseSeed + (floor - 1) * seedStepPerFloor);

        internal void GetUnlockedEnemies(int floor, List<EnemyKind> roster)
        {
            roster.Clear();
            foreach (EnemyUnlock unlock in enemyUnlocks)
            {
                if (floor >= unlock.firstFloor && !roster.Contains(unlock.kind))
                    roster.Add(unlock.kind);
            }
        }

        internal FacilityLayout LoadLayout(int floor, int seed)
        {
            int growth = (floor - 1) / Mathf.Max(1, floorsPerExpansion);
            int columns = Mathf.Clamp(openingRooms.x + Mathf.Min(growth / 2 + growth % 2, MaximumGridAxis),
                2, Mathf.Clamp(maximumRooms.x, 2, MaximumGridAxis));
            int rows = Mathf.Clamp(openingRooms.y + Mathf.Min(growth / 2, MaximumGridAxis),
                2, Mathf.Clamp(maximumRooms.y, 2, MaximumGridAxis));
            int pitInterval = floor >= firstPitFloor ? pitPatternInterval : 0;
            return new FacilityLayout(seed, columns, rows, pitInterval, extraDoorChance);
        }

        internal int EnemyCount(int floor, int availableRooms) =>
            (int)System.Math.Min(Mathf.Min(availableRooms, maximumEnemies),
                openingEnemies + (long)(floor - 1) * extraEnemiesPerFloor);

        internal int EnemyHull(EnemyStats stats, int floor) =>
            (int)System.Math.Min(int.MaxValue, stats.hull + (long)(floor - 1) * extraHullPerFloor);

        internal float ChaseSpeed(EnemyStats stats, int floor) =>
            stats.chaseSpeed * Mathf.Min(maximumChaseMultiplier, 1f + (floor - 1) * chaseSpeedGainPerFloor);

        internal float QuotaShare(int floor) => Mathf.Lerp(openingQuotaShare, maximumQuotaShare,
            Mathf.Clamp01((floor - 1) / (float)Mathf.Max(1, floorsToMaximumQuota)));
    }
}
