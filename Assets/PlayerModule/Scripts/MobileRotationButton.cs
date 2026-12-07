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

        activePointerId = int.MinValue;
        if (controls != null)
            controls.SetRotationHeld(clockwise, false);
    }

    private void OnDisable()
    {
        activePointerId = int.MinValue;
        if (controls != null)
            controls.SetRotationHeld(clockwise, false);
    }
}
