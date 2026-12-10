using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// 컨셉용 방 배경 한 장. 방 범위만 덮고(SpriteRenderer Tiled 크기로 잘림),
/// 플레이 중에는 카메라를 아주 약하게 따라 움직인다 (먼 배경 패럴랙스).
/// 시네머신이 카메라를 옮긴 바로 뒤에 따라가서 떨리지 않는다.
/// 에디터에서는 움직이지 않으므로 손으로 옮긴 자리가 그대로 기준점이 된다.
/// </summary>
[DefaultExecutionOrder(10000)]
[RequireComponent(typeof(SpriteRenderer))]
public class ConceptRoomBackdrop : MonoBehaviour
{
    [Tooltip("이 자리에 들어갈 그림 파일 이름 (같은 이름 그림을 넣고 도구를 다시 돌리면 바뀜)")]
    public string artName;

    [Tooltip("방 크기 (월드)")]
    public Vector2 roomSize;

    [Range(0f, 0.5f)]
    [Tooltip("카메라를 따라가는 정도. 0 = 땅에 고정, 클수록 멀어 보임")]
    public float follow = 0.08f;

    [Tooltip("기준점에서 최대 이만큼만 움직임 (월드). 그림 가장자리가 방 안으로 들어오지 않게")]
    public float maxShift = 3f;

    private Vector3 anchor;
    private bool anchored;
    private Camera cam;

    private void OnEnable()
    {
        CinemachineCore.CameraUpdatedEvent.AddListener(OnCameraUpdated);
    }

    private void OnDisable()
    {
        CinemachineCore.CameraUpdatedEvent.RemoveListener(OnCameraUpdated);
    }

    private void Start()
    {
        anchor = transform.position;
        anchored = true;
    }

    private void OnCameraUpdated(CinemachineBrain brain)
    {
        if (brain != null && brain.OutputCamera != null) cam = brain.OutputCamera;
        Follow();
    }

    private void LateUpdate() => Follow();

    private void Follow()
    {
        if (!anchored) return;
        if (cam == null) cam = Camera.main;
        if (cam == null) return;

        Vector2 off = ((Vector2)cam.transform.position - (Vector2)anchor) * follow;
        off.x = Mathf.Clamp(off.x, -maxShift, maxShift);
        off.y = Mathf.Clamp(off.y, -maxShift, maxShift);
        transform.position = new Vector3(anchor.x + off.x, anchor.y + off.y, anchor.z);
    }
}
