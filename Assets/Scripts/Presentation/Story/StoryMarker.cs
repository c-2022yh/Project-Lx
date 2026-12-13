using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// 그레이박스용 표시. 연출 자리, 떡밥(관찰 포인트), 제단, NPC, 구역을 색 상자와 이름표로 보여 준다.
/// 그림을 입힐 때 이 자리에 실제 오브젝트를 놓고 표시는 지우면 된다.
///
/// 색: 연출(주황) · 떡밥(노랑) · 제단(초록) · NPC(보라) · 구역(파랑, 반투명)
/// 게임 화면에도 반투명 상자로 보이고, 씬 뷰에는 이름과 메모가 뜬다.
/// </summary>
public class StoryMarker : MonoBehaviour
{
    public enum Kind { Story, Clue, Altar, Npc, Zone }

    public Kind kind = Kind.Story;
    [TextArea] public string note = "";
    [Tooltip("발밑(피벗)부터 위로 그리는 상자 크기")]
    public Vector2 size = Vector2.one;

    public static Color ColorOf(Kind k)
    {
        switch (k)
        {
            case Kind.Clue: return new Color(1f, 0.85f, 0.2f, 0.75f);
            case Kind.Altar: return new Color(0.3f, 0.9f, 0.45f, 0.75f);
            case Kind.Npc: return new Color(0.7f, 0.45f, 1f, 0.75f);
            case Kind.Zone: return new Color(0.4f, 0.7f, 1f, 0.18f);
            default: return new Color(1f, 0.55f, 0.2f, 0.75f);
        }
    }

    private void OnDrawGizmos()
    {
        Color c = ColorOf(kind);
        Gizmos.color = new Color(c.r, c.g, c.b, 1f);
        Vector3 center = transform.position + new Vector3(0f, size.y * 0.5f, 0f);
        Gizmos.DrawWireCube(center, new Vector3(size.x, size.y, 0f));
#if UNITY_EDITOR
        string text = string.IsNullOrEmpty(note) ? name : name + "\n" + note;
        Handles.Label(transform.position + new Vector3(-size.x * 0.5f, size.y + 0.6f, 0f), text);
#endif
    }
}
