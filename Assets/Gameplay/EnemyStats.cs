using UnityEngine;

namespace HaulBots.Gameplay
{
    [CreateAssetMenu(menuName = "Haul Bots/Enemy Stats")]
    public sealed class EnemyStats : ScriptableObject
    {
        [Header("Hull and movement")]
        [Min(1)] public int hull = 60;
        [Min(0f)] public float hitboxRadius = 0.36f;
        [Min(0f)] public float navigationRadius = 0.34f;
        [Min(0f)] public float patrolSpeed = 1.35f;
        [Min(0f)] public float chaseSpeed = 3.6f;

        [Header("Detection")]
        [Min(0f)] public float sightRange = 7f;
        [Min(0f)] public float pursuitMemorySeconds = 3f;
        [Min(0f)] public float proximityRange;
        [Min(0f)] public float footstepRange;
        [Min(0f)] public float muffledFootstepRange;

        [Header("Attack or steal")]
        [Min(0)] public int damage;
        [Min(0f)] public float attackRange;
        [Min(0f)] public float windupSeconds;
        [Min(0f)] public float recoverySeconds;
        [Min(0f)] public float actionNoiseRadius;

        [Header("Projectile")]
        [Min(0f)] public float projectileSpeed;
        [Min(0f)] public float projectileLifetime;
        [Min(0f)] public float projectileRadius;

        [Header("Charge")]
        [Min(0f)] public float chargeSpeed;
        [Min(0f)] public float chargeSeconds;
        [Min(0f)] public float chargeHitRadius;

        [Header("Explosion")]
        [Min(0f)] public float blastRadius;
        [Min(0f)] public float blastNoiseRadius;

        [Header("Escape")]
        [Min(0f)] public float escapeSpeed;
        [Min(0f)] public float escapeSeconds;
        [Min(0f)] public float missingLootRecoverySeconds;
        [Min(0f)] public float dropNoiseRadius;
    }
}
