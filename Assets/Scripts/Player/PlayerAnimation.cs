#pragma warning disable CS0108 // Concrete API intentionally hides the shared compatibility view.
using System.Collections;
using UnityEngine;

//플레이어의 애니메이션 출력을 처리하는 스크립트
[System.Serializable]
public partial class PlayerAnimation : global::ProjectLx.PlayerRuntime.PlayerModule, global::ProjectLx.PlayerRuntime.IPlayerAnimation
{
    [System.NonSerialized]
    private Player player;
    [System.NonSerialized]
    private PlayerSkill playerSkill;
    [System.NonSerialized]
    private PlayerHealth playerHealth;
    [System.NonSerialized]
    private bool hasReactionAnimationParameters;

    [Header("Respawn Animation") ]
    [SerializeField] private string respawnStateName = "Base Layer.Player_Idle";
    private bool hasSkillAnimationParameters;
    private bool hasLegacySkillAnimationParameters;
    [Header("Shared Skill Motion")]
    [SerializeField] private string sharedSkillStateName = "Base Layer.Player_Skill";
    [Tooltip("A unique placeholder clip used only by the common Skill state.")]
    [SerializeField] private AnimationClip skillMotionPlaceholder;
    [System.NonSerialized] private global::ProjectLx.PlayerRuntime.PlayerSkillMotionPlayer skillMotionPlayer;
    [System.NonSerialized] private SkillMotionProfile warnedMotionProfile;
    [System.NonSerialized]
    private bool hasAwakeningAnimationParameters;
    [SerializeField] private Animator animator;

    [Header("Walk To Run Animation")]
    [Tooltip("Seconds of continuous grounded movement in the same direction before the run animation starts.")]
    [SerializeField, Min(0f)] private float runStartDelay = 0.6f;
    [Header("Airborne Animation")]
    [Tooltip("Presentation-only grace period for brief ground contact gaps. Physical grounding is unchanged.")]
    [SerializeField, Min(0f)] private float minimumAirTime = 0.08f;
    [Tooltip("Minimum downward speed required for the fall animation.")]
    [SerializeField, Min(0f)] private float minimumFallSpeed = 0.5f;
    [Tooltip("Seconds of continuous descent before the fall animation can start.")]
    [SerializeField, Min(0f)] private float fallConfirmationTime = 0.06f;
    [System.NonSerialized]
    private global::ProjectLx.PlayerRuntime.PlayerAirborneAnimationState airborneAnimation;

    [Header("Double Jump Animation")]
    [SerializeField] private string doubleJumpStateName = "Base Layer.Player_DoubleJump";
    [System.NonSerialized] private bool isDoubleJumpAnimating;
    [System.NonSerialized] private bool hasDoubleJumpParameter;
    [System.NonSerialized] private bool warnedMissingDoubleJump;
    [System.NonSerialized] private bool hasDoubleJumpTrigger;
    private static readonly int DoubleJump = Animator.StringToHash("DoubleJump");
    private static readonly int IsDoubleJumping = Animator.StringToHash("IsDoubleJumping");

    private float continuousMoveTime;
    [System.NonSerialized]
    private int continuousMoveDirection;
    [System.NonSerialized]
    private bool hasRunningAnimationParameter;

    //애니메이션 제어 변수
    private static readonly int Speed = Animator.StringToHash("Speed");
    private static readonly int IsRunning = Animator.StringToHash("IsRunning");
    private static readonly int IsGrounded = Animator.StringToHash("IsGrounded");
    private static readonly int VerticalVelocity = Animator.StringToHash("VerticalVelocity");

    private static readonly int IsDashing = Animator.StringToHash("IsDashing");
    private static readonly int IsDashAnimating = Animator.StringToHash("IsDashAnimating");

    private static readonly int AttackIndex = Animator.StringToHash("AttackIndex");
    private static readonly int Attack = Animator.StringToHash("Attack");
    private static readonly int IsAttacking = Animator.StringToHash("IsAttacking");




    private static readonly int SkillIndex = Animator.StringToHash("SkillIndex");
    private static readonly int Skill = Animator.StringToHash("Skill");
    private static readonly int IsSkillActive = Animator.StringToHash("IsSkillActive");

    private static readonly int Awakening = Animator.StringToHash("Awakening");
    private static readonly int IsAwakening = Animator.StringToHash("IsAwakening");

    private static readonly int Hit = Animator.StringToHash("Hit");
    private static readonly int IsHitStunned = Animator.StringToHash("IsHitStunned");
    private static readonly int IsDead = Animator.StringToHash("IsDead");

    [System.NonSerialized]
    private bool isDashAnimating;

    private bool IsDeadNow => (playerHealth != null && playerHealth.IsDead)
        || (player != null && player.ActionState != null && player.ActionState.isDead);
    private bool IsHitStunnedNow => player != null && player.ActionState != null
        && player.ActionState.isHitStunned;


    internal override void ModuleAwake()
    {
        player = GetComponent<Player>();
        playerSkill = GetComponent<PlayerSkill>();
        playerHealth = GetComponent<PlayerHealth>();
        CacheSkillAnimationParameters();
        CacheAwakeningAnimationParameters();
        CacheReactionAnimationParameters();
        CacheRunningAnimationParameter();
    }

    internal override void ModuleOnEnable()
    {
        if (playerSkill != null) playerSkill.OnSkillUsed += HandleSkillUsed;
    }

    internal override void ModuleOnDisable()
    {
        skillMotionPlayer?.Dispose();
        ResetDoubleJumpAnimation();
        airborneAnimation.Reset();
        ResetRunningAnimation();
        if (playerSkill != null) playerSkill.OnSkillUsed -= HandleSkillUsed;
        ResetAwakeningAnimation();
        if (animator != null && hasSkillAnimationParameters)
        {
            if (hasLegacySkillAnimationParameters) animator.ResetTrigger(Skill);
            animator.SetBool(IsSkillActive, false);
        }
    }

    // Controllers without IsRunning can keep using their existing movement animations.
    private void CacheRunningAnimationParameter()
    {
        if (animator == null || animator.runtimeAnimatorController == null) return;
        foreach (AnimatorControllerParameter parameter in animator.parameters)
        {
            if (parameter.nameHash == IsRunning && parameter.type == AnimatorControllerParameterType.Bool)
            {
                hasRunningAnimationParameter = true;
                break;
            }
        }
    }

    private void ResetRunningAnimation()
    {
        continuousMoveTime = 0f;
        continuousMoveDirection = 0;
        if (animator != null && hasRunningAnimationParameter)
            animator.SetBool(IsRunning, false);
    }

    private void UpdateRunningAnimation()
    {
        float inputX = player.moveInput.x;
        float velocityX = player.rb.linearVelocity.x;
        // Require input and actual movement: holding against a wall must not build up run time.
        if (!airborneAnimation.IsGrounded || !player.ActionState.isNormal || IsDeadNow ||
            isDashAnimating || Mathf.Abs(inputX) <= 0.01f || Mathf.Abs(velocityX) <= 0.1f ||
            Mathf.Sign(inputX) != Mathf.Sign(velocityX))
        {
            ResetRunningAnimation();
            return;
        }

        int direction = inputX > 0f ? 1 : -1;
        if (direction != continuousMoveDirection)
        {
            ResetRunningAnimation();
            continuousMoveDirection = direction;
        }

        continuousMoveTime += Time.deltaTime;
        if (hasRunningAnimationParameter)
            animator.SetBool(IsRunning, continuousMoveTime >= runStartDelay);
    }

    // Existing controllers remain usable until the skill parameters are added.
    private void CacheSkillAnimationParameters()
    {
        if (animator == null || animator.runtimeAnimatorController == null) return;
        bool hasIndex = false;
        bool hasTrigger = false;
        bool hasActive = false;
        foreach (AnimatorControllerParameter parameter in animator.parameters)
        {
            if (parameter.nameHash == SkillIndex && parameter.type == AnimatorControllerParameterType.Int) hasIndex = true;
            if (parameter.nameHash == Skill && parameter.type == AnimatorControllerParameterType.Trigger) hasTrigger = true;
            if (parameter.nameHash == IsSkillActive && parameter.type == AnimatorControllerParameterType.Bool) hasActive = true;
        }
        hasSkillAnimationParameters = hasActive;
        hasLegacySkillAnimationParameters = hasIndex && hasTrigger && hasActive;
    }

    private void CacheAwakeningAnimationParameters()
    {
        if (animator == null || animator.runtimeAnimatorController == null) return;
        bool hasTrigger = false;
        bool hasActive = false;
        foreach (AnimatorControllerParameter parameter in animator.parameters)
        {
            if (parameter.nameHash == Awakening && parameter.type == AnimatorControllerParameterType.Trigger) hasTrigger = true;
            if (parameter.nameHash == IsAwakening && parameter.type == AnimatorControllerParameterType.Bool) hasActive = true;
        }
        hasAwakeningAnimationParameters = hasTrigger && hasActive;
    }

    private void ResetAwakeningAnimation()
    {
        if (animator == null || !hasAwakeningAnimationParameters) return;
        animator.ResetTrigger(Awakening);
        animator.SetBool(IsAwakening, false);
    }

    private void CacheReactionAnimationParameters()
    {
        if (animator == null || animator.runtimeAnimatorController == null) return;
        bool hasHit = false, hasStun = false, hasDead = false;
        foreach (AnimatorControllerParameter parameter in animator.parameters)
        {
            if (parameter.nameHash == Hit && parameter.type == AnimatorControllerParameterType.Trigger) hasHit = true;
            if (parameter.nameHash == IsHitStunned && parameter.type == AnimatorControllerParameterType.Bool) hasStun = true;
            if (parameter.nameHash == IsDead && parameter.type == AnimatorControllerParameterType.Bool) hasDead = true;
        }
        hasReactionAnimationParameters = hasHit && hasStun && hasDead;
        if (!hasReactionAnimationParameters)
            Debug.LogWarning("Add Animator parameters: Hit (Trigger), IsHitStunned (Bool), IsDead (Bool).", Owner);
    }

    private void CancelActionAnimation()
    {
        skillMotionPlayer?.Stop();
        ResetDoubleJumpAnimation();
        ResetRunningAnimation();
        StopAllCoroutines();
        isDashAnimating = false;
        ResetAwakeningAnimation();
        if (animator == null) return;
        animator.ResetTrigger(Attack);
        animator.SetBool(IsAttacking, false);
        animator.SetBool(IsDashing, false);
        animator.SetBool(IsDashAnimating, false);
        if (hasSkillAnimationParameters)
        {
            if (hasLegacySkillAnimationParameters) animator.ResetTrigger(Skill);
            animator.SetBool(IsSkillActive, false);
        }
    }

    public void PlayHit()
    {
        if (IsDeadNow) return;
        CancelActionAnimation();
        if (animator == null || !hasReactionAnimationParameters) return;
        animator.SetBool(IsDead, false);
        animator.SetBool(IsHitStunned, true);
        animator.ResetTrigger(Hit);
        animator.SetTrigger(Hit);
    }

    public void PlayDeath()
    {
        CancelActionAnimation();
        if (animator == null || !hasReactionAnimationParameters) return;
        animator.ResetTrigger(Hit);
        animator.SetBool(IsHitStunned, false);
        animator.SetBool(IsDead, true);
    }

    public void ResetOnRespawn()
    {
        airborneAnimation.Reset(player != null && player.isGrounded);
        CancelActionAnimation();
        if (animator == null) return;
        foreach (AnimatorControllerParameter parameter in animator.parameters)
            if (parameter.type == AnimatorControllerParameterType.Trigger)
                animator.ResetTrigger(parameter.nameHash);
        if (hasReactionAnimationParameters)
        {
            animator.SetBool(IsHitStunned, false);
            animator.SetBool(IsDead, false);
        }
        animator.SetFloat(Speed, 0f);
        animator.SetFloat(VerticalVelocity, 0f);
        animator.SetBool(IsGrounded, player != null && player.isGrounded);
        int stateHash = Animator.StringToHash(respawnStateName);
        if (animator.HasState(0, stateHash))
        {
            animator.Play(stateHash, 0, 0f);
            animator.Update(0f);
        }
        else
            Debug.LogWarning("Respawn state not found. Set Respawn State Name to the full Idle state path: " + respawnStateName, Owner);
    }

    private void HandleSkillUsed(SkillData skill)
    {
        if (skill != null) PlaySkill(skill);
    }

    public void PlaySkill(SkillData skill)
    {
        if (skill == null || animator == null || IsDeadNow || IsHitStunnedNow) return;
        skillMotionPlayer?.Stop();
        if (skill.motionProfile != null)
        {
            if (skillMotionPlayer == null)
                skillMotionPlayer = new global::ProjectLx.PlayerRuntime.PlayerSkillMotionPlayer();
            if (skillMotionPlayer.TryPlay(animator, skillMotionPlaceholder, sharedSkillStateName,
                skill.motionProfile, out string reason))
            {
                ResetRunningAnimation();
                ResetDoubleJumpAnimation();
                if (hasLegacySkillAnimationParameters) animator.ResetTrigger(Skill);
                warnedMotionProfile = null;
                return;
            }
            if (warnedMotionProfile != skill.motionProfile)
                Debug.LogWarning("Skill motion fallback: " + reason, Owner);
            warnedMotionProfile = skill.motionProfile;
        }
        PlaySkill(skill.animationType);
    }

    public void PlaySkill(SkillAnimationType animationType)
    {
        if (animator == null || !hasLegacySkillAnimationParameters || IsDeadNow || IsHitStunnedNow) return;
        skillMotionPlayer?.Stop();
        ResetRunningAnimation();
        animator.ResetTrigger(Skill);
        if (animationType == SkillAnimationType.None) return;
        ResetDoubleJumpAnimation();
        animator.SetInteger(SkillIndex, (int)animationType);
        animator.SetBool(IsSkillActive, true);
        animator.SetTrigger(Skill);
    }

    public void PlayAwakening()
    {
        if (animator == null || !hasAwakeningAnimationParameters || IsDeadNow || IsHitStunnedNow) return;
        skillMotionPlayer?.Stop();
        ResetDoubleJumpAnimation();
        ResetRunningAnimation();
        animator.ResetTrigger(Awakening);
        animator.SetBool(IsAwakening, true);
        animator.SetTrigger(Awakening);
    }

    internal override void ModuleUpdate()
    {
        if (animator == null || player == null || player.rb == null || player.ActionState == null) return;
        airborneAnimation.Step(player.isGrounded, player.rb.linearVelocity.y, Time.deltaTime,
            minimumAirTime, minimumFallSpeed, fallConfirmationTime);
        UpdateDoubleJumpAnimation();
        UpdateRunningAnimation();
        bool blocked = IsDeadNow || IsHitStunnedNow;
        if (hasReactionAnimationParameters)
        {
            animator.SetBool(IsDead, IsDeadNow);
            animator.SetBool(IsHitStunned, !IsDeadNow && IsHitStunnedNow);
        }
        animator.SetFloat(Speed, Mathf.Abs(player.rb.linearVelocity.x));
        animator.SetBool(IsGrounded, airborneAnimation.IsGrounded);
        animator.SetFloat(VerticalVelocity, airborneAnimation.VerticalVelocity);
        animator.SetBool(IsDashing, !blocked && player.ActionState.isDashing);
        animator.SetBool(IsAttacking, !blocked && player.ActionState.isAttacking);
        if (hasAwakeningAnimationParameters)
        {
            bool isAwakening = !blocked && player.ActionState.isAwakening;
            animator.SetBool(IsAwakening, isAwakening);
            if (!isAwakening) animator.ResetTrigger(Awakening);
        }
        if (hasSkillAnimationParameters)
        {
            bool isSkillActive = !blocked && player.ActionState.isSkillActive;
            animator.SetBool(IsSkillActive, isSkillActive);
            if (!isSkillActive)
            {
                skillMotionPlayer?.Stop();
                if (hasLegacySkillAnimationParameters) animator.ResetTrigger(Skill);
            }
            else skillMotionPlayer?.Tick(Time.deltaTime);
        }
    }


    //대쉬 시간 후에도 대쉬모션을 유지하기 위한 함수
    public void PlayDash(float holdTime)
    {
        if (animator == null || IsDeadNow || IsHitStunnedNow) return;
        CancelActionAnimation();
        StartCoroutine(DashAnimationRoutine(holdTime));
    }

    private IEnumerator DashAnimationRoutine(float holdTime)
    {
        isDashAnimating = true;
        animator.SetBool(IsDashAnimating, true);

        yield return new WaitForSeconds(holdTime);

        isDashAnimating = false;
        animator.SetBool(IsDashAnimating, false);
    }

    //공격 애니메이션 재생 함수
    public void PlayAttack(int index)
    {
        if (animator == null || IsDeadNow || IsHitStunnedNow) return;
        skillMotionPlayer?.Stop();
        ResetDoubleJumpAnimation();
        ResetRunningAnimation();
        animator.SetInteger(AttackIndex, index);
        animator.SetTrigger(Attack);
    }

    public void PlayDoubleJump()
    {
        if (animator == null || player == null || player.ActionState == null ||
            player.isGrounded || !player.ActionState.isNormal || IsDeadNow || IsHitStunnedNow) return;
        hasDoubleJumpParameter = false;
        hasDoubleJumpTrigger = false;
        if (animator.runtimeAnimatorController != null)
            foreach (AnimatorControllerParameter parameter in animator.parameters)
            {
                if (parameter.nameHash == IsDoubleJumping && parameter.type == AnimatorControllerParameterType.Bool)
                    hasDoubleJumpParameter = true;
                if (parameter.nameHash == DoubleJump && parameter.type == AnimatorControllerParameterType.Trigger)
                    hasDoubleJumpTrigger = true;
            }
        int stateHash = Animator.StringToHash(doubleJumpStateName);
        if (!hasDoubleJumpParameter || !hasDoubleJumpTrigger || !animator.HasState(0, stateHash))
        {
            if (!warnedMissingDoubleJump)
                Debug.LogWarning("Double jump animation needs DoubleJump (Trigger), IsDoubleJumping (Bool), and state: " + doubleJumpStateName, Owner);
            warnedMissingDoubleJump = true;
            return;
        }
        ResetRunningAnimation();
        isDoubleJumpAnimating = true;
        animator.SetBool(IsDoubleJumping, true);
        animator.ResetTrigger(DoubleJump);
        animator.SetTrigger(DoubleJump);
    }

    private void UpdateDoubleJumpAnimation()
    {
        if (isDoubleJumpAnimating && (player.isGrounded || !player.ActionState.isNormal ||
            IsDeadNow || IsHitStunnedNow || !animator.GetBool(IsDoubleJumping)))
            ResetDoubleJumpAnimation();
    }

    private void ResetDoubleJumpAnimation()
    {
        isDoubleJumpAnimating = false;
        if (animator != null && hasDoubleJumpParameter) animator.SetBool(IsDoubleJumping, false);
        if (animator != null && hasDoubleJumpTrigger) animator.ResetTrigger(DoubleJump);
    }
    

}

#pragma warning restore CS0108
