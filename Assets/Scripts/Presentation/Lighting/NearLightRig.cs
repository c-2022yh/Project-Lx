using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 어둠 구역(DarkZone) 안에서만 캐릭터와 보주 둘레를 밝히고, 나머지(땅굴·먼 배경)는 어둠에 묻는 조명.
///   - 캐릭터가 DarkZone 밖에 있으면 원래 조명 그대로. 안으로 들어가면 서서히 아래처럼 바뀐다.
///   - 전체 빛(Global Light 2D)을 아주 어둡게 낮춘다 (구역 분위기 색은 살짝 남긴다)
///   - 캐릭터 빛: 안쪽 또렷한 원 + 바깥 넓고 옅은 번짐(실행 중에만 만드는 빛) 두 겹
///   - 보주 빛: 따뜻한 색으로 조금 더 밝게, 살짝 일렁임
///   - 땅(Ground, GroundCover)은 캐릭터·보주 빛을 받지 않아 실루엣처럼 어둡게 남는다
/// Player·보주 프리팹은 건드리지 않고 실행 중에만 덮어쓴다. 끄면 원래 값으로 돌려 놓는다.
/// 씬에 없으면 DarkZone이 실행할 때 자동으로 만든다. 값을 정해 두고 싶으면 씬에 직접 하나 놓는다.
/// </summary>
[DefaultExecutionOrder(1100)]   // MoodDirector(1000)·CaveLightRamp·PlayerLightTuner가 값을 정한 뒤에 덮어쓴다
public class NearLightRig : MonoBehaviour
{
    [Header("어둠 구역")]
    [Tooltip("끄면 DarkZone과 상관없이 어디서나 어둡게 한다")]
    public bool onlyInDarkZones = true;
    [Tooltip("구역에 들어가고 나올 때 바뀌는 시간(초). 가장자리 번짐(edgeFade)과 함께 쓰인다")]
    [Min(0.01f)] public float blendTime = 0.5f;

    [Header("전체 어둠 (Global Light)")]
    [Tooltip("어둠 구역 안에서의 전체 빛 세기. 낮을수록 빛 밖이 까맣다")]
    [Range(0f, 1f)] public float ambientIntensity = 0.06f;
    [Tooltip("전체 빛 색. 구역 분위기 색과 섞인다")]
    public Color ambientTint = new Color(0.45f, 0.62f, 0.68f);
    [Tooltip("0 = 구역 색 그대로, 1 = 위 색으로")]
    [Range(0f, 1f)] public float tintAmount = 0.5f;

    [Header("캐릭터 빛 · 안쪽 (또렷한 원)")]
    public string playerLightName = "PlayerLight";
    public Color playerColor = new Color(1f, 0.92f, 0.78f);
    [Min(0f)] public float playerIntensity = 0.9f;
    [Min(0f)] public float playerInner = 1.2f;
    [Min(0f)] public float playerOuter = 5.5f;
    [Range(0f, 1f)] public float playerFalloff = 0.6f;

    [Header("캐릭터 빛 · 바깥 (넓고 옅은 번짐)")]
    public bool halo = true;
    public Color haloColor = new Color(0.7f, 0.88f, 0.82f);
    [Min(0f)] public float haloIntensity = 0.28f;
    [Min(0f)] public float haloOuter = 10f;
    [Range(0f, 1f)] public float haloFalloff = 0.85f;

    [Header("보주 빛")]
    public Color orbColor = new Color(1f, 0.8f, 0.48f);
    [Min(0f)] public float orbIntensity = 1.1f;
    [Min(0f)] public float orbInner = 0.3f;
    [Min(0f)] public float orbOuter = 4f;
    [Range(0f, 1f)] public float orbFalloff = 0.6f;
    [Tooltip("보주 빛이 일렁이는 정도 (0 = 고정)")]
    [Range(0f, 0.5f)] public float orbFlicker = 0.08f;
    [Min(0.01f)] public float orbFlickerSpeed = 1.6f;

    [Header("빛을 받지 않을 층 (실루엣)")]
    [Tooltip("어둠 구역 안에서 이 정렬 층은 캐릭터·보주 빛을 받지 않아 어둡게 남는다")]
    public string[] silhouetteLayers = { "Ground", "GroundCover", "UI" };

    [Header("기타")]
    [Tooltip("어둠 구역 안에서 캐릭터 빛·보주 빛의 그림자 (무거우면 끈다)")]
    public bool shadows = false;

    /// <summary>지금 어두운 정도 (0 = 원래 조명, 1 = 완전히 어둠 구역).</summary>
    public float Darkness => weight;

    public static NearLightRig Instance { get; private set; }

    /// <summary>씬에 없으면 하나 만든다 (DarkZone이 부른다).</summary>
    public static void EnsureExists()
    {
        if (Instance != null) return;
        var found = FindAnyObjectByType<NearLightRig>();
        if (found != null) { Instance = found; return; }
        new GameObject("NearLightRig (자동)").AddComponent<NearLightRig>();
    }

    // ───────────── 빛 하나의 값 ─────────────

    private struct Look
    {
        public Color color;
        public float intensity, inner, outer, falloff;

        public static Look Of(Light2D l) => new Look
        {
            color = l.color,
            intensity = l.intensity,
            inner = l.pointLightInnerRadius,
            outer = l.pointLightOuterRadius,
            falloff = l.falloffIntensity,
        };

        public static Look Lerp(Look a, Look b, float t) => new Look
        {
            color = Color.Lerp(a.color, b.color, t),
            intensity = Mathf.Lerp(a.intensity, b.intensity, t),
            inner = Mathf.Lerp(a.inner, b.inner, t),
            outer = Mathf.Lerp(a.outer, b.outer, t),
            falloff = Mathf.Lerp(a.falloff, b.falloff, t),
        };

        public bool Same(Look o) =>
            color == o.color
            && Mathf.Approximately(intensity, o.intensity)
            && Mathf.Approximately(inner, o.inner)
            && Mathf.Approximately(outer, o.outer)
            && Mathf.Approximately(falloff, o.falloff);
    }

    /// <summary>
    /// 남의 빛을 덮어쓰는 기록. 다른 스크립트(PlayerLightTuner 등)가 값을 바꾸면 그 값을 새 "원래 값"으로 삼는다.
    /// </summary>
    private class Tracked
    {
        public Light2D light;
        public Look baseLook, written;
        public int[] baseLayers;
        public bool baseShadows, hasWritten;

        public Tracked(Light2D l)
        {
            light = l;
            baseLook = Look.Of(l);
            baseLayers = (int[])l.targetSortingLayers.Clone();
            baseShadows = l.shadowsEnabled;
        }

        public void Sync()
        {
            Look now = Look.Of(light);
            if (!hasWritten) { baseLook = now; return; }
            // 바뀐 값만 새 기준으로 (예: PlayerLightTuner는 색만 매 프레임 바꾼다)
            if (now.color != written.color) baseLook.color = now.color;
            if (!Mathf.Approximately(now.intensity, written.intensity)) baseLook.intensity = now.intensity;
            if (!Mathf.Approximately(now.inner, written.inner)) baseLook.inner = now.inner;
            if (!Mathf.Approximately(now.outer, written.outer)) baseLook.outer = now.outer;
            if (!Mathf.Approximately(now.falloff, written.falloff)) baseLook.falloff = now.falloff;
        }

        public void Write(Look look, float w, int[] litLayers, bool darkShadows)
        {
            Apply(light, look);
            bool dark = w > 0.001f;
            int[] layers = dark && litLayers != null ? litLayers : baseLayers;
            if (!SameLayers(light.targetSortingLayers, layers)) light.targetSortingLayers = layers;
            light.shadowsEnabled = dark ? darkShadows : baseShadows;
            written = Look.Of(light);   // 실제로 들어간 값으로 기록 (반올림 차이 방지)
            hasWritten = true;
        }

        public void Restore()
        {
            if (light == null) return;
            Apply(light, baseLook);
            light.targetSortingLayers = baseLayers;
            light.shadowsEnabled = baseShadows;
        }
    }

    private static void Apply(Light2D l, Look v)
    {
        l.color = v.color;
        l.intensity = Mathf.Max(0f, v.intensity);
        l.pointLightOuterRadius = Mathf.Max(0.01f, v.outer);
        l.pointLightInnerRadius = Mathf.Clamp(v.inner, 0f, l.pointLightOuterRadius);
        l.falloffIntensity = v.falloff;
    }

    private static bool SameLayers(int[] a, int[] b)
    {
        if (a == null || b == null || a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
        return true;
    }

    // ───────────── 상태 ─────────────

    private Light2D global;
    private Color globalBaseColor, globalWrittenColor;
    private float globalBaseIntensity, globalWrittenIntensity;
    private bool globalHasBase, globalHasWritten;

    private Tracked player;
    private Light2D haloLight;
    private readonly List<Tracked> orbs = new List<Tracked>();

    private int[] litLayers;
    private float nextSearch;
    private float weight;

    private void Awake()
    {
        if (Instance == null) Instance = this;
    }

    private void OnEnable()
    {
        if (Instance == null) Instance = this;
        litLayers = null;
        nextSearch = 0f;
        weight = 0f;
    }

    private void OnDisable()
    {
        RestoreAll();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void OnValidate()
    {
        litLayers = null;   // 층 목록을 바꾸면 다음 프레임에 다시 만든다
    }

    private void LateUpdate()
    {
        if (litLayers == null) litLayers = BuildLitLayers();

        if (Time.unscaledTime >= nextSearch)
        {
            nextSearch = Time.unscaledTime + 0.5f;
            Search();
        }

        float target = onlyInDarkZones ? ZoneWeight(FocusPosition()) : 1f;
        weight = Mathf.MoveTowards(weight, target, Time.unscaledDeltaTime / blendTime);

        ApplyGlobal(weight);
        ApplyPlayer(weight);
        ApplyOrbs(weight);
    }

    // ───────────── 찾기 ─────────────

    private void Search()
    {
        if (global == null || !global.isActiveAndEnabled)
        {
            global = null;
            globalHasBase = globalHasWritten = false;
            foreach (Light2D l in FindObjectsByType<Light2D>(FindObjectsSortMode.None))
                if (l.lightType == Light2D.LightType.Global && l.isActiveAndEnabled) { global = l; break; }
        }

        if (player == null || player.light == null)
        {
            DestroyHalo();
            Light2D pl = FindPlayerLight();
            player = pl != null ? new Tracked(pl) : null;
        }

        orbs.RemoveAll(t => t.light == null);
        foreach (EnergyOrb orb in FindObjectsByType<EnergyOrb>(FindObjectsSortMode.None))
            foreach (Light2D l in orb.GetComponentsInChildren<Light2D>(true))
                if (l.lightType == Light2D.LightType.Point && orbs.TrueForAll(t => t.light != l))
                    orbs.Add(new Tracked(l));
    }

    private Light2D FindPlayerLight()
    {
        foreach (var actor in FindObjectsByType<global::ProjectLx.PlayerRuntime.PlayerActor>(FindObjectsSortMode.None))
            foreach (Light2D l in actor.GetComponentsInChildren<Light2D>(true))
                if (l.name == playerLightName) return l;
        return null;
    }

    private int[] BuildLitLayers()
    {
        var skip = new HashSet<string>(silhouetteLayers ?? new string[0]);
        var ids = new List<int>();
        foreach (SortingLayer sl in SortingLayer.layers)
            if (!skip.Contains(sl.name)) ids.Add(sl.id);
        return ids.ToArray();
    }

    private Vector2 FocusPosition()
    {
        if (player != null && player.light != null) return player.light.transform.position;
        Camera cam = Camera.main;
        return cam != null ? (Vector2)cam.transform.position : (Vector2)transform.position;
    }

    private static float ZoneWeight(Vector2 pos)
    {
        int bestPriority = int.MinValue;
        float best = 0f;
        foreach (DarkZone z in DarkZone.All)
        {
            if (z == null || !z.isActiveAndEnabled) continue;
            float w = z.WeightAt(pos);
            if (w <= 0f) continue;
            if (z.priority > bestPriority) { bestPriority = z.priority; best = w; }
            else if (z.priority == bestPriority) best = Mathf.Max(best, w);
        }
        return best;
    }

    // ───────────── 적용 ─────────────

    private void ApplyGlobal(float w)
    {
        if (global == null) return;

        // 다른 스크립트(MoodDirector, CaveLightRamp)가 바꿨으면 그 값을 새 기준으로 삼는다
        if (!globalHasBase || !globalHasWritten)
        {
            globalBaseColor = global.color;
            globalBaseIntensity = global.intensity;
            globalHasBase = true;
        }
        else
        {
            if (global.color != globalWrittenColor) globalBaseColor = global.color;
            if (!Mathf.Approximately(global.intensity, globalWrittenIntensity)) globalBaseIntensity = global.intensity;
        }

        Color dark = Color.Lerp(globalBaseColor, ambientTint, tintAmount);
        dark.a = globalBaseColor.a;
        global.color = Color.Lerp(globalBaseColor, dark, w);
        global.intensity = Mathf.Lerp(globalBaseIntensity, Mathf.Min(ambientIntensity, globalBaseIntensity), w);

        globalWrittenColor = global.color;
        globalWrittenIntensity = global.intensity;
        globalHasWritten = true;
    }

    private void ApplyPlayer(float w)
    {
        if (player == null || player.light == null) return;

        player.Sync();
        var dark = new Look { color = playerColor, intensity = playerIntensity, inner = playerInner, outer = playerOuter, falloff = playerFalloff };
        player.Write(Look.Lerp(player.baseLook, dark, w), w, litLayers, shadows);

        if (halo && w > 0.001f)
        {
            if (haloLight == null)
            {
                var go = new GameObject("NearLight_Halo") { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(player.light.transform, false);
                haloLight = go.AddComponent<Light2D>();
                haloLight.lightType = Light2D.LightType.Point;
                haloLight.blendStyleIndex = player.light.blendStyleIndex;
            }
            Apply(haloLight, new Look { color = haloColor, intensity = haloIntensity * w, inner = 0f, outer = haloOuter, falloff = haloFalloff });
            haloLight.shadowsEnabled = false;
            if (litLayers != null && !SameLayers(haloLight.targetSortingLayers, litLayers)) haloLight.targetSortingLayers = litLayers;
        }
        else DestroyHalo();
    }

    private void ApplyOrbs(float w)
    {
        foreach (Tracked t in orbs)
        {
            if (t.light == null) continue;
            t.Sync();
            float wave = orbFlicker > 0f
                ? 1f + orbFlicker * (Mathf.PerlinNoise(Time.time * orbFlickerSpeed, t.light.GetInstanceID() * 0.013f) * 2f - 1f)
                : 1f;
            var dark = new Look { color = orbColor, intensity = orbIntensity * wave, inner = orbInner, outer = orbOuter, falloff = orbFalloff };
            t.Write(Look.Lerp(t.baseLook, dark, w), w, litLayers, shadows);
        }
    }

    // ───────────── 되돌리기 ─────────────

    private void RestoreAll()
    {
        if (global != null && globalHasBase)
        {
            global.color = globalBaseColor;
            global.intensity = globalBaseIntensity;
        }
        global = null;
        globalHasBase = globalHasWritten = false;

        player?.Restore();
        player = null;
        DestroyHalo();

        foreach (Tracked t in orbs) t.Restore();
        orbs.Clear();
    }

    private void DestroyHalo()
    {
        if (haloLight == null) return;
        if (Application.isPlaying) Destroy(haloLight.gameObject); else DestroyImmediate(haloLight.gameObject);
        haloLight = null;
    }
}
