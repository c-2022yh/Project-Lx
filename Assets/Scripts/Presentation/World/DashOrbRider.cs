using System.Reflection;
using ProjectLx.PlayerRuntime;
using UnityEngine;

/// <summary>
/// 대시 오브를 탄 플레이어의 움직임을 맡는다. DashOrb가 실행 중에 플레이어에 붙인다 (프리팹에 미리 붙일 필요 없음).
///   진입(멈춤) → 발사(중력 없이 정해진 속도) → 관성(가로 속도를 천천히 입력 속도로) 순서.
/// 새 Player · 옛 Player(Player_Before) 모두 PlayerActor로 다룬다.
/// Player 코드는 고치지 않고, Player.FixedUpdate가 끝난 다음에 속도를 덮어쓴다 (실행 순서 100).
/// </summary>
[DefaultExecutionOrder(100)]
public class DashOrbRider : MonoBehaviour
{
    private enum Phase { None, Hold, Carry, Tail }

    private const float InputDeadZone = 0.35f;
    private PlayerActor player;
    private FieldInfo remainingAirJumpsField;
    private Rigidbody2D rb;
    private Phase phase;
    private DashOrb orb;
    private float phaseStart;
    private Vector2 holdStart;
    private Vector2 entryDir;
    private Vector2 launchVelocity;
    private float tailX;
    private bool frozenByMe;

    public bool IsRiding => phase == Phase.Hold || phase == Phase.Carry;

    private void Awake()
    {
        player = GetComponent<PlayerActor>();
        rb = GetComponent<Rigidbody2D>();
        // 남은 공중 점프 수는 공개되어 있지 않아서, 실제 이동 컴포넌트 종류에서 찾는다.
        if (player != null && player.Move != null)
            remainingAirJumpsField = player.Move.GetType().GetField("remainingAirJumps", BindingFlags.Instance | BindingFlags.NonPublic);
    }

    /// <summary>오브에 들어간다. 들어갈 수 없는 상태면 false.</summary>
    public bool TryEnter(DashOrb target)
    {
        if (player == null || rb == null || target == null) return false;
        if (phase == Phase.Hold) return false;
        if (SceneFader.IsPlayerControlBlocked) return false;

        PlayerActionStateComponent state = player.ActionState;
        if (state == null || state.isDead || state.isHitStunned || state.isAwakening || state.isSkillActive) return false;
        // 일반 대시 중이면 대시가 끝난 뒤에 잡는다 (오브의 TriggerStay가 다시 부른다).
        if (state.isDashing && phase != Phase.Carry) return false;

        Vector2 v = rb.linearVelocity;
        if (phase == Phase.Carry) v = launchVelocity;
        entryDir = v.sqrMagnitude > 0.25f ? v.normalized : new Vector2(player.isFacingRight ? 1f : -1f, 0f);
        if (target.snapEntryDirection) entryDir = Snap8(entryDir);

        player.Attack?.CancelCurrentAttack();
        player.Move.ClearJumpRequest();
        state.EnterDash();
        if (!frozenByMe)
        {
            player.SetPhysicsFreeze(true);
            frozenByMe = true;
        }

        orb = target;
        holdStart = rb.position;
        rb.linearVelocity = Vector2.zero;
        phase = Phase.Hold;
        phaseStart = Time.time;

        Refill(target);
        return true;
    }

    private void Refill(DashOrb target)
    {
        if (target.refillAirDash) player.Move.lastDashTime = -999f;
        if (target.refillAirJumps && remainingAirJumpsField != null)
            remainingAirJumpsField.SetValue(player.Move, player.Move.MaxAirJumps);
    }

    private void FixedUpdate()
    {
        if (phase == Phase.None) return;

        if (player == null || player.ActionState == null || SceneFader.IsPlayerControlBlocked
            || player.ActionState.isDead || player.ActionState.isHitStunned)
        {
            Stop(false);
            return;
        }

        switch (phase)
        {
            case Phase.Hold: TickHold(); break;
            case Phase.Carry: TickCarry(); break;
            case Phase.Tail: TickTail(); break;
        }
    }

    private void TickHold()
    {
        // 누가 상태를 가져갔으면 (피격 등) 그만둔다.
        if (!player.ActionState.isDashing) { Stop(false); return; }

        float t = Time.time - phaseStart;
        float k = Mathf.Clamp01(t / Mathf.Max(0.001f, orb.pullTime));
        k = k * k * (3f - 2f * k);
        rb.position = Vector2.Lerp(holdStart, orb.Center, k);
        rb.linearVelocity = Vector2.zero;

        if (t >= orb.holdTime) Launch();
    }

    private void Launch()
    {
        Vector2 input = player.moveInput;
        Vector2 dir = input.magnitude > InputDeadZone ? Snap8(input) : entryDir;
        launchVelocity = dir * orb.launchSpeed;

        rb.position = orb.Center;
        rb.linearVelocity = launchVelocity;
        if (Mathf.Abs(dir.x) > 0.01f)
        {
            player.isFacingRight = dir.x > 0f;
            if (player.sr != null) player.sr.flipX = !player.isFacingRight;
        }
        player.Animation?.PlayDash(orb.carryTime + 0.05f);
        player.NotifyJumpStarted();   // 땅 위에서 위로 쏠 때 바로 착지 판정되지 않게
        orb.NotifyLaunched();

        phase = Phase.Carry;
        phaseStart = Time.time;
        if (orb.carryTime <= 0f) BeginTail();
    }

    private void TickCarry()
    {
        if (!player.ActionState.isDashing) { Stop(false); return; }

        // 벽·천장에 막혔으면 (실제 속도가 많이 줄었으면) 바로 관성 단계로
        Vector2 actual = rb.linearVelocity;
        bool blocked = Vector2.Dot(actual, launchVelocity) < launchVelocity.sqrMagnitude * 0.3f;
        if (blocked || Time.time - phaseStart >= orb.carryTime) { BeginTail(); return; }

        rb.linearVelocity = launchVelocity;
    }

    private void BeginTail()
    {
        if (frozenByMe)
        {
            player.SetPhysicsFreeze(false);   // 중력을 되돌린다 (속도는 0이 되므로 아래에서 다시 넣는다)
            frozenByMe = false;
        }
        if (player.ActionState.isDashing) player.ActionState.EnterNormal();

        tailX = launchVelocity.x;
        float vy = launchVelocity.y * orb.keepVertical;
        rb.linearVelocity = new Vector2(tailX, vy);

        phase = Phase.Tail;
        phaseStart = Time.time;
    }

    private void TickTail()
    {
        // Player.FixedUpdate의 ExecuteMove가 방금 가로 속도를 입력 속도로 바꿨다. 그걸 천천히 따라가게 덮어쓴다.
        if (!player.ActionState.CanMove() || player.isGrounded || Time.time - phaseStart >= orb.tailTime)
        {
            Stop(true);
            return;
        }

        // 입력이 원하는 속도. (ExecuteMove가 남긴 값은 이미 부드럽게 섞인 값이라 쓰지 않는다)
        float target = player.moveInput.x * player.Move.moveSpeed;
        if (!player.isGrounded) target *= player.Move.airControlMin;
        tailX = Mathf.Lerp(tailX, target, 1f - Mathf.Exp(-orb.horizontalEase * Time.fixedDeltaTime));
        if (Mathf.Abs(tailX - target) < 0.3f) { Stop(true); return; }
        rb.linearVelocity = new Vector2(tailX, rb.linearVelocity.y);
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (phase != Phase.Tail) return;
        // 옆벽에 부딪히면 관성을 버린다 (벽에 붙은 채로 미끄러지지 않게)
        foreach (ContactPoint2D c in collision.contacts)
            if (Mathf.Abs(c.normal.x) > 0.7f && Mathf.Sign(c.normal.x) != Mathf.Sign(tailX)) { Stop(true); return; }
    }

    private void Stop(bool keepVelocity)
    {
        if (frozenByMe)
        {
            Vector2 v = rb.linearVelocity;
            player.SetPhysicsFreeze(false);
            frozenByMe = false;
            if (keepVelocity) rb.linearVelocity = v;
        }
        if (phase == Phase.Hold || phase == Phase.Carry)
        {
            if (player.ActionState != null && player.ActionState.isDashing) player.ActionState.EnterNormal();
        }
        phase = Phase.None;
        orb = null;
    }

    private void OnDisable()
    {
        if (phase != Phase.None && player != null && rb != null) Stop(false);
    }

    private static Vector2 Snap8(Vector2 v)
    {
        if (v.sqrMagnitude < 0.0001f) return Vector2.right;
        float a = Mathf.Atan2(v.y, v.x);
        float step = Mathf.PI / 4f;
        a = Mathf.Round(a / step) * step;
        return new Vector2(Mathf.Cos(a), Mathf.Sin(a));
    }
}
