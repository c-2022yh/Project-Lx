using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 물레방아 발판. 바퀴 그림(wheel)을 축 둘레로 천천히 돌리고, 바퀴 날개 끝마다 수평 발판을 붙여 같이 돌린다.
///   - 발판은 늘 수평 (그림만 따라 돌지 않고 자리만 원을 그린다)
///   - 한쪽 발판(PlatformEffector2D): 아래에서 점프하면 통과, 위에 서면 실려 간다
///   - 실어 나르기는 MovingPlatform과 같은 방식: 발판이 움직인 만큼 위에 선 몸을 옮긴다 (Player 코드는 안 건드림)
/// 바퀴·기둥 그림에는 충돌체가 없다. 발판만 충돌체가 있다. 이 물체의 자리 = 축.
/// </summary>
[ExecuteAlways]
public class WaterWheelPlatforms : MonoBehaviour
{
    [Tooltip("돌릴 바퀴 그림")]
    public Transform wheel;
    [Tooltip("축에서 발판 윗면까지 거리 (칸) = 날개 끝")]
    [Min(0.5f)] public float radius = 3.9f;
    [Tooltip("초당 도는 각도. 음수면 시계 방향")]
    public float degreesPerSecond = -20f;
    [Tooltip("발판 크기 (칸)")]
    public Vector2 plankSize = new Vector2(1.6f, 0.3f);
    [Tooltip("발판들. 비어 있으면 처음에 만든다")]
    public List<Transform> planks = new List<Transform>();

    [Range(0f, 1f)] public float minRiderNormalY = 0.7f;

    private float startAngle;
    private readonly List<Rigidbody2D> bodies = new List<Rigidbody2D>();
    private readonly List<ContactPoint2D> contacts = new List<ContactPoint2D>();
    private readonly HashSet<Rigidbody2D> riders = new HashSet<Rigidbody2D>();

    private float Angle(float t) => startAngle + degreesPerSecond * t;

    private void OnEnable()
    {
        startAngle = wheel != null ? wheel.localEulerAngles.z : 0f;
        bodies.Clear();
        foreach (Transform p in planks)
        {
            if (p == null) continue;
            var rb = p.GetComponent<Rigidbody2D>();
            if (rb != null) { rb.bodyType = RigidbodyType2D.Kinematic; rb.interpolation = RigidbodyInterpolation2D.Interpolate; }
            bodies.Add(rb);
        }
        Place(Application.isPlaying ? Angle(Time.time) : startAngle, false);
    }

    private void Update()
    {
        float a = Application.isPlaying ? Angle(Time.time) : startAngle;
        if (wheel != null) wheel.localRotation = Quaternion.Euler(0f, 0f, a);
        if (!Application.isPlaying) Place(a, false);   // 편집 중: 바퀴를 손으로 돌리면 발판도 따라 놓인다
    }

    private void FixedUpdate()
    {
        if (!Application.isPlaying) return;
        Place(Angle(Time.fixedTime), true);
    }

    private void Place(float angle, bool physics)
    {
        int n = planks.Count;
        for (int i = 0; i < n; i++)
        {
            Transform p = planks[i];
            if (p == null) continue;
            float rad = (angle + 360f * i / n) * Mathf.Deg2Rad;
            Vector2 target = (Vector2)transform.position + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * radius;
            Rigidbody2D rb = i < bodies.Count ? bodies[i] : null;
            if (!physics || rb == null) { p.position = new Vector3(target.x, target.y, p.position.z); p.rotation = Quaternion.identity; continue; }

            Vector2 delta = target - rb.position;
            CollectRiders(rb);
            foreach (Rigidbody2D r in riders)
            {
                if (r.linearVelocity.y > 0.01f) continue;          // 점프 중이면 두기
                // 옆으로는 늘 같이, 아래로 내려갈 때는 같이 (올라갈 때는 충돌이 밀어 올린다)
                r.position += new Vector2(delta.x, Mathf.Min(0f, delta.y));
            }
            rb.MovePosition(target);
        }
    }

    private void CollectRiders(Rigidbody2D rb)
    {
        riders.Clear();
        rb.GetContacts(contacts);
        foreach (ContactPoint2D c in contacts)
        {
            Rigidbody2D other = c.rigidbody == rb ? c.otherRigidbody : c.rigidbody;
            if (other == null || other == rb || other.bodyType != RigidbodyType2D.Dynamic) continue;
            // 접촉 법선이 발판 → 몸 방향으로 위를 향해야 "위에 섰다"
            float ny = c.rigidbody == rb ? -c.normal.y : c.normal.y;
            if (Mathf.Abs(ny) >= minRiderNormalY && other.position.y > rb.position.y) riders.Add(other);
        }
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.8f, 0.3f, 0.6f);
        const int seg = 48;
        for (int i = 0; i < seg; i++)
        {
            float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
            Gizmos.DrawLine(transform.position + new Vector3(Mathf.Cos(a0), Mathf.Sin(a0)) * radius, transform.position + new Vector3(Mathf.Cos(a1), Mathf.Sin(a1)) * radius);
        }
    }
#endif
}
