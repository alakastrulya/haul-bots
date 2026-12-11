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
        [SerializeField, Min(0)] private int extraHullPerFloor = 4;
        [SerializeField, Min(0f)] private float chaseSpeedGainPerFloor = 0.035f;
        [SerializeField, Min(1f)] private float maximumChaseMultiplier = 1.45f;
        [SerializeField] private EnemyKind[] introductionOrder =
        {
            EnemyKind.Skull, EnemyKind.Stealer, EnemyKind.OldMan, EnemyKind.Charger, EnemyKind.Banger
        };

        internal int EnemyTypeCount => introductionOrder.Length;
        internal EnemyKind EnemyType(int index) => introductionOrder[index];
        internal FacilityLayout LoadLayout(int floor, int seed)
        {
            int growth = (floor - 1) / Mathf.Max(1, floorsPerExpansion);
            int columns = Mathf.Clamp(openingRooms.x + Mathf.Min(growth / 2 + growth % 2, 12), 2, Mathf.Clamp(maximumRooms.x, 2, 12));
            int rows = Mathf.Clamp(openingRooms.y + Mathf.Min(growth / 2, 12), 2, Mathf.Clamp(maximumRooms.y, 2, 12));
            return new FacilityLayout(seed, columns, rows, floor >= firstPitFloor, extraDoorChance);
        }

        internal int EnemyCount(int floor, int availableRooms) =>
            Mathf.Min(availableRooms, Mathf.Max(1, maximumEnemies), openingEnemies + Mathf.Min(floor - 1, availableRooms));

        internal int EnemyHull(EnemyStats stats, int floor) =>
            (int)System.Math.Min(int.MaxValue, stats.hull + (long)(floor - 1) * extraHullPerFloor);

        internal float ChaseSpeed(EnemyStats stats, int floor) =>
            stats.chaseSpeed * Mathf.Min(maximumChaseMultiplier, 1f + (floor - 1) * chaseSpeedGainPerFloor);

        internal float QuotaShare(int floor) => Mathf.Lerp(openingQuotaShare, maximumQuotaShare,
            Mathf.Clamp01((floor - 1) / (float)Mathf.Max(1, floorsToMaximumQuota)));
    }
}
