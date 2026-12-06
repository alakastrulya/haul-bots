using UnityEngine;

[RequireComponent(typeof(GrabbableItem))]
public sealed class ItemSelectionIndicator : MonoBehaviour
{
    [SerializeField] private Sprite cornerSprite;
    [SerializeField, Min(0f)] private float padding = 0.12f;
    [SerializeField] private Color highlightColor = new Color(1f, 0.81f, 0.29f, 1f);

    private GrabbableItem item;
    private SpriteRenderer[] corners;

    private void Awake()
    {
        item = GetComponent<GrabbableItem>();
        CreateCorners();
        UpdateVisibility();
    }

    private void LateUpdate()
    {
        UpdateVisibility();
    }

    private void CreateCorners()
    {
        BoxCollider2D box = GetComponent<BoxCollider2D>();
        SpriteRenderer itemRenderer = GetComponent<SpriteRenderer>();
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
            renderer.sortingOrder = itemRenderer != null ? itemRenderer.sortingOrder + 5 : 10;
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
