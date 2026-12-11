using UnityEngine;
using UnityEngine.EventSystems;

public sealed class MobileRotationButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    [SerializeField] private MobileControls controls;
    [SerializeField] private bool clockwise;
    private int activePointerId = int.MinValue;

    public void OnPointerDown(PointerEventData eventData)
    {
        if (activePointerId != int.MinValue)
            return;

        activePointerId = eventData.pointerId;
        if (controls != null)
            controls.SetRotationHeld(clockwise, true);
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
        if (controls != null)
            controls.SetRotationHeld(clockwise, false);
    }
}
