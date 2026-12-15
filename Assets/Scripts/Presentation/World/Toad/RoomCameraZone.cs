using ProjectLx.PlayerRuntime;
using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// 방 카메라 범위. 플레이어가 이 방(Trigger 상자)에 들어오면 카메라 경계(CinemachineConfiner2D)를 이 방의 bounds로 바꾼다.
///   - room: 플레이어가 들어왔는지 보는 Trigger (방 안쪽 빈 공간)
///   - bounds: 카메라가 비출 수 있는 범위 (방 + 벽 두께). 방이 화면보다 작으면 가운데에 고정된다.
/// 방에서 나와도 다음 방에 들어가기 전까지는 앞 방 경계를 그대로 쓴다.
/// </summary>
[RequireComponent(typeof(BoxCollider2D))]
public class RoomCameraZone : MonoBehaviour
{
    public Collider2D bounds;

    private static RoomCameraZone current;

    /// <summary>지금 카메라가 쓰는 방 (없으면 null).</summary>
    public static RoomCameraZone Current => current;

    private void Awake() => GetComponent<BoxCollider2D>().isTrigger = true;

    private void OnTriggerEnter2D(Collider2D other) => Enter(other);
    private void OnTriggerStay2D(Collider2D other) { if (current == null) Enter(other); }

    private void Enter(Collider2D other)
    {
        if (current == this || bounds == null) return;
        if (other.GetComponentInParent<PlayerActor>() == null) return;
        Apply();
    }

    /// <summary>이 방의 범위를 바로 카메라 경계로 쓴다.</summary>
    public void Apply()
    {
        if (bounds == null) return;
        current = this;
        foreach (var c in FindObjectsByType<CinemachineConfiner2D>(FindObjectsSortMode.None))
        {
            c.BoundingShape2D = bounds;
            c.InvalidateBoundingShapeCache();
        }
    }

    /// <summary>
    /// 이 자리를 품은 방의 범위를 바로 쓴다 (첫 프레임용: 물리 충돌을 기다리지 않는다).
    /// 겹치는 방이 여럿이면 가장 작은 방.
    /// </summary>
    public static bool EnterAt(Vector2 point)
    {
        RoomCameraZone best = null;
        float bestArea = float.MaxValue;
        foreach (var z in FindObjectsByType<RoomCameraZone>(FindObjectsSortMode.None))
        {
            var room = z.GetComponent<BoxCollider2D>();
            if (room == null || z.bounds == null) continue;
            Bounds b = room.bounds;
            if (!b.Contains(new Vector3(point.x, point.y, b.center.z))) continue;
            float area = b.size.x * b.size.y;
            if (area < bestArea) { best = z; bestArea = area; }
        }
        if (best == null) return false;
        if (current != best) best.Apply();
        return true;
    }

    private void OnDestroy() { if (current == this) current = null; }
}
