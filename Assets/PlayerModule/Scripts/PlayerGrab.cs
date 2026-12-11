using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
public sealed class PlayerGrab : MonoBehaviour
{
    [SerializeField] private InputActionAsset inputActions;
    [SerializeField, Min(0.1f)] private float grabRange = 1.2f;
    [SerializeField, Min(0.1f)] private float maximumCarryDistance = 3f;
    [SerializeField, Min(0f)] private float rotationSpeed = 120f;
    [SerializeField] private Vector2 holdOffset = new Vector2(0f, 0.55f);
    [SerializeField] private LayerMask grabbableLayers = ~0;
    [SerializeField] private LineRenderer tetherRenderer;
    [SerializeField] private bool useLocalKeyboardControls;
    [SerializeField] private Key interactKey = Key.E;
    [SerializeField] private Key rotateCounterClockwiseKey = Key.Q;
    [SerializeField] private Key rotateClockwiseKey = Key.R;

    private Rigidbody2D body;
    private InputAction interactAction;
    private InputAction localInteractAction;
    private GrabbableItem heldItem;
    private float keyboardRotationInput;
    private float externalRotationInput;

    public GrabbableItem HeldItem => heldItem;
    public bool IsHolding => heldItem != null;

    public void ConfigureLocalKeyboard(Key grab, Key rotateLeft, Key rotateRight)
    {
        useLocalKeyboardControls = true;
        interactKey = grab;
        rotateCounterClockwiseKey = rotateLeft;
        rotateClockwiseKey = rotateRight;
    }

    public float CarriedMovementSpeedMultiplier => heldItem != null
        ? heldItem.GetCarrySpeedMultiplier(body)
        : 1f;

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();

        if (useLocalKeyboardControls)
        {
            string keyPath = interactKey.ToString().ToLowerInvariant();
            localInteractAction = new InputAction(
                $"{name} Grab/Drop",
                InputActionType.Button,
                $"<Keyboard>/{keyPath}");
            localInteractAction.performed += OnLocalInteractPerformed;
            ConfigureTether();
            return;
        }

        if (inputActions == null)
        {
            Debug.LogError("Assign the Input System action asset to PlayerGrab.", this);
            enabled = false;
            return;
        }

        interactAction = inputActions.FindAction("Player/Interact", false);
        if (interactAction == null)
        {
            Debug.LogError("The input action asset does not contain Player/Interact.", this);
            enabled = false;
            return;
        }

        ConfigureTether();
    }

    private void ConfigureTether()
    {
        if (tetherRenderer != null)
        {
            tetherRenderer.positionCount = 2;
            tetherRenderer.useWorldSpace = true;
            tetherRenderer.enabled = false;
        }
    }

    private void OnEnable()
    {
        localInteractAction?.Enable();
        interactAction?.Enable();
    }

    private void OnDisable()
    {
        localInteractAction?.Disable();
        interactAction?.Disable();
        keyboardRotationInput = 0f;
        externalRotationInput = 0f;
        ReleaseHeldItem();
    }

    private void OnDestroy()
    {
        if (localInteractAction == null)
            return;

        localInteractAction.performed -= OnLocalInteractPerformed;
        localInteractAction.Dispose();
    }

    private void Update()
    {
        if (!useLocalKeyboardControls && interactAction != null && interactAction.WasPressedThisFrame())
            ToggleGrab();

        UpdateKeyboardRotationInput();

        if (heldItem == null)
        {
            ClearHeldState();
            return;
        }

        if (!heldItem.IsHeldBy(body))
        {
            ClearHeldState();
            return;
        }

        if (Vector2.Distance(body.position, heldItem.Body.position) > maximumCarryDistance)
        {
            ReleaseHeldItem();
            return;
        }

        UpdateTetherVisual();
    }

    private void FixedUpdate()
    {
        if (heldItem == null || !heldItem.IsHeldBy(body))
            return;

        float rotationInput = Mathf.Clamp(keyboardRotationInput + externalRotationInput, -1f, 1f);
        heldItem.RotateWhileHeld(body, rotationInput, rotationSpeed);
    }

    private void UpdateKeyboardRotationInput()
    {
        Keyboard keyboard = Keyboard.current;
        float direction = 0f;

        if (keyboard != null)
        {
            Key counterClockwiseKey = useLocalKeyboardControls
                ? rotateCounterClockwiseKey
                : Key.Q;
            Key clockwiseKey = useLocalKeyboardControls
                ? rotateClockwiseKey
                : Key.R;

            if (keyboard[counterClockwiseKey].isPressed)
                direction -= 1f;

            if (keyboard[clockwiseKey].isPressed)
                direction += 1f;
        }

        keyboardRotationInput = direction;
    }

    public void SetRotationInput(float direction)
    {
        externalRotationInput = Mathf.Clamp(direction, -1f, 1f);
    }

    public void ToggleGrab()
    {
        if (IsHolding)
            ReleaseHeldItem();
        else
            TryGrabNearest();
    }

    public bool TryGrabNearest()
    {
        Debug.Log($"[{name}] requesting grab; item=nearest valid, heldItem={heldItem?.name ?? "none"}", this);

        if (body == null)
        {
            Debug.LogWarning($"[{name}] grab rejected; reason=player Rigidbody2D is missing; holders=0", this);
            return false;
        }

        if (IsHolding)
        {
            Debug.Log($"[{name}] grab rejected; item={heldItem.name}, reason=player already holds an item, holders={heldItem.HolderCount}", this);
            return false;
        }

        Collider2D[] nearbyColliders = Physics2D.OverlapCircleAll(
            body.position,
            grabRange,
            grabbableLayers);

        GrabbableItem nearestItem = null;
        float nearestValidDistance = float.PositiveInfinity;
        GrabbableItem nearestJoinItem = null;
        float nearestJoinDistance = float.PositiveInfinity;
        GrabbableItem nearestRejectedItem = null;
        float nearestRejectedDistance = float.PositiveInfinity;
        string nearestRejectionReason = null;
        float immediateJoinRange = grabRange * 0.75f;

        foreach (Collider2D nearbyCollider in nearbyColliders)
        {
            GrabbableItem item = nearbyCollider.GetComponentInParent<GrabbableItem>();
            if (item == null || item.Body == null)
                continue;

            if (item.IsCargoCart && nearbyCollider != item.CartHandle)
                continue;

            Vector2 closestPoint = nearbyCollider.ClosestPoint(body.position);
            float distance = Vector2.Distance(body.position, closestPoint);
            if (distance > grabRange || !HasClearGrabPath(item, nearbyCollider, closestPoint, distance))
                continue;

            string rejectionReason = item.GetGrabRejectionReason(body);
            if (rejectionReason != null)
            {
                if (distance < nearestRejectedDistance)
                {
                    nearestRejectedDistance = distance;
                    nearestRejectedItem = item;
                    nearestRejectionReason = rejectionReason;
                }

                continue;
            }

            if (item.HolderCount > 0 && !item.IsHeldBy(body) && distance <= immediateJoinRange)
            {
                if (distance < nearestJoinDistance)
                {
                    nearestJoinItem = item;
                    nearestJoinDistance = distance;
                }

                continue;
            }

            if (distance < nearestValidDistance)
            {
                nearestItem = item;
                nearestValidDistance = distance;
            }
        }

        if (nearestJoinItem != null)
        {
            nearestItem = nearestJoinItem;
            nearestValidDistance = nearestJoinDistance;
        }

        if (nearestItem == null)
        {
            if (nearestRejectedItem != null)
            {
                Debug.Log($"[{name}] grab rejected; item={nearestRejectedItem.name}, reason={nearestRejectionReason}, holders={nearestRejectedItem.HolderCount}", this);
                return false;
            }

            Debug.Log($"[{name}] grab rejected; item=none, reason=no grabbable item within {grabRange:0.##} units, holders=0", this);
            return false;
        }

        if (!nearestItem.TryGrab(body))
        {
            string reason = nearestItem.GetGrabRejectionReason(body) ?? "item rejected request";
            Debug.Log($"[{name}] grab rejected; item={nearestItem.name}, reason={reason}, holders={nearestItem.HolderCount}", this);
            return false;
        }

        heldItem = nearestItem;
        Debug.Log($"[{name}] grab accepted; item={heldItem.name}, holders={heldItem.HolderCount}", this);
        UpdateTetherVisual();
        return true;
    }

    private bool HasClearGrabPath(
        GrabbableItem item,
        Collider2D targetCollider,
        Vector2 closestPoint,
        float distance)
    {
        if (distance <= Mathf.Epsilon)
            return true;

        Vector2 direction = (closestPoint - body.position) / distance;
        RaycastHit2D[] hits = Physics2D.RaycastAll(body.position, direction, distance);
        foreach (RaycastHit2D hit in hits)
        {
            Collider2D hitCollider = hit.collider;
            if (hitCollider == null || hitCollider.isTrigger)
                continue;

            if (hitCollider.attachedRigidbody == body || hitCollider.transform.IsChildOf(transform))
                continue;

            GrabbableItem hitItem = hitCollider.GetComponentInParent<GrabbableItem>();
            if (hitCollider == targetCollider || hitItem == item)
                return true;

            if (hitItem != null && hitItem.IsCargoCart)
                continue;

            if (hit.distance < distance - 0.01f)
                return false;
        }

        return true;
    }

    public bool ReleaseHeldItem()
    {
        if (heldItem == null)
        {
            ClearHeldState();
            return false;
        }

        Debug.Log($"[{name}] releasing item={heldItem.name}; holdersBefore={heldItem.HolderCount}", this);
        bool released = heldItem.Release(body);
        Debug.Log($"[{name}] release {(released ? "accepted" : "rejected")}; item={heldItem.name}, holdersAfter={heldItem.HolderCount}", this);
        ClearHeldState();
        return released;
    }

    private void OnLocalInteractPerformed(InputAction.CallbackContext context)
    {
        Debug.Log($"[{name}] interaction input received; key={interactKey}", this);
        ToggleGrab();
    }

    private Vector2 GetHoldPoint()
    {
        return transform.TransformPoint(holdOffset);
    }

    private void UpdateTetherVisual()
    {
        if (tetherRenderer == null || heldItem == null)
            return;

        tetherRenderer.SetPosition(0, GetHoldPoint());
        tetherRenderer.SetPosition(1, heldItem.transform.position);
        tetherRenderer.enabled = true;
    }

    private void ClearHeldState()
    {
        heldItem = null;

        if (tetherRenderer != null)
            tetherRenderer.enabled = false;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.78f, 0.28f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, grabRange);
    }
}
