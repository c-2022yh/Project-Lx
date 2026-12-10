using UnityEngine;

/// <summary>
/// 옆에서 본 폭포. 이 물체 자리(위 가운데 = 천장 밑면)에서 height칸 아래(수면)까지 width칸 폭으로 그린다.
/// 그리기는 "ProjectLx/Waterfall" 셰이더: 반투명 몸통, 흐르는 물줄기 결, 내려오는 하얀 물결 띠, 아래 물보라.
/// 아래에 물(WaterSurface)이 있으면 떨어지는 자리에서 두 겹 파장이 계속 퍼진다 (WaterFx.Ripple).
/// 폭·길이·진하기는 인스펙터에서 바로 바꿀 수 있다. 그림 파일은 쓰지 않는다.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class Waterfall : MonoBehaviour
{
    [Min(0.3f)] public float width = 3f;
    [Min(0.5f)] public float height = 20f;
    [Range(0f, 1f)] public float alpha = 1f;
    [Tooltip("흐르는 빠르기 (칸/초)")]
    public float speed = 5f;
    public Color bodyColor = new Color(0.55f, 0.9f, 0.88f, 0.42f);
    public Color foamColor = new Color(0.95f, 1f, 1f, 1f);
    public string sortingLayer = "BackGround";
    public int sortingOrder = 56;

    [Header("떨어지는 자리 파장")]
    public bool ripples = true;
    [Tooltip("파장 간격 (초)")]
    public float rippleInterval = 0.9f;

    private Mesh mesh;
    private MeshRenderer mr;
    private MaterialPropertyBlock block;
    private float builtW = -1f, builtH = -1f, nextRipple;
    private WaterFx fx;
    private bool searched;

    private void OnEnable() { Build(); }

    private void OnDisable()
    {
        if (mesh != null) { if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh); mesh = null; }
    }

    private void Build()
    {
        mr = GetComponent<MeshRenderer>();
        if (mr.sharedMaterial == null)
        {
            Shader sh = Shader.Find("ProjectLx/Waterfall");
            if (sh != null) mr.sharedMaterial = new Material(sh) { name = "폭포", hideFlags = HideFlags.DontSave };
        }
        if (mesh == null) mesh = new Mesh { name = "폭포", hideFlags = HideFlags.DontSave };
        float hw = width * 0.5f;
        mesh.Clear();
        mesh.vertices = new[] { new Vector3(-hw, 0f), new Vector3(hw, 0f), new Vector3(-hw, -height), new Vector3(hw, -height) };
        mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, height), new Vector2(1f, height) };
        mesh.triangles = new[] { 0, 1, 2, 2, 1, 3 };
        mesh.RecalculateBounds();
        GetComponent<MeshFilter>().sharedMesh = mesh;
        builtW = width; builtH = height;
        Apply();
    }

    private void Apply()
    {
        mr.sortingLayerName = sortingLayer;
        mr.sortingOrder = sortingOrder;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        block ??= new MaterialPropertyBlock();
        mr.GetPropertyBlock(block);
        block.SetFloat("_Width", width);
        block.SetFloat("_Height", height);
        block.SetFloat("_Alpha", alpha);
        block.SetFloat("_Speed", speed);
        block.SetColor("_BodyColor", bodyColor);
        block.SetColor("_DeepColor", new Color(bodyColor.r * 0.4f, bodyColor.g * 0.62f, bodyColor.b * 0.7f, Mathf.Min(1f, bodyColor.a + 0.13f)));
        block.SetColor("_FoamColor", foamColor);
        mr.SetPropertyBlock(block);
    }

    private void OnValidate() { builtW = -1f; }

    private void Update()
    {
        if (mesh == null || builtW != width || builtH != height) Build();
        else Apply();

        if (!Application.isPlaying || !ripples) return;
        if (!searched) { searched = true; fx = FindWater(); }
        if (fx == null || !mr.isVisible || Time.time < nextRipple) return;
        nextRipple = Time.time + rippleInterval * Random.Range(0.8f, 1.2f);
        float x = transform.position.x + Random.Range(-0.3f, 0.3f) * width;
        fx.Ripple(x, Mathf.Clamp(width * 0.55f, 0.6f, 2.2f), 1.4f, 0.28f * alpha);
    }

    // 폭포 아래 끝 바로 근처 수면
    private WaterFx FindWater()
    {
        Vector3 bottom = transform.position + Vector3.down * height;
        foreach (WaterSurface s in FindObjectsByType<WaterSurface>(FindObjectsSortMode.None))
        {
            if (!s.Contains(bottom.x)) continue;
            if (Mathf.Abs(s.transform.position.y - bottom.y) > 1.5f) continue;
            return s.GetComponent<WaterFx>();
        }
        return null;
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.6f, 1f, 1f, 0.6f);
        Gizmos.DrawWireCube(transform.position + Vector3.down * height * 0.5f, new Vector3(width, height, 0f));
    }
#endif
}
