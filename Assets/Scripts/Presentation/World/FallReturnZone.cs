using ProjectLx.PlayerRuntime;
using UnityEngine;

/// <summary>
/// 점프 연습 발판 아래에 깔아 두는 칸. 플레이어가 떨어져 이 칸에 들어오면
/// 지나온 발판 중 가장 가까운 자리(returnPoints)로 돌려보낸다. 체력은 깎지 않는다.
///   - returnPoints: 발판마다 하나씩, 발판 위 서는 자리에 둔다.
///     떨어진 자리보다 뒤(오른쪽으로 가는 길이면 왼쪽)에 있는 것 중 가장 앞의 것으로 보낸다.
///   - 플레이어 프리팹은 건드리지 않고 실행 중에 위치·속도만 바꾼다.
/// 구성: 트리거 BoxCollider2D (떨어지는 길 전체를 덮게) + returnPoints.
/// </summary>
[RequireComponent(typeof(BoxCollider2D))]
public class FallReturnZone : MonoBehaviour
{
    [Tooltip("돌아갈 자리들 (발판 위)")]
    public Transform[] returnPoints = new Transform[0];
    [Tooltip("오른쪽으로 나아가는 길이면 켠다")]
    public bool runToRight = true;

    private float lastAt = -10f;

    private void Reset() => GetComponent<BoxCollider2D>().isTrigger = true;
    private void Awake() => GetComponent<BoxCollider2D>().isTrigger = true;

    private void OnTriggerEnter2D(Collider2D other) => Catch(other);
    private void OnTriggerStay2D(Collider2D other) => Catch(other);

    private void Catch(Collider2D other)
    {
        if (Time.time - lastAt < 0.15f) return;
        PlayerActor p = other.GetComponentInParent<PlayerActor>();
        if (p == null) return;
        Transform to = Pick(p.transform.position.x);
        if (to == null) return;
        lastAt = Time.time;

        Vector2 pos = to.position;
        if (p.rb != null)
        {
            p.rb.linearVelocity = Vector2.zero;
            p.rb.position = pos;
        }
        p.transform.position = new Vector3(pos.x, pos.y, p.transform.position.z);
        Physics2D.SyncTransforms();
    }

    private Transform Pick(float x)
    {
        Transform best = null;
        Transform first = null;
        foreach (Transform t in returnPoints)
        {
            if (t == null) continue;
            if (first == null || (runToRight ? t.position.x < first.position.x : t.position.x > first.position.x)) first = t;
            bool behind = runToRight ? t.position.x <= x : t.position.x >= x;
            if (!behind) continue;
            if (best == null || (runToRight ? t.position.x > best.position.x : t.position.x < best.position.x)) best = t;
        }
        return best != null ? best : first;
    }

    private void OnDrawGizmos()
    {
        BoxCollider2D box = GetComponent<BoxCollider2D>();
        if (box != null)
        {
            Gizmos.color = new Color(1f, 0.6f, 0.2f, 0.6f);
            Gizmos.DrawWireCube(transform.TransformPoint(box.offset), Vector3.Scale(box.size, transform.lossyScale));
        }
        Gizmos.color = new Color(1f, 0.85f, 0.3f, 0.9f);
        foreach (Transform t in returnPoints)
            if (t != null) Gizmos.DrawWireSphere(t.position, 0.35f);
    }
}
