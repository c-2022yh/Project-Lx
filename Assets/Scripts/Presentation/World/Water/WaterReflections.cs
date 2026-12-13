using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 물에 물체가 살짝 비치게 한다. WaterSurface와 같은 물체에 붙인다.
///   - 물 위에 서 있는 물건(바위·연꽃·기둥 등): 시작할 때 한 번 찾아 둔다
///   - 움직이는 몸(플레이어·적): 매 프레임 물 위 상자에서 찾는다
/// 찾은 그림마다 "거울 조각"을 하나 두고, 그 그림을 수면 기준으로 뒤집어 따라 그린다 (애니메이션도 그대로 따라감).
/// 그리기는 "ProjectLx/Water Reflection" 셰이더: 수면 아래로 갈수록 흐려지고 가로로 살짝 일렁인다.
/// 원래 물체·플레이어 코드는 건드리지 않는다.
/// </summary>
[RequireComponent(typeof(WaterSurface))]
[DefaultExecutionOrder(100)]   // 배경(ParallaxBackdrop)이 자리를 옮긴 뒤에 따라 그린다 (한 프레임 늦게 흔들리지 않게)
public class WaterReflections : MonoBehaviour
{
    [Tooltip("수면 위 몇 칸 안에 바닥이 닿은 그림을 비출지")]
    public float reachAbove = 1.2f;
    [Tooltip("바닥이 수면 아래 몇 칸까지 잠긴 그림도 비출지 (줄기가 물에 잠긴 연꽃 등)")]
    [Min(0f)] public float reachBelow = 0.4f;
    [Tooltip("비침이 아래로 흐려져 사라지는 깊이 (칸). 큰 물체는 길게")]
    [Min(0.1f)] public float fadeDepth = 1.6f;
    [Tooltip("비침이 옆으로 일렁이는 정도 (0 = 거울처럼 잔잔). 재질 기본값 0.006")]
    [Min(0f)] public float wave = 0.006f;
    [Tooltip("비침 재질 (없으면 셰이더로 만든다)")]
    public Material reflectionMaterial;
    [Range(0f, 1f)] public float strength = 0.35f;
    [Tooltip("이보다 큰 그림(땅 조각·배경 판)은 비추지 않는다 (칸)")]
    public float maxSize = 18f;

    [Tooltip("크기·자리와 상관없이 늘 비출 그림 (예: 아레나 배경 그림의 아래쪽 연꽃)")]
    public SpriteRenderer[] alwaysReflect = new SpriteRenderer[0];

    private const int MaxMirrors = 48;

    private class Mirror { public SpriteRenderer source, sr; public bool dynamic, behind; public float seen; }

    private WaterSurface surface;
    private Material material;
    private Transform holder;
    private readonly List<Mirror> mirrors = new List<Mirror>();
    private readonly Dictionary<SpriteRenderer, Mirror> bySource = new Dictionary<SpriteRenderer, Mirror>();
    private readonly List<Collider2D> hits = new List<Collider2D>();
    private readonly List<SpriteRenderer> bodyParts = new List<SpriteRenderer>();   // 매 프레임 새 목록을 만들지 않게
    private ContactFilter2D filter;

    private void Start()
    {
        surface = GetComponent<WaterSurface>();
        Material baseMat = reflectionMaterial;
        if (baseMat == null)
        {
            Shader sh = Shader.Find("ProjectLx/Water Reflection");
            if (sh == null) { enabled = false; return; }
            baseMat = new Material(sh);
        }
        material = new Material(baseMat) { name = "물 비침 (" + name + ")" };
        material.SetFloat("_SurfaceY", transform.position.y);
        material.SetFloat("_Strength", strength);
        material.SetFloat("_FadeDepth", fadeDepth);
        material.SetFloat("_WaveAmp", wave);
        material.SetFloat("_WaveFreq", 6f);   // 길고 느린 일렁임

        holder = new GameObject("물 비침").transform;
        holder.SetParent(transform, false);
        filter = ContactFilter2D.noFilter;
        filter.useTriggers = false;

        CollectStatics();
        foreach (SpriteRenderer sr in alwaysReflect)
        {
            if (sr == null) continue;
            Mirror m = Add(sr, false);
            if (m != null) m.behind = true;   // 다른 비침(캐릭터·연꽃)보다 뒤에 그린다
        }
    }

    private void OnDestroy()
    {
        if (material != null) Destroy(material);
    }

    // 물 위에 서 있는 그림을 한 번 모은다
    private void CollectStatics()
    {
        float top = transform.position.y;
        foreach (SpriteRenderer sr in FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Exclude))
        {
            if (!Reflectable(sr)) continue;
            Bounds b = sr.bounds;
            if (b.min.y < top - reachBelow || b.min.y > top + reachAbove) continue;
            if (!surface.Contains(b.center.x, 0.5f)) continue;
            if (sr.GetComponentInParent<Rigidbody2D>() != null) continue;   // 움직이는 몸은 따로
            Add(sr, false);
        }
    }

    private bool Reflectable(SpriteRenderer sr)
    {
        if (sr == null || !sr.enabled || sr.sprite == null) return false;
        if (sr.transform.IsChildOf(transform)) return false;                      // 물 자신의 조각
        Vector3 size = sr.bounds.size;
        if (size.x > maxSize || size.y > maxSize) return false;                     // 땅 조각·배경 판
        if (sr.GetComponentInParent<StoryMarker>() != null) return false;          // 자리 표시 상자
        if (sr.GetComponent<ParallaxBackdrop>() != null) return false;
        if (sr.name.StartsWith("Terrain_")) return false;
        return true;
    }

    private Mirror Add(SpriteRenderer source, bool dynamic)
    {
        if (bySource.TryGetValue(source, out Mirror m)) return m;
        if (mirrors.Count >= MaxMirrors) return null;
        var go = new GameObject("비침 · " + source.name);
        go.transform.SetParent(holder, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sharedMaterial = material;
        sr.sortingLayerName = surface.sortingLayer;
        sr.sortingOrder = surface.sortingOrder + 1;   // 물 몸통 위, 물결 고리 아래
        m = new Mirror { source = source, sr = sr, dynamic = dynamic };
        mirrors.Add(m);
        bySource[source] = m;
        return m;
    }

    private void LateUpdate()
    {
        if (material == null) return;
        bool visible = surface.IsVisible;
        float now = Time.time;

        if (visible) FindMovers(now);

        for (int i = mirrors.Count - 1; i >= 0; i--)
        {
            Mirror m = mirrors[i];
            if (m.source == null || (m.dynamic && now - m.seen > 0.3f))
            {
                if (m.sr != null) Destroy(m.sr.gameObject);
                if (m.source != null) bySource.Remove(m.source);
                mirrors.RemoveAt(i);
                continue;
            }
            Copy(m, visible);
        }
    }

    // 물 위 상자 안의 움직이는 몸(플레이어·적)의 그림을 찾는다
    private void FindMovers(float now)
    {
        Vector2 p = transform.position;
        Vector2 center = new Vector2(p.x + surface.width * 0.5f, p.y + reachAbove + 1.5f);
        hits.Clear();
        Physics2D.OverlapBox(center, new Vector2(surface.width, (reachAbove + 1.5f) * 2f), 0f, filter, hits);
        foreach (Collider2D c in hits)
        {
            Rigidbody2D rb = c.attachedRigidbody;
            if (rb == null) continue;
            // 몸에서 가장 큰 그림 하나만 (그림자·이펙트 조각 말고 본체)
            SpriteRenderer best = null;
            float area = 0f;
            rb.GetComponentsInChildren(bodyParts);
            foreach (SpriteRenderer sr in bodyParts)
            {
                if (!Reflectable(sr)) continue;
                float a = sr.bounds.size.x * sr.bounds.size.y;
                if (a > area) { area = a; best = sr; }
            }
            if (best == null) continue;
            Mirror m = Add(best, true);
            if (m != null) m.seen = now;
        }
    }

    private void Copy(Mirror m, bool visible)
    {
        SpriteRenderer s = m.source;
        bool show = visible && s.enabled && s.gameObject.activeInHierarchy && s.sprite != null;
        m.sr.enabled = show;
        if (!show) return;

        m.sr.sprite = s.sprite;
        // 좌우·상하 뒤집기는 flipX/flipY 대신 크기(-1)로 한다.
        // 비침 셰이더는 SpriteRenderer의 flip 값을 읽지 않아서, flipX로 넘기면 비침이 늘 원래 그림 방향으로 나온다.
        m.sr.flipX = false;
        m.sr.flipY = false;
        float fx = s.flipX ? -1f : 1f, fy = s.flipY ? -1f : 1f;
        m.sr.color = s.color;
        m.sr.drawMode = s.drawMode;
        if (s.drawMode != SpriteDrawMode.Simple) m.sr.size = s.size;

        // 수면(그 자리의 물결 높이)을 기준으로 위아래를 뒤집는다
        Transform t = s.transform;
        Vector3 pos = t.position;
        float water = surface.SurfaceY(pos.x);
        Vector3 ls = t.lossyScale;
        Vector3 e = t.eulerAngles;
        m.sr.transform.SetPositionAndRotation(new Vector3(pos.x, 2f * water - pos.y, pos.z + (m.behind ? 0.5f : 0f)), Quaternion.Euler(0f, 0f, -e.z));
        m.sr.transform.localScale = new Vector3(ls.x * fx, -ls.y * fy, 1f);
    }
}
