using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public sealed class PlayerSpriteAnimator : MonoBehaviour
{
    [SerializeField] private PlayerController playerController;
    [SerializeField] private PlayerGrab playerGrab;
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField, Min(1f)] private float walkFramesPerSecond = 7f;
    [SerializeField, Min(0f)] private float movementDeadZone = 0.08f;
    [SerializeField] private Sprite frontIdle;
    [SerializeField] private Sprite frontWalk;
    [SerializeField] private Sprite backIdle;
    [SerializeField] private Sprite backWalk;
    [SerializeField] private Sprite leftIdle;
    [SerializeField] private Sprite leftWalk;
    [SerializeField] private Sprite rightIdle;
    [SerializeField] private Sprite rightWalk;

    private Facing facing = Facing.Front;
    private float walkTimer;
    private bool walkFrame;

    private enum Facing
    {
        Front,
        Back,
        Left,
        Right
    }

    private void Awake()
    {
        if (spriteRenderer == null)
            spriteRenderer = GetComponent<SpriteRenderer>();

        if (playerController == null)
            playerController = GetComponentInParent<PlayerController>();
        if (playerGrab == null)
            playerGrab = GetComponentInParent<PlayerGrab>();
    }

    private void Update()
    {
        if (playerController == null || spriteRenderer == null)
            return;

        Vector2 direction = playerController.ActualMovementDirection;
        bool moving = direction.sqrMagnitude > movementDeadZone * movementDeadZone;
        Vector2 facingDirection = playerController.MovementDirection;
        if (playerGrab != null && playerGrab.HeldItem != null)
            facingDirection = playerGrab.HeldItem.transform.position - transform.position;

        if (facingDirection.sqrMagnitude > 0.001f)
        {
            if (Mathf.Abs(facingDirection.x) > Mathf.Abs(facingDirection.y))
                facing = facingDirection.x < 0f ? Facing.Left : Facing.Right;
            else
                facing = facingDirection.y < 0f ? Facing.Front : Facing.Back;

        }

        if (moving)
        {
            walkTimer += Time.deltaTime;
            if (walkTimer >= 1f / walkFramesPerSecond)
            {
                walkTimer = 0f;
                walkFrame = !walkFrame;
            }
        }
        else
        {
            walkTimer = 0f;
            walkFrame = false;
        }

        spriteRenderer.sprite = GetSprite(facing, moving && walkFrame);
    }

    private Sprite GetSprite(Facing direction, bool walking)
    {
        switch (direction)
        {
            case Facing.Back:
                return walking && backWalk != null ? backWalk : backIdle;
            case Facing.Left:
                return walking && leftWalk != null ? leftWalk : leftIdle;
            case Facing.Right:
                return walking && rightWalk != null ? rightWalk : rightIdle;
            default:
                return walking && frontWalk != null ? frontWalk : frontIdle;
        }
    }
}
