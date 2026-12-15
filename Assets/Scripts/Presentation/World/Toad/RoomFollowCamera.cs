using ProjectLx.PlayerRuntime;
using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// 방 안에서 카메라가 캐릭터를 부드럽게 따라간다. 화면은 지금 방의 카메라 범위(RoomCameraZone.bounds) 밖으로 나가지 않는다.
/// 지금 방에 RoomCameraFraming이 있으면 그 방에서만 화면을 넓히고 정해진 쪽을 미리 비춘다.
/// CinemachineCamera에 붙인다. 켜져 있는 동안 같은 카메라의 PositionComposer · Confiner2D를 끄고 직접 자리를 잡는다 (끄면 원래대로).
/// </summary>
[DefaultExecutionOrder(-50)]
[RequireComponent(typeof(CinemachineCamera))]
public class RoomFollowCamera : MonoBehaviour
{
    [Header("따라가기")]
    [Tooltip("따라가는 늦춤 (초). 클수록 천천히 따라온다")]
    [Min(0f)] public float followSmoothTime = 0.35f;
    [Tooltip("캐릭터가 화면에 오는 높이. 0 = 가운데, +0.5 = 아래 끝. 아래 3분의 1 ≈ 0.17")]
    [Range(-0.45f, 0.45f)] public float screenY = 0.17f;

    [Header("방 바꿀 때")]
    [Tooltip("방이 바뀐 뒤 새 방으로 미끄러지는 시간 (초). 이 시간이 지나면 방 밖은 다시 완전히 가려진다")]
    [Min(0f)] public float roomChangeSeconds = 0.35f;
    [Tooltip("방이 바뀌는 동안의 늦춤 (초)")]
    [Min(0.01f)] public float roomChangeSmoothTime = 0.12f;

    [Header("넓히기 · 미리 비추기 (RoomCameraFraming이 있는 방)")]
    [Tooltip("화면 크기가 바뀌는 늦춤 (초)")]
    [Min(0.01f)] public float zoomSmoothTime = 0.6f;
    [Tooltip("미리 비추는 쪽으로 옮겨 가는 늦춤 (초)")]
    [Min(0.01f)] public float lookSmoothTime = 0.8f;

    private CinemachineCamera cam;
    private CinemachinePositionComposer composer;
    private CinemachineConfiner2D confiner;
    private bool composerWasOn, confinerWasOn;
    private Transform target;
    private float baseSize, sizeVel;
    private Vector2 pos, vel, look, lookVel;
    private RoomCameraZone room;
    private float roomChangedAt = -99f;
    private bool snapped;

    private void Awake()
    {
        cam = GetComponent<CinemachineCamera>();
        composer = GetComponent<CinemachinePositionComposer>();
        confiner = GetComponent<CinemachineConfiner2D>();
        baseSize = cam.Lens.OrthographicSize;
    }

    private void OnEnable()
    {
        if (composer != null) { composerWasOn = composer.enabled; composer.enabled = false; }
        if (confiner != null) { confinerWasOn = confiner.enabled; confiner.enabled = false; }
        snapped = false;
    }

    private void OnDisable()
    {
        if (composer != null) composer.enabled = composerWasOn;
        if (confiner != null) confiner.enabled = confinerWasOn;
        if (cam != null && target != null) cam.Follow = target;
    }

    private void LateUpdate()
    {
        if (target == null)
        {
            var p = FindAnyObjectByType<PlayerActor>();
            if (p == null) return;
            target = p.transform;
            snapped = false;
        }
        if (cam.Follow != null) cam.Follow = null;   // 자리는 이 스크립트가 잡는다

        if (!snapped) RoomCameraZone.EnterAt(target.position);
        var now = RoomCameraZone.Current;
        if (now != room) { room = now; roomChangedAt = Time.time; }
        var framing = room != null ? room.GetComponent<RoomCameraFraming>() : null;

        float dt = Time.deltaTime;
        float wantSize = baseSize + (framing != null ? framing.zoomOut : 0f);
        Vector2 wantLook = framing != null ? framing.LookOffset : Vector2.zero;

        LensSettings lens = cam.Lens;
        float size;
        if (!snapped) { size = wantSize; look = wantLook; sizeVel = 0f; lookVel = Vector2.zero; }
        else
        {
            size = Mathf.SmoothDamp(lens.OrthographicSize, wantSize, ref sizeVel, zoomSmoothTime, Mathf.Infinity, dt);
            look = Vector2.SmoothDamp(look, wantLook, ref lookVel, lookSmoothTime, Mathf.Infinity, dt);
        }
        lens.OrthographicSize = size;
        cam.Lens = lens;

        float aspect = Camera.main != null ? Camera.main.aspect : 16f / 9f;
        Vector2 half = new Vector2(size * aspect, size);
        Vector2 want = (Vector2)target.position + new Vector2(0f, screenY * 2f * size) + look;
        want = Clamp(want, half);

        bool changing = Time.time - roomChangedAt < roomChangeSeconds;
        if (!snapped) { pos = want; vel = Vector2.zero; cam.PreviousStateIsValid = false; snapped = true; }
        else
        {
            pos = Vector2.SmoothDamp(pos, want, ref vel, changing ? roomChangeSmoothTime : followSmoothTime, Mathf.Infinity, dt);
            if (!changing) pos = Clamp(pos, half);   // 방 밖은 보이지 않게
        }

        transform.position = new Vector3(pos.x, pos.y, transform.position.z);
    }

    private Vector2 Clamp(Vector2 p, Vector2 half)
    {
        if (room == null || room.bounds == null) return p;
        Bounds b = room.bounds.bounds;
        return new Vector2(Axis(p.x, b.min.x, b.max.x, half.x), Axis(p.y, b.min.y, b.max.y, half.y));
    }

    private static float Axis(float v, float min, float max, float half)
        => max - min <= half * 2f ? (min + max) * 0.5f : Mathf.Clamp(v, min + half, max - half);
}
