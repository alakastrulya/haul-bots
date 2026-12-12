using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class MobileJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    [SerializeField] private MobileControls controls;
    [SerializeField] private RectTransform baseRect;
    [SerializeField] private RectTransform handle;
    [SerializeField] private Image baseImage;
    [SerializeField, Range(0f, 0.9f)] private float deadZone = 0.15f;
    [SerializeField, Min(0f)] private float smoothingTime = 0.06f;
    [Tooltip("Invisible extra touch area around the joystick circle, so a thumb that lands a little off still catches it.")]
    [SerializeField, Min(0f)] private float extraTouchRadius = 70f;

    private int activePointerId = int.MinValue;
    private Vector2 targetInput;
    private Vector2 currentInput;
    private Vector2 inputVelocity;

    private void Awake()
    {
        if (baseImage != null)
            baseImage.raycastPadding = -Vector4.one * extraTouchRadius;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (activePointerId != int.MinValue)
            return;

        activePointerId = eventData.pointerId;
        UpdatePointer(eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (eventData.pointerId == activePointerId)
            UpdatePointer(eventData);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.pointerId != activePointerId)
            return;

        ReleasePointer();
    }

    private void OnDisable()
    {
        ReleasePointer();
    }

    // A touch held while the app is paused or loses focus never gets its pointer-up event.
    private void OnApplicationPause(bool paused)
    {
        if (paused)
            ReleasePointer();
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus)
            ReleasePointer();
    }

    private void ReleasePointer()
    {
        activePointerId = int.MinValue;
        targetInput = Vector2.zero;
        currentInput = Vector2.zero;
        inputVelocity = Vector2.zero;

        if (handle != null)
            handle.anchoredPosition = Vector2.zero;
        if (controls != null)
            controls.SetJoystick(Vector2.zero, false);
    }

    private void LateUpdate()
    {
        currentInput = smoothingTime <= 0f
            ? targetInput
            : Vector2.SmoothDamp(currentInput, targetInput, ref inputVelocity, smoothingTime);

        if (controls != null && activePointerId != int.MinValue)
            controls.SetJoystick(currentInput, true);
    }

    private void UpdatePointer(PointerEventData eventData)
    {
        if (baseRect == null || handle == null)
            return;

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                baseRect, eventData.position, eventData.pressEventCamera, out Vector2 localPosition))
            return;

        float radius = Mathf.Min(baseRect.rect.width, baseRect.rect.height) * 0.5f;
        Vector2 clampedPosition = Vector2.ClampMagnitude(localPosition, radius);
        Vector2 rawInput = radius > 0f ? clampedPosition / radius : Vector2.zero;

        if (rawInput.magnitude < deadZone)
            targetInput = Vector2.zero;
        else
            targetInput = rawInput.normalized
                * Mathf.InverseLerp(deadZone, 1f, Mathf.Min(rawInput.magnitude, 1f));

        handle.anchoredPosition = clampedPosition;
        if (controls != null)
            controls.SetJoystick(targetInput, true);
    }
}
