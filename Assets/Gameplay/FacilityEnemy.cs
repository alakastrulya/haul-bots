using System.Collections.Generic;
using UnityEngine;

namespace HaulBots.Gameplay
{
    public enum EnemyKind { OldMan, Skull, Charger, Banger, Stealer }

    public sealed class FacilityEnemy : MonoBehaviour
    {
        private enum State { Patrol, Pursuit, Aim, Windup, Charge, Recover, Steal, Escape }

        private readonly List<Vector2Int> path = new List<Vector2Int>();
        private FacilityRun run;
        private EnemyKind kind;
        private State state;
        private SpriteRenderer visual;
        private FacilityEnemyAnimation animation;
        private FacilityEnemyAnimation.Clip currentClip;
        private float clipStartedAt;
        private float lastMovedAt = float.NegativeInfinity;
        private float attackPoseUntil;
        private FacilityDifficulty difficulty;
        private float chaseSpeed;
        private TextMesh countdown;
        private CrewHealth target;
        private GrabbableItem stolen;
        private readonly List<Renderer> hiddenLootRenderers = new List<Renderer>();
        private int heardThrough;
        private int hull;
        private Vector2 home;
        private Vector2 patrol;
        private Vector2 lastKnown;
        private Vector2 aim;
        private Vector2 chargeDirection;
        private Vector2Int pathGoal;
        private int waypoint;
        private float timer;
        private float fuse = -1f;
        private float forgetAt;
        private float attackAt;
        private bool headingHome;

        internal void Initialize(FacilityRun facility, EnemyKind type, FacilityEnemyAnimation animation,
            Vector2 patrolPoint, FacilityDifficulty difficulty, int floor)
        {
            run = facility;
            kind = type;
            this.animation = animation;
            this.difficulty = difficulty;
            chaseSpeed = difficulty.ChaseSpeed(type, floor);
            hull = difficulty.EnemyHull(floor);
            home = transform.position;
            patrol = patrolPoint;
            Sprite sprite = animation.Get(EnemyPose.Idle).FrameAt(0f);
            visual = run.Draw(transform, "Sprite", sprite, Vector2.zero, sprite.bounds.size, Color.white, 3);
            var hitbox = gameObject.AddComponent<CircleCollider2D>();
            hitbox.radius = 0.36f;
            hitbox.isTrigger = true;
            if (kind == EnemyKind.Banger)
            {
                var label = new GameObject("Fuse");
                label.transform.SetParent(transform, false);
                label.transform.localPosition = new Vector3(0, 0.85f);
                countdown = label.AddComponent<TextMesh>();
                countdown.anchor = TextAnchor.MiddleCenter;
                countdown.fontSize = 48;
                countdown.characterSize = 0.12f;
                countdown.color = new Color(1f, 0.35f, 0.22f);
                label.GetComponent<MeshRenderer>().sortingOrder = 10;
            }
        }

        private Vector2 Position => transform.position;

        private void LateUpdate()
        {
            if (visual == null)
                return;

            FacilityEnemyAnimation.Clip clip = animation.Get(CurrentPose());
            if (clip != currentClip)
            {
                currentClip = clip;
                clipStartedAt = Time.time;
            }

            visual.sprite = clip.FrameAt(Time.time - clipStartedAt);
            if (kind == EnemyKind.Banger && fuse >= 0f)
                visual.color = Color.Lerp(Color.white, new Color(1f, 0.38f, 0.27f),
                    Mathf.PingPong(Time.time * (fuse <= 1f ? 9f : 4f), 1f));
        }

        private EnemyPose CurrentPose()
        {
            if (Time.time < attackPoseUntil)
                return EnemyPose.Attack;

            return state switch
            {
                State.Aim or State.Windup => EnemyPose.Windup,
                State.Charge => EnemyPose.Attack,
                State.Recover when kind != EnemyKind.Stealer => EnemyPose.Recover,
                State.Steal => EnemyPose.Steal,
                State.Escape => EnemyPose.Escape,
                State.Pursuit when Time.time - lastMovedAt < 0.12f => EnemyPose.Chase,
                State.Pursuit when kind == EnemyKind.Banger && fuse >= 0f => EnemyPose.Armed,
                State.Patrol when Time.time - lastMovedAt < 0.12f => EnemyPose.Walk,
                _ => EnemyPose.Idle
            };
        }

        private void FixedUpdate()
        {
            if (fuse >= 0f)
            {
                fuse = Mathf.Max(0f, fuse - Time.fixedDeltaTime);
                countdown.text = Mathf.CeilToInt(fuse).ToString();
                if (fuse <= 0f)
                {
                    run.Explode(this, Position, animation.Get(EnemyPose.Explosion));
                    gameObject.SetActive(false);
                    Destroy(gameObject);
                    return;
                }
            }

            timer -= Time.fixedDeltaTime;
            switch (state)
            {
                case State.Aim:
                    if (timer <= 0f)
                    {
                        run.Fire(this, Position, (aim - Position).normalized);
                        attackPoseUntil = Time.time + animation.Get(EnemyPose.Attack).Duration;
                        Recover(difficulty.oldManRecoverySeconds);
                    }
                    return;
                case State.Windup:
                    if (timer <= 0f)
                    {
                        chargeDirection = (aim - Position).normalized;
                        state = State.Charge;
                        timer = difficulty.chargeSeconds;
                    }
                    return;
                case State.Charge:
                    Charge();
                    return;
                case State.Recover:
                    if (timer > 0f)
                        return;
                    visual.color = Color.white;
                    state = State.Patrol;
                    break;
                case State.Escape:
                    Escape();
                    return;
                case State.Steal:
                    if (timer <= 0f)
                    {
                        state = State.Escape;
                        timer = difficulty.stealerEscapeSeconds;
                    }
                    return;
            }

            CrewHealth detected = Detect();
            if (kind == EnemyKind.OldMan)
            {
                if (run.TryHear(Position, ref heardThrough, out Vector2 noise))
                    BeginAttack(State.Aim, difficulty.oldManAimSeconds, noise);
                else if (detected != null)
                    BeginAttack(State.Aim, difficulty.oldManAimSeconds, detected.Position);
                return;
            }

            if (detected != null)
            {
                target = detected;
                lastKnown = target.Position;
                forgetAt = Time.time + difficulty.pursuitMemorySeconds;
                state = State.Pursuit;
                AttackOrChase();
                return;
            }

            if (state == State.Pursuit && (Time.time < forgetAt || fuse >= 0f))
            {
                Navigate(lastKnown, chaseSpeed);
                return;
            }

            state = State.Patrol;
            Vector2 destination = headingHome ? home : patrol;
            if (Vector2.Distance(Position, destination) < 0.12f)
                headingHome = !headingHome;
            else
                Navigate(destination, difficulty.PatrolSpeed);
        }

        private CrewHealth Detect()
        {
            CrewHealth nearest = null;
            float nearestDistance = float.PositiveInfinity;
            foreach (CrewHealth player in run.Crew)
            {
                if (player == null || !player.isActiveAndEnabled ||
                    (kind == EnemyKind.Stealer && !CanSteal(player)))
                    continue;

                float distance = Vector2.Distance(Position, player.Position);
                if (distance >= nearestDistance)
                    continue;

                bool clear = run.IsClear(Position, player.Position);
                bool detects = kind == EnemyKind.OldMan
                    ? (clear && distance <= difficulty.oldManSenseRange) ||
                      (distance <= (clear ? difficulty.oldManFootstepRange : difficulty.oldManMuffledFootstepRange) &&
                       player.Controller.ActualMovementDirection != Vector2.zero)
                    : distance <= difficulty.SightRange && clear;
                if (detects)
                {
                    nearest = player;
                    nearestDistance = distance;
                }
            }

            return nearest;
        }

        private static bool CanSteal(CrewHealth player)
        {
            GrabbableItem item = player.Grab.HeldItem;
            return item != null && !item.IsCargoCart && item.HolderCount == 1;
        }

        private void AttackOrChase()
        {
            float distance = Vector2.Distance(Position, lastKnown);
            switch (kind)
            {
                case EnemyKind.Skull:
                    if (distance <= difficulty.skullAttackRange && Time.time >= attackAt)
                    {
                        target.Damage(difficulty.skullDamage);
                        attackAt = Time.time + difficulty.skullAttackCooldown;
                        attackPoseUntil = Time.time + animation.Get(EnemyPose.Attack).Duration;
                    }
                    break;
                case EnemyKind.Charger:
                    if (distance <= difficulty.chargeTriggerRange)
                    {
                        BeginAttack(State.Windup, difficulty.ChargeWindupSeconds, lastKnown);
                        run.ReportNoise(Position, difficulty.chargeNoiseRadius);
                        return;
                    }
                    break;
                case EnemyKind.Banger:
                    if (fuse < 0f)
                    {
                        fuse = difficulty.BangerFuseSeconds;
                        run.ReportNoise(Position, difficulty.bangerFuseNoiseRadius);
                    }
                    break;
                case EnemyKind.Stealer:
                    if (distance <= difficulty.stealRange && TrySteal())
                        return;
                    break;
            }

            Navigate(lastKnown, chaseSpeed);
        }

        private void BeginAttack(State next, float duration, Vector2 destination)
        {
            aim = destination;
            if (aim == Position)
                aim += Vector2.right;
            Face(aim - Position);
            visual.color = new Color(1f, 0.67f, 0.35f);
            state = next;
            timer = duration;
        }

        private void Recover(float duration)
        {
            state = State.Recover;
            timer = duration;
            visual.color = Color.white;
        }

        private void Charge()
        {
            Vector2 start = Position;
            Vector2 end = start + chargeDirection * (difficulty.chargeSpeed * Time.fixedDeltaTime);
            if (timer <= 0f || !run.CanTravel(start, end, 0.34f))
            {
                Recover(difficulty.chargeRecoverySeconds);
                return;
            }

            transform.position = end;
            foreach (CrewHealth player in run.Crew)
            {
                if (player != null && player.IsAlive && FacilityRun.DistanceToSegment(player.Position, start, end) < difficulty.chargeHitRadius &&
                    run.IsClear(end, player.Position))
                {
                    player.Damage(difficulty.chargeDamage);
                    Recover(difficulty.chargeRecoverySeconds);
                    return;
                }
            }
        }

        private bool TrySteal()
        {
            GrabbableItem item = target.Grab.HeldItem;
            if (!CanSteal(target) || !run.IsClear(Position, item.Body.position) ||
                !target.Grab.ReleaseHeldItem())
                return false;

            stolen = item;
            stolen.Body.simulated = false;
            stolen.transform.position = Position;
            foreach (Renderer renderer in stolen.GetComponentsInChildren<Renderer>())
            {
                if (renderer.forceRenderingOff)
                    continue;
                renderer.forceRenderingOff = true;
                hiddenLootRenderers.Add(renderer);
            }

            Face(target.Position - Position);
            state = State.Steal;
            timer = animation.Get(EnemyPose.Steal).Duration;
            return true;
        }

        internal void TakeShot(int damage)
        {
            if (!isActiveAndEnabled || hull <= 0)
                return;

            hull -= damage;
            if (hull > 0)
                return;

            run.SpawnSoul(Position);
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void Escape()
        {
            if (stolen == null)
            {
                Recover(1f);
                return;
            }

            Navigate(home, difficulty.stealerEscapeSpeed);
            stolen.transform.position = Position;
            if (Vector2.Distance(Position, home) <= 0.16f || timer <= 0f)
            {
                DropLoot();
                Recover(difficulty.stealerRecoverySeconds);
            }
        }

        private void OnDisable() => DropLoot();

        private void DropLoot()
        {
            foreach (Renderer renderer in hiddenLootRenderers)
            {
                if (renderer != null)
                    renderer.forceRenderingOff = false;
            }
            hiddenLootRenderers.Clear();

            if (stolen == null)
                return;

            stolen.transform.position = Position;
            stolen.Body.position = Position;
            stolen.Body.simulated = true;
            if (run != null && run.isActiveAndEnabled)
                run.ReportNoise(Position, 5f);
            stolen = null;
        }

        private void Navigate(Vector2 destination, float speed)
        {
            if (run.CanTravel(Position, destination, 0.34f))
            {
                path.Clear();
                waypoint = 0;
                MoveToward(destination, speed);
                return;
            }

            Vector2Int goal = FacilityLayout.Cell(destination);
            if (waypoint >= path.Count)
            {
                Vector2Int start = FacilityLayout.Cell(Position);
                run.Layout.FindPath(start, goal, path);
                waypoint = 0;
                pathGoal = goal;
                if (path.Count != 0)
                    path.Insert(0, start);
            }

            if (waypoint >= path.Count)
                return;

            Vector2 point = FacilityLayout.World(path[waypoint]);
            if (Vector2.Distance(Position, point) <= 0.035f)
            {
                waypoint++;
                if (pathGoal != goal)
                {
                    path.Clear();
                    waypoint = 0;
                }
                return;
            }

            MoveToward(point, speed);
        }

        private void MoveToward(Vector2 point, float speed)
        {
            Vector2 next = Vector2.MoveTowards(Position, point, speed * Time.fixedDeltaTime);
            if (next != Position && run.CanTravel(Position, next, 0.34f))
            {
                Face(next - Position);
                transform.position = next;
                lastMovedAt = Time.time;
            }
        }

        private void Face(Vector2 direction)
        {
            if (Mathf.Abs(direction.x) > 0.01f)
                visual.flipX = kind == EnemyKind.Skull ? direction.x > 0f : direction.x < 0f;
        }
    }
}
