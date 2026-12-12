using HaulBots.Gameplay;
using UnityEngine;

// Places the touch controls inside the safe area. The facility room is drawn as a square in the
// middle of the HUD view, so on wide screens there is free space left and right of it: the joystick
// goes into the left space and the grab and rotate buttons are stacked into the right one.
// The controls never get smaller than a physical size that is comfortable for a thumb.
[RequireComponent(typeof(RectTransform))]
public sealed class MobileControlsLayout : MonoBehaviour
{
    [SerializeField] private RectTransform joystick;
    [SerializeField] private RectTransform grabButton;
    [SerializeField] private RectTransform rotateLeftButton;
    [SerializeField] private RectTransform rotateRightButton;

    [Tooltip("Keep the controls beside the square room that the facility HUD shows in its view area.")]
    [SerializeField] private bool avoidFacilityHudView = true;
    [Tooltip("Distance from the safe area edges, in canvas units.")]
    [SerializeField, Min(0f)] private float edgePadding = 28f;
    [Tooltip("Space kept between the controls and the room, in canvas units.")]
    [SerializeField, Min(0f)] private float columnPadding = 12f;
    [Tooltip("Gap between the stacked buttons, in canvas units.")]
    [SerializeField, Min(0f)] private float buttonGap = 16f;
    [Tooltip("Smallest scale for the controls when a HUD column is narrow; keeps them easy to tap.")]
    [SerializeField, Range(0.4f, 1f)] private float minimumScale = 0.6f;
    [SerializeField, Range(0.5f, 2f)] private float maximumScale = 1.4f;
    [Tooltip("Smallest on-screen size of a button on a real device, in millimetres (uses Screen.dpi).")]
    [SerializeField, Min(0f)] private float minimumButtonMillimeters = 11f;
    [Tooltip("The button group is at least this share of the safe area height wide. On 4:3 tablets the room "
        + "leaves only thin strips at the sides, so the controls may then overlap the room's outer wall.")]
    [SerializeField, Range(0f, 0.4f)] private float minimumHeightShare = 0.22f;
    [Tooltip("How much bigger the joystick is than the buttons' scale; a thumb needs more room to steer.")]
    [SerializeField, Range(1f, 2f)] private float joystickSizeMultiplier = 1.35f;

    private RectTransform area;
    private Canvas canvas;
    private Vector2Int lastScreen;
    private Rect lastSafeArea;
    private float lastScaleFactor;
    private Vector2 lastAreaSize;

    private void Awake()
    {
        area = (RectTransform)transform;
        canvas = GetComponentInParent<Canvas>();
    }

    private void OnEnable()
    {
        lastScaleFactor = 0f;
    }

    private void LateUpdate()
    {
        float scaleFactor = canvas != null ? canvas.rootCanvas.scaleFactor : 1f;
        var screen = new Vector2Int(Screen.width, Screen.height);
        Vector2 areaSize = area.rect.size;
        if (screen == lastScreen && Screen.safeArea == lastSafeArea && areaSize == lastAreaSize
            && Mathf.Approximately(scaleFactor, lastScaleFactor))
            return;

        lastScreen = screen;
        lastSafeArea = Screen.safeArea;
        lastScaleFactor = scaleFactor;
        lastAreaSize = areaSize;
        ApplyLayout(Mathf.Max(0.01f, scaleFactor));
    }

    private void ApplyLayout(float scaleFactor)
    {
        if (joystick == null || grabButton == null || rotateLeftButton == null || rotateRightButton == null)
            return;

        Rect safe = Screen.safeArea;
        float leftColumn = 0f;
        float rightColumn = 0f;
        if (avoidFacilityHudView)
        {
            // The room is square and fitted into the view, so it is as wide as the view is tall.
            Rect view = FacilityHud.ViewArea();
            float roomHalf = Mathf.Min(view.width * Screen.width, view.height * Screen.height) * 0.5f;
            float roomCenter = view.center.x * Screen.width;
            leftColumn = Mathf.Max(0f, roomCenter - roomHalf - safe.xMin) / scaleFactor;
            rightColumn = Mathf.Max(0f, safe.xMax - roomCenter - roomHalf) / scaleFactor;
        }

        float areaWidth = area.rect.width;
        float smallestButton = Mathf.Min(rotateLeftButton.rect.width, rotateLeftButton.rect.height);
        float physicalScale = Screen.dpi > 0f && smallestButton > 0f
            ? minimumButtonMillimeters / 25.4f * Screen.dpi / scaleFactor / smallestButton
            : 0f;
        float clusterWidth = Mathf.Max(2f * rotateLeftButton.rect.width + buttonGap, grabButton.rect.width);
        float heightScale = minimumHeightShare * area.rect.height / Mathf.Max(1f, clusterWidth);
        physicalScale = Mathf.Max(physicalScale, heightScale);
        PlaceJoystick(leftColumn, areaWidth, physicalScale);
        PlaceButtons(rightColumn, areaWidth, physicalScale);
    }

    private void PlaceJoystick(float column, float areaWidth, float physicalScale)
    {
        float size = Mathf.Max(joystick.rect.width, joystick.rect.height);
        float scale = Limit(Mathf.Max(FitScale(size, column, areaWidth), physicalScale) * joystickSizeMultiplier,
            size, areaWidth);
        float half = size * scale * 0.5f;
        float x = edgePadding + half;
        joystick.localScale = Vector3.one * scale;
        Place(joystick, 0f, x, edgePadding + half);
    }

    private void PlaceButtons(float column, float areaWidth, float physicalScale)
    {
        Vector2 rotate = rotateLeftButton.rect.size;
        Vector2 grab = grabButton.rect.size;
        float clusterWidth = Mathf.Max(2f * rotate.x + buttonGap, grab.x);
        float scale = Limit(Mathf.Max(FitScale(clusterWidth, column, areaWidth), physicalScale), clusterWidth, areaWidth);

        // Rotate left and right sit side by side at the bottom, grab/drop is centred above them.
        float center = edgePadding + clusterWidth * scale * 0.5f;
        float sideOffset = (rotate.x + buttonGap) * 0.5f * scale;
        float rotateY = edgePadding + rotate.y * 0.5f * scale;
        float grabY = edgePadding + (rotate.y + buttonGap + grab.y * 0.5f) * scale;

        foreach (RectTransform button in new[] { rotateLeftButton, rotateRightButton, grabButton })
            button.localScale = Vector3.one * scale;
        Place(rotateLeftButton, 1f, -(center + sideOffset), rotateY);
        Place(rotateRightButton, 1f, -(center - sideOffset), rotateY);
        Place(grabButton, 1f, -center, grabY);
    }

    private bool HasColumn(float width, float column) =>
        column >= width * minimumScale + edgePadding + columnPadding;

    private float FitScale(float width, float column, float areaWidth)
    {
        float available = HasColumn(width, column) ? column - edgePadding - columnPadding : areaWidth / 3f - edgePadding;
        return Mathf.Clamp(available / Mathf.Max(1f, width), minimumScale, maximumScale);
    }

    // Even at the physical minimum a group never takes more than a third of the safe area.
    private float Limit(float scale, float width, float areaWidth) =>
        Mathf.Min(scale, Mathf.Max(minimumScale, (areaWidth / 3f - edgePadding) / Mathf.Max(1f, width)));

    private static void Place(RectTransform element, float anchorX, float x, float y)
    {
        element.anchorMin = element.anchorMax = new Vector2(anchorX, 0f);
        element.pivot = new Vector2(0.5f, 0.5f);
        element.anchoredPosition = new Vector2(x, y);
    }
}
