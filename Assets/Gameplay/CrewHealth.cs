using UnityEngine;

namespace HaulBots.Gameplay
{
    [RequireComponent(typeof(PlayerController), typeof(PlayerGrab))]
    public sealed class CrewHealth : MonoBehaviour
    {
        [SerializeField, Min(1)] private int maxHealth = 100;

        private Rigidbody2D body;
        private float invulnerableUntil;

        public int Health { get; private set; }
        public int MaxHealth => maxHealth;
        public bool IsAlive => Health > 0;
        internal event System.Action Downed;
        public PlayerController Controller { get; private set; }
        public PlayerGrab Grab { get; private set; }
        public Vector2 Position => body.position;
        public Vector2 Facing { get; private set; } = Vector2.right;
        internal float NextBlasterShot { get; set; }

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            Controller = GetComponent<PlayerController>();
            Grab = GetComponent<PlayerGrab>();
            Health = maxHealth;
        }

        private void Update()
        {
            Vector2 movement = Controller.MovementDirection;
            if (movement.sqrMagnitude > 0.01f)
                Facing = movement.normalized;
        }

        public void Damage(int amount)
        {
            if (!isActiveAndEnabled || !IsAlive || Time.time < invulnerableUntil)
                return;

            Health = Mathf.Max(0, Health - amount);
            invulnerableUntil = Time.time + 0.35f;
            if (Health > 0)
                return;

            Grab.ReleaseHeldItem();
            Controller.ClearSpeedBoost();
            body.linearVelocity = Vector2.zero;
            gameObject.SetActive(false);
            Downed?.Invoke();
        }

        internal void ReviveAt(Vector2 position)
        {
            if (IsAlive)
                return;

            transform.position = position;
            body.position = position;
            Health = maxHealth;
            invulnerableUntil = Time.time + 1.5f;
            gameObject.SetActive(true);
        }

        internal void FallIntoPit(Vector2 rim)
        {
            Grab.ReleaseHeldItem();
            Damage(25);
            if (!IsAlive)
                return;

            body.linearVelocity = Vector2.zero;
            body.position = rim;
            transform.position = rim;
        }

        internal void ApplyReinforcedHull()
        {
            maxHealth += 25;
            if (IsAlive)
                Health += 25;
        }
    }
}
