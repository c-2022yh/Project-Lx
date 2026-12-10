using UnityEngine;

/// <summary>
/// 분위기 구역. 카메라가 이 상자 안에 있으면 preset 분위기로 바뀐다.
/// 겹치면 priority가 큰 구역이 이긴다. 상자는 씬 뷰에 색 테두리로 보인다.
/// </summary>
public class MoodZone : MonoBehaviour
{
    public MoodPreset preset;
    public Vector2 size = new Vector2(40f, 30f);
    public int priority;

    public bool Contains(Vector2 p)
    {
        Vector2 c = transform.position;
        return Mathf.Abs(p.x - c.x) <= size.x * 0.5f && Mathf.Abs(p.y - c.y) <= size.y * 0.5f;
    }

    private void OnDrawGizmos()
    {
        Color c = preset != null ? preset.ambientColor : Color.gray;
        c.a = 0.9f;
        Gizmos.color = c;
        Gizmos.DrawWireCube(transform.position, new Vector3(size.x, size.y, 0f));
#if UNITY_EDITOR
        UnityEditor.Handles.color = c;
        UnityEditor.Handles.Label(transform.position + new Vector3(-size.x * 0.5f + 1f, size.y * 0.5f - 1f, 0f),
            "분위기: " + (preset != null ? preset.name : "(없음)"));
#endif
    }
}
