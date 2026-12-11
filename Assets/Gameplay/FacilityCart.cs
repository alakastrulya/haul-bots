using System.Collections.Generic;
using UnityEngine;

namespace HaulBots.Gameplay
{
    internal sealed class FacilityCart
    {
        private static readonly Vector2 TrayHalfSize = new Vector2(1.12f, 1.04f);

        public GrabbableItem Item { get; }
        private Vector2 previousPosition;
        private float previousRotation;
        private Vector2 previousVelocity;
        private Vector2 slideVelocity;

        public FacilityCart(GrabbableItem item)
        {
            Item = item;
            ResetMotion();
        }

        public void ResetMotion()
        {
            previousPosition = Item.Body.position;
            previousRotation = Item.Body.rotation;
            previousVelocity = Vector2.zero;
            slideVelocity = Vector2.zero;
        }

        public void CarryLooseLoot(FacilityRun run, List<GrabbableItem> loot)
        {
            Vector2 position = Item.Body.position;
            float rotation = Item.Body.rotation;
            float step = Time.fixedDeltaTime;
            Vector2 velocity = (position - previousPosition) / step;
            // Sudden starts, stops, and turns make cargo slide against the cart's motion.
            slideVelocity += (previousVelocity - velocity) * 0.75f;
            slideVelocity = Vector2.MoveTowards(slideVelocity, Vector2.zero, 5f * step);
            Quaternion fromWorld = Quaternion.Euler(0f, 0f, -previousRotation);
            Quaternion toWorld = Quaternion.Euler(0f, 0f, rotation);
            if (position != previousPosition || !Mathf.Approximately(previousRotation, rotation) ||
                slideVelocity.sqrMagnitude > 0.0001f)
            {
                foreach (GrabbableItem item in loot)
                {
                    if (item == null || !item.isActiveAndEnabled || item.IsHeld || !item.Body.simulated)
                        continue;

                    Vector2 offset = fromWorld * (item.Body.position - previousPosition);
                    if (Mathf.Abs(offset.x) > TrayHalfSize.x || Mathf.Abs(offset.y) > TrayHalfSize.y)
                        continue;

                    Vector2 next = position + (Vector2)(toWorld * offset) + slideVelocity * step;
                    if (run.IsClear(item.Body.position, next, 0.12f))
                        item.Body.MovePosition(next);
                }
            }

            previousPosition = position;
            previousRotation = rotation;
            previousVelocity = velocity;
        }
    }
}
