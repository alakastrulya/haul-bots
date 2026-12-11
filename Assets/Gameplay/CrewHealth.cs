using UnityEngine;

namespace HaulBots.Gameplay
{
    [RequireComponent(typeof(PlayerController), typeof(PlayerGrab))]
    public sealed class CrewHealth : MonoBehaviour
    {
        [SerializeField, Min(1)] private int maxHealth = 100;

        private Rigidbody2D body;
        private FacilitySound sound;
        private FacilityRun facility;
        private Vector2 lastStepPosition;
        private float stepDistance;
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
            lastStepPosition = body.position;
            facility = GetComponentInParent<FacilityRun>();
            sound = facility != null ? facility.Sound : null;
            Health = maxHealth;
        }

        private void Update()
        {
            Vector2 direction = Controller.MovementDirection;
            if (direction.sqrMagnitude > 0.01f)
                Facing = direction.normalized;
        }

        private void FixedUpdate()
        {
            Vector2 position = body.position;
            float distance = Vector2.Distance(lastStepPosition, position);
            lastStepPosition = position;
            if (sound == null || distance < .002f || distance > .3f)
            {
                stepDistance = 0f;
                return;
            }

            bool running = distance / Time.fixedDeltaTime >= 3f;
            stepDistance += distance;
            if (stepDistance >= (running ? .82f : .62f))
            {
                sound.PlayStep(position, running, facility.SurfaceAt(position));
                stepDistance = 0f;
            }
        }

        public void Damage(int amount) => ApplyDamage(amount, playHit: true);

        private void ApplyDamage(int amount, bool playHit)
        {
            if (!isActiveAndEnabled || !IsAlive || Time.time < invulnerableUntil)
                return;

            int previousHealth = Health;
            Health = Mathf.Max(0, Health - amount);
            if (sound != null && Health < previousHealth)
            {
                if (playHit)
                    sound.PlayRobotHit(Position);
                float threshold = maxHealth * .25f;
                if (Health > 0 && Health <= threshold && previousHealth > threshold)
                    sound.PlayLowHealth();
            }
            invulnerableUntil = Time.time + 0.35f;
            if (Health > 0)
                return;

            if (sound != null)
                sound.PlayPlayerDeath();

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
            lastStepPosition = position;
            stepDistance = 0f;
            Health = maxHealth;
            invulnerableUntil = Time.time + 1.5f;
            gameObject.SetActive(true);
        }

        internal void FallIntoPit(Vector2 rim)
        {
            if (sound != null)
                sound.PlayPlayerFall(Position);
            Grab.ReleaseHeldItem();
            ApplyDamage(25, playHit: false);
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
