using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// 정해진 구역(월드 사각형) 안에 카메라 대상(플레이어)이 있으면 카메라를 위아래로 조금 옮겨 보여 준다.
/// 물 바닥 구역에서 수면이 화면 아래 1/3쯤 오게 할 때 쓴다 (화면에 물이 더 많이 보이게).
/// 씬의 CinemachinePositionComposer의 TargetOffset만 실행 중에 바꾼다. 여러 개를 두면 겹친 구역의 값을 쓴다.
/// </summary>
public class CameraOffsetZone : MonoBehaviour
{
    [Tooltip("월드 좌표 사각형 (x, y = 왼쪽 아래)")]
    public Rect area;
    [Tooltip("카메라를 얼마나 옮길지 (칸). 음수 = 카메라가 내려가서 수면이 화면 위로 올라온다")]
    public float offsetY = -2f;
    [Tooltip("구역 경계에서 서서히 바뀌는 거리 (칸)")]
    [Min(0.1f)] public float feather = 6f;

    private static CameraOffsetZone[] zones;
    private static CinemachinePositionComposer composer;
    private static float baseY, current;
    private static int frame = -1;

    private void OnEnable() { zones = null; }
    private void OnDisable() { zones = null; }

    private void LateUpdate()
    {
        if (frame == Time.frameCount) return;   // 구역이 여러 개여도 한 프레임에 한 번만
        frame = Time.frameCount;
        if (composer == null)
        {
            composer = FindAnyObjectByType<CinemachinePositionComposer>();
            if (composer == null) return;
            baseY = composer.TargetOffset.y;
        }
        if (zones == null) zones = FindObjectsByType<CameraOffsetZone>(FindObjectsSortMode.None);

        Transform target = null;
        var cam = composer.GetComponent<CinemachineCamera>();
        if (cam != null) target = cam.Target.TrackingTarget;
        if (target == null) return;

        float want = 0f, weight = 0f;
        foreach (CameraOffsetZone z in zones)
        {
            if (z == null || !z.isActiveAndEnabled) continue;
            float w = z.Weight(target.position);
            if (w > weight) { weight = w; want = z.offsetY * w; }
        }
        current = Mathf.MoveTowards(current, want, Time.deltaTime * 3f);
        Vector3 o = composer.TargetOffset;
        o.y = baseY + current;
        composer.TargetOffset = o;
    }

    private float Weight(Vector2 p)
    {
        float dx = Mathf.Max(area.xMin - p.x, 0f, p.x - area.xMax);
        float dy = Mathf.Max(area.yMin - p.y, 0f, p.y - area.yMax);
        float d = Mathf.Sqrt(dx * dx + dy * dy);
        return Mathf.SmoothStep(0f, 1f, 1f - Mathf.Clamp01(d / feather));
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.4f, 0.9f, 1f, 0.5f);
        Gizmos.DrawWireCube(area.center, area.size);
    }
#endif
}
