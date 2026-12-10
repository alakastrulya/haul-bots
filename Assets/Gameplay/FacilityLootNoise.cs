using UnityEngine;

namespace HaulBots.Gameplay
{
    internal sealed class FacilityLootNoise : MonoBehaviour
    {
        private FacilityRun run;
        private GrabbableItem loot;
        private float audibleAfter;
        private bool dropped;

        internal void Initialize(FacilityRun facility, GrabbableItem item)
        {
            run = facility;
            loot = item;
            loot.Dropped += MarkDrop;
        }

        private void MarkDrop() => dropped = true;

        private void FixedUpdate()
        {
            if (!dropped)
                return;

            dropped = false;
            if (loot.Body.simulated && !loot.IsHeld)
                EmitNoise(5f);
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (collision.relativeVelocity.sqrMagnitude >= 1.5f * 1.5f)
                EmitNoise(6f);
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
            if (loot != null)
                loot.Dropped -= MarkDrop;
        }
    }
}
