using UnityEngine;

namespace HaulBots.Gameplay
{
    internal sealed class FacilityLootNoise : MonoBehaviour
    {
        private FacilityRun run;
        private GrabbableItem loot;
        private float audibleAfter;
        private bool dropped;
        private float nextImpactSound;

        internal void Initialize(FacilityRun facility, GrabbableItem item)
        {
            run = facility;
            loot = item;
            loot.Grabbed += PlayPickup;
            loot.Dropped += MarkDrop;
        }

        private void PlayPickup() => run.Sound.PlayPickup(loot.Body.position, loot.HolderCount == 2);

        private void MarkDrop() => dropped = true;

        private void FixedUpdate()
        {
            if (!dropped)
                return;

            dropped = false;
            if (loot.Body.simulated && !loot.IsHeld)
            {
                run.Sound.PlayRelease(loot.Body.position);
                EmitNoise(5f);
            }
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            float speedSquared = collision.relativeVelocity.sqrMagnitude;
            if (speedSquared >= 1.5f * 1.5f)
                EmitNoise(6f);

            if (run != null && speedSquared >= .4f * .4f && Time.time >= nextImpactSound)
            {
                nextImpactSound = Time.time + .12f;
                run.Sound.PlayImpact(loot.Body.position, loot.Category, Mathf.Sqrt(speedSquared));
            }
        }

        private void EmitNoise(float radius)
        {
            if (run == null || Time.time < audibleAfter)
                return;

            audibleAfter = Time.time + 0.2f;
            run.ReportNoise(loot.Body.position, radius);
        }

        private void OnDestroy()
        {
            if (loot == null)
                return;

            loot.Grabbed -= PlayPickup;
            loot.Dropped -= MarkDrop;
        }
    }
}
