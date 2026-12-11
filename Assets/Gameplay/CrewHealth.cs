using UnityEngine;

namespace HaulBots.Gameplay
{
    [RequireComponent(typeof(PlayerController), typeof(PlayerGrab))]
    public sealed class CrewHealth : MonoBehaviour
    {
        [SerializeField, Min(1)] private int maxHealth = 100;

        private Rigidbody2D body;
        private Vector2 spawn;
        private float invulnerableUntil;

        public int Health { get; private set; }
        public int MaxHealth => maxHealth;
        public PlayerController Controller { get; private set; }
        public PlayerGrab Grab { get; private set; }
        public Vector2 Position => body.position;
        public Vector2 Facing { get; private set; } = Vector2.right;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            Controller = GetComponent<PlayerController>();
            Grab = GetComponent<PlayerGrab>();
            spawn = body.position;
            Health = maxHealth;
        }

        private void Update()
        {
            Vector2 direction = Controller.MovementDirection;
            if (direction.sqrMagnitude > 0.01f)
                Facing = direction.normalized;
        }

        internal void FallIntoPit(Vector2 rim)
        {
            Grab.ReleaseHeldItem();
            body.linearVelocity = Vector2.zero;
            body.position = rim;
            transform.position = rim;
            Damage(25);
        }

        public void Damage(int amount)
        {
            if (Time.time < invulnerableUntil)
                return;

            Health = Mathf.Max(0, Health - amount);
            invulnerableUntil = Time.time + 0.35f;
            if (Health > 0)
                return;

            Grab.ReleaseHeldItem();
            body.linearVelocity = Vector2.zero;
            body.position = spawn;
            Health = maxHealth;
            invulnerableUntil = Time.time + 1.5f;
        }
    }
}
