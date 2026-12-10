using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 이 묶음 아래 그림들을 정해진 분위기 구역에 있을 때만 보이게 한다 (구역이 바뀌면 MoodDirector와 같이 서서히).
/// 동굴 배경은 동굴에서만, 숲 배경은 숲에서만 보이게 할 때 쓴다.
/// 분위기 연출이 안 돌고 있으면(에디터 미리보기 끔 등) 그냥 다 보인다.
/// useArea를 켜면 분위기 대신 사각형 범위(월드)로 정한다: 카메라가 그 안이면 보이고, feather만큼 서서히.
/// (석굴 사당·쉼터·서천꽃밭처럼 한 구역 안의 작은 장소 배경용)
/// </summary>
[ExecuteAlways]
public class ZoneFade : MonoBehaviour
{
    [Tooltip("이 중 하나라도 섞여 있으면 보인다 (무게를 더함)")]
    public MoodPreset[] presets = new MoodPreset[0];
    [Range(0f, 1f)] public float alpha = 1f;

    [Header("범위로 정하기")]
    public bool useArea;
    [Tooltip("월드 좌표 사각형 (x, y = 왼쪽 아래)")]
    public Rect area;
    [Min(0.1f)] public float feather = 6f;

    private readonly List<SpriteRenderer> renderers = new List<SpriteRenderer>();

    private void OnEnable()
    {
        renderers.Clear();
        GetComponentsInChildren(true, renderers);
        applied = -1f;
    }

    private float applied = -1f;

    private void LateUpdate()
    {
        // 부품을 먼저 붙이고 그림을 나중에 넣은 경우(만드는 도구) 다시 모은다
        if (renderers.Count == 0)
        {
            renderers.Clear();
            GetComponentsInChildren(true, renderers);
            applied = -1f;
        }
        float w = Weight();
        if (Mathf.Abs(w - applied) < 0.002f) return;   // 바뀔 때만 (매 프레임 색을 쓰지 않게)
        applied = w;
        foreach (SpriteRenderer r in renderers)
        {
            if (r == null) continue;
            Color c = r.color;
            c.a = alpha * w;
            r.color = c;
            r.enabled = w > 0.001f;
        }
    }

    private float Weight()
    {
        if (useArea)
        {
            Camera cam = Camera.main;
            if (cam == null) return 0f;
            Vector2 p = cam.transform.position;
            float dx = Mathf.Max(area.xMin - p.x, 0f, p.x - area.xMax);
            float dy = Mathf.Max(area.yMin - p.y, 0f, p.y - area.yMax);
            float dist = Mathf.Sqrt(dx * dx + dy * dy);
            return Mathf.SmoothStep(0f, 1f, 1f - Mathf.Clamp01(dist / feather));
        }

        MoodDirector d = MoodDirector.Active;
        if (d == null || !d.Running || presets == null || presets.Length == 0) return 1f;
        float w = 0f;
        foreach (MoodPreset p in presets)
            if (p != null) w += d.WeightOf(p);
        return Mathf.Clamp01(w);
    }
}
