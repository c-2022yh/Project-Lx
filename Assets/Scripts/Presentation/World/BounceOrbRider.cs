using System.Reflection;
using ProjectLx.PlayerRuntime;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 튕김 구슬(BounceOrb)을 탄 플레이어의 움직임과 버튼 입력을 맡는다. 구슬이 실행 중에 플레이어에 붙인다.
///   - 버튼: PlayerInput의 Attack · Jump 액션을 그대로 읽어 누른 시각을 기억한다 (키를 직접 박지 않음).
///   - 튕김: 멈춤 없이 바로 앞쪽 위로 속도를 넣고, 가로 속도를 잠깐 유지했다가 입력 속도로 천천히 돌린다.
/// Player 코드는 고치지 않고, Player.FixedUpdate가 끝난 다음에 가로 속도만 덮어쓴다 (실행 순서 100).
/// 대시 오브용 DashOrbRider와는 따로 움직인다.
/// </summary>
[DefaultExecutionOrder(100)]
public class BounceOrbRider : MonoBehaviour
{
    private const float InputDeadZone = 0.35f;

    private PlayerActor player;
    private Rigidbody2D rb;
    private PlayerInput input;
    private InputAction attackAction, jumpAction;
    private FieldInfo remainingAirJumpsField;

    private float lastAttackPress = float.NegativeInfinity;
    private float lastJumpPress = float.NegativeInfinity;
    private float consumedUntil = float.NegativeInfinity;

    private bool riding;
    private BounceOrb orb;
    private float startTime;
    private float tailX;

    public bool IsRiding => riding;

    private void Awake()
    {
        player = GetComponent<PlayerActor>();
        rb = GetComponent<Rigidbody2D>();
        input = GetComponent<PlayerInput>();
        if (input == null) input = GetComponentInParent<PlayerInput>();
        if (player != null && player.Move != null)
            remainingAirJumpsField = player.Move.GetType().GetField("remainingAirJumps", BindingFlags.Instance | BindingFlags.NonPublic);
    }

    private void Update()
    {
        if (input == null || input.actions == null) return;
        if (attackAction == null) attackAction = input.actions.FindAction("Attack", false);
        if (jumpAction == null) jumpAction = input.actions.FindAction("Jump", false);
        if (attackAction != null && attackAction.WasPressedThisFrame()) lastAttackPress = Time.time;
        if (jumpAction != null && jumpAction.WasPressedThisFrame()) lastJumpPress = Time.time;
    }

    /// <summary>since 이후에 누른(아직 안 쓴) 버튼이 있으면 쓴 것으로 표시하고 true.</summary>
    public bool ConsumePress(BounceOrb.TriggerButton button, float since)
    {
        // 같은 프레임에 구슬이 먼저 Update되면 이번 입력을 아직 못 읽었을 수 있어서 여기서도 한 번 읽는다.
        Update();
        float from = Mathf.Max(since, consumedUntil);
        bool attack = button != BounceOrb.TriggerButton.Jump && lastAttackPress > from;
        bool jump = button != BounceOrb.TriggerButton.Attack && lastJumpPress > from;
        if (!attack && !jump) return false;
        consumedUntil = Time.time;
        return true;
    }

    /// <summary>튕긴다. 튕길 수 없는 상태면 false.</summary>
    public bool TryBounce(BounceOrb target)
    {
        if (player == null || rb == null || target == null) return false;
        if (SceneFader.IsPlayerControlBlocked) return false;
        PlayerActionStateComponent state = player.ActionState;
        if (state == null || state.isDead || state.isHitStunned || state.isAwakening || state.isSkillActive) return false;
        // 대시 오브를 타는 중이면 그쪽이 끝난 뒤에
        DashOrbRider dashRider = GetComponent<DashOrbRider>();
        if (dashRider != null && dashRider.IsRiding) return false;

        // 누른 버튼이 공격 · 점프로도 나가지 않게 지운다
        player.ClearBufferedActionInputs();
        player.Attack?.CancelCurrentAttack();
        if (state.isDashing) state.EnterNormal();

        float x = player.moveInput.x;
        float dir = Mathf.Abs(x) > InputDeadZone ? Mathf.Sign(x) : (player.isFacingRight ? 1f : -1f);
        player.isFacingRight = dir > 0f;
        if (player.sr != null) player.sr.flipX = !player.isFacingRight;

        orb = target;
        tailX = dir * target.forwardSpeed;
        // 닿는 범위가 넓어서, 튕기는 자리는 늘 구슬 중심으로 맞춘다 (어디서 눌러도 같은 길로 날아가게)
        if (target.snapToCenter) rb.position = target.Center;
        rb.linearVelocity = new Vector2(tailX, target.upSpeed);
        player.NotifyJumpStarted();   // 바로 착지 판정되지 않게
        Refill(target);

        riding = true;
        startTime = Time.time;
        return true;
    }

    private void Refill(BounceOrb target)
    {
        if (target.refillAirDash) player.Move.lastDashTime = -999f;
        if (target.refillAirJumps && remainingAirJumpsField != null)
            remainingAirJumpsField.SetValue(player.Move, player.Move.MaxAirJumps);
    }

    private void FixedUpdate()
    {
        if (!riding) return;
        PlayerActionStateComponent state = player != null ? player.ActionState : null;
        float t = Time.time - startTime;
        if (orb == null || state == null || SceneFader.IsPlayerControlBlocked || state.isDead || state.isHitStunned
            || state.isDashing || !state.CanMove() || t >= orb.tailTime
            || (t > 0.06f && player.isGrounded))
        {
            Stop();
            return;
        }

        // Player.FixedUpdate의 ExecuteMove가 가로 속도를 입력 속도로 바꿨다. 튕긴 속도를 이어 가게 덮어쓴다.
        if (t >= orb.keepForwardTime)
        {
            float target = player.moveInput.x * player.Move.moveSpeed;
            if (!player.isGrounded) target *= player.Move.airControlMin;
            tailX = Mathf.Lerp(tailX, target, 1f - Mathf.Exp(-orb.horizontalEase * Time.fixedDeltaTime));
            if (Mathf.Abs(tailX - target) < 0.3f) { Stop(); return; }
        }
        rb.linearVelocity = new Vector2(tailX, rb.linearVelocity.y);
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (!riding) return;
        // 옆벽에 부딪히면 관성을 버린다 (벽에 붙은 채로 미끄러지지 않게)
        foreach (ContactPoint2D c in collision.contacts)
            if (Mathf.Abs(c.normal.x) > 0.7f && Mathf.Sign(c.normal.x) != Mathf.Sign(tailX)) { Stop(); return; }
    }

    private void Stop()
    {
        riding = false;
        orb = null;
    }

    private void OnDisable()
    {
        riding = false;
        orb = null;
        lastAttackPress = lastJumpPress = float.NegativeInfinity;
    }
}
