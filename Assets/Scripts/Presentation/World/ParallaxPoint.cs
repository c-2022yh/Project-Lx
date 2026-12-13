using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// 한 자리에 놓인 그림을 카메라와 다른 속도로 움직여 깊이를 준다 (가로로 반복하지 않음).
///   follow 음수 = 카메라보다 빨리 지나감 → 화면 앞 전경 실루엣 / 양수 = 느리게 → 먼 배경 소품
/// 카메라가 home 위치에 있을 때 그림이 home에 온다.
///   - followParent: 편집 중에는 움직이지 않고, 플레이 시작 때 놓인 자리를 기준으로 시차를 준다 (자유롭게 옮겨도 됨)
///   - horizontalOnly: 가로로만 움직인다 (땅에 붙은 물건이 위아래로 뜨지 않게)
/// </summary>
[ExecuteAlways]
[DefaultExecutionOrder(10000)]
public class ParallaxPoint : MonoBehaviour
{
    public Vector2 home;
    [Range(-1f, 1f)] public float follow = -0.3f;
    public bool followParent;
    public bool horizontalOnly;

    private Camera cam;
    private Vector3 start;
    private bool started;

    private void OnEnable() => CinemachineCore.CameraUpdatedEvent.AddListener(OnCameraUpdated);
    private void OnDisable() => CinemachineCore.CameraUpdatedEvent.RemoveListener(OnCameraUpdated);
    private void OnCameraUpdated(CinemachineBrain brain) => LateUpdate();

    private void LateUpdate()
    {
        // followParent: 편집 중에는 아무것도 안 한다 (보통 물건처럼 자유롭게 옮긴다).
        // 플레이를 시작할 때 놓인 자리를 기준으로 삼아 그 둘레에서만 시차로 움직인다.
        if (followParent)
        {
            if (!Application.isPlaying) return;
            if (!started) { start = transform.position; started = true; }
        }
        if (cam == null) cam = Camera.main;
        if (cam == null) return;
        Vector2 h = followParent ? (Vector2)start : home;
        Vector2 c = cam.transform.position;
        Vector2 p = h + (c - h) * follow;
        if (horizontalOnly) p.y = h.y;
        transform.position = new Vector3(p.x, p.y, transform.position.z);
    }
}
