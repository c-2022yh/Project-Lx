using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 물기둥 보이는 것 (WaterPillar 옆에 붙인다). 박자 · 피해 · 충돌은 WaterPillar가 그대로 맡고, 이 부품은 그 상태를 읽어서 그리기만 한다.
///   예고: 틈에서 물방울이 톡톡 튀고 약한 빛이 깜빡이며 새어 나온다.
///   솟음: 반투명 파란 물줄기("ProjectLx/WaterJet" 셰이더, 무늬가 입구→끝으로 흐름, 가장자리 하얀 빛)
///        + 틈 입구와 물줄기 끝에서 하얀 물보라 입자가 튄다. 솟는 순간 한 번 크게 터진다.
/// 그림 파일은 쓰지 않는다 (메시 · 셰이더 · 파티클만). 실행 중에만 만들어진다.
/// 화면 밖에 있으면 그리기 · 입자 · 빛을 모두 멈춘다.
/// 물체(WaterPillar)를 180° 돌리면 위에서 아래로 쏟아지는 모양이 된다.
/// </summary>
[RequireComponent(typeof(WaterPillar))]
[DisallowMultipleComponent]
public class WaterPillarFx : MonoBehaviour
{
    [Header("물줄기 (셰이더)")]
    [Tooltip("비우면 ProjectLx/WaterJet을 찾는다. 빌드에 들어가도록 씬에서 넣어 두는 걸 권한다")]
    public Shader jetShader;
    public Color bodyColor = new Color(0.45f, 0.75f, 1f, 0.38f);
    public Color deepColor = new Color(0.15f, 0.45f, 0.85f, 0.5f);
    [Tooltip("가장자리 하얀 빛")]
    public Color edgeColor = new Color(0.9f, 1f, 1f, 0.95f);
    [Tooltip("물결 띠 · 입구 · 끝 물보라 색")]
    public Color foamColor = new Color(0.95f, 1f, 1f, 1f);
    [Range(0f, 1f)] public float alpha = 0.85f;
    [Tooltip("물줄기 무늬가 흐르는 빠르기 (칸/초)")]
    public float flowSpeed = 9f;
    [Tooltip("하얀 물결 띠 간격 (칸)")]
    [Min(0.1f)] public float bandEvery = 2.2f;
    [Range(0f, 1.5f)] public float bandStrength = 0.7f;
    [Tooltip("틈 입구 폭 비율 (작을수록 좁은 틈에서 뿜는 느낌)")]
    [Range(0.2f, 1f)] public float mouthNarrow = 0.55f;
    [Tooltip("그림 폭 = 기둥 폭(WaterPillar.width) × 이 값")]
    [Min(0.1f)] public float widthScale = 1f;
    public string sortingLayer = "Effects";
    public int sortingOrder = 4;

    [Header("예고")]
    [Tooltip("예고 때 새어 나오는 빛의 진하기")]
    [Range(0f, 1f)] public float warnAlpha = 0.75f;
    [Tooltip("예고 빛 길이 (칸)")]
    [Min(0.1f)] public float warnGlowLength = 1f;
    [Tooltip("예고 동안 깜빡이는 횟수")]
    [Min(0f)] public float warnPulses = 3f;
    [Tooltip("예고 물방울 (개/초)")]
    [Min(0f)] public float warnDropRate = 18f;
    public Vector2 warnDropSpeed = new Vector2(1.5f, 3.5f);
    public Color warnDropColor = new Color(0.75f, 0.92f, 1f, 0.85f);

    [Header("물보라 입자")]
    [Tooltip("틈 입구 물보라 (개/초)")]
    [Min(0f)] public float mouthSplashRate = 40f;
    [Tooltip("솟는 순간 입구에서 한 번에 튀는 개수")]
    [Min(0)] public int mouthBurst = 20;
    public Vector2 mouthSplashSpeed = new Vector2(2f, 5.5f);
    [Tooltip("물줄기 끝 물보라 (개/초)")]
    [Min(0f)] public float tipSplashRate = 45f;
    [Tooltip("솟는 순간 끝에서 한 번에 튀는 개수")]
    [Min(0)] public int tipBurst = 12;
    public Vector2 tipSplashSpeed = new Vector2(1.5f, 4f);
    public Color splashColor = new Color(1f, 1f, 1f, 0.85f);
    public Vector2 splashSize = new Vector2(0.06f, 0.16f);
    public Vector2 splashLifetime = new Vector2(0.35f, 0.65f);
    [Tooltip("입자에 걸리는 중력 (클수록 빨리 떨어진다)")]
    public float splashGravity = 1.6f;
    [Tooltip("입자 시스템 하나당 최대 개수")]
    [Min(1)] public int maxParticles = 120;
    [Tooltip("비우면 ProjectLx/WaterParticle을 찾는다")]
    public Shader particleShader;

    [Header("빛 (Light2D)")]
    public bool useLight = true;
    public Color lightColor = new Color(0.6f, 0.85f, 1f);
    [Min(0f)] public float warnLightIntensity = 0.3f;
    [Min(0f)] public float riseLightIntensity = 0.55f;
    [Min(0.1f)] public float lightRadius = 3f;

    [Header("성능")]
    [Tooltip("화면 밖 몇 칸까지는 계속 움직일지")]
    [Min(0f)] public float offscreenMargin = 3f;

    private WaterPillar pillar;
    private MeshRenderer jetRenderer;
    private Mesh mesh;
    private MaterialPropertyBlock block;
    private float builtLength = -1f, builtWidth = -1f;
    private ParticleSystem drops, mouth, tip;
    private Light2D glow;
    private float lastHeight;
    private bool wasVisible = true, built;

    private static Material sharedJetMat, sharedParticleMat;

    private void Awake()
    {
        pillar = GetComponent<WaterPillar>();
    }

    private void Start()
    {
        Build();
    }

    private void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
    }

    private void OnValidate()
    {
        if (Application.isPlaying && built) Configure();
    }

    // ───────────────────────── 만들기 ─────────────────────────

    private void Build()
    {
        if (built) return;
        built = true;

        // 물줄기 메시
        var go = new GameObject("물줄기 (코드)", typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(transform, false);
        jetRenderer = go.GetComponent<MeshRenderer>();
        jetRenderer.sharedMaterial = JetMaterial();
        jetRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        jetRenderer.receiveShadows = false;
        jetRenderer.enabled = false;
        mesh = new Mesh { name = "물줄기" };
        mesh.MarkDynamic();
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        block = new MaterialPropertyBlock();

        drops = MakeParticles("예고 물방울 (코드)");
        mouth = MakeParticles("입구 물보라 (코드)");
        tip = MakeParticles("끝 물보라 (코드)");

        if (useLight)
        {
            var lg = new GameObject("물기둥 빛 (코드)", typeof(Light2D));
            lg.transform.SetParent(transform, false);
            lg.transform.localPosition = new Vector3(0f, 0.3f, 0f);
            glow = lg.GetComponent<Light2D>();
            glow.lightType = Light2D.LightType.Point;
            glow.shadowsEnabled = false;
            glow.pointLightInnerRadius = 0.2f;
            glow.enabled = false;
        }
        Configure();
    }

    private Material JetMaterial()
    {
        if (jetShader == null) jetShader = Shader.Find("ProjectLx/WaterJet");
        if (sharedJetMat == null && jetShader != null) sharedJetMat = new Material(jetShader) { name = "물줄기 (코드)" };
        return sharedJetMat;
    }

    private Material ParticleMaterial()
    {
        if (particleShader == null) particleShader = Shader.Find("ProjectLx/WaterParticle");
        if (sharedParticleMat == null && particleShader != null) sharedParticleMat = new Material(particleShader) { name = "물 입자 (코드)" };
        return sharedParticleMat;
    }

    private ParticleSystem MakeParticles(string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        var em = ps.emission; em.rateOverTime = 0f;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.rotation = new Vector3(-90f, 0f, 0f);   // 물줄기 방향(물체의 위)으로

        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var size = ps.sizeOverLifetime; size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.35f));

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.sharedMaterial = ParticleMaterial();
        ps.Play();
        return ps;
    }

    /// <summary>인스펙터 값을 입자 · 빛에 다시 넣는다.</summary>
    private void Configure()
    {
        float w = Width();
        SetupParticles(drops, w * 0.2f, 18f, warnDropSpeed, new Vector2(0.04f, 0.09f), new Vector2(0.4f, 0.7f), warnDropColor, 2.2f);
        SetupParticles(mouth, w * 0.25f, 55f, mouthSplashSpeed, splashSize, splashLifetime, splashColor, splashGravity);
        SetupParticles(tip, w * 0.45f, 75f, tipSplashSpeed, splashSize, splashLifetime, splashColor, splashGravity);
        if (glow != null)
        {
            glow.color = lightColor;
            glow.pointLightOuterRadius = lightRadius;
        }
    }

    private void SetupParticles(ParticleSystem ps, float radius, float angle, Vector2 speed, Vector2 size, Vector2 life, Color color, float gravity)
    {
        if (ps == null) return;
        var main = ps.main;
        main.maxParticles = maxParticles;
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
        main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
        main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
        main.startColor = color;
        main.gravityModifier = gravity;
        var sh = ps.shape; sh.radius = Mathf.Max(0.01f, radius); sh.angle = angle;
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.sortingLayerName = sortingLayer;
        r.sortingOrder = sortingOrder + 1;   // 물줄기 바로 앞
    }

    private float Width() => (pillar != null ? pillar.width : 1.2f) * widthScale;

    // ───────────────────────── 매 프레임 ─────────────────────────

    private void LateUpdate()
    {
        if (!built || pillar == null) return;

        bool visible = OnScreen.Check(PillarBounds(), offscreenMargin);
        if (!visible)
        {
            if (wasVisible) Sleep();
            wasVisible = false;
            lastHeight = pillar.CurrentHeight;
            return;
        }
        if (!wasVisible) Wake();
        wasVisible = true;

        float h = pillar.CurrentHeight;
        bool rising = h > 0.05f;
        bool warning = pillar.IsWarning;
        float pulse = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(pillar.WarnProgress * Mathf.PI * warnPulses));
        float ramp = Mathf.Lerp(0.4f, 1f, pillar.WarnProgress);   // 솟기 직전으로 갈수록 진해진다

        // 물줄기
        if (rising)
        {
            DrawJet(h, 0f, alpha);
        }
        else if (warning)
        {
            DrawJet(warnGlowLength, 1f, warnAlpha * pulse * ramp);
        }
        else jetRenderer.enabled = false;

        // 입자
        SetRate(drops, warning ? warnDropRate * ramp : 0f);
        SetRate(mouth, rising ? mouthSplashRate : 0f);
        SetRate(tip, rising ? tipSplashRate : 0f);
        tip.transform.localPosition = new Vector3(0f, Mathf.Max(0f, h - 0.2f), 0f);
        if (rising && lastHeight <= 0.05f)   // 솟는 순간 한 번 크게 튄다
        {
            if (mouthBurst > 0) mouth.Emit(mouthBurst);
            if (tipBurst > 0) tip.Emit(tipBurst);
        }
        lastHeight = h;

        // 빛
        if (glow != null)
        {
            float k = rising ? riseLightIntensity : warning ? warnLightIntensity * pulse * ramp : 0f;
            glow.enabled = k > 0.001f;
            glow.intensity = k;
            glow.transform.localPosition = new Vector3(0f, rising ? Mathf.Min(h * 0.5f, 1.5f) : 0.3f, 0f);
        }
    }

    private void DrawJet(float length, float warn, float a)
    {
        float w = Width();
        if (!Mathf.Approximately(length, builtLength) || !Mathf.Approximately(w, builtWidth)) RebuildMesh(w, length);
        jetRenderer.enabled = true;
        jetRenderer.sortingLayerName = sortingLayer;
        jetRenderer.sortingOrder = sortingOrder;
        jetRenderer.GetPropertyBlock(block);
        block.SetFloat("_Width", w);
        block.SetFloat("_Length", length);
        block.SetFloat("_Alpha", a);
        block.SetFloat("_Warn", warn);
        block.SetFloat("_Speed", flowSpeed);
        block.SetFloat("_BandEvery", bandEvery);
        block.SetFloat("_BandStrength", bandStrength);
        block.SetFloat("_MouthNarrow", mouthNarrow);
        block.SetColor("_BodyColor", bodyColor);
        block.SetColor("_DeepColor", deepColor);
        block.SetColor("_EdgeColor", edgeColor);
        block.SetColor("_FoamColor", foamColor);
        jetRenderer.SetPropertyBlock(block);
    }

    // 입구(0)에서 물줄기 방향(물체의 위)으로 length칸. uv.y = 입구에서 간 칸
    private void RebuildMesh(float w, float length)
    {
        builtLength = length; builtWidth = w;
        float hw = w * 0.5f;
        mesh.Clear();
        mesh.vertices = new[] { new Vector3(-hw, 0f), new Vector3(hw, 0f), new Vector3(-hw, length), new Vector3(hw, length) };
        mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, length), new Vector2(1f, length) };
        mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        mesh.RecalculateBounds();
    }

    private static void SetRate(ParticleSystem ps, float rate)
    {
        var em = ps.emission;
        if (!Mathf.Approximately(em.rateOverTime.constant, rate)) em.rateOverTime = rate;
    }

    private Bounds PillarBounds()
    {
        Vector3 a = transform.position;
        Vector3 b = transform.TransformPoint(new Vector3(0f, pillar.height, 0f));
        var bounds = new Bounds(a, new Vector3(Width() + 1f, 1f, 0f));
        bounds.Encapsulate(b);
        return bounds;
    }

    private void Sleep()
    {
        jetRenderer.enabled = false;
        if (glow != null) glow.enabled = false;
        drops.Pause(); mouth.Pause(); tip.Pause();
    }

    private void Wake()
    {
        drops.Play(); mouth.Play(); tip.Play();
    }
}
