using UnityEngine;

/// <summary>
/// 물보라 상승 구간 보이는 것 (SprayUpdraft 옆에 붙인다). 구간 크기는 같은 물체의 BoxCollider2D를 따른다.
///   바람 선: 아래에서 위로 빠르게 지나가는 길게 늘어난 하얀 입자 ("ProjectLx/WaterParticle")
///   안개: 위로 빨려 올라가는 옅은 안개 판 ("ProjectLx/UpdraftMist"). 에디터에서도 보인다.
///   플레이어가 들어오는 순간 몸 둘레로 바람 선이 한 번 휙 지나간다.
/// 그림 파일은 쓰지 않는다. 화면 밖에 있으면 입자 · 안개를 멈춘다.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(BoxCollider2D))]
[DisallowMultipleComponent]
public class SprayUpdraftFx : MonoBehaviour
{
    [Header("바람 선 (길게 늘어난 입자)")]
    [Min(0f)] public float windRate = 40f;
    [Min(1)] public int windMax = 220;
    [Tooltip("올라가는 빠르기 (칸/초)")]
    public Vector2 windSpeed = new Vector2(16f, 26f);
    [Tooltip("선 굵기 (칸)")]
    public Vector2 windThickness = new Vector2(0.03f, 0.07f);
    [Tooltip("선 길이 = 빠르기 × 이 값 (칸)")]
    [Min(0f)] public float windStretch = 0.1f;
    public Color windColor = new Color(1f, 1f, 1f, 0.5f);
    [Tooltip("좌우로 살짝 흔들리는 정도")]
    [Min(0f)] public float windSway = 0.4f;
    [Tooltip("양옆 가장자리 몇 칸은 비워 둔다 (벽에 붙어 보이지 않게)")]
    [Min(0f)] public float windInset = 0.5f;
    public string windSortingLayer = "Effects";
    public int windSortingOrder = 2;

    [Header("들어올 때 한 번 휙")]
    [Min(0)] public int entryBurst = 14;
    [Tooltip("휙 지나가는 바람 선 빠르기 (칸/초)")]
    [Min(0f)] public float entryBurstSpeed = 32f;
    [Tooltip("플레이어 둘레 몇 칸에 뿌릴지")]
    [Min(0f)] public float entryBurstRadius = 1.2f;

    [Header("안개")]
    public bool showMist = true;
    public Color mistColor = new Color(0.9f, 0.97f, 1f, 0.14f);
    [Range(0f, 1f)] public float mistAlpha = 1f;
    [Tooltip("올라가는 빠르기 (칸/초)")]
    public float mistSpeed = 7f;
    [Tooltip("안개 덩어리 크기 (칸)")]
    [Min(0.1f)] public float mistScale = 3f;
    [Tooltip("양옆 흐림 (칸)")]
    [Min(0f)] public float mistSideFade = 4f;
    [Tooltip("아래쪽(물보라가 피는 곳)을 얼마나 더 진하게")]
    [Range(0f, 2f)] public float mistBottomBoost = 0.6f;
    [Tooltip("플레이어 뒤에 깔리도록 뒤쪽 효과 층에 둔다")]
    public string mistSortingLayer = "Effects_Back";
    public int mistSortingOrder = 2;

    [Header("셰이더 (비우면 이름으로 찾는다. 빌드용으로 넣어 두는 걸 권한다)")]
    public Shader particleShader;
    public Shader mistShader;

    [Header("성능")]
    [Tooltip("화면 밖 몇 칸까지는 계속 움직일지")]
    [Min(0f)] public float offscreenMargin = 4f;

    private const string MistName = "물보라 안개 (코드)";
    private const string WindName = "바람 선 (코드)";

    private BoxCollider2D box;
    private SprayUpdraft updraft;
    private MeshRenderer mistRenderer;
    private Mesh mistMesh;
    private Material mistMat, particleMat;
    private MaterialPropertyBlock block;
    private ParticleSystem wind;
    private Vector2 builtSize = new Vector2(-1f, -1f), builtOffset;
    private bool wasVisible = true;

    private void OnEnable()
    {
        box = GetComponent<BoxCollider2D>();
        updraft = GetComponent<SprayUpdraft>();
        block ??= new MaterialPropertyBlock();
        BuildMist();
        if (Application.isPlaying)
        {
            BuildWind();
            if (updraft != null) updraft.Entered += OnEntered;
        }
    }

    private void OnDisable()
    {
        if (updraft != null) updraft.Entered -= OnEntered;
        if (mistRenderer != null) mistRenderer.gameObject.SetActive(false);
        if (mistMesh != null) { Kill(mistMesh); mistMesh = null; }
        if (mistMat != null) { Kill(mistMat); mistMat = null; }
        if (particleMat != null) { Kill(particleMat); particleMat = null; }
        if (wind != null) { Kill(wind.gameObject); wind = null; }
        builtSize = new Vector2(-1f, -1f);
    }

    private static void Kill(Object o)
    {
        if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
    }

    private void OnValidate()
    {
        builtSize = new Vector2(-1f, -1f);   // 다음 프레임에 다시 맞춘다
    }

    // ───────────────────────── 안개 ─────────────────────────

    private void BuildMist()
    {
        // 안개 판은 자식 물체에 둔다 (저장하지 않고 늘 코드로 다시 만든다)
        Transform child = transform.Find(MistName);
        if (child == null)
        {
            child = new GameObject(MistName, typeof(MeshFilter), typeof(MeshRenderer)).transform;
            child.SetParent(transform, false);
            child.gameObject.hideFlags = HideFlags.DontSave;
        }
        child.gameObject.SetActive(true);
        mistRenderer = child.GetComponent<MeshRenderer>();
        mistRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mistRenderer.receiveShadows = false;
        if (mistShader == null) mistShader = Shader.Find("ProjectLx/UpdraftMist");
        if (mistMat == null && mistShader != null) mistMat = new Material(mistShader) { name = "물보라 안개 (코드)", hideFlags = HideFlags.DontSave };
        mistRenderer.sharedMaterial = mistMat;
        if (mistMesh == null) mistMesh = new Mesh { name = "물보라 안개", hideFlags = HideFlags.DontSave };
        child.GetComponent<MeshFilter>().sharedMesh = mistMesh;
    }

    private void RebuildMist()
    {
        Vector2 size = box.size, off = box.offset;
        builtSize = size; builtOffset = off;
        Vector2 min = off - size * 0.5f;
        mistMesh.Clear();
        mistMesh.vertices = new[] { (Vector3)min, new Vector3(min.x + size.x, min.y), new Vector3(min.x + size.x, min.y + size.y), new Vector3(min.x, min.y + size.y) };
        mistMesh.uv = new[] { Vector2.zero, new Vector2(size.x, 0f), size, new Vector2(0f, size.y) };   // 칸 단위
        mistMesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        mistMesh.RecalculateBounds();
        if (wind != null) ShapeWind();
    }

    private void ApplyMist()
    {
        mistRenderer.enabled = showMist;
        if (!showMist) return;
        mistRenderer.sortingLayerName = mistSortingLayer;
        mistRenderer.sortingOrder = mistSortingOrder;
        mistRenderer.GetPropertyBlock(block);
        block.SetColor("_Color", mistColor);
        block.SetFloat("_Alpha", mistAlpha);
        block.SetFloat("_Speed", mistSpeed);
        block.SetFloat("_Scale", mistScale);
        block.SetFloat("_Width", builtSize.x);
        block.SetFloat("_Height", builtSize.y);
        block.SetFloat("_SideFade", mistSideFade);
        block.SetFloat("_BottomBoost", mistBottomBoost);
        mistRenderer.SetPropertyBlock(block);
    }

    // ───────────────────────── 바람 선 ─────────────────────────

    private void BuildWind()
    {
        if (wind != null) return;
        var go = new GameObject(WindName);
        go.transform.SetParent(transform, false);
        wind = go.AddComponent<ParticleSystem>();
        wind.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = wind.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var sh = wind.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.rotation = new Vector3(-90f, 0f, 0f);   // 위로 쏜다
        var col = wind.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0f, 0.08f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });   // 막 생긴 선의 꼬리가 구간 아래로 보이지 않게 늦게 나타난다
        col.color = g;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.lengthScale = 1f;
        if (particleShader == null) particleShader = Shader.Find("ProjectLx/WaterParticle");
        if (particleMat == null && particleShader != null)
        {
            particleMat = new Material(particleShader) { name = "바람 선 (코드)" };
            particleMat.SetFloat("_Softness", 0.9f);
            particleMat.SetFloat("_Core", 0.2f);
        }
        r.sharedMaterial = particleMat;
        ConfigureWind();
        wind.Play();
    }

    private void ShapeWind()
    {
        Vector2 size = box.size, off = box.offset;
        var sh = wind.shape;
        sh.position = new Vector3(off.x, off.y - size.y * 0.5f, 0f);   // 구간 바닥
        sh.scale = new Vector3(Mathf.Max(0.1f, size.x - windInset * 2f), 0.1f, 0.1f);
        var main = wind.main;
        float avg = Mathf.Max(1f, (windSpeed.x + windSpeed.y) * 0.5f);
        main.startLifetime = new ParticleSystem.MinMaxCurve(size.y / Mathf.Max(1f, windSpeed.y), size.y / avg);   // 꼭대기쯤에서 사라진다
    }

    private void ConfigureWind()
    {
        if (wind == null) return;
        var main = wind.main;
        main.maxParticles = windMax;
        main.startSpeed = new ParticleSystem.MinMaxCurve(windSpeed.x, windSpeed.y);
        main.startSize = new ParticleSystem.MinMaxCurve(windThickness.x, windThickness.y);
        main.startColor = windColor;
        var em = wind.emission; em.rateOverTime = windRate;
        var noise = wind.noise;
        noise.enabled = windSway > 0f;
        noise.strengthX = windSway; noise.strengthY = 0f; noise.separateAxes = true;
        noise.frequency = 0.4f; noise.scrollSpeed = 0.6f;
        var r = wind.GetComponent<ParticleSystemRenderer>();
        r.velocityScale = windStretch;
        r.sortingLayerName = windSortingLayer;
        r.sortingOrder = windSortingOrder;
        ShapeWind();
    }

    private void OnEntered(Vector2 at)
    {
        if (wind == null || entryBurst <= 0 || !wasVisible) return;
        var ep = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        for (int i = 0; i < entryBurst; i++)
        {
            Vector2 p = at + new Vector2(Random.Range(-1f, 1f) * entryBurstRadius, Random.Range(-1.5f, 0.5f) * entryBurstRadius);
            ep.position = p;
            ep.velocity = new Vector3(Random.Range(-0.4f, 0.4f), entryBurstSpeed * Random.Range(0.8f, 1.15f), 0f);
            ep.startLifetime = Random.Range(0.25f, 0.45f);
            ep.startSize = Random.Range(windThickness.x, windThickness.y) * 1.2f;
            Color c = windColor; c.a = Mathf.Min(1f, c.a * 1.5f);
            ep.startColor = c;
            wind.Emit(ep, 1);
        }
    }

    // ───────────────────────── 매 프레임 ─────────────────────────

    private void LateUpdate()
    {
        if (box == null || mistMesh == null || mistRenderer == null) return;
        if (builtSize != box.size || builtOffset != box.offset)
        {
            RebuildMist();
            if (wind != null) ConfigureWind();
        }

        if (Application.isPlaying)
        {
            bool visible = OnScreen.Check(box.bounds, offscreenMargin);
            if (visible != wasVisible)
            {
                wasVisible = visible;
                if (wind != null) { if (visible) wind.Play(); else wind.Pause(); }
            }
            if (!visible) { mistRenderer.enabled = false; return; }
        }
        ApplyMist();
    }
}
