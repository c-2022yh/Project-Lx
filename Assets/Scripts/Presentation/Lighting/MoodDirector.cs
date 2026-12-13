using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 카메라가 있는 MoodZone을 찾아 그 분위기로 부드럽게 바꾼다. 씬에 하나만 둔다.
///   - 씬에 있던 Global Light 2D의 색·세기를 덮어쓴다 (끄면 원래 값으로 돌려 놓는다).
///   - 카메라 바탕색, 깊이 안개, 화면 효과(Volume), 떠다니는 입자를 맡는다.
///   - 안개·Volume·입자는 실행 중에만 만드는 임시 물체라 씬에 저장되지 않는다.
/// 에디터에서도 돌아서(previewInEditor) 씬을 열어 둔 채로 분위기를 볼 수 있다.
/// 구역 안의 등불·빛줄기 같은 고정 장식은 MoodKitBuilder가 따로 놓는다.
/// </summary>
[ExecuteAlways]
[DefaultExecutionOrder(1000)]
public class MoodDirector : MonoBehaviour
{
    [Tooltip("구역이 바뀔 때 섞이는 시간(초)")]
    [Min(0.01f)] public float blendTime = 1.2f;
    public bool previewInEditor = true;

    [Header("그리는 재료")]
    public Sprite hazeSprite;
    [Tooltip("하늘 가림막용 단색 그림")]
    public Sprite backdropSprite;
    public Material hazeMaterial;
    public Material additiveMaterial;
    public Material alphaMaterial;

    [Header("그리는 순서")]
    public string hazeSortingLayer = "BackGround";
    public int hazeSortingOrder = 40;
    [Tooltip("구역 바탕(단색) 그리는 순서. 배경 그림보다 뒤에 두려면 작게")]
    public int backdropSortingOrder = 39;
    public string particleSortingLayer = "Default";
    public int particleSortingOrder = 30;

    [SerializeField, HideInInspector] private bool hasOriginal;
    [SerializeField, HideInInspector] private Color originalLightColor = Color.white;
    [SerializeField, HideInInspector] private float originalLightIntensity = 1f;
    [SerializeField, HideInInspector] private Color originalSky;

    private class Slot
    {
        public MoodPreset preset;
        public float weight;
        public Volume volume;
        public ParticleSystem particles;
    }

    private readonly List<Slot> slots = new List<Slot>();
    private readonly List<MoodZone> zones = new List<MoodZone>();
    private Light2D globalLight;
    private Camera cam;
    private SpriteRenderer haze;
    private SpriteRenderer backdrop;
    private MoodPreset current;

    /// <summary>지금 섞이고 있는 목표 분위기 (구역 밖이면 null).</summary>
    public MoodPreset Current => current;

    /// <summary>씬에서 돌고 있는 MoodDirector (없으면 null).</summary>
    public static MoodDirector Active { get; private set; }

    /// <summary>그 분위기가 지금 얼마나 섞여 있는지 (0~1). ZoneFade가 구역별 그림을 켜고 끌 때 쓴다.</summary>
    public float WeightOf(MoodPreset preset)
    {
        foreach (Slot s in slots) if (s.preset == preset) return s.weight;
        return 0f;
    }

    private bool IsRunning => Application.isPlaying || previewInEditor;

    /// <summary>지금 분위기를 섞고 있는지 (플레이 중이거나 에디터 미리보기 켬).</summary>
    public bool Running => IsRunning && isActiveAndEnabled;

    private void OnEnable()
    {
        MoodDirector.Active = this;
        if (!IsRunning) return;
        Collect();
        if (Application.isPlaying && cam != null)
        {
            var data = cam.GetComponent<UniversalAdditionalCameraData>();
            if (data != null) data.renderPostProcessing = true;
        }
        ApplyAt(CameraPosition(), true);
    }

    private void OnDisable()
    {
        if (MoodDirector.Active == this) MoodDirector.Active = null;
        Restore();
        foreach (Slot s in slots)
        {
            if (s.volume != null) DestroyNow(s.volume.gameObject);
            if (s.particles != null) DestroyNow(s.particles.gameObject);
        }
        slots.Clear();
        if (haze != null) DestroyNow(haze.gameObject);
        if (backdrop != null) DestroyNow(backdrop.gameObject);
        haze = null;
        backdrop = null;
    }

    private void LateUpdate()
    {
        if (!IsRunning) return;
        if (cam == null || globalLight == null) Collect();
        ApplyAt(CameraPosition(), !Application.isPlaying);
    }

    /// <summary>pos 기준으로 분위기를 맞춘다. instant면 섞지 않고 바로 바꾼다 (미리보기·캡처용).</summary>
    public void ApplyAt(Vector3 pos, bool instant)
    {
        if (zones.Count == 0) Collect();
        current = PickZone(pos);

        float step = instant ? 1f : Time.unscaledDeltaTime / blendTime;
        if (current != null) SlotFor(current);
        foreach (Slot s in slots)
            s.weight = Mathf.MoveTowards(s.weight, s.preset == current ? 1f : 0f, step);

        float total = 0f;
        Color ambient = Color.black, sky = Color.black, hazeColor = Color.black;
        float intensity = 0f, hazeAlpha = 0f, backdropAlpha = 0f;
        foreach (Slot s in slots)
        {
            if (s.weight <= 0f) continue;
            total += s.weight;
            ambient += s.preset.ambientColor * s.weight;
            intensity += s.preset.ambientIntensity * s.weight;
            sky += s.preset.skyColor * s.weight;
            hazeColor += s.preset.hazeColor * s.weight;
            hazeAlpha += s.preset.hazeStrength * s.weight;
            backdropAlpha += s.preset.backdropOpacity * s.weight;
        }

        if (total > 0.0001f)
        {
            ambient /= total; intensity /= total; sky /= total; hazeColor /= total; hazeAlpha /= total; backdropAlpha /= total;
            CaptureOriginal();
            if (globalLight != null) { globalLight.color = ambient; globalLight.intensity = intensity; }
            if (cam != null) cam.backgroundColor = new Color(sky.r, sky.g, sky.b, cam.backgroundColor.a);
        }

        UpdateHaze(pos, hazeColor, total > 0.0001f ? hazeAlpha : 0f);
        UpdateBackdrop(pos, sky, total > 0.0001f ? backdropAlpha : 0f);

        foreach (Slot s in slots)
        {
            if (s.volume != null) s.volume.weight = s.weight;
            UpdateParticles(s, pos);
        }
    }

    // ───────────── 찾기 ─────────────

    private void Collect()
    {
        cam = Camera.main;
        zones.Clear();
        zones.AddRange(GetComponentsInChildren<MoodZone>(true));
        if (zones.Count == 0) zones.AddRange(FindObjectsByType<MoodZone>());

        globalLight = null;
        foreach (Light2D l in FindObjectsByType<Light2D>())
            if (l.lightType == Light2D.LightType.Global && l.isActiveAndEnabled) { globalLight = l; break; }
    }

    private MoodPreset PickZone(Vector3 pos)
    {
        MoodZone best = null;
        foreach (MoodZone z in zones)
        {
            if (z == null || z.preset == null || !z.isActiveAndEnabled || !z.Contains(pos)) continue;
            if (best == null || z.priority > best.priority) best = z;
        }
        return best != null ? best.preset : null;
    }

    private Vector3 CameraPosition()
    {
        if (cam == null) cam = Camera.main;
        return cam != null ? cam.transform.position : transform.position;
    }

    // ───────────── 원래 값 ─────────────

    private void CaptureOriginal()
    {
        if (hasOriginal) return;
        if (globalLight != null) { originalLightColor = globalLight.color; originalLightIntensity = globalLight.intensity; }
        if (cam != null) originalSky = cam.backgroundColor;
        hasOriginal = true;
    }

    private void Restore()
    {
        if (!hasOriginal) return;
        if (globalLight != null) { globalLight.color = originalLightColor; globalLight.intensity = originalLightIntensity; }
        if (cam != null) cam.backgroundColor = originalSky;
        hasOriginal = false;
    }

    // ───────────── 임시 물체 ─────────────

    private Slot SlotFor(MoodPreset preset)
    {
        foreach (Slot s in slots) if (s.preset == preset) return s;
        var slot = new Slot { preset = preset };

        if (preset.profile != null)
        {
            var go = Temp("Volume · " + preset.name);
            slot.volume = go.AddComponent<Volume>();
            slot.volume.isGlobal = true;
            slot.volume.priority = 10;
            slot.volume.sharedProfile = preset.profile;
            slot.volume.weight = 0f;
        }

        if (preset.particles != null && preset.particles.enabled)
        {
            var go = Temp("입자 · " + preset.name);
            slot.particles = go.AddComponent<ParticleSystem>();
            MoodParticles.Configure(slot.particles, preset.particles,
                preset.particles.additive ? additiveMaterial : alphaMaterial,
                particleSortingLayer, particleSortingOrder, new Vector2(30f, 18f));
        }

        slots.Add(slot);
        return slot;
    }

    private void UpdateParticles(Slot s, Vector3 pos)
    {
        if (s.particles == null) return;
        s.particles.transform.position = new Vector3(pos.x, pos.y, 0f);
        if (cam != null)
        {
            var shape = s.particles.shape;
            float h = cam.orthographicSize * 2.4f;
            shape.scale = new Vector3(h * cam.aspect, h, 1f);
        }
        var emission = s.particles.emission;
        emission.rateOverTime = s.preset.particles.rate * s.weight;
        if (Application.isPlaying && s.weight > 0f && !s.particles.isPlaying) s.particles.Play();
    }

    private void UpdateHaze(Vector3 pos, Color color, float alpha)
    {
        if (hazeSprite == null) return;
        if (haze == null)
        {
            haze = Temp("깊이 안개").AddComponent<SpriteRenderer>();
            haze.sprite = hazeSprite;
            if (hazeMaterial != null) haze.sharedMaterial = hazeMaterial;
            haze.sortingLayerName = hazeSortingLayer;
            haze.sortingOrder = hazeSortingOrder;
        }
        haze.transform.position = new Vector3(pos.x, pos.y, 0f);
        if (cam != null)
        {
            Vector2 s = hazeSprite.bounds.size;
            float h = cam.orthographicSize * 2.2f;
            haze.transform.localScale = new Vector3(h * cam.aspect / s.x, h / s.y, 1f);
        }
        color.a = alpha;
        haze.color = color;
        haze.enabled = alpha > 0.001f;
    }

    private void UpdateBackdrop(Vector3 pos, Color color, float alpha)
    {
        if (backdropSprite == null) return;
        if (backdrop == null)
        {
            backdrop = Temp("하늘 가림막").AddComponent<SpriteRenderer>();
            backdrop.sprite = backdropSprite;
            if (hazeMaterial != null) backdrop.sharedMaterial = hazeMaterial;
            backdrop.sortingLayerName = hazeSortingLayer;
            backdrop.sortingOrder = backdropSortingOrder;
        }
        backdrop.transform.position = new Vector3(pos.x, pos.y, 0f);
        if (cam != null)
        {
            Vector2 s = backdropSprite.bounds.size;
            float h = cam.orthographicSize * 2.2f;
            backdrop.transform.localScale = new Vector3(h * cam.aspect / s.x, h / s.y, 1f);
        }
        color.a = alpha;
        backdrop.color = color;
        backdrop.enabled = alpha > 0.001f;
    }

    private GameObject Temp(string name)
    {
        var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
        go.transform.SetParent(transform, false);
        return go;
    }

    private static void DestroyNow(Object o)
    {
        if (o == null) return;
        if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
    }
}

/// <summary>분위기 입자 설정 도우미. MoodDirector와 장식(그을음 웅덩이 등)이 같이 쓴다.</summary>
public static class MoodParticles
{
    public static void Configure(ParticleSystem ps, MoodParticleSettings s, Material material,
        string sortingLayer, int sortingOrder, Vector2 area)
    {
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(s.lifetime * 0.7f, s.lifetime * 1.3f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(s.size.x, s.size.y);
        main.startColor = s.color;
        main.maxParticles = 400;
        main.gravityModifier = 0f;
        main.scalingMode = ParticleSystemScalingMode.Shape;

        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = s.rate;

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(area.x, area.y, 1f);

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(s.velocity.x * 0.6f, s.velocity.x * 1.4f);
        vel.y = new ParticleSystem.MinMaxCurve(s.velocity.y * 0.6f, s.velocity.y * 1.4f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);

        var noise = ps.noise;
        noise.enabled = s.wobble > 0f;
        noise.strength = s.wobble;
        noise.frequency = 0.25f;
        noise.scrollSpeed = 0.2f;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Billboard;
        if (material != null) r.sharedMaterial = material;
        r.sortingLayerName = sortingLayer;
        r.sortingOrder = sortingOrder;

        if (Application.isPlaying) ps.Play();
    }
}
