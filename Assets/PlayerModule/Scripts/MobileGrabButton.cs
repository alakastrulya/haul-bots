using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public sealed class MobileGrabButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    [SerializeField] private MobileControls controls;
    [SerializeField] private Image buttonImage;
    [SerializeField] private Color idleColor = new Color(0.24f, 0.22f, 0.3f, 0.98f);
    [SerializeField] private Color activeColor = new Color(0.86f, 0.67f, 0.29f, 1f);

    private void Awake()
    {
        GetComponent<Button>().onClick.AddListener(HandleClick);
    }

    private void OnDestroy()
    {
        Button button = GetComponent<Button>();
        if (button != null)
            button.onClick.RemoveListener(HandleClick);
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        SetPressed(true);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        SetPressed(false);
    }

    private void OnDisable()
    {
        SetPressed(false);
    }

    private void HandleClick()
    {
        if (controls != null)
            controls.ToggleGrabDrop();
    }

    private void SetPressed(bool pressed)
    {
        if (buttonImage != null)
            buttonImage.color = pressed ? activeColor : idleColor;
    }
}
