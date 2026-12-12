using UnityEngine;

/// <summary>
/// 잔잔한 물의 몸통과 출렁임. 물이 곧 바닥이다: 수면 = 땅 윗면에 두면 캐릭터가 수면 위에 서고, 아래는 물로 보인다.
/// 옆에서 본 물을 메시 한 장으로 그리고, 수면을 가는 기둥(용수철)들로 나눠
/// 한 곳을 누르면 물결이 양옆으로 퍼져 나가게 한다.
///
///   물체 위치 = 수면 왼쪽 끝 (가만히 있을 때의 수면 높이)
///   width · depth = 칸 단위 폭과 깊이
///
/// 그리는 법은 "ProjectLx/Water Body" 셰이더가 맡는다 (수면 선, 빛 번짐, 깊이색, 빛 무늬).
/// 밟았을 때의 물결 고리·물방울은 WaterFx, 누가 밟는지는 WaterWading이 맡는다 (같은 물체에 함께 붙인다).
/// 에디터에서도 모양이 보이도록 메시는 항상 만들고, 출렁임 계산은 플레이 중에만 한다.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class WaterSurface : MonoBehaviour
{
    [Header("크기 (칸)")]
    [Min(0.5f)] public float width = 8f;
    [Min(0.1f)] public float depth = 0.8f;
    [Tooltip("수면 위로 번지는 빛의 높이")]
    [Min(0f)] public float glowHeight = 0.35f;
    [Tooltip("양끝에서 바닥이 수면 쪽으로 올라오는 거리 (칸). 물이 땅에 파인 웅덩이처럼 보인다")]
    [Min(0f)] public float shore = 1.2f;
    [Tooltip("수면 색이 깊은 색으로 바뀌는 깊이 (칸). 0이면 재질 값을 쓴다. 깊은 못은 크게")]
    [Min(0f)] public float colorDepth = 0f;
    [Tooltip("물속 일렁이는 빛 무늬 세기. 음수면 재질 값. 잔잔한 물은 0.05~0.1")]
    public float caustic = -1f;
    [Tooltip("물속 빛줄기 세기. 음수면 재질 값")]
    public float shaft = -1f;

    [Header("출렁임")]
    [Tooltip("수면 기둥 간격. 작을수록 곱다")]
    [Range(0.04f, 0.3f)] public float spacing = 0.08f;
    [Tooltip("제자리로 돌아오려는 힘")]
    public float stiffness = 0.018f;
    [Tooltip("출렁임이 잦아드는 빠르기")]
    public float damping = 0.035f;
    [Tooltip("옆으로 퍼지는 정도 (클수록 물결이 멀리 간다)")]
    [Range(0.05f, 0.45f)] public float spread = 0.28f;
    [Tooltip("물결 최대 높이")]
    public float maxHeight = 0.32f;

    [Header("가만히 있을 때 일렁임")]
    public float idleAmplitude = 0.012f;
    public float idleSpeed = 1.1f;

    [Header("그리기")]
    public string sortingLayer = "GroundCover";
    public int sortingOrder = 4;

    private const float Step = 1f / 60f;

    private float[] height, velocity, left, right;
    private int columns;
    private float accum;
    private Mesh mesh;
    private Vector3[] verts;
    private Color32[] colors;
    private MeshRenderer meshRenderer;
    private MaterialPropertyBlock block;
    private bool dirty = true;
    private float builtWidth, builtDepth, builtSpacing, builtGlow, builtShore, builtColorDepth, builtCaustic, builtShaft;

    public float Width => width;
    public bool IsVisible => meshRenderer != null && meshRenderer.isVisible;

    // ───────────── 바깥에서 부르는 것 ─────────────

    /// <summary>월드 x에서 지금 수면 높이(월드 y).</summary>
    public float SurfaceY(float worldX)
    {
        float lx = worldX - transform.position.x;
        return transform.position.y + DisplayHeight(lx);
    }

    /// <summary>월드 x가 물 폭 안인지.</summary>
    public bool Contains(float worldX, float margin = 0f)
    {
        float lx = worldX - transform.position.x;
        return lx >= -margin && lx <= width + margin;
    }

    /// <summary>
    /// 수면을 누른다(음수) / 들어 올린다(양수). radius 칸 안을 부드럽게.
    /// 예: 발을 디디면 -0.05, 떨어져 첨벙이면 -0.2
    /// </summary>
    public void Push(float worldX, float amount, float radius = 0.35f)
    {
        if (height == null) return;
        float lx = worldX - transform.position.x;
        int c = Mathf.RoundToInt(lx / spacing);
        int r = Mathf.Max(1, Mathf.RoundToInt(radius / spacing));
        for (int i = c - r; i <= c + r; i++)
        {
            if (i < 1 || i >= columns - 1) continue;
            float k = Mathf.Cos((i - c) / (float)r * Mathf.PI * 0.5f);
            velocity[i] += amount * k * k;
        }
    }

    // ───────────── 만들기 ─────────────

    private void OnEnable()
    {
        meshRenderer = GetComponent<MeshRenderer>();
        Rebuild();
    }

    private void OnDisable()
    {
        if (mesh != null)
        {
            if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh);
            mesh = null;
        }
    }

    private void OnValidate() => dirty = true;

    /// <summary>폭·깊이 등을 코드에서 바꾼 뒤 부른다 (인스펙터에서 바꾸면 알아서 다시 만든다).</summary>
    public void Rebuild()
    {
        dirty = false;
        builtWidth = width; builtDepth = depth; builtSpacing = spacing; builtGlow = glowHeight; builtShore = shore; builtColorDepth = colorDepth; builtCaustic = caustic; builtShaft = shaft;
        if (meshRenderer == null) meshRenderer = GetComponent<MeshRenderer>();
        columns = Mathf.Max(3, Mathf.CeilToInt(width / spacing) + 1);
        height = new float[columns];
        velocity = new float[columns];
        left = new float[columns];
        right = new float[columns];
        verts = new Vector3[columns * 3];
        colors = new Color32[columns * 3];

        if (mesh == null)
        {
            mesh = new Mesh { name = "물" };
            mesh.hideFlags = HideFlags.DontSave;
            mesh.MarkDynamic();
        }
        mesh.Clear();

        var uv = new Vector2[columns * 3];
        var tris = new int[(columns - 1) * 12];
        int ti = 0;
        for (int i = 0; i < columns; i++)
        {
            float x = Mathf.Min(i * spacing, width);
            // 0 = 빛 번짐 위끝, 1 = 수면, 2 = 바닥
            uv[i * 3] = new Vector2(x, -glowHeight);
            uv[i * 3 + 1] = new Vector2(x, 0f);
            uv[i * 3 + 2] = new Vector2(x, depth * ShoreDepth(x));
            if (i == columns - 1) break;
            int a = i * 3, b = (i + 1) * 3;
            // 빛 번짐 띠
            tris[ti++] = a; tris[ti++] = b; tris[ti++] = b + 1;
            tris[ti++] = a; tris[ti++] = b + 1; tris[ti++] = a + 1;
            // 물 몸통
            tris[ti++] = a + 1; tris[ti++] = b + 1; tris[ti++] = b + 2;
            tris[ti++] = a + 1; tris[ti++] = b + 2; tris[ti++] = a + 2;
        }
        WriteVertices();
        mesh.vertices = verts;
        mesh.uv = uv;
        mesh.colors32 = colors;
        mesh.triangles = tris;
        mesh.bounds = new Bounds(new Vector3(width * 0.5f, 0f, 0f), new Vector3(width + 1f, (depth + glowHeight + maxHeight) * 2f + 1f, 1f));
        GetComponent<MeshFilter>().sharedMesh = mesh;

        meshRenderer.sortingLayerName = sortingLayer;
        meshRenderer.sortingOrder = sortingOrder;
        meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;
        block ??= new MaterialPropertyBlock();
        meshRenderer.GetPropertyBlock(block);
        block.SetFloat("_Width", width);
        block.SetFloat("_GlowHeight", glowHeight);
        if (colorDepth > 0f) block.SetFloat("_Depth", colorDepth);
        if (caustic >= 0f) block.SetFloat("_CausticStrength", caustic);
        if (shaft >= 0f) block.SetFloat("_ShaftStrength", shaft);
        meshRenderer.SetPropertyBlock(block);
    }

    // ───────────── 매 프레임 ─────────────

    private void Update()
    {
        if (dirty || mesh == null || height == null || builtWidth != width || builtDepth != depth || builtSpacing != spacing
            || builtGlow != glowHeight || builtShore != shore || builtColorDepth != colorDepth || builtCaustic != caustic || builtShaft != shaft) Rebuild();
        if (!Application.isPlaying) return;

        accum = Mathf.Min(accum + Time.deltaTime, Step * 4f);
        while (accum >= Step)
        {
            Simulate();
            accum -= Step;
        }
        if (IsVisible) Upload();
    }

    private void Simulate()
    {
        for (int i = 1; i < columns - 1; i++)
        {
            float a = -stiffness * height[i] - damping * velocity[i];
            velocity[i] += a;
            height[i] = Mathf.Clamp(height[i] + velocity[i], -maxHeight, maxHeight);
        }

        // 이웃 기둥끼리 당겨서 물결이 옆으로 퍼지게 (여러 번 돌수록 빨리 퍼진다)
        for (int pass = 0; pass < 4; pass++)
        {
            for (int i = 1; i < columns - 1; i++)
            {
                left[i] = spread * (height[i] - height[i - 1]);
                right[i] = spread * (height[i] - height[i + 1]);
            }
            for (int i = 1; i < columns - 1; i++)
            {
                if (i > 1) { velocity[i - 1] += left[i]; height[i - 1] += left[i]; }
                if (i < columns - 2) { velocity[i + 1] += right[i]; height[i + 1] += right[i]; }
            }
        }
    }

    private float DisplayHeight(float lx)
    {
        float idle = 0f;
        if (idleAmplitude > 0f)
        {
            float t = (Application.isPlaying ? Time.time : 0f) * idleSpeed;
            idle = idleAmplitude * (Mathf.Sin(lx * 1.3f + t) + 0.6f * Mathf.Sin(lx * 2.9f - t * 1.6f + 1.7f));
        }
        if (height == null) return idle;
        float f = Mathf.Clamp(lx / spacing, 0f, columns - 1.001f);
        int i = (int)f;
        float h = Mathf.Lerp(height[i], height[Mathf.Min(i + 1, columns - 1)], f - i);
        // 양끝은 땅에 닿으니 덜 움직인다
        float edge = Mathf.Clamp01(Mathf.Min(lx, width - lx) / 0.6f);
        return (h + idle) * edge;
    }

    // 0(양끝) → 1(안쪽). 바닥이 둥글게 올라와 렌즈 모양 웅덩이가 된다
    private float ShoreDepth(float lx)
    {
        if (shore <= 0f) return 1f;
        float k = Mathf.Clamp01(Mathf.Min(lx, width - lx) / shore);
        return Mathf.Max(0.08f, Mathf.Sqrt(k * (2f - k)));
    }

    private void Upload()
    {
        WriteVertices();
        mesh.vertices = verts;
        mesh.colors32 = colors;
    }

    private void WriteVertices()
    {
        for (int i = 0; i < columns; i++)
        {
            float x = Mathf.Min(i * spacing, width);
            float h = DisplayHeight(x);
            verts[i * 3] = new Vector3(x, h + glowHeight, 0f);
            verts[i * 3 + 1] = new Vector3(x, h, 0f);
            verts[i * 3 + 2] = new Vector3(x, -depth * ShoreDepth(x), 0f);
            // 물마루(높이 올라간 곳·빨리 움직이는 곳)를 더 밝게
            float crest = height != null ? Mathf.Clamp01(Mathf.Abs(height[i]) * 9f + Mathf.Abs(velocity[i]) * 25f) : 0f;
            byte b = (byte)(crest * 255f);
            Color32 col = new Color32(b, 0, 0, 255);
            colors[i * 3] = col;
            colors[i * 3 + 1] = col;
            colors[i * 3 + 2] = new Color32(0, 0, 0, 255);
        }
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.4f, 0.9f, 1f, 0.8f);
        Vector3 p = transform.position;
        Gizmos.DrawWireCube(p + new Vector3(width * 0.5f, -depth * 0.5f, 0f), new Vector3(width, depth, 0f));
    }
#endif
}
