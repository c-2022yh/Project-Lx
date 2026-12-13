using ProjectLx.PlayerRuntime;
using UnityEngine;

/// <summary>
/// 경사로(WalkableSlope) 위에서 플레이어를 붙여 걷게 한다. 경사로가 실행 중에 플레이어에 붙인다 (Player 프리팹 · 코드는 그대로).
///   - 걸을 때: Player가 정한 가로 속도를 경사 방향으로 돌린다 (경사를 따라 같은 빠르기)
///   - 멈췄을 때: 속도를 0으로 하고 중력을 상쇄해 미끄러지지 않게 한다 (몸 재질이 마찰 0이라 그냥 두면 미끄러진다)
///   - 내려갈 때: 바닥에서 조금 떠도(점프가 아니면) 경사에 다시 붙여서 통통 튀지 않게 한다
/// 점프 · 대시 · 피격 · 구슬을 타는 중에는 손대지 않는다. Player.FixedUpdate 다음에 돈다 (실행 순서 101).
/// </summary>
[DefaultExecutionOrder(101)]
public class SlopeWalker : MonoBehaviour
{
    [Tooltip("내려갈 때 경사에 다시 붙여 주는 최대 거리 (칸)")]
    [Min(0f)] public float snapDistance = 0.6f;
    [Tooltip("경사로 보는 최소 기울기 (도). 이보다 평평하면 손대지 않는다")]
    [Range(0f, 20f)] public float minAngle = 3f;
    [Tooltip("경사 쪽으로 살짝 눌러 붙이는 속도")]
    [Min(0f)] public float stickSpeed = 1.5f;

    private PlayerActor player;
    private Rigidbody2D rb;
    private Collider2D body;
    private DashOrbRider dashRider;
    private BounceOrbRider bounceRider;
    private bool wasOnSlopeGround;
    private readonly RaycastHit2D[] hits = new RaycastHit2D[8];

    private void Awake()
    {
        player = GetComponent<PlayerActor>();
        rb = GetComponent<Rigidbody2D>();
        foreach (Collider2D c in GetComponents<Collider2D>())
            if (!c.isTrigger) { body = c; break; }
    }

    private void FixedUpdate()
    {
        if (player == null || rb == null || body == null || !rb.simulated || rb.gravityScale <= 0f) { wasOnSlopeGround = false; return; }
        if (dashRider == null) dashRider = GetComponent<DashOrbRider>();
        if (bounceRider == null) bounceRider = GetComponent<BounceOrbRider>();

        PlayerActionStateComponent state = player.ActionState;
        bool busy = state == null || state.isDead || state.isHitStunned || state.isDashing || state.isAwakening
            || (dashRider != null && dashRider.IsRiding) || (bounceRider != null && bounceRider.IsRiding);
        if (busy) { wasOnSlopeGround = false; return; }

        if (!FindSlope(out Vector2 normal, out float gap, out bool tilted)) { wasOnSlopeGround = false; return; }

        bool grounded = player.isGrounded && gap <= 0.3f;
        // 내려가다 조금 뜬 경우: 바로 전에 경사로 위에 서 있었고, 위로 뛰는 중이 아니면 다시 붙인다
        bool snap = !player.isGrounded && wasOnSlopeGround && rb.linearVelocity.y <= 0.5f && gap <= snapDistance;
        if (!grounded && !snap) { wasOnSlopeGround = false; return; }
        // 경사로의 평평한 이음 부분: 서 있는 것만 기억하고 움직임은 Player에 맡긴다 (꼭대기에서 내려갈 때 붙이기용)
        if (!tilted && !snap) { wasOnSlopeGround = true; return; }

        if (snap)
        {
            float down = Mathf.Max(0f, gap - 0.15f);
            rb.position += Vector2.down * down;
            player.isGrounded = true;
        }

        // 중력을 상쇄한다 (이번 물리 단계에서 경사를 따라 미끄러지지 않게)
        rb.AddForce(-Physics2D.gravity * rb.gravityScale * rb.mass, ForceMode2D.Force);

        bool canMove = state.CanMove() && !SceneFader.IsPlayerControlBlocked;
        float vx = rb.linearVelocity.x;
        if (!canMove || (Mathf.Abs(player.moveInput.x) < 0.1f && Mathf.Abs(vx) < 0.5f))
        {
            rb.linearVelocity = Vector2.zero;
        }
        else
        {
            Vector2 tangent = new Vector2(normal.y, -normal.x);   // 오른쪽으로 가는 경사 방향
            rb.linearVelocity = tangent * vx - normal * stickSpeed;
        }
        wasOnSlopeGround = true;
    }

    // 발밑 가운데에서 아래로 쏴서 경사로를 찾는다. gap = 발바닥에서 경사까지 거리
    private bool FindSlope(out Vector2 normal, out float gap, out bool tilted)
    {
        normal = Vector2.up; gap = float.PositiveInfinity; tilted = false;
        Bounds b = body.bounds;
        Vector2 from = new Vector2(b.center.x, b.min.y + 0.3f);
        int n = Physics2D.RaycastNonAlloc(from, Vector2.down, hits, 0.3f + snapDistance + 0.2f, player.groundLayer);
        float best = float.PositiveInfinity;
        for (int i = 0; i < n; i++)
        {
            RaycastHit2D h = hits[i];
            if (h.collider == null || h.collider.isTrigger || h.distance <= 0f) continue;
            if (h.collider.attachedRigidbody == rb) continue;
            if (h.distance < best) { best = h.distance; normal = h.normal; }
            if (!h.collider.TryGetComponent(out WalkableSlope _)) continue;   // 없을 때 할당이 없는 쪽
            gap = h.distance - 0.3f;
            normal = h.normal;
            tilted = Vector2.Angle(normal, Vector2.up) >= minAngle;
            // 가장 가까운 바닥이 경사로일 때만 (경사로 아래 다른 바닥을 밟고 있으면 손대지 않는다)
            return h.distance <= best + 0.01f && normal.y > 0.5f;
        }
        return false;
    }
}
