using System;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
public sealed class GrabbableItem : MonoBehaviour
{
    public enum WeightCategory
    {
        Light,
        Medium,
        Heavy
    }

    [Serializable]
    private struct WeightProfile
    {
        [Min(0.1f)] public float mass;
        [Min(0f)] public float linearDamping;
        [Min(0f)] public float angularDamping;
        [Range(0f, 1f)] public float carrySpeedMultiplier;
        [Min(0.1f)] public float carrySpringFrequency;
        [Range(0.1f, 1.5f)] public float carryDampingRatio;
        [Min(0f)] public float maximumCarryForce;
        [Min(0f)] public float maximumSoloCarryForce;
        [Range(0f, 1f)] public float rotationSpeedMultiplier;
        [Min(0f)] public float rotationControlStrength;
        [Min(0f)] public float maximumRotationTorque;
        [Min(1f)] public float maximumAngularVelocity;
        [Min(0.1f)] public float maximumLinearVelocity;
        public Color testColor;
        [Range(0f, 1f)] public float cooperativeCarrySpeedMultiplier;
        [Min(0f)] public float maximumCooperativeCarryForce;
        [Min(0f)] public float cooperativeLinearDamping;
    }

    private sealed class HolderState
    {
        public Rigidbody2D body;
        public Vector2 relativeGrabOffset;
        public Vector2 previousTargetPosition;
        public float rotationInput;
        public float rotationSpeed;
        public Collider2D[] colliders;
        public bool[] originalIgnoreStates;
    }

    private const int MaximumHolders = 2;

    [SerializeField] private WeightCategory weightCategory = WeightCategory.Medium;
    [SerializeField, Min(1)] private int salePrice = 100;
    [SerializeField] private bool tintSpriteByWeight = true;
    [Tooltip("Write grab and release messages for this item to the Console.")]
    [SerializeField] private bool logGrabEvents;

    [Header("Cooperative carry")]
    [Tooltip("How much closer to full walking speed a Light item gets when two players carry it (0 = no help, 1 = full speed).")]
    [SerializeField, Range(0f, 1f)] private float lightCooperativeSpeedBonus = 0.1f;
    [Tooltip("How much closer to full walking speed a Medium item gets when two players carry it.")]
    [SerializeField, Range(0f, 1f)] private float mediumCooperativeSpeedBonus = 0.3f;
    [Tooltip("How much closer to full walking speed a Heavy item gets when two players carry it.")]
    [SerializeField, Range(0f, 1f)] private float heavyCooperativeSpeedBonus = 0.55f;
    [Tooltip("Used only when a weight profile has no cooperative force: two players then pull with the solo force times this value.")]
    [SerializeField, Min(1f)] private float cooperativeForceFallbackMultiplier = 1.4f;
    [SerializeField] private WeightProfile light = new WeightProfile
    {
        mass = 1.5f,
        linearDamping = 2.5f,
        angularDamping = 3f,
        carrySpeedMultiplier = 0.9f,
        carrySpringFrequency = 0.65f,
        carryDampingRatio = 0.85f,
        maximumCarryForce = 45f,
        maximumSoloCarryForce = 45f,
        rotationSpeedMultiplier = 1f,
        rotationControlStrength = 0.08f,
        maximumRotationTorque = 8f,
        maximumAngularVelocity = 100f,
        maximumLinearVelocity = 4f,
        testColor = new Color(0.65f, 1f, 0.75f),
        cooperativeCarrySpeedMultiplier = 0.9f,
        maximumCooperativeCarryForce = 45f
    };
    [SerializeField] private WeightProfile medium = new WeightProfile
    {
        mass = 8f,
        linearDamping = 4f,
        angularDamping = 6f,
        carrySpeedMultiplier = 0.65f,
        carrySpringFrequency = 0.45f,
        carryDampingRatio = 0.95f,
        maximumCarryForce = 85f,
        maximumSoloCarryForce = 85f,
        rotationSpeedMultiplier = 0.5f,
        rotationControlStrength = 0.07f,
        maximumRotationTorque = 18f,
        maximumAngularVelocity = 48f,
        maximumLinearVelocity = 2.4f,
        testColor = new Color(1f, 0.78f, 0.35f),
        cooperativeCarrySpeedMultiplier = 0.65f,
        maximumCooperativeCarryForce = 85f
    };
    [SerializeField] private WeightProfile heavy = new WeightProfile
    {
        mass = 40f,
        linearDamping = 7f,
        angularDamping = 10f,
        carrySpeedMultiplier = 0.05f,
        carrySpringFrequency = 0.28f,
        carryDampingRatio = 1f,
        maximumCarryForce = 105f,
        maximumSoloCarryForce = 2f,
        rotationSpeedMultiplier = 0.2f,
        rotationControlStrength = 0.06f,
        maximumRotationTorque = 30f,
        maximumAngularVelocity = 18f,
        maximumLinearVelocity = 2.4f,
        testColor = new Color(1f, 0.48f, 0.42f),
        cooperativeCarrySpeedMultiplier = 0.55f,
        maximumCooperativeCarryForce = 150f,
        cooperativeLinearDamping = 1.5f
    };

    private Rigidbody2D body;
    private Collider2D itemCollider;
    private SpriteRenderer spriteRenderer;
    private readonly HolderState[] holders =
    {
        new HolderState(),
        new HolderState()
    };
    private RigidbodyConstraints2D originalConstraints;
    private RigidbodyType2D originalBodyType;
    private bool hasSavedConstraints;
    private Vector2 carryTargetPosition;
    private bool hasCarryTarget;

    public Rigidbody2D Body
    {
        get
        {
            if (body == null)
                body = GetComponent<Rigidbody2D>();

            return body;
        }
    }

    public WeightCategory Category => weightCategory;
    public int SalePrice => salePrice;
    public bool IsCargoCart { get; private set; }
    public Collider2D CartHandle { get; private set; }

    public void ConfigureFacilityCargo(int price, Collider2D cartHandle = null)
    {
        salePrice = price;
        CartHandle = cartHandle;
        IsCargoCart = cartHandle != null;
        weightCategory = WeightCategory.Light;
        tintSpriteByWeight = false;
        if (IsCargoCart)
            light.maximumLinearVelocity = 8f;
    }
    public event Action Grabbed;
    public event Action Dropped;
    public bool IsHeld => HolderCount > 0;
    public int HolderCount
    {
        get
        {
            int count = 0;
            foreach (HolderState state in holders)
            {
                if (state.body != null)
                    count++;
            }

            return count;
        }
    }

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        itemCollider = GetComponent<Collider2D>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        ApplyWeightProfile();
        SetIdlePhysics();
    }

    private void OnValidate()
    {
        body = GetComponent<Rigidbody2D>();
        itemCollider = GetComponent<Collider2D>();
        spriteRenderer = GetComponent<SpriteRenderer>();

        if (body != null)
            ApplyWeightProfile();
    }

    private void FixedUpdate()
    {
        Rigidbody2D itemBody = Body;
        if (itemBody == null)
            return;

        WeightProfile profile = GetWeightProfile();
        Vector2 velocity = itemBody.linearVelocity;
        if (velocity.sqrMagnitude > profile.maximumLinearVelocity * profile.maximumLinearVelocity)
            itemBody.linearVelocity = velocity.normalized * profile.maximumLinearVelocity;

        if (IsHeld)
        {
            ApplyCarryForce();
            ApplyRotation();
            ClampAngularVelocity(profile);
        }
    }

    public bool IsHeldBy(Rigidbody2D holder)
    {
        return FindHolder(holder) != null;
    }

    public bool CanBeGrabbedBy(Rigidbody2D holder)
    {
        return GetGrabRejectionReason(holder) == null;
    }

    public string GetGrabRejectionReason(Rigidbody2D holder)
    {
        if (holder == null)
            return "player Rigidbody2D is missing";

        Rigidbody2D itemBody = Body;
        if (itemBody == null || itemCollider == null)
            return "item Rigidbody2D or collider is missing";
        if (holder == itemBody)
            return "player cannot grab itself";
        if (!itemBody.simulated)
            return "item physics is not simulated";
        if (IsHeldBy(holder))
            return "player is already registered as a holder";

        int currentHolderCount = HolderCount;
        if (currentHolderCount >= MaximumHolders)
            return $"item already has the maximum of {MaximumHolders} holders";

        return null;
    }

    public bool TryGrab(Rigidbody2D holder)
    {
        Rigidbody2D itemBody = Body;
        string rejectionReason = GetGrabRejectionReason(holder);
        if (itemBody == null || rejectionReason != null)
        {
            if (logGrabEvents)
                Debug.Log($"[{holder?.name ?? "Unknown player"}] grab rejected; item={name}, reason={rejectionReason ?? "item Rigidbody2D is missing"}, holders={HolderCount}", this);
            return false;
        }

        HolderState state = FindFreeHolder();
        if (state == null)
            return false;

        bool isFirstHolder = HolderCount == 0;
        state.body = holder;
        state.relativeGrabOffset = itemBody.position - holder.position;
        state.previousTargetPosition = itemBody.position;
        state.rotationInput = 0f;
        state.rotationSpeed = 0f;
        state.colliders = holder.GetComponentsInChildren<Collider2D>();
        state.originalIgnoreStates = new bool[state.colliders.Length];
        for (int i = 0; i < state.colliders.Length; i++)
        {
            Collider2D holderCollider = state.colliders[i];
            if (holderCollider == null || !holderCollider.enabled)
                continue;

            state.originalIgnoreStates[i] = Physics2D.GetIgnoreCollision(holderCollider, itemCollider);
            Physics2D.IgnoreCollision(holderCollider, itemCollider, true);
        }

        if (isFirstHolder)
        {
            originalBodyType = itemBody.bodyType;
            originalConstraints = itemBody.constraints;
            hasSavedConstraints = true;
            itemBody.bodyType = RigidbodyType2D.Dynamic;
            itemBody.linearVelocity = Vector2.zero;
            itemBody.angularVelocity = 0f;
            itemBody.constraints &= ~RigidbodyConstraints2D.FreezeRotation;
        }

        ReinitializeCarryTargets(itemBody.position);
        int currentHolderCount = HolderCount;
        if (weightCategory == WeightCategory.Heavy && currentHolderCount > 1)
            itemBody.linearDamping = heavy.cooperativeLinearDamping > 0f
                ? heavy.cooperativeLinearDamping
                : heavy.linearDamping;
        if (logGrabEvents)
            Debug.Log($"[{holder.name}] grab accepted; item={name}, holders={currentHolderCount}", this);
        Grabbed?.Invoke();
        return true;
    }

    public float GetCarrySpeedMultiplier(Rigidbody2D holder)
    {
        if (IsCargoCart || !IsHeldBy(holder))
            return 1f;

        WeightProfile profile = GetWeightProfile();
        if (HolderCount > 1)
        {
            float categoryBenefit = weightCategory switch
            {
                WeightCategory.Light => lightCooperativeSpeedBonus,
                WeightCategory.Medium => mediumCooperativeSpeedBonus,
                _ => heavyCooperativeSpeedBonus
            };
            float improvedSpeed = Mathf.Lerp(profile.carrySpeedMultiplier, 1f, categoryBenefit);
            return Mathf.Max(profile.cooperativeCarrySpeedMultiplier, improvedSpeed);
        }

        return profile.carrySpeedMultiplier;
    }

    public bool RotateWhileHeld(Rigidbody2D holder, float direction, float degreesPerSecond)
    {
        HolderState state = FindHolder(holder);
        if (state == null || !Body.simulated)
            return false;

        state.rotationInput = Mathf.Clamp(direction, -1f, 1f);
        state.rotationSpeed = Mathf.Max(0f, degreesPerSecond);
        return true;
    }

    public bool Release(Rigidbody2D holder)
    {
        HolderState state = FindHolder(holder);
        if (state == null)
            return false;

        RestoreHolderCollisions(state);
        ClearHolderState(state);
        int remainingHolders = HolderCount;

        if (remainingHolders == 0)
        {
            RestoreIndependentPhysics();
            Dropped?.Invoke();
        }
        else
        {
            ReinitializeCarryTargets(Body.position);
            if (weightCategory == WeightCategory.Heavy)
                Body.linearDamping = GetWeightProfile().linearDamping;
        }

        if (logGrabEvents)
            Debug.Log($"[{holder.name}] released item={name}; holders={remainingHolders}", this);
        return true;
    }

    private void OnDisable()
    {
        ClearHold();
    }

    private void OnDestroy()
    {
        ClearHold();
    }

    private void ClearHold()
    {
        foreach (HolderState state in holders)
        {
            RestoreHolderCollisions(state);
            ClearHolderState(state);
        }

        hasCarryTarget = false;
        RestoreIndependentPhysics();
    }

    private void RestoreIndependentPhysics()
    {
        if (body != null)
        {
            body.linearVelocity = Vector2.zero;
            body.angularVelocity = 0f;
            if (hasSavedConstraints)
            {
                body.constraints = originalConstraints;
                body.bodyType = originalBodyType;
            }
            else
            {
                SetIdlePhysics();
            }
        }

        hasSavedConstraints = false;
    }

    private void ApplyCarryForce()
    {
        int currentHolderCount = HolderCount;
        if (currentHolderCount == 0 || !Body.simulated)
            return;

        WeightProfile profile = GetWeightProfile();
        Vector2 combinedDisplacement = Vector2.zero;

        foreach (HolderState state in holders)
        {
            if (state.body == null)
                continue;

            Vector2 holderTargetPosition = state.body.position + state.relativeGrabOffset;
            combinedDisplacement += holderTargetPosition - state.previousTargetPosition;
            state.previousTargetPosition = holderTargetPosition;
        }

        Vector2 averageDisplacement = combinedDisplacement / currentHolderCount;
        if (!hasCarryTarget)
        {
            carryTargetPosition = Body.worldCenterOfMass;
            hasCarryTarget = true;
        }

        carryTargetPosition += averageDisplacement;
        Vector2 positionError = carryTargetPosition - Body.worldCenterOfMass;
        Vector2 targetVelocity = Time.fixedDeltaTime > 0f
            ? averageDisplacement / Time.fixedDeltaTime
            : Vector2.zero;

        float angularFrequency = 2f * Mathf.PI * profile.carrySpringFrequency;
        float stiffness = Body.mass * angularFrequency * angularFrequency;
        float damping = 2f * profile.carryDampingRatio * Mathf.Sqrt(stiffness * Body.mass);
        Vector2 velocityError = targetVelocity - Body.linearVelocity;
        Vector2 force = positionError * stiffness + velocityError * damping;

        float maximumForce = profile.maximumSoloCarryForce;
        if (maximumForce <= 0f)
        {
            maximumForce = weightCategory == WeightCategory.Heavy
                ? 2f
                : profile.maximumCarryForce;
        }

        if (currentHolderCount > 1)
        {
            maximumForce = profile.maximumCooperativeCarryForce > 0f
                ? profile.maximumCooperativeCarryForce
                : profile.maximumCarryForce * cooperativeForceFallbackMultiplier;
        }

        Body.AddForce(Vector2.ClampMagnitude(force, maximumForce), ForceMode2D.Force);
    }

    private void ReinitializeCarryTargets(Vector2 itemPosition)
    {
        carryTargetPosition = itemPosition;
        hasCarryTarget = true;

        foreach (HolderState state in holders)
        {
            if (state.body == null)
                continue;

            state.relativeGrabOffset = itemPosition - state.body.position;
            state.previousTargetPosition = itemPosition;
        }
    }

    private void ApplyRotation()
    {
        int currentHolderCount = HolderCount;
        if (currentHolderCount == 0 || !Body.simulated)
            return;

        if (weightCategory == WeightCategory.Heavy && currentHolderCount == 1)
            return;

        float combinedInput = 0f;
        float combinedSpeed = 0f;
        int activeRotationInputs = 0;

        foreach (HolderState state in holders)
        {
            if (state.body == null || Mathf.Approximately(state.rotationInput, 0f))
                continue;

            combinedInput += state.rotationInput;
            combinedSpeed += state.rotationSpeed;
            activeRotationInputs++;
        }

        float targetSpeed = activeRotationInputs == 0
            ? 0f
            : Mathf.Clamp(combinedInput / activeRotationInputs, -1f, 1f)
                * (combinedSpeed / activeRotationInputs)
                * GetWeightProfile().rotationSpeedMultiplier;
        WeightProfile profile = GetWeightProfile();
        float velocityError = targetSpeed - Body.angularVelocity;
        float torque = Mathf.Clamp(
            velocityError * profile.rotationControlStrength,
            -profile.maximumRotationTorque,
            profile.maximumRotationTorque);

        Body.AddTorque(torque, ForceMode2D.Force);
    }

    private HolderState FindHolder(Rigidbody2D holder)
    {
        if (holder == null)
            return null;

        foreach (HolderState state in holders)
        {
            if (state.body == holder)
                return state;
        }

        return null;
    }

    private HolderState FindFreeHolder()
    {
        foreach (HolderState state in holders)
        {
            if (state.body == null)
                return state;
        }

        return null;
    }

    private void RestoreHolderCollisions(HolderState state)
    {
        if (itemCollider != null && state.colliders != null && state.originalIgnoreStates != null)
        {
            for (int i = 0; i < state.colliders.Length; i++)
            {
                Collider2D holderCollider = state.colliders[i];
                if (holderCollider != null)
                    Physics2D.IgnoreCollision(holderCollider, itemCollider, state.originalIgnoreStates[i]);
            }
        }
    }

    private static void ClearHolderState(HolderState state)
    {
        state.body = null;
        state.relativeGrabOffset = Vector2.zero;
        state.previousTargetPosition = Vector2.zero;
        state.rotationInput = 0f;
        state.rotationSpeed = 0f;
        state.colliders = null;
        state.originalIgnoreStates = null;
    }

    private void ClampAngularVelocity(WeightProfile profile)
    {
        float limit = profile.maximumAngularVelocity;
        if (Mathf.Abs(Body.angularVelocity) > limit)
            Body.angularVelocity = Mathf.Clamp(Body.angularVelocity, -limit, limit);
    }

    private void ApplyWeightProfile()
    {
        WeightProfile profile = GetWeightProfile();
        body.mass = profile.mass;
        body.linearDamping = profile.linearDamping;
        body.angularDamping = profile.angularDamping;

        if (spriteRenderer != null)
            spriteRenderer.color = tintSpriteByWeight ? profile.testColor : Color.white;
    }

    private void SetIdlePhysics()
    {
        if (body == null || !body.simulated)
            return;

        body.linearVelocity = Vector2.zero;
        body.angularVelocity = 0f;
        body.constraints |= RigidbodyConstraints2D.FreezeRotation;
        body.bodyType = RigidbodyType2D.Kinematic;
    }

    private WeightProfile GetWeightProfile()
    {
        switch (weightCategory)
        {
            case WeightCategory.Light:
                return light;
            case WeightCategory.Heavy:
                return heavy;
            default:
                return medium;
        }
    }
}
