#pragma warning disable CS0108 // Concrete API intentionally hides the shared compatibility view.
using System.Collections;
using UnityEngine;
using System.Collections.Generic;
using UnityEngine.InputSystem;

//플레이어 전체 통제하는 스크립트
public abstract partial class Player : global::ProjectLx.PlayerRuntime.PlayerActor
{
    [SerializeField] private PlayerActionState actionState = new PlayerActionState();
    [SerializeField] private PlayerPersistence persistence = new PlayerPersistence();
    private global::ProjectLx.PlayerRuntime.PlayerModule[] modules;
    internal global::ProjectLx.PlayerRuntime.PlayerModule[] Modules => modules;
    [System.NonSerialized]
    private bool modulesEnabled;

    //컴포넌트
    [Header("Components")]
    public Rigidbody2D rb { get; private set; }
    [SerializeField] private SpriteRenderer spriteRenderer;
    public SpriteRenderer sr => spriteRenderer;

    //플레이어 상태 처리
    [Header("State Data")]
    public bool isGrounded;
    public Vector2 moveInput;
    public bool isFacingRight = true;

    [Header("Input Buffer")]
    [Tooltip("Seconds to remember a basic attack pressed before the current action finishes. Jump uses PlayerMove > Buffer Time.")]
    [SerializeField, Min(0f)] private float attackBufferTime = 0.15f;
    private float lastAttackRequestTime = float.NegativeInfinity;

    [System.NonSerialized]
    private PlayerMotor motor;
    public Transform groundCheck { get => motor.Grounding.groundCheck; set => motor.Grounding.groundCheck = value; }
    public LayerMask groundLayer { get => motor.Grounding.groundLayer; set => motor.Grounding.groundLayer = value; }

    //중력 값을 저장하는 변수 freeze 함수 내부에서 사용
    [System.NonSerialized]
    private float originalGravity;
    [System.NonSerialized]
    private float originalDrag;

    //현재 상호작용 가능한 오브젝트 참조
    [System.NonSerialized]
    private IInteractable currentInteractable;

    


    //컴포넌트 참조
    [field: System.NonSerialized]
    public PlayerState currentState { get; private set; }
    [field: System.NonSerialized]
    public PlayerMove Move { get; private set; }
    [field: System.NonSerialized]
    public PlayerAttack Attack { get; private set; }
    [field: System.NonSerialized]
    public PlayerSkill Skill { get; private set; }
    [field: System.NonSerialized]
    public PlayerHealth Health { get; private set; }
    [field: System.NonSerialized]
    public PlayerHitReaction HitReaction { get; private set; }
    [field: System.NonSerialized]
    public PlayerRespawn Respawn { get; private set; }
    [field: System.NonSerialized]
    public PlayerEnergy Energy { get; private set; }
    [field: System.NonSerialized]
    public PlayerAwakening Awakening { get; private set; }
    [field: System.NonSerialized]
    public PlayerActionState ActionState { get; private set; }
    [field: System.NonSerialized]
    public PlayerAnimation Animation { get; private set; }
    [field: System.NonSerialized]
    public PlayerStats Stats { get; private set; }


    //처음 한번만 실행하는 함수
    //변수 초기화
    protected virtual void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.freezeRotation = true;

        motor = GetComponent<PlayerMotor>();
        var combat = GetComponent<PlayerCombat>();
        var vitals = GetComponent<PlayerVitals>();
        var presentation = GetComponent<PlayerPresentation>();
        Move = motor.Move;
        Attack = combat.Attack;
        Skill = combat.Skill;
        Awakening = combat.Awakening;
        Health = vitals.Health;
        Energy = vitals.Energy;
        Stats = vitals.Stats;
        HitReaction = vitals.HitReaction;
        Respawn = vitals.Respawn;
        Animation = presentation.Animation;
        ActionState = actionState;
        modules = new global::ProjectLx.PlayerRuntime.PlayerModule[]
        {
            actionState, Stats, Health, Energy, Move, Attack, Skill,
            HitReaction, Respawn, Animation, Awakening, combat.KillTracker,
            presentation.WeaponVisualState, persistence
        };
        foreach (var module in modules)
        {
            MonoBehaviour owner = module == Move ? motor
                : module == Attack || module == Skill || module == Awakening || module == combat.KillTracker ? (MonoBehaviour)combat
                : module == Animation || module == presentation.WeaponVisualState ? presentation
                : module == actionState || module == persistence ? this : vitals;
            module.Bind(owner);
        }
        motor.Grounding.Initialize(this);
        foreach (var module in modules) module.ModuleAwake();

        global::ProjectLx.PlayerRuntime.PlayerActionBindings.Ensure(gameObject);
        ChangeState(new NormalState(this));
    }

    protected virtual void OnEnable()
    {
        if (modules == null) return;
        modulesEnabled = true;
        foreach (var module in modules) module.ModuleOnEnable();
    }

    protected virtual void Start()
    {
        foreach (var module in modules) module.ModuleStart();
    }

    protected virtual void Update()
    {
        foreach (var module in modules) module.ModuleUpdate();
    }

    protected virtual void OnDestroy()
    {
        if (modules == null) return;
        foreach (var module in modules) module.ModuleOnDestroy();
    }
    protected virtual void FixedUpdate()
    {
        Move.UpdateDropCollisions();
        //땅에 닿았는지 체크
        isGrounded = motor.Grounding.CheckGrounded();
        Move.TickMovementAudio();

        if (SceneFader.IsPlayerControlBlocked)
        {
            ClearBufferedActionInputs();
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        }
        else
        {
            Move.ExecuteMove();
            ProcessBufferedAttack();
            Move.ExecuteJump();
        }
        Move.ApplyApexGravity();
        Move.ApplyFallSpeedLimit();

        //currentState?.DoFixedUpdate();
    }

    public void NotifyJumpStarted() => motor.Grounding.NotifyJumpStarted();
    public bool TryGetGroundSupport(out Collider2D ground, out Vector2 point)
        => motor.Grounding.TryGetGroundSupport(out ground, out point);
    public bool TryGetDropPlatforms(List<Collider2D> platforms)
        => motor.Grounding.TryGetDropPlatforms(platforms);

    //인풋시스템과 연결
    public void OnMove(InputValue value) { moveInput = value.Get<Vector2>(); } //방향값 설정
    
    public void OnJump(InputValue value)
    {
        if (!value.isPressed || !CanBufferActionInput()) return;
        lastAttackRequestTime = float.NegativeInfinity;
        Move.RequestJump();
    }
    public void OnDash(InputValue value) { if (value.isPressed && ActionState.CanDash()) Move.ExecuteDash(); }
    public void OnAttack(InputValue value)
    {
        if (!value.isPressed || !CanBufferActionInput()) return;
        Move.ClearJumpRequest();
        lastAttackRequestTime = Time.time;
        ProcessBufferedAttack();
    }

    private bool CanBufferActionInput()
    {
        return !SceneFader.IsPlayerControlBlocked && ActionState != null && !ActionState.isDead && !ActionState.isHitStunned
            && !ActionState.isAwakening && (Health == null || !Health.IsDead);
    }

    private void ProcessBufferedAttack()
    {
        if (!CanBufferActionInput())
        {
            ClearBufferedActionInputs();
            return;
        }

        if (Time.time - lastAttackRequestTime > attackBufferTime)
        {
            lastAttackRequestTime = float.NegativeInfinity;
            return;
        }

        if (!ActionState.CanAttack()) return;
        lastAttackRequestTime = float.NegativeInfinity;
        Attack.ExecuteAttack();
    }

    public void ClearBufferedActionInputs()
    {
        lastAttackRequestTime = float.NegativeInfinity;
        if (Move != null) Move.ClearJumpRequest();
    }

    protected virtual void OnDisable()
    {
        ClearBufferedActionInputs();
        if (!modulesEnabled) return;
        modulesEnabled = false;
        foreach (var module in modules) module.ModuleOnDisable();
        foreach (var module in modules) module.StopAllCoroutines();
    }

    public void OnSkillX(InputValue value) => OnParry(value);
    public void OnSkillA(InputValue value) => OnSkill1(value);
    public void OnSkillS(InputValue value) => OnSkill2(value);
    public void OnSkillD(InputValue value) => OnSkill3(value);
    public void OnSkillF(InputValue value) => OnSkill4(value);

    public void OnParry(InputValue value) { if (value.isPressed) global::ProjectLx.PlayerRuntime.PlayerActions.UseSkill(this, global::ProjectLx.PlayerRuntime.PlayerActionId.Parry); }
    public void OnSkill1(InputValue value) { if (value.isPressed) global::ProjectLx.PlayerRuntime.PlayerActions.UseSkill(this, global::ProjectLx.PlayerRuntime.PlayerActionId.Skill1); }
    public void OnSkill2(InputValue value) { if (value.isPressed) global::ProjectLx.PlayerRuntime.PlayerActions.UseSkill(this, global::ProjectLx.PlayerRuntime.PlayerActionId.Skill2); }
    public void OnSkill3(InputValue value) { if (value.isPressed) global::ProjectLx.PlayerRuntime.PlayerActions.UseSkill(this, global::ProjectLx.PlayerRuntime.PlayerActionId.Skill3); }
    public void OnSkill4(InputValue value) { if (value.isPressed) global::ProjectLx.PlayerRuntime.PlayerActions.UseSkill(this, global::ProjectLx.PlayerRuntime.PlayerActionId.Skill4); }
    public void OnHeal(InputValue value) { if (value.isPressed) global::ProjectLx.PlayerRuntime.PlayerActions.UseSkill(this, global::ProjectLx.PlayerRuntime.PlayerActionId.Heal); }

    //평상시 Q는 각성을 시도하고, 각성 중 Q는 폭주 유물의 초토화를 시도한다.
    //초토화는 PlayerSkill 내부에서 별도로 실행하므로 X/A/S/D/F 슬롯을 차지하지 않는다.
    public void OnAwaken(InputValue value)
    {
        if (SceneFader.IsPlayerControlBlocked || !value.isPressed || Awakening == null || ActionState == null) return;

        if (Awakening.IsAwakened)
        {
            Skill?.TryUseAwakeningSkill(this);
            return;
        }

        if (ActionState.CanAwakening()) Awakening.TryAwaken(this);
    }

    //public void OnTransformSuper(InputValue value) { if (value.isPressed && ActionState.CanTransform()) currentState?.OnTransformSuper(); }
    //public void OnTransformAnimal(InputValue value) { if (value.isPressed && ActionState.CanTransform()) currentState?.OnTransformAnimal(); }

    public void OnInteract()
    {
        if (SceneFader.IsPlayerControlBlocked) return;
        currentInteractable?.Interact(this);
    }


    public void ChangeState(PlayerState newState)
    {
        currentState?.ExitTransform();
        currentState = newState;
        currentState.EnterTransform();
    }
    

    [System.NonSerialized]
    private bool isPhysicsFrozen = false;

    // 중력 일시정지 함수
    public void SetPhysicsFreeze(bool freeze)
    {
        if (freeze)
        {
            if (isPhysicsFrozen) return;

            isPhysicsFrozen = true;

            originalGravity = rb.gravityScale;
            originalDrag = rb.linearDamping;

            rb.gravityScale = 0f;
            rb.linearDamping = 0f;
            rb.linearVelocity = Vector2.zero;
        }
        else
        {
            if (!isPhysicsFrozen) return;

            isPhysicsFrozen = false;

            rb.gravityScale = originalGravity;
            rb.linearDamping = originalDrag;
            rb.linearVelocity = Vector2.zero;
        }
    }

    //현재 상호작용 가능한 오브젝트 설정
    public void SetInteractable(IInteractable interactable)
    {
        currentInteractable = interactable;
    }

    public void ClearInteractable(IInteractable interactable)
    {
        if (currentInteractable == interactable)
        {
            currentInteractable = null;
        }
    }

}

#pragma warning restore CS0108
