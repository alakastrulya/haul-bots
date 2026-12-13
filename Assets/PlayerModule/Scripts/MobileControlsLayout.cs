using System.Collections.Generic;
using HaulBots.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

// Places the touch controls inside the safe area. The facility room is drawn as a square in the
// middle of the HUD view, so on wide screens there is free space left and right of it: the joystick
// goes into the left space and grab/drop (plus Fire, and the rotate buttons if enabled) into the right one.
// The controls never get smaller than a physical size that is comfortable for a thumb, and they
// stay below the HUD cards: if there is not enough room under a card the buttons form one row.
[RequireComponent(typeof(RectTransform))]
public sealed class MobileControlsLayout : MonoBehaviour
{
    [SerializeField] private RectTransform joystick;
    [SerializeField] private RectTransform grabButton;
    [SerializeField] private RectTransform rotateLeftButton;
    [SerializeField] private RectTransform rotateRightButton;
    [Tooltip("The game does not need item rotation on phones, so the two rotate buttons are hidden by default.")]
    [SerializeField] private bool showRotateButtons;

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
    [Tooltip("Root canvas whose visible panels (the HUD cards) the controls must stay below.")]
    [SerializeField] private string hudCanvasName = "Facility HUD Canvas";
    [Tooltip("HUD button that is moved next to grab/drop on touch screens, so the right thumb can fire.")]
    [SerializeField] private string fireButtonName = "Blaster fire";

    private RectTransform area;
    private Canvas canvas;
    private Vector2Int lastScreen;
    private Rect lastSafeArea;
    private float lastScaleFactor;
    private Vector2 lastAreaSize;
    private Canvas hudCanvas;
    private float nextHudSearch;
    private readonly List<Rect> hudPanels = new List<Rect>();
    private readonly List<Rect> lastHudPanels = new List<Rect>();
    private readonly Vector3[] corners = new Vector3[4];
    private RectTransform fireButton;
    private float joystickCenterY;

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
        CollectHudPanels();
        if (screen == lastScreen && Screen.safeArea == lastSafeArea && areaSize == lastAreaSize
            && Mathf.Approximately(scaleFactor, lastScaleFactor) && SameHudPanels())
            return;

        lastHudPanels.Clear();
        lastHudPanels.AddRange(hudPanels);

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

        rotateLeftButton.gameObject.SetActive(showRotateButtons);
        rotateRightButton.gameObject.SetActive(showRotateButtons);
        float areaWidth = area.rect.width;
        float sideWidth = areaWidth / 3f * scaleFactor;
        float leftHeight = FreeHeight(safe.xMin, safe.xMin + sideWidth, safe, scaleFactor);
        float rightHeight = FreeHeight(safe.xMax - sideWidth, safe.xMax, safe, scaleFactor);
        float smallestButton = Mathf.Min(rotateLeftButton.rect.width, rotateLeftButton.rect.height);
        float physicalScale = Screen.dpi > 0f && smallestButton > 0f
            ? minimumButtonMillimeters / 25.4f * Screen.dpi / scaleFactor / smallestButton
            : 0f;
        float clusterWidth = showRotateButtons
            ? Mathf.Max(2f * rotateLeftButton.rect.width + buttonGap, grabButton.rect.width)
            : grabButton.rect.width;
        float heightScale = minimumHeightShare * area.rect.height / Mathf.Max(1f, clusterWidth);
        physicalScale = Mathf.Max(physicalScale, heightScale);
        PlaceJoystick(leftColumn, areaWidth, physicalScale, leftHeight);
        PlaceButtons(rightColumn, areaWidth, physicalScale, rightHeight);
    }

    private void PlaceJoystick(float column, float areaWidth, float physicalScale, float freeHeight)
    {
        float size = Mathf.Max(joystick.rect.width, joystick.rect.height);
        float scale = Limit(Mathf.Max(FitScale(size, column, areaWidth), physicalScale) * joystickSizeMultiplier,
            size, areaWidth);
        scale = FitHeight(scale, size, freeHeight);
        float half = size * scale * 0.5f;
        float x = edgePadding + half;
        joystick.localScale = Vector3.one * scale;
        joystickCenterY = edgePadding + half;
        Place(joystick, 0f, x, joystickCenterY);
    }

    private void PlaceButtons(float column, float areaWidth, float physicalScale, float freeHeight)
    {
        Vector2 rotate = rotateLeftButton.rect.size;
        Vector2 grab = grabButton.rect.size;
        float clusterWidth = showRotateButtons ? Mathf.Max(2f * rotate.x + buttonGap, grab.x) : grab.x;
        float scale = Limit(Mathf.Max(FitScale(clusterWidth, column, areaWidth), physicalScale), clusterWidth, areaWidth);

        float rotateRow = showRotateButtons ? rotate.y + buttonGap : 0f;
        float fireHeight = fireButton != null ? grab.y + buttonGap : 0f;
        if ((rotateRow + grab.y + fireHeight) * scale > freeHeight)
        {
            PlaceButtonRow(column, areaWidth, physicalScale, freeHeight, rotate, grab);
            return;
        }

        // The group sits in the middle of the strip beside the room, not pressed against the screen edge,
        // and grab/drop is level with the joystick when there is room for that under the HUD card.
        float halfWidth = clusterWidth * scale * 0.5f;
        float center = Mathf.Max(edgePadding + halfWidth, column * 0.5f);
        float needed = (rotateRow + grab.y + fireHeight) * scale;
        float bottom = edgePadding;
        if (!showRotateButtons)
            bottom = Mathf.Clamp(joystickCenterY - grab.y * scale * 0.5f, edgePadding, edgePadding + freeHeight - needed);

        // Rotate left and right sit side by side at the bottom, grab/drop is centred above them.
        float sideOffset = (rotate.x + buttonGap) * 0.5f * scale;
        float rotateY = bottom + rotate.y * 0.5f * scale;
        float grabY = bottom + (rotateRow + grab.y * 0.5f) * scale;

        foreach (RectTransform button in new[] { rotateLeftButton, rotateRightButton, grabButton })
            button.localScale = Vector3.one * scale;
        Place(rotateLeftButton, 1f, -(center + sideOffset), rotateY);
        Place(rotateRightButton, 1f, -(center - sideOffset), rotateY);
        Place(grabButton, 1f, -center, grabY);
        // Fire sits above grab/drop, as tall as it.
        PlaceFire(scale, grab.y, -center, grabY + (grab.y + buttonGap) * scale);
    }

    private float FireWidth(float height) =>
        fireButton == null ? 0f : fireButton.rect.width * height / Mathf.Max(1f, fireButton.rect.height);

    private void PlaceFire(float scale, float height, float x, float y)
    {
        if (fireButton == null)
            return;
        fireButton.localScale = Vector3.one * (scale * height / Mathf.Max(1f, fireButton.rect.height));
        Place(fireButton, 1f, x, y);
    }

    // Not enough height under the HUD card: grab/drop in the corner, the rotate buttons to its left.
    private void PlaceButtonRow(float column, float areaWidth, float physicalScale, float freeHeight,
        Vector2 rotate, Vector2 grab)
    {
        float rowHeight = showRotateButtons ? Mathf.Max(rotate.y, grab.y) : grab.y;
        float rotateWidth = showRotateButtons ? 2f * rotate.x + 2f * buttonGap : 0f;
        float fireWidth = fireButton != null ? FireWidth(rowHeight) + buttonGap : 0f;
        float rowWidth = grab.x + rotateWidth + fireWidth;
        float scale = Limit(Mathf.Max(FitScale(rowWidth, column, areaWidth), physicalScale), rowWidth, areaWidth);
        scale = FitHeight(scale, rowHeight, freeHeight);
        float y = edgePadding + rowHeight * 0.5f * scale;

        foreach (RectTransform button in new[] { rotateLeftButton, rotateRightButton, grabButton })
            button.localScale = Vector3.one * scale;
        Place(grabButton, 1f, -(edgePadding + grab.x * 0.5f * scale), y);
        Place(rotateRightButton, 1f, -(edgePadding + (grab.x + buttonGap + rotate.x * 0.5f) * scale), y);
        Place(rotateLeftButton, 1f, -(edgePadding + (grab.x + 2f * buttonGap + rotate.x * 1.5f) * scale), y);
        PlaceFire(scale, rowHeight, -(edgePadding + (grab.x + rotateWidth + buttonGap +
            FireWidth(rowHeight) * 0.5f) * scale), y);
    }

    private float FitHeight(float scale, float height, float freeHeight) =>
        Mathf.Min(scale, Mathf.Max(minimumScale, freeHeight / Mathf.Max(1f, height)));

    // Height in canvas units between the bottom padding and the lowest HUD card above this strip.
    private float FreeHeight(float xMin, float xMax, Rect safe, float scaleFactor)
    {
        float ceiling = safe.yMax;
        foreach (Rect panel in hudPanels)
            if (panel.xMax > xMin && panel.xMin < xMax && panel.yMin > safe.yMin)
                ceiling = Mathf.Min(ceiling, panel.yMin);
        return (ceiling - safe.yMin) / scaleFactor - edgePadding - columnPadding;
    }

    private void CollectHudPanels()
    {
        hudPanels.Clear();
        if (hudCanvas == null && !string.IsNullOrEmpty(hudCanvasName) && Time.unscaledTime >= nextHudSearch)
        {
            nextHudSearch = Time.unscaledTime + 0.5f;
            foreach (Canvas candidate in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (candidate.isRootCanvas && candidate.name == hudCanvasName)
                    hudCanvas = candidate;
        }
        if (hudCanvas == null)
            return;
        if (fireButton == null)
            AdoptFireButton();

        float screenArea = (float)Screen.width * Screen.height;
        foreach (Transform child in hudCanvas.transform)
        {
            if (!child.gameObject.activeInHierarchy || !(child is RectTransform panel))
                continue;
            // On a screen-space overlay canvas the world corners are screen pixels.
            panel.GetWorldCorners(corners);
            Rect rect = Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
            // Full-screen overlays (pause, results) are modal and hide the controls anyway.
            if (rect.width * rect.height < screenArea * 0.4f)
                hudPanels.Add(rect);
        }
    }

    // Touch screens only. The HUD still shows, hides and labels the button; it is only placed here.
    // Until the HUD gives the button this name, nothing is found and the button stays on its card.
    private void AdoptFireButton()
    {
        if (string.IsNullOrEmpty(fireButtonName) || (Touchscreen.current == null && !Application.isMobilePlatform))
            return;
        foreach (RectTransform child in hudCanvas.GetComponentsInChildren<RectTransform>(true))
        {
            if (child.name != fireButtonName)
                continue;
            fireButton = child;
            fireButton.SetParent(area, false);
            fireButton.pivot = new Vector2(0.5f, 0.5f);
            lastScaleFactor = 0f;   // lay out again with the new button
            return;
        }
    }

    private bool SameHudPanels()
    {
        if (hudPanels.Count != lastHudPanels.Count)
            return false;
        for (int i = 0; i < hudPanels.Count; i++)
            if (hudPanels[i] != lastHudPanels[i])
                return false;
        return true;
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
