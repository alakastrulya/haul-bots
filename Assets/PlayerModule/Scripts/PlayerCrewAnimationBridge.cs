using UnityEngine;
using HaulBots;

[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerController), typeof(PlayerGrab))]
public sealed class PlayerCrewAnimationBridge : MonoBehaviour
{
    private const float TransitionDuration = 3f / 7f;

    [SerializeField] private CrewSpriteAnimator crewAnimator;
    [SerializeField] private SpriteRenderer characterRenderer;
    [SerializeField, Range(0, 3)] private int crewSlot;
    [SerializeField, Min(0f)] private float movementDeadZone = 0.0001f;

    private PlayerGrab playerGrab;
    private Vector3 previousPosition;
    private GrabbableItem previousHeldItem;
    private float transitionTimeRemaining;
    private bool transitionInProgress;

    private void Awake()
    {
        playerGrab = GetComponent<PlayerGrab>();

        if (crewAnimator == null)
            crewAnimator = GetComponentInChildren<CrewSpriteAnimator>(true);

        if (characterRenderer == null && crewAnimator != null)
            characterRenderer = crewAnimator.GetComponent<SpriteRenderer>();

        if (crewAnimator == null || characterRenderer == null)
        {
            Debug.LogError("Assign a CrewSpriteAnimator and its SpriteRenderer.", this);
            enabled = false;
            return;
        }

        crewAnimator.SetSlot(crewSlot);
        crewAnimator.Play(CrewSpriteAnimator.Action.Idle);
        previousHeldItem = playerGrab.HeldItem;
        previousPosition = transform.position;
    }

    private void Update()
    {
        Vector3 position = transform.position;
        Vector2 displacement = position - previousPosition;
        previousPosition = position;

        bool isMoving = displacement.sqrMagnitude > movementDeadZone * movementDeadZone;
        UpdateFacing(displacement);

        GrabbableItem heldItem = playerGrab.HeldItem;
        if (heldItem != previousHeldItem)
        {
            previousHeldItem = heldItem;
            transitionInProgress = true;
            transitionTimeRemaining = TransitionDuration;
            crewAnimator.Play(heldItem != null
                ? CrewSpriteAnimator.Action.PickUp
                : CrewSpriteAnimator.Action.PutDown);
            return;
        }

        if (transitionInProgress)
        {
            transitionTimeRemaining -= Time.deltaTime;
            if (transitionTimeRemaining <= 0f)
            {
                transitionInProgress = false;
                crewAnimator.Play(GetSteadyState(heldItem, isMoving));
            }

            return;
        }

        crewAnimator.Play(GetSteadyState(heldItem, isMoving));
    }

    private void UpdateFacing(Vector2 displacement)
    {
        float facingX = displacement.x;
        if (Mathf.Abs(facingX) <= movementDeadZone && playerGrab.HeldItem != null)
            facingX = playerGrab.HeldItem.transform.position.x - transform.position.x;

        if (Mathf.Abs(facingX) > movementDeadZone)
            characterRenderer.flipX = facingX < 0f;
    }

    private static CrewSpriteAnimator.Action GetSteadyState(GrabbableItem heldItem, bool isMoving)
    {
        if (heldItem != null)
            return isMoving ? CrewSpriteAnimator.Action.Carry : CrewSpriteAnimator.Action.Hold;

        return isMoving ? CrewSpriteAnimator.Action.Walk : CrewSpriteAnimator.Action.Idle;
    }
}
