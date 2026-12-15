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
    private enum Pattern { None, Combo, PiercingDash, Cast, ApproachCombo, CastDash }

    [Header("Presentation")]
    [SerializeField] private Animator animator;
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private UnityEvent onPhaseTwo = new();
    [SerializeField, Min(0.01f)] private float deathDuration = 0.8f;

    [Header("Encounter")]
    [SerializeField] private bool autoBegin;
    [SerializeField] private LayerMask playerLayers;
    [SerializeField] private LayerMask solidLayers;
    [SerializeField, Min(0f)] private float moveSpeed = 3f;
    [SerializeField, Min(0.01f)] private float attackHeight = 1f;
    [SerializeField, Range(0.01f, 0.99f)] private float phaseTwoHealth = 0.5f;
    [SerializeField, Min(0.01f)] private float parryStagger = 0.8f;

    [Header("Attacks")]
    [SerializeField, Min(0.1f)] private float meleeRange = 1.7f;
    [SerializeField, Min(0.1f)] private float dashRange = 5f;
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

    private readonly float[] readyAt = new float[6];
    private readonly RaycastHit2D[] blockingHits = new RaycastHit2D[8];
    private EnemyHealth health;
    private EnemyStats stats;
    private Rigidbody2D body;
    private CapsuleCollider2D capsule;
    private IPlayerHealth player;
    private Coroutine action;
    private GolemBossArea area;
    private AttackParryContext parryContext;
    private AttackParryContext waveParryContext;
    private EnemyProjectile swordWave;
    private Bounds? arena;
    private Pattern lastPattern;
    private bool engaged;
    private bool phaseTwo;
    private bool staggerPending;
    private int facing = 1;
    private string visualState;
    private float nextSearch;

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
    }

    private void OnEnable()
    {
        health.DeathPresentationRequested += HandleDeath;
        if (autoBegin) Begin(null);
    }

    private void OnDisable()
    {
        health.DeathPresentationRequested -= HandleDeath;
        CancelAction();
        engaged = false;
        IsPlayingDeath = false;
        player = null;
        nextSearch = 0f;
        visualState = null;
    }

    public void BeginEncounter(Bounds combatBounds) => Begin(combatBounds);

    private void Begin(Bounds? combatBounds)
    {
        if (!isActiveAndEnabled || health.IsDead) return;
        arena = combatBounds;
        if (engaged) return;
        engaged = true;
        phaseTwo = false;
        lastPattern = Pattern.None;
        Array.Clear(readyAt, 0, readyAt.Length);
        Play("Idle");
    }

    private void FixedUpdate()
    {
        if (!engaged || health.IsDead) return;
        if (staggerPending)
        {
            CancelAction();
            action = StartCoroutine(Pause("Hit", parryStagger));
            return;
        }

        if (!HasPlayer && Time.time >= nextSearch)
        {
            player = PlayerServices.Find<IPlayerHealth>();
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
            action = StartCoroutine(Pause("Idle", 0.7f));
            onPhaseTwo.Invoke();
            return;
        }

        Vector2 delta = TargetCenter - (Vector2)capsule.bounds.center;
        Face(delta.x);
        Pattern pattern = SelectPattern(delta);
        if (pattern != Pattern.None)
        {
            lastPattern = pattern;
            readyAt[(int)pattern] = Time.time + 2.5f;
            action = StartCoroutine(RunPattern(pattern));
        }
        else if (Mathf.Abs(delta.x) > meleeRange * 0.8f)
        {
            float requested = Mathf.Min(moveSpeed * Time.fixedDeltaTime, Mathf.Abs(delta.x) - meleeRange * 0.8f);
            float travel = ClearTravel(requested);
            if (travel > 0.001f)
            {
                Play("Run");
                body.MovePosition(body.position + Vector2.right * (facing * travel));
            }
            else Play("Idle");
        }
        else Play("Idle");
    }

    private bool HasPlayer => PlayerServices.IsAlive(player) && player.isActiveAndEnabled && !player.IsDead;

    private Vector2 TargetCenter
    {
        get
        {
            Collider2D shape = player.GetComponent<Collider2D>();
            return shape != null ? (Vector2)shape.bounds.center : (Vector2)player.transform.position;
        }
    }

    private Pattern SelectPattern(Vector2 delta)
    {
        if (Mathf.Abs(delta.y) > attackHeight) return Pattern.None;

        float range = Mathf.Abs(delta.x);
        bool cast = swordWavePrefab != null && range > meleeRange && range <= castRange &&
            Mathf.Abs(delta.y) <= castHeight * 0.5f;
        bool dash = range > meleeRange && range <= dashRange && ClearTravel(dashRange) >= range - 0.15f;
        bool combo = range <= meleeRange;
        if (phaseTwo && cast && range > dashRange && Ready(Pattern.CastDash)) return Pattern.CastDash;
        if (phaseTwo && dash && Ready(Pattern.ApproachCombo)) return Pattern.ApproachCombo;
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
            case Pattern.ApproachCombo:
                Play("Dash");
                yield return new WaitForSeconds(0.16f);
                if (HasPlayer)
                {
                    MoveInstantly(Mathf.Clamp((TargetCenter.x - capsule.bounds.center.x) * facing - meleeRange * 0.65f, 0f, dashRange));
                    Vector2 remaining = TargetCenter - (Vector2)capsule.bounds.center;
                    if (Mathf.Abs(remaining.x) <= meleeRange && Mathf.Abs(remaining.y) <= attackHeight)
                    {
                        Face(remaining.x);
                        yield return Combo();
                    }
                }
                recovery = 0.65f;
                break;
            case Pattern.Combo:
                yield return Combo();
                break;
            case Pattern.PiercingDash:
                yield return PiercingDash();
                recovery = 0.65f;
                break;
            case Pattern.Cast:
            case Pattern.CastDash:
                yield return Cast();
                recovery = 0.75f;
                if (pattern == Pattern.CastDash)
                {
                    yield return new WaitForSeconds(0.25f);
                    if (HasPlayer)
                    {
                        Vector2 delta = TargetCenter - (Vector2)capsule.bounds.center;
                        Face(delta.x);
                        if (Mathf.Abs(delta.x) <= dashRange && Mathf.Abs(delta.y) <= attackHeight &&
                            ClearTravel(dashRange) >= Mathf.Abs(delta.x) - 0.15f)
                        {
                            yield return PiercingDash();
                            recovery = 0.85f;
                        }
                    }
                }
                break;
        }

        Play("Idle");
        yield return new WaitForSeconds(recovery);
        action = null;
    }

    private IEnumerator Combo()
    {
        yield return Strike("Attack1", swordDamage, meleeRange, 0.34f, false);
        yield return new WaitForSeconds(0.1f);
        if (!staggerPending)
            yield return Strike("Attack2", swordDamage, meleeRange, 0.31f, false);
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
        yield return Warn(state, capsule.bounds.center, reach, attackHeight, windup, spec);
        if (dash) MoveInstantly(reach);
        area.Commit(CreateDamage(spec), playerLayers, 0.1f, null);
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

    private void Face(float delta)
    {
        if (Mathf.Abs(delta) < 0.01f) return;
        facing = delta < 0f ? -1 : 1;
        if (spriteRenderer != null) spriteRenderer.flipX = facing < 0;
    }

    private float ClearTravel(float travel)
    {
        Bounds bounds = capsule.bounds;
        if (arena is Bounds room)
        {
            float roomTravel = facing > 0 ? room.max.x - bounds.max.x : bounds.min.x - room.min.x;
            travel = Mathf.Min(travel, roomTravel);
        }
        if (travel <= 0f) return 0f;

        ContactFilter2D filter = new() { useTriggers = false };
        filter.SetLayerMask(solidLayers);
        int count = capsule.Cast(Vector2.right * facing, filter, blockingHits, travel + 0.02f);
        for (int i = 0; i < count; i++)
        {
            if (Vector2.Dot(blockingHits[i].normal, Vector2.right * facing) < -0.1f)
                travel = Mathf.Min(travel, blockingHits[i].distance - 0.02f);
        }

        return Mathf.Max(0f, travel);
    }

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
        if (parryContext != null) parryContext.OnParried -= HandleParry;
        parryContext = null;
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
        ClearArea();
        DestroyWave();
    }
}
