using UnityEngine;

// Visual-only roots, clipped to the frozen warning rectangle.
public sealed class ShinmokRootBurst : MonoBehaviour
{
    public const float RiseTime = 0.1f;
    private const float RetractTime = 0.25f;
    private const int SortingOrder = 60;
    private Transform[] roots;
    private Vector3[] raisedPositions;
    private SpriteRenderer[] renderers;
    private float height;
    private float holdTime;
    private float committedAt;
    private bool committed;

    public static ShinmokRootBurst Create(Sprite sprite, Vector2 center, Vector2 size)
    {
        var obj = new GameObject("Shinmok Root Burst");
        obj.transform.position = center;
        var effect = obj.AddComponent<ShinmokRootBurst>();
        effect.height = size.y;

        var maskObject = new GameObject("Ground Clip");
        maskObject.transform.SetParent(obj.transform, false);
        maskObject.transform.localScale = new Vector3(size.x, size.y, 1f);
        var mask = maskObject.AddComponent<SpriteMask>();
        mask.sprite = GolemBossVisual.Square;
        mask.isCustomRangeActive = true;
        int layer = SortingLayer.NameToID("Ground");
        mask.backSortingLayerID = mask.frontSortingLayerID = layer;
        mask.backSortingOrder = SortingOrder - 1;
        mask.frontSortingOrder = SortingOrder + 1;

        Bounds bounds = sprite.bounds;
        float naturalWidth = size.y * bounds.size.x / Mathf.Max(0.001f, bounds.size.y);
        int count = Mathf.Clamp(Mathf.CeilToInt(size.x / Mathf.Max(0.1f, naturalWidth)), 1, 24);
        float cellWidth = size.x / count;
        float scale = Mathf.Min(cellWidth / Mathf.Max(0.001f, bounds.size.x),
            size.y / Mathf.Max(0.001f, bounds.size.y));
        effect.roots = new Transform[count];
        effect.renderers = new SpriteRenderer[count];
        effect.raisedPositions = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            var root = new GameObject("Root");
            root.transform.SetParent(obj.transform, false);
            root.transform.localScale = Vector3.one * scale;
            var renderer = root.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingLayerID = layer;
            renderer.sortingOrder = SortingOrder;
            renderer.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            effect.renderers[i] = renderer;
            float x = -size.x * 0.5f + cellWidth * (i + 0.5f);
            effect.roots[i] = root.transform;
            effect.raisedPositions[i] = new Vector3(x - bounds.center.x * scale,
                -size.y * 0.5f - bounds.min.y * scale, 0f);
            root.transform.localPosition = effect.raisedPositions[i] - Vector3.up * size.y;
        }
        return effect;
    }

    public void SetRiseProgress(float progress)
    {
        float visible = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress));
        for (int i = 0; i < roots.Length; i++)
            roots[i].localPosition = raisedPositions[i] - Vector3.up * (height * (1f - visible));
    }

    public void Commit(float activeTime)
    {
        holdTime = activeTime;
        committedAt = Time.time;
        committed = true;
        SetRiseProgress(1f);
    }

    private void Update()
    {
        if (!committed) return;
        float retract = Mathf.Clamp01((Time.time - committedAt - holdTime) / RetractTime);
        SetRiseProgress(1f - retract);
        foreach (SpriteRenderer renderer in renderers)
            renderer.color = new Color(1f, 1f, 1f, 1f - retract);
        if (retract >= 1f) Destroy(gameObject);
    }
}
