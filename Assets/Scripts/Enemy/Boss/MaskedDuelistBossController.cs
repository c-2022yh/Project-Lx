using System;
using System.Collections;
using ProjectLx.PlayerRuntime;
using UnityEngine;
using UnityEngine.Events;

[DisallowMultipleComponent]
[RequireComponent(typeof(Enemy), typeof(EnemyHealth), typeof(EnemyStats))]
[RequireComponent(typeof(Rigidbody2D), typeof(CapsuleCollider2D))]
public sealed class MaskedDuelistBossController : MonoBehaviour
{
    private enum Pattern { None, Combo, PiercingDash, Cast, DoubleJumpCombo, Counter }

    [Header("Presentation")]
    [SerializeField] private Animator animator;
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private UnityEvent onPhaseTwo = new();
    [SerializeField, Min(0.01f)] private float deathDuration = 0.8f;

    [Header("Boss Outline")]
    [SerializeField] private Color outlineColor = new(1f, 0.24f, 0.56f);
    [SerializeField, Range(2f, 32f)] private float outlineWidth = 18f;
    [SerializeField, Range(0f, 1f)] private float outlineStrength = 0.85f;

    [Header("Encounter")]
    [SerializeField] private bool autoBegin;
    [SerializeField] private LayerMask playerLayers;
    [SerializeField] private LayerMask solidLayers;
    [SerializeField, Min(0f)] private float moveSpeed = 3f;
    [SerializeField, Min(0.01f)] private float attackHeight = 1f;
    [SerializeField, Range(0.01f, 0.99f)] private float phaseTwoHealth = 0.5f;
    [SerializeField, Min(0.01f)] private float parryStagger = 0.8f;

    [Header("Jump")]
    [SerializeField, Min(0.1f)] private float jumpInterval = 2.6f;
    [SerializeField, Min(0.1f)] private float jumpDistance = 1.45f;
    [SerializeField, Min(0.1f)] private float jumpHeight = 0.85f;
    [SerializeField, Min(0.1f)] private float jumpDuration = 0.42f;
    [SerializeField, Min(0.1f)] private float doubleJumpHeight = 1.6f;
    [SerializeField, Min(0.1f)] private float doubleJumpDuration = 0.52f;

    [Header("Attacks")]
    [SerializeField, Min(0.1f)] private float meleeRange = 1.7f;
    [SerializeField, Min(0.1f)] private float dashRange = 5f;
    [SerializeField, Min(0f)] private float dashCooldown = 4.5f;
    [SerializeField, Min(0.1f)] private float castRange = 8f;
    [SerializeField, Min(0.1f)] private float castHeight = 0.6f;
    [SerializeField, Min(0.1f)] private float castSpeed = 10f;
    [SerializeField] private EnemyProjectile swordWavePrefab;
    [SerializeField] private AttackDamageSpec swordDamage = new()
    {
        damageType = DamageType.Physical, damageMultiplier = 1f, canBeParried = true
    };
    [SerializeField] private AttackDamageSpec dashDamage = new()
    {
        damageType = DamageType.Physical, damageMultiplier = 1.25f, canBeParried = true
    };
    [SerializeField] private AttackDamageSpec castDamage = new()
    {
        damageType = DamageType.Magical, damageMultiplier = 1f, canBeParried = true
    };

    [Header("Counter")]
    [SerializeField, Min(0f)] private float counterCooldown = 7f;
    [SerializeField, Min(0.1f)] private float counterWarningTime = 0.35f;
    [SerializeField, Min(0.1f)] private float counterActiveTime = 0.65f;
    [SerializeField, Min(0f)] private float counterDamageMultiplier = 0.75f;
    [SerializeField, Min(0.1f)] private float counterWarningRingScale = 1.18f;
    [SerializeField, Min(0.1f)] private float counterActiveRingScale = 1.18f;
    [SerializeField] private Vector2 counterRingOffset;
    [SerializeField] private Color counterWarningRingColor = new(0.32f, 1f, 0.43f);
    [SerializeField] private Color counterActiveRingColor = new(1f, 0.86f, 0.18f);

    [Header("Attack Visuals")]
    [SerializeField] private GameObject attack1Effect;
    [SerializeField] private GameObject attack2Effect;
    [SerializeField] private GameObject dashEffect;

    [Header("Sound")]
    [SerializeField] private SoundCue swordSwingSound = new();
    [SerializeField] private SoundCue dashWarningSound = new();
    [SerializeField] private SoundCue dashReleaseSound = new();
    [SerializeField] private SoundCue jumpSound = new();
    [SerializeField] private SoundCue phaseTwoSound = new();
    [SerializeField] private SoundCue parryStaggerSound = new();
    [SerializeField] private SoundCue counterSuccessSound = new();

    private readonly float[] readyAt = new float[(int)Pattern.Counter + 1];
    private readonly RaycastHit2D[] blockingHits = new RaycastHit2D[8];
    private EnemyHealth health;
    private EnemyStats stats;
    private Rigidbody2D body;
    private CapsuleCollider2D capsule;
    private SeorinAuraFx aura;
    private IPlayerHealth player;
    private Collider2D playerCollider;
    private Coroutine action;
    private GolemBossArea area;
    private BossFxSprite counterRing;
    private bool counterTriggered;
    private SeorinDashFx dashTrace;
    private AttackParryContext parryContext;
    private AttackParryContext waveParryContext;
    private EnemyProjectile swordWave;
    private Bounds? arena;
    private Pattern lastPattern;
    private bool engaged;
    private bool phaseTwo;
    private bool staggerPending;
    private bool pursueAcrossArena;
    private int facing = 1;
    private string visualState;
    private float nextSearch;
    private float nextJumpAt;

    public bool IsPlayingDeath { get; private set; }

    private void Reset()
    {
        animator = GetComponentInChildren<Animator>();
        spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        playerLayers = LayerMask.GetMask("Player");
        solidLayers = LayerMask.GetMask("Ground", "GroundCover");
    }

    private void Awake()
    {
        health = GetComponent<EnemyHealth>();
        stats = GetComponent<EnemyStats>();
        body = GetComponent<Rigidbody2D>();
        capsule = GetComponent<CapsuleCollider2D>();
        if (spriteRenderer == null && animator != null)
            spriteRenderer = animator.GetComponentInChildren<SpriteRenderer>(true);
        if (spriteRenderer == null)
            spriteRenderer = GetComponentInChildren<SpriteRenderer>(true);
        if (spriteRenderer != null) aura = new SeorinAuraFx(spriteRenderer);
    }

    private void OnEnable()
    {
        health.DeathPresentationRequested += HandleDeath;
        phaseTwo = false;
        UpdateOutline();
        if (autoBegin) Begin(null);
    }

    private void LateUpdate() => UpdateOutline();

    private void UpdateOutline()
    {
        aura?.SetOutline(outlineColor, outlineWidth, outlineStrength, phaseTwo, !health.IsDead);
    }

    private void OnDisable()
    {
        health.DeathPresentationRequested -= HandleDeath;
        CancelAction();
        engaged = false;
        pursueAcrossArena = false;
        IsPlayingDeath = false;
        player = null;
        playerCollider = null;
        nextSearch = 0f;
        visualState = null;
    }

    public void BeginEncounter(Bounds combatBounds) => Begin(combatBounds);

    public void BeginEncounter(Bounds combatBounds, IPlayerHealth target, bool pursueAcrossArena = false)
    {
        this.pursueAcrossArena = pursueAcrossArena;
        SetPlayer(target);
        Begin(combatBounds);
    }

    private void Begin(Bounds? combatBounds)
    {
        if (!isActiveAndEnabled || health.IsDead) return;
        arena = combatBounds;
        if (engaged) return;
        engaged = true;
        phaseTwo = false;
        lastPattern = Pattern.None;
        Array.Clear(readyAt, 0, readyAt.Length);
        readyAt[(int)Pattern.PiercingDash] = Time.time + 2f;
        nextJumpAt = Time.time + 1.2f;
        Play("Idle");
    }

    private void FixedUpdate()
    {
        if (!engaged || health.IsDead) return;
        if (staggerPending)
        {
            CancelAction();
            GameAudio.Play(parryStaggerSound, body.position, transform);
            action = StartCoroutine(Pause("Hit", parryStagger));
            return;
        }

        if (!HasPlayer && Time.time >= nextSearch)
        {
            SetPlayer(PlayerServices.Find<IPlayerHealth>());
            nextSearch = Time.time + 0.4f;
        }

        if (!HasPlayer)
        {
            CancelAction();
            Play("Idle");
            return;
        }

        if (action != null) return;
        if (!phaseTwo && health.CurrentHp <= health.MaxHp * phaseTwoHealth)
        {
            phaseTwo = true;
            Bounds shape = capsule.bounds;
            aura?.EnterPhaseTwo(new Vector3(shape.center.x, shape.min.y + 0.04f, shape.center.z));
            GameAudio.Play(phaseTwoSound, body.position, transform);
            action = StartCoroutine(Pause("Idle", 0.7f));
            onPhaseTwo.Invoke();
            return;
        }

        Vector2 delta = TargetCenter - (Vector2)capsule.bounds.center;
        Face(delta.x);
        // 넓은 스토리 아레나에서는 제자리 이동 점프보다 사거리 진입을 우선한다.
        float attackRange = Mathf.Max(meleeRange, dashRange);
        if (swordWavePrefab != null) attackRange = Mathf.Max(attackRange, castRange);
        if (pursueAcrossArena && Mathf.Abs(delta.x) > attackRange)
        {
            if (!ChasePlayer(delta.x) && Time.time >= nextJumpAt)
                TryStartMovementJump(delta.x);
            return;
        }
        if (Time.time >= nextJumpAt && TryStartMovementJump(delta.x)) return;

        Pattern pattern = SelectPattern(delta);
        if (pattern != Pattern.None)
        {
            lastPattern = pattern;
            readyAt[(int)pattern] = Time.time + (pattern switch
            {
                Pattern.PiercingDash => dashCooldown,
                Pattern.Counter => counterCooldown,
                _ => 2.5f
            });
            action = StartCoroutine(RunPattern(pattern));
        }
        else if (Mathf.Abs(delta.x) > meleeRange * 0.8f)
        {
            ChasePlayer(delta.x);
        }
        else Play("Idle");
    }

    private bool HasPlayer => PlayerServices.IsAlive(player) && player.isActiveAndEnabled && !player.IsDead;

    private bool ChasePlayer(float deltaX)
    {
        Face(deltaX);
        float requested = Mathf.Min(moveSpeed * Time.fixedDeltaTime,
            Mathf.Max(0f, Mathf.Abs(deltaX) - meleeRange * 0.8f));
        float travel = ClearTravel(requested);
        if (travel <= 0.001f)
        {
            Play("Idle");
            return false;
        }
        Play("Run");
        body.MovePosition(body.position + Vector2.right * (facing * travel));
        return true;
    }

    private void SetPlayer(IPlayerHealth target)
    {
        player = target;
        playerCollider = null;
        if (!PlayerServices.IsAlive(player)) return;
        playerCollider = player.GetComponent<CapsuleCollider2D>();
        if (playerCollider == null) playerCollider = player.GetComponent<Collider2D>();
    }

    private Bounds TargetBounds => playerCollider != null && playerCollider.enabled
        && playerCollider.gameObject.activeInHierarchy
        ? playerCollider.bounds : new Bounds(player.transform.position, Vector3.zero);

    private Vector2 TargetCenter => TargetBounds.center;

    private bool CanHitPlayerAtHeight(float height)
    {
        Bounds target = TargetBounds;
        float centerY = capsule.bounds.center.y;
        float halfHeight = height * 0.5f;
        return target.max.y >= centerY - halfHeight && target.min.y <= centerY + halfHeight;
    }

    private Pattern SelectPattern(Vector2 delta)
    {
        if (!CanHitPlayerAtHeight(attackHeight)) return Pattern.None;

        float range = Mathf.Abs(delta.x);
        bool cast = swordWavePrefab != null && range > meleeRange && range <= castRange &&
            CanHitPlayerAtHeight(castHeight);
        bool dash = range > meleeRange && range <= dashRange && ClearTravel(dashRange) >= range - 0.15f;
        bool combo = range <= meleeRange;
        if (phaseTwo && combo && Ready(Pattern.Counter)) return Pattern.Counter;
        if (phaseTwo && combo && Ready(Pattern.DoubleJumpCombo) &&
            TryGetDoubleJumpLanding(out _)) return Pattern.DoubleJumpCombo;
        if (combo && Ready(Pattern.Combo)) return Pattern.Combo;
        if (dash && Ready(Pattern.PiercingDash)) return Pattern.PiercingDash;
        if (cast && Ready(Pattern.Cast)) return Pattern.Cast;
        if (combo && CooledDown(Pattern.Combo)) return Pattern.Combo;
        if (dash && CooledDown(Pattern.PiercingDash)) return Pattern.PiercingDash;
        if (cast && CooledDown(Pattern.Cast)) return Pattern.Cast;
        return Pattern.None;
    }

    private bool CooledDown(Pattern pattern) => Time.time >= readyAt[(int)pattern];
    private bool Ready(Pattern pattern) => pattern != lastPattern && CooledDown(pattern);

    private IEnumerator RunPattern(Pattern pattern)
    {
        float recovery = 0.55f;
        switch (pattern)
        {
            case Pattern.Counter:
                yield return Counter();
                break;
            case Pattern.DoubleJumpCombo:
                yield return Combo(crossOver: true);
                break;
            case Pattern.Combo:
                yield return Combo();
                break;
            case Pattern.PiercingDash:
                yield return PiercingDash();
                recovery = 0.65f;
                break;
            case Pattern.Cast:
                yield return Cast();
                recovery = 0.75f;
                break;
        }

        Play("Idle");
        yield return new WaitForSeconds(recovery);
        if (pattern == Pattern.PiercingDash)
            readyAt[(int)pattern] = Time.time + dashCooldown;
        action = null;
    }

    private IEnumerator Counter()
    {
        counterTriggered = false;
        Play("Idle");
        ShowCounterRing(isWarning: true);
        yield return new WaitForSeconds(counterWarningTime);
        CloseCounterStance();
        if (!HasPlayer || staggerPending) yield break;

        Play("Counter", true);
        ShowCounterRing(isWarning: false);

        health.BlockIncomingDamage = TryBlockCounterDamage;
        float endsAt = Time.time + counterActiveTime;
        do
        {
            yield return null;
        } while (!counterTriggered && Time.time < endsAt);

        CloseCounterStance();
    }

    private void ShowCounterRing(bool isWarning)
    {
        Bounds shape = capsule.bounds;
        Sprite ring = BossFxArt.Ring;
        string layer = spriteRenderer != null ? spriteRenderer.sortingLayerName : BossFx.Layer;
        int order = spriteRenderer != null ? spriteRenderer.sortingOrder + 1 : 25;
        Vector3 offset = new(counterRingOffset.x * facing, counterRingOffset.y);
        counterRing = BossFxSprite.Create("Seorin Counter Ring", ring, shape.center + offset, layer, order);
        counterRing.color = isWarning ? counterWarningRingColor : counterActiveRingColor;

        float ringScale = isWarning ? counterWarningRingScale : counterActiveRingScale;
        float scale = shape.size.y * ringScale / ring.bounds.size.y;
        counterRing.scaleFrom = Vector3.one * (isWarning ? scale * 1.3f : scale);
        counterRing.scaleTo = Vector3.one * scale;
        counterRing.life = isWarning ? counterWarningTime : counterActiveTime;
        counterRing.alphaFrom = isWarning ? 0.25f : 1f;
        counterRing.alphaTo = isWarning ? 0.55f : 0.82f;
        counterRing.transform.localScale = counterRing.scaleFrom;
        Color initialColor = counterRing.color;
        initialColor.a *= counterRing.alphaFrom;
        counterRing.sr.color = initialColor;
        counterRing.sr.enabled = true;
    }

    private bool TryBlockCounterDamage(DamageInfo damage)
    {
        if (damage.damage <= 0f || damage.attacker == null) return false;

        IPlayerHealth attacker = damage.attacker.GetPlayerServiceInParent<IPlayerHealth>();
        if (!PlayerServices.IsAlive(attacker) || attacker.IsDead) return false;

        if (counterTriggered) return true;

        counterTriggered = true;
        var reflectedAttack = new AttackDamageSpec
        {
            damageType = DamageType.Physical,
            damageMultiplier = counterDamageMultiplier
        };
        DamageInfo reflectedDamage = DamageInfo.Create(stats.Offense, reflectedAttack, gameObject);
        reflectedDamage.bypassPlayerInvulnerability = true;
        Vector2 hitDirection = (Vector2)attacker.transform.position - body.position;
        attacker.TakeDamage(reflectedDamage, hitDirection.normalized);
        GameAudio.Play(counterSuccessSound, body.position, transform);
        HideCounterRing();
        return true;
    }

    private void CloseCounterStance()
    {
        if (health.BlockIncomingDamage == TryBlockCounterDamage) health.BlockIncomingDamage = null;
        HideCounterRing();
    }

    private void HideCounterRing()
    {
        if (counterRing == null) return;
        counterRing.gameObject.SetActive(false);
        Destroy(counterRing.gameObject);
        counterRing = null;
    }

    private bool TryStartMovementJump(float horizontalDistance)
    {
        float distance = Mathf.Abs(horizontalDistance);
        float travel = distance > meleeRange
            ? Mathf.Min(jumpDistance, distance - meleeRange * 0.75f)
            : -jumpDistance;
        float startX = capsule.bounds.center.x;
        if (!TryGetJumpLanding(startX + facing * travel, out Vector2 landing) &&
            !TryGetJumpLanding(startX, out landing))
        {
            nextJumpAt = Time.time + 0.35f;
            return false;
        }

        nextJumpAt = Time.time + jumpInterval;
        action = StartCoroutine(MovementJump(landing));
        return true;
    }

    private IEnumerator MovementJump(Vector2 landing)
    {
        yield return Jump(landing, doubleJump: false);
        Play("Idle");
        action = null;
    }

    private IEnumerator Combo(bool crossOver = false)
    {
        yield return Strike("Attack1", swordDamage, meleeRange, 0.34f, false);
        yield return new WaitForSeconds(0.1f);
        if (staggerPending || !HasPlayer) yield break;

        if (crossOver)
        {
            if (!TryGetDoubleJumpLanding(out Vector2 landing)) yield break;
            yield return Jump(landing, doubleJump: true);
            if (staggerPending || !HasPlayer ||
                Mathf.Abs(body.position.x - landing.x) > 0.08f ||
                Mathf.Abs(body.position.y - landing.y) > 0.08f) yield break;

            Vector2 delta = TargetCenter - (Vector2)capsule.bounds.center;
            if (Mathf.Abs(delta.x) > meleeRange || !CanHitPlayerAtHeight(attackHeight) ||
                delta.x * facing >= 0f) yield break;

            Face(delta.x);
        }

        yield return Strike("Attack2", swordDamage, meleeRange, 0.31f, false);
    }

    private bool TryGetDoubleJumpLanding(out Vector2 landing)
    {
        landing = default;
        Bounds shape = capsule.bounds;
        Vector2 center = shape.center;
        Vector2 target = TargetCenter;
        float forward = (target.x - center.x) * facing;
        if (forward <= 0f || forward > meleeRange || !CanHitPlayerAtHeight(attackHeight))
            return false;

        return TryGetJumpLanding(target.x + facing * meleeRange * 0.65f, out landing);
    }

    private bool TryGetJumpLanding(float landingX, out Vector2 landing)
    {
        landing = default;
        Bounds shape = capsule.bounds;
        Vector2 center = shape.center;
        if (arena is Bounds room &&
            (landingX - shape.extents.x < room.min.x || landingX + shape.extents.x > room.max.x))
            return false;

        const float floorProbeHeight = 0.16f;
        Vector2 floorProbe = new(center.x, shape.min.y + floorProbeHeight);
        RaycastHit2D startFloor = Physics2D.Raycast(floorProbe, Vector2.down, floorProbeHeight * 2f, solidLayers);
        floorProbe.x = landingX;
        RaycastHit2D endFloor = Physics2D.Raycast(floorProbe, Vector2.down, floorProbeHeight * 2f, solidLayers);
        if (startFloor.collider == null || endFloor.collider == null ||
            startFloor.normal.y < 0.7f || endFloor.normal.y < 0.7f) return false;

        landing = body.position + new Vector2(landingX - center.x, endFloor.point.y - shape.min.y + 0.02f);
        return true;
    }

    private IEnumerator Jump(Vector2 landing, bool doubleJump)
    {
        float duration = doubleJump ? doubleJumpDuration : jumpDuration;
        float height = doubleJump ? doubleJumpHeight : jumpHeight;
        Vector2 start = body.position;
        ContactFilter2D filter = new() { useTriggers = false };
        filter.SetLayerMask(solidLayers);
        var fixedStep = new WaitForFixedUpdate();
        Play(doubleJump ? "DoubleJump" : "Jump", true);
        GameAudio.Play(jumpSound, start, transform);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed = Mathf.Min(elapsed + Time.fixedDeltaTime, duration);
            float progress = elapsed / duration;
            Vector2 next = Vector2.Lerp(start, landing, progress);
            next.y += height * (doubleJump ? DoubleJumpArc(progress) : Mathf.Sin(progress * Mathf.PI));
            Vector2 movement = next - body.position;
            float distance = movement.magnitude;
            if (distance > 0.001f)
            {
                Vector2 direction = movement / distance;
                int count = capsule.Cast(direction, filter, blockingHits, distance);
                for (int i = 0; i < count; i++)
                {
                    if (Vector2.Dot(blockingHits[i].normal, direction) < -0.1f)
                        yield break;
                }
                body.MovePosition(next);
            }
            yield return fixedStep;
        }
    }

    private static float DoubleJumpArc(float progress)
    {
        const float boostTime = 0.42f;
        const float boostHeight = 0.42f;
        bool beforeBoost = progress < boostTime;
        float segment = beforeBoost ? progress / boostTime : (progress - boostTime) / (1f - boostTime);
        float baseline = beforeBoost ? boostHeight * segment : boostHeight * (1f - segment);
        float lift = beforeBoost ? 0.3f : 0.76f;
        return baseline + 4f * lift * segment * (1f - segment);
    }

    private IEnumerator PiercingDash()
    {
        float travel = ClearTravel(dashRange);
        if (travel < 0.15f) yield break;
        yield return Strike("Dash", dashDamage, travel, 0.5f, true);
    }

    private IEnumerator Strike(string state, AttackDamageSpec spec, float range, float windup, bool dash)
    {
        float reach = dash ? range : ClearTravel(range);
        if (reach < 0.05f) yield break;
        if (dash) GameAudio.Play(dashWarningSound, body.position, transform);
        yield return Warn(dash ? "DashReady" : state, capsule.bounds.center, reach, attackHeight, windup, spec);
        GameAudio.Play(dash ? dashReleaseSound : swordSwingSound, body.position, transform);
        DamageInfo damage = CreateDamage(spec);
        if (dash)
        {
            Play(state, true);
            Vector3 start = capsule.bounds.center;
            float initialX = body.position.x;
            MoveInstantly(reach);
            Vector3 end = start + Vector3.right * (body.position.x - initialX);
            dashTrace = SeorinDashFx.Trace(start, end, dashEffect, spriteRenderer);
            if (dashTrace != null && damage.parryContext != null)
                damage.parryContext.OnParried += ShatterDashTrace;
        }
        else
        {
            GameObject effect = state == "Attack2" ? attack2Effect : attack1Effect;
            Vector3 center = new(area.Center.x, area.Center.y, transform.position.z);
            SeorinAttackVfx.Play(effect, center, area.Size.x, facing, spriteRenderer);
        }
        area.ShowImpactAbove(spriteRenderer);
        area.Commit(damage, playerLayers, 0.1f, null);
        yield return new WaitForSeconds(0.1f);
        ClearArea();
    }

    private IEnumerator Cast()
    {
        if (swordWave != null) DestroyWave();
        Vector2 origin = capsule.bounds.center;
        float range = castRange;
        RaycastHit2D wall = Physics2D.Raycast(origin, Vector2.right * facing, range, solidLayers);
        if (wall.collider != null) range = wall.distance;
        if (range < 0.05f) yield break;

        yield return Warn("Cast", origin, range, castHeight, 0.55f, castDamage);
        ClearArea();
        swordWave = Instantiate(swordWavePrefab, origin, Quaternion.identity);
        swordWave.Init(Vector2.right * facing, castSpeed, range, 0f, CreateDamage(castDamage, true), playerLayers, true);
    }

    private IEnumerator Warn(string state, Vector2 start, float range, float height, float duration, AttackDamageSpec spec)
    {
        Vector2 center = start + Vector2.right * (facing * range * 0.5f);
        area = GolemBossArea.Create(center, new Vector2(range, height),
            GolemBossArea.AttackWarningColor(spec, GolemBossArea.DefaultAttackWarningColor), null, null);
        area.ShowUnlitBehind(spriteRenderer);
        Play(state, true);
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
        {
            area.SetProgress(elapsed / duration);
            yield return null;
        }
    }

    private DamageInfo CreateDamage(AttackDamageSpec spec, bool projectile = false)
    {
        DamageInfo damage = DamageInfo.Create(stats.Offense, spec, gameObject);
        if (projectile) waveParryContext = damage.parryContext;
        else parryContext = damage.parryContext;
        if (damage.parryContext != null) damage.parryContext.OnParried += HandleParry;
        return damage;
    }

    private void HandleParry(PlayerActor _) => staggerPending = true;

    private void ShatterDashTrace(PlayerActor playerActor)
    {
        if (dashTrace == null) return;
        dashTrace.Shatter(playerActor.transform.position, spriteRenderer);
        dashTrace = null;
    }

    private void Face(float delta)
    {
        if (Mathf.Abs(delta) < 0.01f) return;
        facing = delta < 0f ? -1 : 1;
        if (spriteRenderer != null) spriteRenderer.flipX = facing < 0;
    }

    private float ClearTravel(float travel) => ClearTravel(travel, facing);

    private float ClearTravel(float travel, int direction)
    {
        Bounds bounds = capsule.bounds;
        if (arena is Bounds room)
        {
            float roomTravel = direction > 0 ? room.max.x - bounds.max.x : bounds.min.x - room.min.x;
            travel = Mathf.Min(travel, roomTravel);
        }
        if (travel <= 0f) return 0f;

        ContactFilter2D filter = new() { useTriggers = false };
        filter.SetLayerMask(solidLayers);
        int count = capsule.Cast(Vector2.right * direction, filter, blockingHits, travel + 0.02f);
        for (int i = 0; i < count; i++)
        {
            if (Vector2.Dot(blockingHits[i].normal, Vector2.right * direction) < -0.1f)
                travel = Mathf.Min(travel, blockingHits[i].distance - 0.02f);
        }

        return Mathf.Max(0f, travel);
    }

#if UNITY_EDITOR
    public string EncounterDiagnostic()
    {
        if (capsule == null) return "Not initialized (Edit Mode)";
        return $"Engaged={engaged}, HasPlayer={HasPlayer}, Target={(HasPlayer ? TargetCenter.ToString() : "none")}, "
            + $"Boss={capsule.bounds.center}, Facing={facing}, Action={action != null}, "
            + $"ArenaPursuit={pursueAcrossArena}, Arena={arena}, "
            + $"LeftTravel={ClearTravel(1f, -1)}, RightTravel={ClearTravel(1f, 1)}";
    }
#endif

    private void MoveInstantly(float range) => body.position += Vector2.right * (facing * ClearTravel(range));

    private void Play(string state, bool restart = false)
    {
        if (!restart && visualState == state) return;
        visualState = state;
        if (animator == null || animator.runtimeAnimatorController == null) return;
        int hash = Animator.StringToHash("Base Layer." + state);
        if (animator.HasState(0, hash)) animator.Play(hash, 0, 0f);
    }

    private IEnumerator Pause(string state, float duration)
    {
        Play(state, true);
        yield return new WaitForSeconds(duration);
        Play("Idle");
        action = null;
    }

    private void HandleDeath(Action finishDeath)
    {
        CancelAction();
        engaged = false;
        IsPlayingDeath = true;
        UpdateOutline();
        action = StartCoroutine(Death(finishDeath));
    }

    private IEnumerator Death(Action finishDeath)
    {
        Play("Death", true);
        yield return new WaitForSeconds(deathDuration);
        action = null;
        IsPlayingDeath = false;
        finishDeath();
    }

    private void ClearArea()
    {
        if (parryContext != null)
        {
            parryContext.OnParried -= HandleParry;
            parryContext.OnParried -= ShatterDashTrace;
        }
        parryContext = null;
        dashTrace = null;
        if (area == null) return;
        area.gameObject.SetActive(false);
        Destroy(area.gameObject);
        area = null;
    }

    private void DestroyWave()
    {
        if (waveParryContext != null) waveParryContext.OnParried -= HandleParry;
        waveParryContext = null;
        if (swordWave != null)
        {
            swordWave.gameObject.SetActive(false);
            Destroy(swordWave.gameObject);
        }
        swordWave = null;
    }

    private void CancelAction()
    {
        if (action != null) StopCoroutine(action);
        action = null;
        staggerPending = false;
        CloseCounterStance();
        ClearArea();
        DestroyWave();
    }
}
