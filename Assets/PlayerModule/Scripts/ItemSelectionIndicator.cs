using UnityEngine;

[RequireComponent(typeof(GrabbableItem))]
public sealed class ItemSelectionIndicator : MonoBehaviour
{
    private const int ShadowTextureSize = 32;

    [SerializeField] private Sprite cornerSprite;
    [SerializeField, Min(0f)] private float padding = 0.12f;
    [SerializeField] private Color highlightColor = new Color(1f, 0.81f, 0.29f, 1f);

    private static Sprite shadowSprite;
    private GrabbableItem item;
    private SpriteRenderer visibleItemRenderer;
    private SpriteRenderer shadowRenderer;
    private SpriteRenderer[] corners;

    private void Awake()
    {
        item = GetComponent<GrabbableItem>();
        visibleItemRenderer = FindVisibleItemRenderer();
        CreateShadow();
        CreateCorners();
        UpdateVisibility();
        UpdateShadow();
    }

    private void LateUpdate()
    {
        UpdateVisibility();
        UpdateShadow();
    }

    private SpriteRenderer FindVisibleItemRenderer()
    {
        foreach (SpriteRenderer renderer in GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (renderer.enabled && renderer.sprite != null)
                return renderer;
        }

        Debug.LogError("ItemSelectionIndicator requires a visible item SpriteRenderer.", this);
        return null;
    }

    private void CreateShadow()
    {
        if (visibleItemRenderer == null)
            return;

        GameObject shadow = new GameObject("Held Item Shadow");
        shadow.transform.SetParent(transform, false);
        shadowRenderer = shadow.AddComponent<SpriteRenderer>();
        shadowRenderer.sprite = GetShadowSprite();
        shadowRenderer.color = new Color(0f, 0f, 0f, 0.95f);
        shadowRenderer.sortingLayerID = visibleItemRenderer.sortingLayerID;
        shadowRenderer.sortingOrder = visibleItemRenderer.sortingOrder - 1;
        shadowRenderer.enabled = false;
    }

    private void UpdateShadow()
    {
        if (shadowRenderer == null)
            return;

        bool visible = item != null && item.IsHeld && visibleItemRenderer != null;
        shadowRenderer.enabled = visible;
        if (!visible)
            return;

        Bounds itemBounds = visibleItemRenderer.bounds;
        float shadowWidth = itemBounds.size.x * 0.90f;
        float shadowHeight = itemBounds.size.y * 0.30f;
        Vector3 parentScale = transform.lossyScale;
        Transform shadowTransform = shadowRenderer.transform;

        shadowTransform.rotation = Quaternion.identity;
        shadowTransform.localScale = new Vector3(
            shadowWidth / Mathf.Max(Mathf.Abs(parentScale.x), 0.0001f),
            shadowHeight / Mathf.Max(Mathf.Abs(parentScale.y), 0.0001f),
            1f);
        shadowTransform.position = new Vector3(
            itemBounds.center.x,
            itemBounds.min.y - shadowHeight * 0.65f,
            transform.position.z);
    }

    private static Sprite GetShadowSprite()
    {
        if (shadowSprite != null)
            return shadowSprite;

        Texture2D texture = new Texture2D(
            ShadowTextureSize,
            ShadowTextureSize,
            TextureFormat.RGBA32,
            false)
        {
            name = "Held Item Shadow Texture",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };

        Color32[] pixels = new Color32[ShadowTextureSize * ShadowTextureSize];
        for (int y = 0; y < ShadowTextureSize; y++)
        {
            for (int x = 0; x < ShadowTextureSize; x++)
            {
                float horizontal = ((x + 0.5f) / ShadowTextureSize) * 2f - 1f;
                float vertical = ((y + 0.5f) / ShadowTextureSize) * 2f - 1f;
                float distance = Mathf.Sqrt(horizontal * horizontal + vertical * vertical);
                byte alpha = (byte)Mathf.RoundToInt(
                    (1f - Mathf.SmoothStep(0.70f, 1f, distance)) * 255f);
                pixels[y * ShadowTextureSize + x] = new Color32(255, 255, 255, alpha);
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        shadowSprite = Sprite.Create(
            texture,
            new Rect(0f, 0f, ShadowTextureSize, ShadowTextureSize),
            new Vector2(0.5f, 0.5f),
            ShadowTextureSize);
        shadowSprite.name = "Held Item Shadow";
        shadowSprite.hideFlags = HideFlags.HideAndDontSave;
        return shadowSprite;
    }

    private void CreateCorners()
    {
        BoxCollider2D box = GetComponent<BoxCollider2D>();
        if (cornerSprite == null || box == null)
            return;

        Vector2 halfSize = box.size * 0.5f + Vector2.one * padding;
        corners = new SpriteRenderer[4];
        for (int i = 0; i < corners.Length; i++)
        {
            GameObject marker = new GameObject("Held Item Corner " + (i + 1));
            marker.transform.SetParent(transform, false);
            marker.transform.localPosition = Vector3.zero;

            SpriteRenderer renderer = marker.AddComponent<SpriteRenderer>();
            renderer.sprite = cornerSprite;
            renderer.color = highlightColor;
            renderer.sortingLayerID = visibleItemRenderer != null ? visibleItemRenderer.sortingLayerID : 0;
            renderer.sortingOrder = visibleItemRenderer != null ? visibleItemRenderer.sortingOrder + 5 : 10;
            renderer.flipX = i == 1 || i == 3;
            renderer.flipY = i == 2 || i == 3;
            corners[i] = renderer;
        }

        corners[0].transform.localPosition = new Vector3(-halfSize.x, halfSize.y, -0.01f);
        corners[1].transform.localPosition = new Vector3(halfSize.x, halfSize.y, -0.01f);
        corners[2].transform.localPosition = new Vector3(-halfSize.x, -halfSize.y, -0.01f);
        corners[3].transform.localPosition = new Vector3(halfSize.x, -halfSize.y, -0.01f);
    }

    private void UpdateVisibility()
    {
        if (corners == null)
            return;

        bool visible = item != null && item.IsHeld;
        foreach (SpriteRenderer corner in corners)
        {
            if (corner != null)
                corner.enabled = visible;
        }
    }
}
