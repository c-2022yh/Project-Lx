using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 어둠 구역. 캐릭터가 이 상자 안에 들어오면 캐릭터·보주 둘레만 보이게 어두워진다 (NearLightRig가 처리).
///   - 크기는 오브젝트의 Scale(가로 x, 세로 y)로 정한다. 씬 뷰에서 Scale 도구(R)나 Rect 도구(T)로 늘리면 된다.
///   - 가장자리(edgeFade)만큼은 서서히 어두워져서, 땅굴 입구로 걸어 들어가면 자연스럽게 깜깜해진다.
///   - 씬에 NearLightRig가 없으면 실행할 때 자동으로 하나 만든다 (빛 세부 값은 그쪽에서 바꾼다).
/// </summary>
public class DarkZone : MonoBehaviour
{
    [Tooltip("얼마나 어둡게 할지 (1 = 끝까지, 0.5 = 절반만)")]
    [Range(0f, 1f)] public float strength = 1f;

    [Tooltip("가장자리에서 서서히 어두워지는 폭 (칸)")]
    [Min(0f)] public float edgeFade = 3f;

    [Tooltip("겹친 구역 중 무엇을 따를지. 높은 쪽 우선, 같으면 더 어두운 쪽")]
    public int priority = 0;

    private static readonly List<DarkZone> all = new List<DarkZone>();
    public static IReadOnlyList<DarkZone> All => all;

    private void OnEnable()
    {
        if (!all.Contains(this)) all.Add(this);
        if (Application.isPlaying) NearLightRig.EnsureExists();
    }

    private void OnDisable()
    {
        all.Remove(this);
    }

    /// <summary>pos가 이 구역 안에서 얼마나 어두워야 하는지 (0~strength).</summary>
    public float WeightAt(Vector2 pos)
    {
        Vector2 c = transform.position;
        Vector2 half = HalfSize;
        float dx = half.x - Mathf.Abs(pos.x - c.x);
        float dy = half.y - Mathf.Abs(pos.y - c.y);
        if (dx <= 0f || dy <= 0f) return 0f;
        float fade = Mathf.Max(0.0001f, edgeFade);
        float k = Mathf.Min(Mathf.Clamp01(dx / fade), Mathf.Clamp01(dy / fade));
        k = k * k * (3f - 2f * k);   // 부드럽게
        return k * strength;
    }

    private Vector2 HalfSize
    {
        get
        {
            Vector3 s = transform.lossyScale;
            return new Vector2(Mathf.Abs(s.x), Mathf.Abs(s.y)) * 0.5f;
        }
    }

    private void OnDrawGizmos()
    {
        Vector3 c = transform.position;
        Vector2 half = HalfSize;
        Gizmos.color = new Color(0.05f, 0.05f, 0.15f, 0.18f * Mathf.Max(0.3f, strength));
        Gizmos.DrawCube(c, new Vector3(half.x * 2f, half.y * 2f, 0.01f));
        Gizmos.color = new Color(0.4f, 0.55f, 1f, 0.9f);
        Gizmos.DrawWireCube(c, new Vector3(half.x * 2f, half.y * 2f, 0f));
        Vector2 inner = new Vector2(Mathf.Max(0f, half.x - edgeFade), Mathf.Max(0f, half.y - edgeFade));
        Gizmos.color = new Color(0.4f, 0.55f, 1f, 0.35f);
        Gizmos.DrawWireCube(c, new Vector3(inner.x * 2f, inner.y * 2f, 0f));
    }
}
