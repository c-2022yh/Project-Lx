using System.Collections;
using UnityEngine;

internal sealed class GaksiFoxSafeZoneFx : MonoBehaviour
{
    private const int BladesPerVolley = 6;
    private const float VolleyInterval = 0.052f;
    private const float BladeLifetime = 0.21f;

    private static readonly int Dome = Shader.PropertyToID("_Dome");
    private static readonly int Mode = Shader.PropertyToID("_Mode");
    private static readonly int Progress = Shader.PropertyToID("_Progress");
    private static Material material;
    private Vector2 center;
    private float radius;
    private SpriteRenderer barrier;
    private MaterialPropertyBlock barrierProperties;

    public static GaksiFoxSafeZoneFx Create(Vector2 floorCenter, float radius)
    {
        var root = new GameObject("Gaksi Fox Safety Dome");
        var effect = root.AddComponent<GaksiFoxSafeZoneFx>();
        effect.center = floorCenter;
        effect.radius = radius;
        effect.barrier = effect.CreateRenderer("Blue Dome", BossFxArt.White,
            floorCenter + Vector2.up * radius * 0.5f, new Vector2(radius * 2f, radius), 30);
        effect.barrierProperties = effect.Properties(0f);
        effect.SetProgress(0f);
        return effect;
    }

    public bool Contains(Vector2 point)
    {
        Vector2 offset = point - center;
        return offset.y >= 0f && offset.sqrMagnitude <= radius * radius;
    }

    public void SetProgress(float progress)
    {
        barrierProperties.SetFloat(Progress, Mathf.Clamp01(progress));
        barrier.SetPropertyBlock(barrierProperties);
    }

    public float PlayBarrage(Bounds arena, int bladeCount, float bladeThickness)
    {
        float duration = ((bladeCount - 1) / BladesPerVolley) * VolleyInterval + BladeLifetime;
        SetProgress(1f);
        StartCoroutine(Barrage(arena, bladeCount, bladeThickness, duration));
        return duration;
    }

    private IEnumerator Barrage(Bounds arena, int total, float thickness, float duration)
    {
        Rect coverage = Rect.MinMaxRect(arena.min.x, arena.min.y, arena.max.x, arena.max.y);
        Camera camera = Camera.main;
        if (camera != null && camera.orthographic)
        {
            Vector3 at = camera.transform.position;
            float halfHeight = camera.orthographicSize;
            float halfWidth = halfHeight * camera.aspect;
            coverage = Rect.MinMaxRect(Mathf.Min(coverage.xMin, at.x - halfWidth),
                Mathf.Min(coverage.yMin, at.y - halfHeight), Mathf.Max(coverage.xMax, at.x + halfWidth),
                Mathf.Max(coverage.yMax, at.y + halfHeight));
        }

        float length = coverage.size.magnitude * 1.16f;
        var strokes = new SpriteRenderer[total];
        var properties = Properties(1f);
        float elapsed = 0f;
        int spawned = 0;
        while (elapsed < duration || spawned < total)
        {
            while (spawned < total && elapsed >= spawned / BladesPerVolley * VolleyInterval)
            {
                int volley = spawned / BladesPerVolley;
                int index = spawned % BladesPerVolley;
                Vector2 at = index == 0 ? center + Vector2.up * (radius * Random.Range(0.18f, 0.78f))
                    : new Vector2(Random.Range(coverage.xMin, coverage.xMax), Random.Range(coverage.yMin, coverage.yMax));
                float angle = (volley + index) % 2 == 0 ? Random.Range(18f, 63f) : Random.Range(-63f, -18f);
                var stroke = CreateRenderer("Barrage Fan Cut", BossFxArt.White, at,
                    new Vector2(length * Random.Range(0.82f, 1.12f), thickness * Random.Range(0.8f, 1.2f)), 27 + index % 2);
                stroke.transform.rotation = Quaternion.Euler(0f, 0f, angle);
                stroke.color = index == 0 ? new Color(1f, 0.57f, 0.57f) : new Color(1f, 0.32f, 0.43f, 0.88f);
                strokes[spawned++] = stroke;
            }

            for (int i = 0; i < spawned; i++)
            {
                var stroke = strokes[i];
                if (!stroke.enabled) continue;
                float progress = (elapsed - i / BladesPerVolley * VolleyInterval) / BladeLifetime;
                stroke.enabled = progress < 1f;
                properties.SetFloat(Progress, Mathf.Clamp01(progress));
                stroke.SetPropertyBlock(properties);
            }

            yield return null;
            elapsed += Time.deltaTime;
        }
    }

    private SpriteRenderer CreateRenderer(string label, Sprite sprite, Vector2 position, Vector2 size, int sortingOrder)
    {
        var renderer = new GameObject(label).AddComponent<SpriteRenderer>();
        renderer.transform.SetParent(transform, false);
        renderer.transform.position = position;
        Vector2 bounds = sprite.bounds.size;
        renderer.transform.localScale = new Vector3(size.x / bounds.x, size.y / bounds.y, 1f);
        renderer.sprite = sprite;
        renderer.sortingLayerName = "Effects";
        renderer.sortingOrder = sortingOrder;
        if (material == null)
        {
            var shader = Resources.Load<Shader>("Presentation/Boss/GaksiFoxSafeZoneEdge");
            if (shader != null)
                material = new Material(shader) { name = "Gaksi Fox Dome and Barrage", hideFlags = HideFlags.DontSave };
        }
        renderer.sharedMaterial = material;
        renderer.enabled = material != null;
        return renderer;
    }

    private MaterialPropertyBlock Properties(float mode)
    {
        var properties = new MaterialPropertyBlock();
        properties.SetVector(Dome, new Vector4(center.x, center.y, radius, 0f));
        properties.SetFloat(Mode, mode);
        return properties;
    }
}
