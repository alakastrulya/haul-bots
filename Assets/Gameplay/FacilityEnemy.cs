using System.Collections.Generic;
using UnityEngine;

namespace HaulBots.Gameplay
{
    public enum EnemyKind { OldMan, Skull, Charger, Banger, Stealer }

    public sealed class FacilityEnemy : MonoBehaviour
    {
        private const float SkullWarningDuration = .24f;
        private float skullStrikeAt = -1f;

        private enum State { Patrol, Pursuit, Aim, Windup, Charge, Recover, Steal, Escape }

        private readonly List<Vector2Int> path = new List<Vector2Int>();
        private FacilityRun run;
        private EnemyKind kind;
        private State state;
        private SpriteRenderer visual;
        private FacilityEnemyAnimation animation;
        private FacilityEnemyAnimation.Clip currentClip;
        private float clipStartedAt;
        private float nextMovementSound;
        private float nextCry;
        private AudioSource ghostVoice;
        private AudioSource stealerVoice;
        private float laughAt = float.PositiveInfinity;
        private float lastMovedAt = float.NegativeInfinity;
        private float attackPoseUntil;
        internal EnemyStats Stats { get; private set; }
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
        private EnemyPose? networkPose;   // online shift, non-captain phones: pose sent by the captain

        // Online shift: the captain's phone runs the AI, the other phones show these values.
        internal EnemyKind Kind => kind;
        internal EnemyPose NetworkPose => CurrentPose();
        internal bool NetworkFlip => visual != null && visual.flipX;

        // The room closed mid-shift: this phone runs the monster itself again.
        internal void ClearNetworkPose() => networkPose = null;

        internal void ApplyNetworkPose(Vector2 position, EnemyPose pose, bool flip)
        {
            transform.position = position;
            networkPose = pose;
            if (visual != null)
                visual.flipX = flip;
        }

        internal void Initialize(FacilityRun facility, EnemyKind type, FacilityEnemyAnimation animation,
            Vector2 patrolPoint, EnemyStats stats, FacilityDifficulty difficulty, int floor)
        {
            run = facility;
            kind = type;
            if (kind == EnemyKind.Skull)
                ghostVoice = run.Sound.CreateGhostVoice(gameObject);
            else if (kind == EnemyKind.Stealer)
                stealerVoice = run.Sound.CreateStealerVoice(gameObject);
            this.animation = animation;
            Stats = stats;
            chaseSpeed = difficulty.ChaseSpeed(stats, floor);
            hull = difficulty.EnemyHull(stats, floor);
            home = transform.position;
            patrol = patrolPoint;
            Sprite sprite = animation.Get(EnemyPose.Idle).FrameAt(0f);
            visual = run.Draw(transform, "Sprite", sprite, Vector2.zero, sprite.bounds.size, Color.white, 3);
            var hitbox = gameObject.AddComponent<CircleCollider2D>();
            hitbox.radius = Stats.hitboxRadius;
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

            FacilityEnemyAnimation.Clip clip = animation.Get(networkPose ?? CurrentPose());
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
            // Online shift: only the captain's phone runs monster AI; here the monster follows the captain.
            if (HaulBots.Networking.CoopShift.IsEnemyPuppet)
                return;
            if (ghostVoice != null)
                run.Sound.UpdateGhostVoice(ghostVoice, Position, run.EnemySoundGain(Position), state == State.Pursuit);
            if (Time.time >= laughAt)
            {
                laughAt = float.PositiveInfinity;
                if (stolen != null)
                    run.Sound.PlayStealerLaugh(Position, run.EnemySoundGain(Position));
            }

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
                        Recover(Stats.recoverySeconds);
                    }
                    return;
                case State.Windup:
                    if (timer <= 0f)
                    {
                        chargeDirection = (aim - Position).normalized;
                        state = State.Charge;
                        timer = Stats.chargeSeconds;
                        run.Sound.PlayChargerDash(Position);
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
                        timer = Stats.escapeSeconds;
                    }
                    return;
            }

            CrewHealth detected = Detect();
            if (kind == EnemyKind.OldMan)
            {
                if (run.TryHear(Position, ref heardThrough, out Vector2 noise))
                    BeginAttack(State.Aim, Stats.windupSeconds, noise);
                else if (detected != null)
                    BeginAttack(State.Aim, Stats.windupSeconds, detected.Position);
                return;
            }

            if (detected != null)
            {
                target = detected;
                lastKnown = target.Position;
                forgetAt = Time.time + Stats.pursuitMemorySeconds;
                state = State.Pursuit;
                AttackOrChase();
                return;
            }

            skullStrikeAt = -1f;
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
                Navigate(destination, Stats.patrolSpeed);
        }

        private CrewHealth Detect()
        {
            CrewHealth nearest = null;
            float nearestDistance = float.PositiveInfinity;
            foreach (CrewHealth player in run.Targets)
            {
                if (player == null || !player.isActiveAndEnabled ||
                    (kind == EnemyKind.Stealer && !CanSteal(player)))
                    continue;

                float distance = Vector2.Distance(Position, player.Position);
                if (distance >= nearestDistance)
                    continue;

                bool clear = run.IsClear(Position, player.Position);
                bool detects = kind == EnemyKind.OldMan
                    ? (clear && distance <= Stats.proximityRange) ||
                      (distance <= (clear ? Stats.footstepRange : Stats.muffledFootstepRange) &&
                       player.Controller.ActualMovementDirection != Vector2.zero)
                    : distance <= Stats.sightRange && clear;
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
            // Online room, captain's phone: a teammate's stand-in "holds" what the teammate carries.
            GrabbableItem carried = HaulBots.Networking.CoopShift.HeldItemOf(player);
            if (carried != null)
                return !carried.IsCargoCart;
            GrabbableItem item = player.Grab.HeldItem;
            return item != null && !item.IsCargoCart && item.HolderCount == 1;
        }

        private void AttackOrChase()
        {
            float distance = Vector2.Distance(Position, lastKnown);
            switch (kind)
            {
                case EnemyKind.Skull:
                    if (distance > Stats.attackRange)
                    {
                        skullStrikeAt = -1f;
                        break;
                    }

                    if (Time.time < attackAt)
                        break;

                    if (skullStrikeAt < 0f)
                    {
                        run.Sound.PlayWarning(kind, Position);
                        skullStrikeAt = Time.time + SkullWarningDuration;
                    }

                    if (Time.time >= skullStrikeAt)
                    {
                        target.Damage(Stats.damage);
                        skullStrikeAt = -1f;
                        attackAt = Time.time + Stats.recoverySeconds;
                        attackPoseUntil = Time.time + animation.Get(EnemyPose.Attack).Duration;
                    }
                    return;
                case EnemyKind.Charger:
                    if (distance <= Stats.attackRange)
                    {
                        BeginAttack(State.Windup, Stats.windupSeconds, lastKnown);
                        run.ReportNoise(Position, Stats.actionNoiseRadius);
                        return;
                    }
                    break;
                case EnemyKind.Banger:
                    if (fuse < 0f)
                    {
                        fuse = Stats.windupSeconds;
                        run.Sound.PlayWarning(kind, Position);
                        run.ReportNoise(Position, Stats.actionNoiseRadius);
                    }
                    break;
                case EnemyKind.Stealer:
                    if (distance <= Stats.attackRange && TrySteal())
                        return;
                    if (Time.time >= nextCry)
                    {
                        run.Sound.PlayStealerCry(stealerVoice, Position, run.EnemySoundGain(Position));
                        nextCry = Time.time + 2.25f;
                    }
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
            run.Sound.PlayWarning(kind, Position);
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
            Vector2 end = start + chargeDirection * (Stats.chargeSpeed * Time.fixedDeltaTime);
            if (timer <= 0f)
            {
                Recover(Stats.recoverySeconds);
                return;
            }

            if (!run.CanTravel(start, end, Stats.navigationRadius))
            {
                if (!run.IsClear(start, end, Stats.navigationRadius))
                    run.Sound.PlayChargerCrash(start);
                Recover(Stats.recoverySeconds);
                return;
            }

            transform.position = end;
            foreach (CrewHealth player in run.Targets)
            {
                if (player != null && player.IsAlive && FacilityRun.DistanceToSegment(player.Position, start, end) < Stats.chargeHitRadius &&
                    run.IsClear(end, player.Position))
                {
                    player.Damage(Stats.damage);
                    Recover(Stats.recoverySeconds);
                    return;
                }
            }
        }

        private bool TrySteal()
        {
            GrabbableItem item = HaulBots.Networking.CoopShift.HeldItemOf(target) ?? target.Grab.HeldItem;
            if (!CanSteal(target) || !run.IsClear(Position, item.Body.position) ||
                !(HaulBots.Networking.CoopShift.TakeFromTeammate(target, item) || target.Grab.ReleaseHeldItem()))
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
            stealerVoice.Stop();
            laughAt = Time.time + .5f;
            run.Sound.PlaySteal(Position, run.EnemySoundGain(Position));
            timer = animation.Get(EnemyPose.Steal).Duration;
            return true;
        }

        internal void TakeShot(int damage)
        {
            // Online shift: a hit on another phone is sent to the captain, whose monster takes the damage.
            if (HaulBots.Networking.CoopShift.ForwardEnemyShot(this, damage))
                return;
            if (!isActiveAndEnabled || hull <= 0)
                return;

            hull -= damage;
            if (hull > 0)
                return;

            run.SpawnSoul(Position);
            run.Sound.PlayEnemyDeath(kind, Position);

            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void Escape()
        {
            if (stolen == null)
            {
                Recover(Stats.missingLootRecoverySeconds);
                return;
            }

            Navigate(home, Stats.escapeSpeed);
            stolen.transform.position = Position;
            if (Vector2.Distance(Position, home) <= 0.16f || timer <= 0f)
            {
                DropLoot();
                Recover(Stats.recoverySeconds);
            }
        }

        private void OnDisable()
        {
            laughAt = float.PositiveInfinity;
            DropLoot();
        }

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
                run.ReportNoise(Position, Stats.dropNoiseRadius);
            stolen = null;
        }

        private void Navigate(Vector2 destination, float speed)
        {
            if (run.CanTravel(Position, destination, Stats.navigationRadius))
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
            if (next != Position && run.CanTravel(Position, next, Stats.navigationRadius))
            {
                Face(next - Position);
                transform.position = next;
                lastMovedAt = Time.time;
                if (kind != EnemyKind.Skull && Time.time >= nextMovementSound)
                {
                    bool fast = state == State.Pursuit || state == State.Escape;
                    nextMovementSound = Time.time + (fast ? .28f : .58f);
                    run.Sound.PlayEnemyMovement(kind, fast, state == State.Escape && stolen != null,
                        next, run.EnemySoundGain(next));
                }
            }
        }

        private void Face(Vector2 direction)
        {
            if (Mathf.Abs(direction.x) > 0.01f)
                visual.flipX = kind == EnemyKind.Skull ? direction.x > 0f : direction.x < 0f;
        }
    }
}
