using UnityEngine;

/// <summary>
/// "테스트 맵 꾸미기" 메뉴가 놓은 물건에 붙는 표시. 놓을 때의 자리를 기억해 둔다.
/// 손으로 옮기거나 지운 물건은, 메뉴를 다시 돌려도 손댄 그대로 남는다 (StoryWorldDresser가 읽는다).
/// 게임 중에는 아무 일도 하지 않는다.
/// </summary>
[AddComponentMenu("")]
[DisallowMultipleComponent]
[SelectionBase]   // 씬 화면에서 그림을 누르면 이 물건(부모)이 잡힌다 → 그대로 끌어서 옮길 수 있다
public class DressedPiece : MonoBehaviour
{
    public string key;
    public Vector3 placedPosition;
    public Quaternion placedRotation = Quaternion.identity;
    public Vector3 placedScale = Vector3.one;

    /// <summary>놓은 뒤로 손으로 옮기거나 돌리거나 크기를 바꿨는지.</summary>
    public bool Moved =>
        (transform.localPosition - placedPosition).sqrMagnitude > 1e-6f ||
        Quaternion.Angle(transform.localRotation, placedRotation) > 0.01f ||
        (transform.localScale - placedScale).sqrMagnitude > 1e-6f;
}
