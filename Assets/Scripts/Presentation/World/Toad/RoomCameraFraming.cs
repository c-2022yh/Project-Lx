using UnityEngine;

/// <summary>
/// 방 카메라(RoomCameraZone)에 붙이는 연출 값. 이 방에 있을 때만 RoomFollowCamera가 쓴다.
/// 예: 유인 잡몹 방에서 화면을 살짝 넓히고, 올라갈 쪽을 미리 비춘다.
/// </summary>
[RequireComponent(typeof(RoomCameraZone))]
public class RoomCameraFraming : MonoBehaviour
{
    [Tooltip("화면을 넓히는 정도 (세로 반높이에 더하는 칸). 0 = 그대로")]
    [Min(0f)] public float zoomOut = 1.5f;
    [Tooltip("미리 비추는 방향 (길이는 상관없음). 예: 위 = (0, 1), 오른쪽 위 = (1, 1)")]
    public Vector2 lookDirection = new Vector2(0.4f, 1f);
    [Tooltip("미리 비추는 거리 (칸)")]
    [Min(0f)] public float lookDistance = 4f;

    public Vector2 LookOffset => lookDirection.sqrMagnitude > 0.0001f ? lookDirection.normalized * lookDistance : Vector2.zero;
}
