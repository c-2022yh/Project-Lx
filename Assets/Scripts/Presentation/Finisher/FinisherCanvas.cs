using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 막타 연출용 "캔버스". HTML 시안처럼 매 프레임 처음부터 다시 그린다.
/// 시안의 빛은 모두 더하기(globalCompositeOperation = 'lighter')로 섞으니 그리는 순서가 상관없어서,
/// 그림(텍스처)마다 메시 하나에 모아 한 번에 그린다.
///
///   Begin() → Glow / Line / Ring / Poly / Rect ... → End()
///
/// 좌표는 시안과 같게 "가운데(적이 맞은 자리)에서 떨어진 거리, y는 아래로 +"로 받는다.
/// 각도도 시안처럼 화면에서 시계 방향 +. 월드로 바꿀 때 y와 각도를 뒤집는다.
/// 알파는 시안 값을 그대로 받는다 (셰이더 _AlphaPow 2.2와 함께 sRGB 더하기처럼 보이게 맞춘다).
/// </summary>
public sealed class FinisherCanvas
{
    private sealed class Batch
    {
        public GameObject go;
        public Mesh mesh;
        public MeshRenderer mr;
        public readonly List<Vector3> v = new List<Vector3>();
        public readonly List<Vector2> uv = new List<Vector2>();
        public readonly List<Color> col = new List<Color>();
        public readonly List<int> idx = new List<int>();
        public bool used;
    }

    private readonly Dictionary<Texture, Batch> batches = new Dictionary<Texture, Batch>();
    private readonly Material material;
    private readonly string sortingLayer;
    private readonly int sortingOrder;
    private readonly Transform parent;
    private readonly MaterialPropertyBlock mpb = new MaterialPropertyBlock();
    private static readonly int MainTex = Shader.PropertyToID("_MainTex");

    /// <summary>가운데 (월드)</summary>
    public Vector3 Center;

    public FinisherCanvas(Material additiveMaterial, string sortingLayer, int sortingOrder, Transform parent = null)
    {
        material = additiveMaterial;
        this.sortingLayer = sortingLayer;
        this.sortingOrder = sortingOrder;
        this.parent = parent;
    }

    public void Begin()
    {
        foreach (Batch b in batches.Values)
        {
            b.v.Clear(); b.uv.Clear(); b.col.Clear(); b.idx.Clear();
            b.used = false;
        }
    }

    public void End()
    {
        foreach (Batch b in batches.Values)
        {
            if (b.go == null) continue;
            b.mesh.Clear();
            b.mr.enabled = b.used;
            if (!b.used) continue;
            b.mesh.SetVertices(b.v);
            b.mesh.SetUVs(0, b.uv);
            b.mesh.SetColors(b.col);
            b.mesh.SetTriangles(b.idx, 0, false);
            b.mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
        }
    }

    /// <summary>모든 메시를 지운다.</summary>
    public void Dispose()
    {
        foreach (Batch b in batches.Values)
        {
            if (b.mesh != null) Object.Destroy(b.mesh);
            if (b.go != null) Object.Destroy(b.go);
        }
        batches.Clear();
    }

    // ───────────────────────── 그리기 ─────────────────────────

    /// <summary>시안 glow(s, x, y, w, h, a, rot): 그림 하나를 w×h로, 가운데 (x, y)에, rot만큼 돌려 그린다.</summary>
    public void Glow(Texture tex, float x, float y, float w, float h, float a, float rot = 0f)
    {
        if (tex == null || a <= 0f || w <= 0f || h <= 0f) return;
        Quad(tex, x, y, w, h, rot, Color.white, Mathf.Min(a, 1f), 0f, 0f, 1f, 1f);
    }

    /// <summary>두께 w, 색 c, 진하기 a인 선 (양 끝을 두께의 반만큼 늘려 둥근 끝처럼).</summary>
    public void Line(float x0, float y0, float x1, float y1, float w, Color c, float a)
    {
        if (a <= 0f || w <= 0f) return;
        float dx = x1 - x0, dy = y1 - y0;
        float len = Mathf.Sqrt(dx * dx + dy * dy);
        float rot = len > 1e-6f ? Mathf.Atan2(dy, dx) : 0f;
        Quad(FinisherSprites.Line, (x0 + x1) * 0.5f, (y0 + y1) * 0.5f, len + w, w, rot, c, Mathf.Min(a, 1f), 0f, 0f, 1f, 1f);
    }

    /// <summary>시안의 arc 선 긋기: 반지름 r, 두께 w인 원.</summary>
    public void Ring(float cx, float cy, float r, float w, Color c, float a, int segments = 96)
    {
        if (a <= 0f || w <= 0f || r <= 0f) return;
        Batch b = Get(FinisherSprites.Line);
        Color vc = VertexColor(c, Mathf.Min(a, 1f));
        float ri = Mathf.Max(0f, r - w * 0.5f), ro = r + w * 0.5f;
        int start = b.v.Count;
        for (int i = 0; i <= segments; i++)
        {
            float ang = i * Mathf.PI * 2f / segments;
            float cs = Mathf.Cos(ang), sn = Mathf.Sin(ang);
            b.v.Add(World(cx + cs * ri, cy + sn * ri));
            b.v.Add(World(cx + cs * ro, cy + sn * ro));
            float u = (float)i / segments;
            b.uv.Add(new Vector2(u, 0f)); b.uv.Add(new Vector2(u, 1f));
            b.col.Add(vc); b.col.Add(vc);
        }
        for (int i = 0; i < segments; i++)
        {
            int k = start + i * 2;
            b.idx.Add(k); b.idx.Add(k + 1); b.idx.Add(k + 3);
            b.idx.Add(k); b.idx.Add(k + 3); b.idx.Add(k + 2);
        }
        b.used = true;
    }

    /// <summary>볼록 다각형을 꽉 채운다 (시안의 path fill). 점은 가운데 기준이 아니라 (ox, oy)에서 rot만큼 돌린 자리.</summary>
    public void Poly(IReadOnlyList<Vector2> pts, float ox, float oy, float rot, Color c, float a)
    {
        if (a <= 0f || pts == null || pts.Count < 3) return;
        Batch b = Get(FinisherSprites.Line);
        Color vc = VertexColor(c, Mathf.Min(a, 1f));
        float cs = Mathf.Cos(rot), sn = Mathf.Sin(rot);
        int start = b.v.Count;
        for (int i = 0; i < pts.Count; i++)
        {
            Vector2 p = pts[i];
            b.v.Add(World(ox + p.x * cs - p.y * sn, oy + p.x * sn + p.y * cs));
            b.uv.Add(new Vector2(0.5f, 0.5f));
            b.col.Add(vc);
        }
        for (int i = 1; i < pts.Count - 1; i++) { b.idx.Add(start); b.idx.Add(start + i); b.idx.Add(start + i + 1); }
        b.used = true;
    }

    /// <summary>가운데 (x, y)의 w×h 꽉 찬 사각형 (화면 섬광).</summary>
    public void Rect(float x, float y, float w, float h, Color c, float a)
    {
        if (a <= 0f) return;
        Quad(FinisherSprites.Line, x, y, w, h, 0f, c, Mathf.Min(a, 1f), 0f, 0.5f, 1f, 0.5f);
    }

    // ───────────────────────── 속 ─────────────────────────

    private void Quad(Texture tex, float x, float y, float w, float h, float rot, Color c, float a, float u0, float v0, float u1, float v1)
    {
        Batch b = Get(tex);
        float cs = Mathf.Cos(rot), sn = Mathf.Sin(rot);
        float hx = w * 0.5f, hy = h * 0.5f;
        // 시안 좌표(y 아래로 +)에서 네 모서리: 왼위, 오위, 오아래, 왼아래. 텍스처 v는 위가 1.
        int start = b.v.Count;
        AddCorner(b, x, y, -hx, -hy, cs, sn); b.uv.Add(new Vector2(u0, v1));
        AddCorner(b, x, y, hx, -hy, cs, sn); b.uv.Add(new Vector2(u1, v1));
        AddCorner(b, x, y, hx, hy, cs, sn); b.uv.Add(new Vector2(u1, v0));
        AddCorner(b, x, y, -hx, hy, cs, sn); b.uv.Add(new Vector2(u0, v0));
        Color vc = VertexColor(c, a);
        b.col.Add(vc); b.col.Add(vc); b.col.Add(vc); b.col.Add(vc);
        b.idx.Add(start); b.idx.Add(start + 1); b.idx.Add(start + 2);
        b.idx.Add(start); b.idx.Add(start + 2); b.idx.Add(start + 3);
        b.used = true;
    }

    private void AddCorner(Batch b, float x, float y, float lx, float ly, float cs, float sn)
    {
        b.v.Add(World(x + lx * cs - ly * sn, y + lx * sn + ly * cs));
    }

    /// <summary>시안 좌표 → 메시 로컬 좌표 (메시는 Center에 놓인다).</summary>
    private static Vector3 World(float x, float y) => new Vector3(x, -y, 0f);

    /// <summary>정점 색은 Linear로 바꿔 넣는다. 알파는 셰이더에서 그림 알파와 함께 2.2제곱한다.</summary>
    private static Color VertexColor(Color c, float a)
    {
        Color lin = QualitySettings.activeColorSpace == ColorSpace.Linear ? c.linear : c;
        lin.a = Mathf.Pow(Mathf.Clamp01(a), 2.2f);
        return lin;
    }

    private Batch Get(Texture tex)
    {
        if (batches.TryGetValue(tex, out Batch b) && b.go != null)
        {
            b.go.transform.position = Center;
            return b;
        }
        b = new Batch();
        b.go = new GameObject("막타_캔버스_" + tex.name);
        if (parent != null) b.go.transform.SetParent(parent, false);
        b.go.transform.position = Center;
        b.mesh = new Mesh { name = "FinisherCanvas" };
        b.mesh.MarkDynamic();
        b.go.AddComponent<MeshFilter>().sharedMesh = b.mesh;
        b.mr = b.go.AddComponent<MeshRenderer>();
        b.mr.sharedMaterial = material;
        b.mr.sortingLayerName = sortingLayer;
        b.mr.sortingOrder = sortingOrder;
        b.mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        b.mr.receiveShadows = false;
        mpb.Clear();
        mpb.SetTexture(MainTex, tex);
        b.mr.SetPropertyBlock(mpb);
        batches[tex] = b;
        return b;
    }
}
