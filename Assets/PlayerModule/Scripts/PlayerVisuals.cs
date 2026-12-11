using UnityEngine;

[RequireComponent(typeof(PlayerController), typeof(PlayerGrab))]
public sealed class PlayerVisuals : MonoBehaviour
{
    public enum VisualState
    {
        Idle,
        Moving,
        Grabbing,
        Carrying,
        Releasing
    }

    [SerializeField] private Transform visualRoot;
    [SerializeField] private SpriteRenderer bodyRenderer;
    [SerializeField] private LineRenderer leftArm;
    [SerializeField] private LineRenderer leftArmHighlight;
    [SerializeField] private LineRenderer rightArm;
    [SerializeField] private LineRenderer rightArmHighlight;
    [SerializeField] private Transform leftShoulderPoint;
    [SerializeField] private Transform leftElbowPoint;
    [SerializeField] private Transform leftGrabPoint;
    [SerializeField] private Transform rightShoulderPoint;
    [SerializeField] private Transform rightElbowPoint;
    [SerializeField] private Transform rightGrabPoint;
    [SerializeField, Min(0.01f)] private float armTransitionTime = 0.16f;
    [SerializeField, Min(0.01f)] private float armFollowTime = 0.06f;
    [SerializeField, Min(0f)] private float elbowBend = 0.16f;
    [SerializeField] private Vector2 leftShoulder = new Vector2(-0.25f, 0.02f);
    [SerializeField] private Vector2 rightShoulder = new Vector2(0.25f, 0.02f);
    [SerializeField] private Vector2 leftHandIdle = new Vector2(-0.42f, -0.1f);
    [SerializeField] private Vector2 rightHandIdle = new Vector2(0.42f, -0.1f);
    [SerializeField, Range(0.1f, 0.9f)] private float armGripSpacing = 0.55f;
    [Tooltip("Colour of the grab beam between the player and the held item.")]
    [SerializeField] private Color grabBeamColor = new Color(1f, 0.91f, 0.68f, 0.8f);
    [Tooltip("Width of the robot arm lines.")]
    [SerializeField, Min(0.01f)] private float armWidth = 0.24f;
    [Tooltip("Width of the lighter line drawn on top of each arm.")]
    [SerializeField, Min(0.01f)] private float armHighlightWidth = 0.14f;

    private PlayerController controller;
    private PlayerGrab grab;
    private LineRenderer grabTether;
    private GrabbableItem previousItem;
    private Vector3 leftHandPosition;
    private Vector3 leftHandVelocity;
    private Vector3 leftElbowPosition;
    private Vector3 leftElbowVelocity;
    private Vector3 rightHandPosition;
    private Vector3 rightHandVelocity;
    private Vector3 rightElbowPosition;
    private Vector3 rightElbowVelocity;
    private float armExtension;
    private float armExtensionVelocity;
    private float stateTime;
    private bool armPositionsInitialized;

    public VisualState State { get; private set; } = VisualState.Idle;

    private void Awake()
    {
        controller = GetComponent<PlayerController>();
        grab = GetComponent<PlayerGrab>();

        Transform tetherTransform = transform.Find("Grab Tether");
        if (tetherTransform == null || !tetherTransform.TryGetComponent(out grabTether))
        {
            Debug.LogError("PlayerVisuals requires the existing Grab Tether LineRenderer.", this);
        }
        else
        {
            grabTether.positionCount = 2;
            grabTether.useWorldSpace = true;
            grabTether.startColor = grabBeamColor;
            grabTether.endColor = grabBeamColor;
            grabTether.enabled = false;
        }

        ConfigureArm(leftArm, armWidth);
        ConfigureArm(leftArmHighlight, armHighlightWidth);
        ConfigureArm(rightArm, armWidth);
        ConfigureArm(rightArmHighlight, armHighlightWidth);
    }

    private void LateUpdate()
    {
        float deltaTime = Time.deltaTime;
        if (deltaTime <= 0f)
            return;

        GrabbableItem heldItem = grab.HeldItem;
        UpdateState(heldItem, deltaTime);
        UpdateArms(heldItem, deltaTime);
        UpdateGrabTether(heldItem);
    }

    private void UpdateGrabTether(GrabbableItem heldItem)
    {
        if (grabTether == null)
            return;

        if (heldItem == null)
        {
            grabTether.enabled = false;
            return;
        }

        Vector3 leftHand = visualRoot.TransformPoint(leftHandIdle);
        Vector3 rightHand = visualRoot.TransformPoint(rightHandIdle);
        Vector3 itemPosition = heldItem.transform.position;
        Vector3 origin = (itemPosition - leftHand).sqrMagnitude <= (itemPosition - rightHand).sqrMagnitude
            ? leftHand
            : rightHand;

        grabTether.SetPosition(0, origin);
        grabTether.SetPosition(1, itemPosition);
        grabTether.enabled = true;
    }

    private void UpdateState(GrabbableItem heldItem, float deltaTime)
    {
        stateTime += deltaTime;

        if (heldItem != previousItem)
        {
            State = heldItem != null ? VisualState.Grabbing : VisualState.Releasing;
            stateTime = 0f;
            previousItem = heldItem;
            return;
        }

        if (heldItem != null)
        {
            if (stateTime >= 0.2f)
                State = VisualState.Carrying;

            return;
        }

        if (State == VisualState.Releasing && stateTime < armTransitionTime)
            return;

        State = controller.MovementDirection.sqrMagnitude > 0.01f
            ? VisualState.Moving
            : VisualState.Idle;
    }

    private void UpdateArms(GrabbableItem heldItem, float deltaTime)
    {
        float targetExtension = heldItem != null ? 1f : 0f;
        armExtension = Mathf.SmoothDamp(
            armExtension,
            targetExtension,
            ref armExtensionVelocity,
            armTransitionTime,
            Mathf.Infinity,
            deltaTime);

        Vector3 leftShoulderWorld = visualRoot.TransformPoint(leftShoulder);
        Vector3 rightShoulderWorld = visualRoot.TransformPoint(rightShoulder);
        Vector3 leftIdleHand = visualRoot.TransformPoint(leftHandIdle);
        Vector3 rightIdleHand = visualRoot.TransformPoint(rightHandIdle);
        Vector3 leftTargetHand = leftIdleHand;
        Vector3 rightTargetHand = rightIdleHand;

        if (heldItem != null)
            GetGripPoints(heldItem, leftShoulderWorld, rightShoulderWorld, out leftTargetHand, out rightTargetHand);

        Vector3 leftDesiredHand = Vector3.Lerp(leftIdleHand, leftTargetHand, armExtension);
        Vector3 rightDesiredHand = Vector3.Lerp(rightIdleHand, rightTargetHand, armExtension);
        Vector3 leftDesiredElbow = GetElbowPoint(leftShoulderWorld, leftDesiredHand, -1f);
        Vector3 rightDesiredElbow = GetElbowPoint(rightShoulderWorld, rightDesiredHand, 1f);

        if (!armPositionsInitialized)
        {
            leftHandPosition = leftDesiredHand;
            rightHandPosition = rightDesiredHand;
            leftElbowPosition = leftDesiredElbow;
            rightElbowPosition = rightDesiredElbow;
            armPositionsInitialized = true;
        }
        else
        {
            leftHandPosition = Vector3.SmoothDamp(
                leftHandPosition, leftDesiredHand, ref leftHandVelocity, armFollowTime, Mathf.Infinity, deltaTime);
            rightHandPosition = Vector3.SmoothDamp(
                rightHandPosition, rightDesiredHand, ref rightHandVelocity, armFollowTime, Mathf.Infinity, deltaTime);

            Vector3 leftElbowTarget = GetElbowPoint(leftShoulderWorld, leftHandPosition, -1f);
            Vector3 rightElbowTarget = GetElbowPoint(rightShoulderWorld, rightHandPosition, 1f);
            leftElbowPosition = Vector3.SmoothDamp(
                leftElbowPosition, leftElbowTarget, ref leftElbowVelocity, armFollowTime, Mathf.Infinity, deltaTime);
            rightElbowPosition = Vector3.SmoothDamp(
                rightElbowPosition, rightElbowTarget, ref rightElbowVelocity, armFollowTime, Mathf.Infinity, deltaTime);
        }

        SetArmPose(
            leftArm, leftArmHighlight,
            leftShoulderPoint, leftElbowPoint, leftGrabPoint,
            leftShoulderWorld, leftElbowPosition, leftHandPosition);
        SetArmPose(
            rightArm, rightArmHighlight,
            rightShoulderPoint, rightElbowPoint, rightGrabPoint,
            rightShoulderWorld, rightElbowPosition, rightHandPosition);
    }

    private Vector3 GetElbowPoint(Vector3 shoulder, Vector3 hand, float side)
    {
        Vector3 direction = (hand - shoulder).normalized;
        Vector3 sideAxis = visualRoot.right * side;
        Vector3 outward = sideAxis - direction * Vector3.Dot(sideAxis, direction);

        if (outward.sqrMagnitude < 0.001f)
            outward = sideAxis;

        return Vector3.Lerp(shoulder, hand, 0.52f) + outward.normalized * elbowBend;
    }

    private void GetGripPoints(
        GrabbableItem heldItem,
        Vector3 leftShoulderWorld,
        Vector3 rightShoulderWorld,
        out Vector3 leftGrip,
        out Vector3 rightGrip)
    {
        BoxCollider2D itemCollider = heldItem.GetComponent<BoxCollider2D>();
        if (itemCollider == null)
        {
            Vector3 center = heldItem.transform.position;
            Vector3 split = heldItem.transform.right * 0.16f;
            leftGrip = center - split;
            rightGrip = center + split;
            return;
        }

        Vector2 halfSize = itemCollider.size * 0.5f;
        Vector3 itemCenter = heldItem.transform.TransformPoint(itemCollider.offset);
        Vector2 localPlayer = (Vector2)heldItem.transform.InverseTransformPoint(transform.position) - itemCollider.offset;
        bool nearVerticalEdge = Mathf.Abs(localPlayer.x) / Mathf.Max(halfSize.x, 0.001f)
            > Mathf.Abs(localPlayer.y) / Mathf.Max(halfSize.y, 0.001f);

        Vector2 firstLocal;
        Vector2 secondLocal;
        if (nearVerticalEdge)
        {
            float edgeX = localPlayer.x < 0f ? -halfSize.x : halfSize.x;
            float spread = halfSize.y * armGripSpacing;
            firstLocal = new Vector2(edgeX, -spread) + itemCollider.offset;
            secondLocal = new Vector2(edgeX, spread) + itemCollider.offset;
        }
        else
        {
            float edgeY = localPlayer.y < 0f ? -halfSize.y : halfSize.y;
            float spread = halfSize.x * armGripSpacing;
            firstLocal = new Vector2(-spread, edgeY) + itemCollider.offset;
            secondLocal = new Vector2(spread, edgeY) + itemCollider.offset;
        }

        Vector3 firstWorld = heldItem.transform.TransformPoint(firstLocal);
        Vector3 secondWorld = heldItem.transform.TransformPoint(secondLocal);
        Vector3 lateralAxis = (rightShoulderWorld - leftShoulderWorld).normalized;
        float firstSide = Vector3.Dot(firstWorld - itemCenter, lateralAxis);
        float secondSide = Vector3.Dot(secondWorld - itemCenter, lateralAxis);

        if (Mathf.Abs(firstSide - secondSide) > 0.03f)
        {
            leftGrip = firstSide < secondSide ? firstWorld : secondWorld;
            rightGrip = firstSide < secondSide ? secondWorld : firstWorld;
        }
        else
        {
            float directDistance = (leftHandPosition - firstWorld).sqrMagnitude
                + (rightHandPosition - secondWorld).sqrMagnitude;
            float swappedDistance = (leftHandPosition - secondWorld).sqrMagnitude
                + (rightHandPosition - firstWorld).sqrMagnitude;
            leftGrip = directDistance <= swappedDistance ? firstWorld : secondWorld;
            rightGrip = directDistance <= swappedDistance ? secondWorld : firstWorld;
        }
    }

    private static void SetArmPose(
        LineRenderer arm,
        LineRenderer highlight,
        Transform shoulderMarker,
        Transform elbowMarker,
        Transform grabMarker,
        Vector3 shoulder,
        Vector3 elbow,
        Vector3 hand)
    {
        arm.SetPosition(0, shoulder);
        arm.SetPosition(1, elbow);
        arm.SetPosition(2, hand);
        highlight.SetPosition(0, shoulder);
        highlight.SetPosition(1, elbow);
        highlight.SetPosition(2, hand);

        if (shoulderMarker != null)
            shoulderMarker.position = shoulder;
        if (elbowMarker != null)
            elbowMarker.position = elbow;
        if (grabMarker != null)
            grabMarker.position = hand;
    }

    private static void ConfigureArm(LineRenderer arm, float width)
    {
        if (arm == null)
            return;

        arm.positionCount = 3;
        arm.useWorldSpace = true;
        arm.widthMultiplier = width;
        arm.numCapVertices = 0;
        arm.numCornerVertices = 0;
        arm.enabled = true;
    }
}
