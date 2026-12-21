using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

internal sealed class GaksiFoxSafeZoneFx : MonoBehaviour
{
    private const int BladesPerVolley = 6;
    private const float VolleyInterval = 0.052f;

    private static readonly int Dome = Shader.PropertyToID("_Dome");
    private static readonly int Progress = Shader.PropertyToID("_Progress");
    private static readonly int FillColor = Shader.PropertyToID("_FillColor");
    private static readonly int RimColor = Shader.PropertyToID("_RimColor");
    private static readonly int RimWidth = Shader.PropertyToID("_RimWidth");
    private static Material material;
    private Vector2 center;
    private float radius;
    private SpriteRenderer barrier;
    private MaterialPropertyBlock barrierProperties;
    public bool BarrageActive { get; private set; }

    public static GaksiFoxSafeZoneFx Create(Vector2 floorCenter, float radius, Color fillColor, Color rimColor,
        float rimWidth)
    {
        var root = new GameObject("Gaksi Fox Safety Dome");
        var effect = root.AddComponent<GaksiFoxSafeZoneFx>();
        effect.center = floorCenter;
        effect.radius = radius;
        effect.barrier = effect.CreateRenderer("Dome", BossFxArt.White,
            floorCenter + Vector2.up * radius * 0.5f, new Vector2(radius * 2f, radius), 30);
        effect.barrierProperties = new MaterialPropertyBlock();
        effect.barrierProperties.SetVector(Dome, new Vector4(floorCenter.x, floorCenter.y, radius, 0f));
        effect.barrierProperties.SetVector(FillColor, fillColor);
        effect.barrierProperties.SetVector(RimColor, rimColor);
        effect.barrierProperties.SetFloat(RimWidth, rimWidth);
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

    public void PlayBarrage(Bounds arena, GameObject prefab, int count, float scale, float minimumLifetime,
        SoundCue volleySound, Transform soundOwner)
    {
        SetProgress(1f);
        float lifetime = minimumLifetime;
        foreach (Animator animator in prefab.GetComponentsInChildren<Animator>(true))
        {
            if (animator.runtimeAnimatorController == null) continue;
            foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
                lifetime = Mathf.Max(lifetime, clip.length / Mathf.Max(0.01f, animator.speed));
        }
        foreach (ParticleSystem particles in prefab.GetComponentsInChildren<ParticleSystem>(true))
        {
            var main = particles.main;
            lifetime = Mathf.Max(lifetime, (main.startDelay.constantMax + main.duration + main.startLifetime.constantMax) /
                Mathf.Max(0.01f, main.simulationSpeed));
        }
        BarrageActive = true;
        StartCoroutine(Barrage(arena, prefab, count, scale, lifetime, volleySound, soundOwner));
    }

    private IEnumerator Barrage(Bounds arena, GameObject prefab, int total, float scale, float lifetime,
        SoundCue volleySound, Transform soundOwner)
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

        var points = new Vector2[total];
        float phase = Random.value;
        for (int i = 0; i < points.Length; i++)
        {
            float u = Mathf.Repeat(phase + i * 0.618f, 1f);
            float v = (i + Random.Range(0.1f, 0.9f)) / points.Length;
            points[i] = new Vector2(Mathf.Lerp(coverage.xMin, coverage.xMax, u), Mathf.Lerp(coverage.yMin, coverage.yMax, v));
        }
        int effectsLayer = SortingLayer.NameToID("Effects");
        var interval = new WaitForSeconds(VolleyInterval);
        for (int remaining = total; remaining > 0;)
        {
            int count = Mathf.Min(BladesPerVolley, remaining);
            for (int i = 0; i < count; i++)
            {
                int pick = Random.Range(0, remaining);
                Vector2 at = points[pick];
                points[pick] = points[--remaining];
                if (i == 0) GameAudio.Play(volleySound, at, soundOwner);
                var rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
                GameObject effect = Instantiate(prefab, at, rotation, transform);
                effect.transform.localScale *= scale * Random.Range(0.8f, 1.25f);
                foreach (Renderer renderer in effect.GetComponentsInChildren<Renderer>(true))
                {
                    renderer.sortingLayerID = effectsLayer;
                    renderer.sortingOrder = 27;
                }
                foreach (SortingGroup group in effect.GetComponentsInChildren<SortingGroup>(true))
                {
                    group.sortingLayerID = effectsLayer;
                    group.sortingOrder = 27;
                }
                Destroy(effect, lifetime);
            }
            if (remaining > 0) yield return interval;
        }

        yield return new WaitForSeconds(lifetime);
        BarrageActive = false;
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
                material = new Material(shader) { name = "Gaksi Fox Dome", hideFlags = HideFlags.DontSave };
        }
        renderer.sharedMaterial = material;
        renderer.enabled = material != null;
        return renderer;
    }

}
