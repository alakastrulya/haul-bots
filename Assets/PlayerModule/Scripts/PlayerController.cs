using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
public sealed class PlayerController : MonoBehaviour
{
    [SerializeField] private InputActionAsset inputActions;
    [SerializeField] private float moveSpeed = 4f;
    [SerializeField] private bool useLocalKeyboardControls;
    [SerializeField] private Key upKey = Key.W;
    [SerializeField] private Key downKey = Key.S;
    [SerializeField] private Key leftKey = Key.A;
    [SerializeField] private Key rightKey = Key.D;

    private Rigidbody2D body;
    private InputAction moveAction;
    private PlayerGrab playerGrab;
    private Vector2 mobileMovement;
    private Vector2 previousBodyPosition;
    private bool mobileMovementActive;

    public Vector2 MovementDirection { get; private set; }
    public Vector2 ActualMovementDirection { get; private set; }

    /// <summary>
    /// Online shift: a teammate's stand-in on the captain's phone has this controller turned off and is moved
    /// by the network, so the network sets the direction it is walking (enemies listen for footsteps by it).
    /// </summary>
    public void SetNetworkMovement(Vector2 direction) => ActualMovementDirection = direction;
    public float MotorMultiplier { get; set; } = 1f;
    private float speedBoostUntil;
    public float SpeedBoostRemaining => Mathf.Max(0f, speedBoostUntil - Time.time);

    public void ActivateSpeedBoost() => speedBoostUntil = Time.time + 10f;

    public void ClearSpeedBoost() => speedBoostUntil = 0f;

    public void ConfigureLocalKeyboard(Key up, Key down, Key left, Key right)
    {
        useLocalKeyboardControls = true;
        upKey = up;
        downKey = down;
        leftKey = left;
        rightKey = right;
    }

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        playerGrab = GetComponent<PlayerGrab>();
        previousBodyPosition = body.position;

        if (useLocalKeyboardControls)
            return;

        if (inputActions == null)
        {
            Debug.LogError("Assign the Input System action asset to PlayerController.", this);
            enabled = false;
            return;
        }

        moveAction = inputActions.FindAction("Player/Move");
        if (moveAction == null)
        {
            Debug.LogError("The input action asset does not contain Player/Move.", this);
            enabled = false;
        }
    }

    private void OnEnable()
    {
        moveAction?.Enable();
    }

    private void OnDisable()
    {
        moveAction?.Disable();
    }

    private void FixedUpdate()
    {
        if (!useLocalKeyboardControls && moveAction == null)
            return;

        Vector2 displacement = body.position - previousBodyPosition;
        ActualMovementDirection = displacement.sqrMagnitude > 0.0001f
            ? displacement.normalized
            : Vector2.zero;
        previousBodyPosition = body.position;

        Vector2 direction;
        if (mobileMovementActive)
            direction = mobileMovement;
        else if (useLocalKeyboardControls)
            direction = ReadLocalKeyboardDirection();
        else
            direction = Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f);

        MovementDirection = direction;
        float carryMultiplier = playerGrab != null ? playerGrab.CarriedMovementSpeedMultiplier : 1f;
        if (direction.sqrMagnitude < 0.0001f)
        {
            body.linearVelocity = Vector2.zero;
            return;
        }

        float boostMultiplier = SpeedBoostRemaining > 0f ? 1.35f : 1f;
        body.MovePosition(body.position + direction * moveSpeed * MotorMultiplier * boostMultiplier *
            carryMultiplier * Time.fixedDeltaTime);
    }

    public void SetMobileMovement(Vector2 direction, bool isActive)
    {
        mobileMovement = Vector2.ClampMagnitude(direction, 1f);
        mobileMovementActive = isActive;
    }

    private Vector2 ReadLocalKeyboardDirection()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return Vector2.zero;

        Vector2 direction = Vector2.zero;
        if (IsPressed(keyboard, upKey))
            direction.y += 1f;
        if (IsPressed(keyboard, downKey))
            direction.y -= 1f;
        if (IsPressed(keyboard, leftKey))
            direction.x -= 1f;
        if (IsPressed(keyboard, rightKey))
            direction.x += 1f;

        return Vector2.ClampMagnitude(direction, 1f);
    }

    // Key.None is not a real key: indexing the keyboard with it throws.
    private static bool IsPressed(Keyboard keyboard, Key key)
    {
        return key != Key.None && keyboard[key].isPressed;
    }
}
