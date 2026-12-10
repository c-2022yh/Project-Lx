using UnityEngine;

/// <summary>
/// 물안개 판. 물 위나 폭포 아래에 낮게 깔려 천천히 흐르는 뽀얀 안개를 그린다 ("ProjectLx/Water Mist" 셰이더).
/// 물체 위치 = 안개 판 왼쪽 아래. WaterSurface와 같이 붙이면 폭을 물에 맞추고 수면 조금 아래에서 시작한다.
/// 혼자 붙여도 된다 (폭포 아래 등). 에디터에서도 보인다.
/// </summary>
[ExecuteAlways]
public class WaterMist : MonoBehaviour
{
    [Tooltip("WaterSurface가 같이 있으면 그 폭을 쓴다")]
    [Min(0.5f)] public float width = 10f;
    [Min(0.2f)] public float height = 1.8f;
    [Tooltip("수면 아래로 얼마나 내려서 시작할지 (칸)")]
    public float sink = 0.3f;
    public Color color = new Color(0.86f, 0.96f, 0.95f, 0.42f);
    [Tooltip("안개 재질 (없으면 셰이더로 만든다)")]
    public Material material;
    public string sortingLayer = "GroundCover";
    [Tooltip("물 몸통보다 앞에 그려서 캐릭터 발치를 살짝 덮는다")]
    public int sortingOrder = 6;

    private MeshRenderer mr;
    private Mesh mesh;
    private Material instance;
    private float builtW, builtH, builtSink;
    private Color builtColor;

    private void OnEnable() => Build();

    private void OnDisable()
    {
        if (mr != null) mr.gameObject.SetActive(false);
        if (mesh != null) { if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh); mesh = null; }
        if (instance != null) { if (Application.isPlaying) Destroy(instance); else DestroyImmediate(instance); instance = null; }
    }

    private void Update()
    {
        float w = Width();
        if (mesh == null || w != builtW || height != builtH || sink != builtSink || color != builtColor) Build();
    }

    private float Width()
    {
        var s = GetComponent<WaterSurface>();
        return s != null ? s.width : width;
    }

    private void Build()
    {
        float w = Width();
        builtW = w; builtH = height; builtSink = sink; builtColor = color;

        // 안개 판은 자식 물체에 둔다 (WaterSurface의 메시와 따로)
        if (mr == null)
        {
            Transform child = transform.Find("물안개");
            if (child == null)
            {
                child = new GameObject("물안개").transform;
                child.SetParent(transform, false);
                child.gameObject.hideFlags = HideFlags.DontSave;
            }
            child.gameObject.SetActive(true);
            mr = child.GetComponent<MeshRenderer>();
            if (mr == null) mr = child.gameObject.AddComponent<MeshRenderer>();
            if (child.GetComponent<MeshFilter>() == null) child.gameObject.AddComponent<MeshFilter>();
        }
        mr.gameObject.SetActive(true);
        mr.transform.localPosition = new Vector3(0f, -sink, 0f);

        if (mesh == null) { mesh = new Mesh { name = "물안개", hideFlags = HideFlags.DontSave }; }
        mesh.Clear();
        mesh.vertices = new[] { new Vector3(0, 0), new Vector3(w, 0), new Vector3(w, height), new Vector3(0, height) };
        mesh.uv = new[] { new Vector2(0, 0), new Vector2(w, 0), new Vector2(w, 1), new Vector2(0, 1) };
        mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        mesh.RecalculateBounds();
        mr.GetComponent<MeshFilter>().sharedMesh = mesh;

        if (instance == null)
        {
            Material baseMat = material;
            if (baseMat == null)
            {
                Shader sh = Shader.Find("ProjectLx/Water Mist");
                if (sh == null) return;
                baseMat = new Material(sh);
            }
            instance = new Material(baseMat) { name = "물안개 (" + name + ")", hideFlags = HideFlags.DontSave };
        }
        instance.SetColor("_Color", color);
        instance.SetFloat("_Width", w);
        instance.SetFloat("_Height", height);
        mr.sharedMaterial = instance;
        mr.sortingLayerName = sortingLayer;
        mr.sortingOrder = sortingOrder;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }
}
