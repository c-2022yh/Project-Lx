using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 줄에 매달려 옆으로 미끄러지는 등불 발판. 양 끝을 오가며, 위에 선 플레이어를 같이 옮긴다.
/// (MovingPlatform은 위아래만 움직여서 따로 둔다. 공용 코드는 고치지 않는다.)
/// 필요한 것: Rigidbody2D(자동으로 Kinematic) + 발판 콜라이더(한쪽 통과면 PlatformEffector2D).
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class RopeLanternSlider : MonoBehaviour
{
    [Tooltip("시작 위치에서 오른쪽으로 가는 거리 (음수면 왼쪽)")]
    public float distance = 10f;
    [Min(0.1f)] public float travelTime = 2.5f;
    [Min(0f)] public float waitTime = 0.8f;
    [Range(0f, 1f)] public float startOffset = 0f;
    [Tooltip("움직일 때 살짝 흔들리는 그림 (비워 두면 안 흔들림)")]
    public Transform swingVisual;
    [Range(0f, 20f)] public float swingDegrees = 6f;
    [Range(0f, 1f)] public float minRiderNormalY = 0.7f;

    private Rigidbody2D rb;
    private Vector2 startPosition;
    private float lastX;
    private readonly List<ContactPoint2D> contacts = new List<ContactPoint2D>();
    private readonly HashSet<Rigidbody2D> riders = new HashSet<Rigidbody2D>();

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        startPosition = rb.position;
        lastX = startPosition.x;
    }

    private void FixedUpdate()
    {
        Vector2 target = startPosition + Vector2.right * (distance * Progress(Time.fixedTime));
        float dx = target.x - rb.position.x;
        if (Mathf.Abs(dx) > 0.00001f)
        {
            CollectRiders();
            foreach (var r in riders)
                if (r.linearVelocity.y <= 0.01f) r.position += new Vector2(dx, 0f);   // 점프 중이면 안 옮김
        }
        rb.MovePosition(target);

        if (swingVisual != null)
        {
            float speed = (target.x - lastX) / Mathf.Max(Time.fixedDeltaTime, 0.0001f);
            float angle = Mathf.Clamp(-speed * 1.2f, -swingDegrees, swingDegrees);
            swingVisual.localRotation = Quaternion.Lerp(swingVisual.localRotation, Quaternion.Euler(0f, 0f, angle), 0.15f);
        }
        lastX = target.x;
    }

    private float Progress(float time)
    {
        float cycle = (travelTime + waitTime) * 2f;
        float t = Mathf.Repeat(time + startOffset * cycle, cycle);
        if (t < waitTime) return 0f;
        t -= waitTime;
        if (t < travelTime) return Mathf.SmoothStep(0f, 1f, t / travelTime);
        t -= travelTime;
        if (t < waitTime) return 1f;
        t -= waitTime;
        return Mathf.SmoothStep(1f, 0f, t / travelTime);
    }

    private void CollectRiders()
    {
        riders.Clear();
        rb.GetContacts(contacts);
        foreach (var c in contacts)
        {
            var other = c.rigidbody;
            if (other == null || other == rb || other.bodyType != RigidbodyType2D.Dynamic) continue;
            if (-c.normal.y < minRiderNormalY) continue;
            riders.Add(other);
        }
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        Vector3 from = Application.isPlaying ? (Vector3)startPosition : transform.position;
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(from, from + Vector3.right * distance);
    }
#endif
}
