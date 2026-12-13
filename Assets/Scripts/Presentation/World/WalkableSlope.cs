using UnityEngine;

/// <summary>
/// 걸어서 오르내리는 경사로 표시. 계단 위에 보이지 않는 경사 충돌체(EdgeCollider2D 등, Ground 레이어)와 함께 둔다.
/// 계단 그림 · 타일은 그대로 두고, 이 충돌체를 계단 모서리보다 살짝 위에 깔면 몸이 타일 모서리에 걸리지 않는다.
/// 플레이어가 이 위에서 미끄러지거나 튀지 않게 하는 일은 SlopeWalker가 맡는다 (시작할 때 플레이어에 붙인다).
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class WalkableSlope : MonoBehaviour
{
    private void Start()
    {
        var player = FindAnyObjectByType<ProjectLx.PlayerRuntime.PlayerActor>();
        if (player != null && player.GetComponent<SlopeWalker>() == null) player.gameObject.AddComponent<SlopeWalker>();
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        Rigidbody2D rb = collision.rigidbody;
        if (rb == null) return;
        var player = rb.GetComponent<ProjectLx.PlayerRuntime.PlayerActor>();
        if (player != null && player.GetComponent<SlopeWalker>() == null) player.gameObject.AddComponent<SlopeWalker>();
    }

    private void OnDrawGizmos()
    {
        if (!TryGetComponent(out EdgeCollider2D edge)) return;
        Gizmos.color = new Color(0.4f, 1f, 0.5f, 0.9f);
        Vector2[] p = edge.points;
        for (int i = 0; i + 1 < p.Length; i++)
            Gizmos.DrawLine(transform.TransformPoint(p[i] + edge.offset), transform.TransformPoint(p[i + 1] + edge.offset));
    }
}
