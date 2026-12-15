using System;
using System.Collections;
using System.Collections.Generic;
using ProjectLx.PlayerRuntime;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Enemy), typeof(EnemyHealth), typeof(EnemyStats))]
[RequireComponent(typeof(Rigidbody2D), typeof(CapsuleCollider2D))]
public sealed class GaksiFoxBossController : MonoBehaviour
{
    private static readonly int Idle = Animator.StringToHash("Base Layer.Idle");
    private static readonly int FanAttack = Animator.StringToHash("Base Layer.FanAttack");
    private static readonly int BellCast = Animator.StringToHash("Base Layer.BellCast");
    private static readonly int Hit = Animator.StringToHash("Base Layer.Hit");
    private static readonly int Death = Animator.StringToHash("Base Layer.Death");

    [Header("Visual")]
    [SerializeField] private Animator animator;
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField, Min(0f)] private float bobHeight = 0.1f;
    [SerializeField, Min(0f)] private float bobFrequency = 1f;
    [SerializeField, Min(0.01f)] private float hitDuration = 0.15f;
    [SerializeField, Min(0.01f)] private float deathDuration = 0.8f;
    [SerializeField, Min(0f)] private float deathDrop = 0.6f;

    [Header("Encounter")]
    [SerializeField] private bool autoBegin;
    [SerializeField] private Vector2 standaloneArenaSize = new(14f, 8f);
    [SerializeField, Min(0f)] private float openingDelay = 0.5f;
    [SerializeField, Min(0f)] private float moveSpeed = 2f;
    [SerializeField] private LayerMask landingObstacles;

    [Header("Fan")]
    [SerializeField] private EnemyAttackHitbox fanHitboxPrefab;
    [SerializeField] private Transform fanAttackOrigin;
    [SerializeField, Min(0.01f)] private float fanRange = 1.75f;
    [SerializeField, Min(0.01f)] private float fanHitboxScale = 1f;
    [SerializeField, Min(0.01f)] private float fanWindup = 0.4f;
    [SerializeField, Min(0.01f)] private float fanActiveTime = 0.12f;
    [SerializeField, Min(0f)] private float fanRecovery = 0.4f;
    [SerializeField, Min(0f)] private float fanCooldown = 1.4f;
    [SerializeField, Min(0.01f)] private float parryStagger = 0.65f;
    [SerializeField] private AttackDamageSpec fanDamage = new()
    {
        damageType = DamageType.Physical,
        damageMultiplier = 1f,
        canBeParried = true
    };

    [Header("Bell")]
    [SerializeField] private SoundCue bellSound = new();
    [SerializeField, Min(0.01f)] private float bellWindup = 0.25f;
    [SerializeField, Min(0f)] private float bellRecovery = 0.45f;
    [SerializeField, Min(0.01f)] private float bellCooldown = 5f;
    [SerializeField, Min(0.05f)] private float bellRadius = 1.15f;
    [SerializeField, Min(0.05f)] private float bellWarningTime = 0.75f;
    [SerializeField, Min(0.02f)] private float bellBurstTime = 0.12f;
    [SerializeField, Min(0f)] private float bellDamage = 12f;
    [SerializeField] private LayerMask bellTargetLayers = 1 << 7;

    [Header("Wall Escape")]
    [SerializeField, Min(0f)] private float wallDistance = 1f;
    [SerializeField, Min(0f)] private float pressureDistance = 2f;
    [SerializeField, Min(0.01f)] private float behindOffset = 2f;
    [SerializeField, Min(0.01f)] private float vanishDuration = 0.18f;
    [SerializeField, Min(0.01f)] private float teleportRecovery = 0.35f;
    [SerializeField, Min(0.01f)] private float teleportCooldown = 6f;

    private readonly List<Collider2D> overlaps = new();
    private EnemyHealth health;
    private EnemyStats stats;
    private Rigidbody2D body;
    private CapsuleCollider2D bodyCollider;
    private IPlayerHealth player;
    private Bounds arena;
    private Vector3 visualRestPosition;
    private Color visualRestColor;
    private Coroutine action;
    private EnemyAttackHitbox activeHitbox;
    private GolemBossArea fanWarning;
    private GolemBossArea bellArea;
    private AttackParryContext activeParry;
    private bool engaged;
    private bool damageSuppressedByTeleport;
    private int facing = 1;
    private float actionReadyAt;
    private float fanReadyAt;
    private float bellReadyAt;
    private float teleportReadyAt;
    private float nextPlayerSearch;

    public bool IsPlayingDeath { get; private set; }

    private bool HasPlayer => PlayerServices.IsAlive(player) && player.isActiveAndEnabled && !player.IsDead;

    private void Reset()
    {
        animator = GetComponentInChildren<Animator>();
        spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        landingObstacles = LayerMask.GetMask("Ground", "Player");
    }

    private void Awake()
    {
        health = GetComponent<EnemyHealth>();
        stats = GetComponent<EnemyStats>();
        body = GetComponent<Rigidbody2D>();
        bodyCollider = GetComponent<CapsuleCollider2D>();
        if (animator == null || spriteRenderer == null ||
            animator.runtimeAnimatorController == null || animator.transform == transform)
        {
            Debug.LogError("Assign the Animator and SpriteRenderer on the boss Visual child.", this);
            enabled = false;
            return;
        }

        visualRestPosition = animator.transform.localPosition;
        visualRestColor = spriteRenderer.color;
    }

    private void OnEnable()
    {
        health.Damaged += HandleDamage;
        health.DeathPresentationRequested += HandleDeath;
        spriteRenderer.enabled = true;
        spriteRenderer.color = visualRestColor;
        animator.transform.localPosition = visualRestPosition;
        SetFacing(1);
        Play(Idle);

        if (autoBegin)
            BeginEncounter(new Bounds(transform.position,
                new Vector3(standaloneArenaSize.x, standaloneArenaSize.y, 0f)));
    }

    private void OnDisable()
    {
        health.Damaged -= HandleDamage;
        health.DeathPresentationRequested -= HandleDeath;
        CancelAction();
        engaged = false;
        IsPlayingDeath = false;
        player = null;
        nextPlayerSearch = 0f;
    }

    public void BeginEncounter(Bounds combatBounds)
    {
        if (!isActiveAndEnabled || health.IsDead) return;
        arena = combatBounds;
        engaged = true;
        actionReadyAt = Time.time + openingDelay;
        fanReadyAt = bellReadyAt = teleportReadyAt = actionReadyAt;
    }

    private void LateUpdate()
    {
        if (health.IsDead) return;
        float bob = Mathf.Sin(Time.time * bobFrequency * (2f * Mathf.PI)) * bobHeight;
        animator.transform.localPosition = visualRestPosition + Vector3.up * bob;
    }

    private void FixedUpdate()
    {
        if (!engaged || health.IsDead) return;
        if (!HasPlayer && Time.time >= nextPlayerSearch)
        {
            player = PlayerServices.Find<IPlayerHealth>();
            nextPlayerSearch = Time.time + 0.5f;
        }

        if (!HasPlayer)
        {
            if (action != null)
            {
                CancelAction();
                spriteRenderer.enabled = true;
                Play(Idle);
            }
            return;
        }

        if (action != null || Time.time < actionReadyAt) return;

        Vector2 toPlayer = (Vector2)player.transform.position - body.position;
        FacePlayer(toPlayer.x);

        float horizontalDistance = Mathf.Abs(toPlayer.x);
        if (Time.time >= teleportReadyAt && IsUnderWallPressure(toPlayer) && TryGetLanding(out _))
            action = StartCoroutine(Teleport());
        else if (fanHitboxPrefab != null && fanAttackOrigin != null &&
                 Time.time >= fanReadyAt && horizontalDistance <= fanRange)
            action = StartCoroutine(SwingFan());
        else if (Time.time >= bellReadyAt)
            action = StartCoroutine(ShakeBell());
        else if (horizontalDistance > fanRange)
            MoveTowardPlayer(toPlayer.x);
    }

    private void MoveTowardPlayer(float horizontalDistance)
    {
        Bounds shape = bodyCollider.bounds;
        float step = Mathf.Min(moveSpeed * Time.fixedDeltaTime, Mathf.Abs(horizontalDistance) - fanRange * 0.9f);
        Vector2 nextPosition = body.position + Vector2.right * (facing * step);
        float centerX = nextPosition.x + shape.center.x - body.position.x;
        if (centerX - shape.extents.x < arena.min.x || centerX + shape.extents.x > arena.max.x) return;
        if (IsSpaceClear(nextPosition)) body.MovePosition(nextPosition);
    }

    private IEnumerator SwingFan()
    {
        int attackFacing = facing;
        AttackDamageSpec attack = fanDamage;
        Vector3 offset = fanAttackOrigin.position - transform.position;
        offset.x *= attackFacing;
        Vector3 attackPosition = transform.position + offset;
        Vector3 scale = fanHitboxPrefab.transform.localScale;
        scale.x *= attackFacing * fanHitboxScale;
        scale.y *= fanHitboxScale;

        if (fanHitboxPrefab.TryGetComponent(out BoxCollider2D area))
        {
            Vector2 center = (Vector2)attackPosition + Vector2.Scale(area.offset, scale);
            Vector2 size = Vector2.Scale(area.size, new Vector2(Mathf.Abs(scale.x), Mathf.Abs(scale.y)));
            Color color = GolemBossArea.AttackWarningColor(attack, GolemBossArea.DefaultAttackWarningColor);
            fanWarning = GolemBossArea.Create(center, size, color, null, null);
            fanWarning.name = "Gaksi Fox Fan Warning";
        }

        Play(FanAttack);
        float startedAt = Time.time;
        do
        {
            yield return null;
            if (fanWarning != null) fanWarning.SetProgress((Time.time - startedAt) / fanWindup);
        } while (Time.time - startedAt < fanWindup);

        CloseFanWarning();
        DamageInfo damage = DamageInfo.Create(stats.Offense, attack, gameObject);
        activeParry = damage.parryContext;
        if (activeParry != null) activeParry.OnParried += HandleParry;
        activeHitbox = Instantiate(fanHitboxPrefab, attackPosition, Quaternion.identity);
        activeHitbox.transform.localScale = scale;
        activeHitbox.Init(damage, Vector2.right * attackFacing, fanActiveTime);
        yield return new WaitForSeconds(fanActiveTime);

        CloseFanHitbox();
        fanReadyAt = Time.time + fanRecovery + fanCooldown;
        yield return new WaitForSeconds(fanRecovery);
        FinishAction();
    }

    private IEnumerator ShakeBell()
    {
        Play(BellCast);
        yield return new WaitForSeconds(bellWindup);
        if (!HasPlayer)
        {
            FinishAction();
            yield break;
        }

        GameAudio.Play(bellSound, transform.position, transform);
        Collider2D playerBody = player.GetComponent<Collider2D>();
        Vector2 center = playerBody != null ? playerBody.bounds.center : player.transform.position;
        bellArea = GolemBossArea.CreateCircle(center, bellRadius, GolemBossArea.DefaultAttackWarningColor);
        bellArea.name = "Gaksi Fox Bell Warning";
        float startedAt = Time.time;
        do
        {
            yield return null;
            bellArea.SetProgress((Time.time - startedAt) / bellWarningTime);
        } while (Time.time - startedAt < bellWarningTime);

        var attack = new AttackDamageSpec { damageType = DamageType.Magical, flatDamage = bellDamage };
        bellArea.Commit(DamageInfo.Create(stats.Offense, attack, gameObject), bellTargetLayers, bellBurstTime, null);
        yield return new WaitForSeconds(bellBurstTime);
        CloseBellArea();
        bellReadyAt = Time.time + bellRecovery + bellCooldown;
        yield return new WaitForSeconds(bellRecovery);
        FinishAction();
    }

    private bool IsUnderWallPressure(Vector2 toPlayer)
    {
        if (toPlayer.sqrMagnitude > pressureDistance * pressureDistance) return false;
        Bounds shape = bodyCollider.bounds;
        return (shape.min.x - arena.min.x <= wallDistance && toPlayer.x > 0f) ||
               (arena.max.x - shape.max.x <= wallDistance && toPlayer.x < 0f);
    }

    private bool TryGetLanding(out Vector2 destination)
    {
        PlayerActor actor = player.transform.GetComponentInParent<PlayerActor>();
        if (actor != null)
        {
            float behindX = player.transform.position.x + (actor.isFacingRight ? -behindOffset : behindOffset);
            destination = new Vector2(behindX, body.position.y);
            if (IsSafeLanding(destination)) return true;
        }

        destination = new Vector2(arena.center.x, body.position.y);
        return IsSafeLanding(destination);
    }

    private bool IsSafeLanding(Vector2 destination)
    {
        Bounds shape = bodyCollider.bounds;
        Vector2 center = (Vector2)shape.center + destination - body.position;
        return center.x - shape.extents.x >= arena.min.x &&
               center.x + shape.extents.x <= arena.max.x &&
               center.y - shape.extents.y >= arena.min.y &&
               center.y + shape.extents.y <= arena.max.y &&
               IsSpaceClear(destination);
    }

    private bool IsSpaceClear(Vector2 destination)
    {
        Bounds shape = bodyCollider.bounds;
        Vector2 center = (Vector2)shape.center + destination - body.position;
        ContactFilter2D filter = new() { useTriggers = false };
        filter.SetLayerMask(landingObstacles);
        Physics2D.OverlapCapsule(center, shape.size, bodyCollider.direction, 0f, filter, overlaps);
        foreach (Collider2D obstacle in overlaps)
        {
            if (obstacle.attachedRigidbody != body) return false;
        }
        return true;
    }

    private IEnumerator Teleport()
    {
        teleportReadyAt = Time.time + teleportCooldown;
        spriteRenderer.enabled = false;
        damageSuppressedByTeleport = !health.IsDamageSuppressed;
        health.IsDamageSuppressed = true;
        yield return new WaitForSeconds(vanishDuration);

        if (HasPlayer && TryGetLanding(out Vector2 destination))
        {
            body.position = destination;
            FacePlayer(player.transform.position.x - destination.x);
        }

        EndTeleport();
        spriteRenderer.enabled = true;
        yield return new WaitForSeconds(teleportRecovery);
        FinishAction();
    }

    private void EndTeleport()
    {
        if (!damageSuppressedByTeleport) return;
        health.IsDamageSuppressed = false;
        damageSuppressedByTeleport = false;
    }

    private void HandleDamage()
    {
        if (engaged && action == null) action = StartCoroutine(PlayHit(hitDuration));
    }

    private void HandleParry(PlayerActor _)
    {
        CancelAction();
        fanReadyAt = Time.time + parryStagger + fanCooldown;
        action = StartCoroutine(PlayHit(parryStagger));
    }

    private IEnumerator PlayHit(float duration)
    {
        Play(Hit);
        yield return new WaitForSeconds(duration);
        FinishAction();
    }

    private void HandleDeath(Action finishDeath)
    {
        CancelAction();
        engaged = false;
        IsPlayingDeath = true;
        spriteRenderer.enabled = true;
        action = StartCoroutine(PlayDeath(finishDeath));
    }

    private IEnumerator PlayDeath(Action finishDeath)
    {
        Play(Death);
        Vector3 start = animator.transform.localPosition;
        for (float elapsed = 0f; elapsed < deathDuration; elapsed += Time.deltaTime)
        {
            float progress = elapsed / deathDuration;
            animator.transform.localPosition = start + Vector3.down * (deathDrop * progress);
            Color color = visualRestColor;
            color.a *= 1f - progress;
            spriteRenderer.color = color;
            yield return null;
        }
        action = null;
        IsPlayingDeath = false;
        finishDeath();
    }

    private void CloseFanHitbox()
    {
        if (activeParry != null) activeParry.OnParried -= HandleParry;
        activeParry = null;
        if (activeHitbox == null) return;
        activeHitbox.gameObject.SetActive(false);
        Destroy(activeHitbox.gameObject);
        activeHitbox = null;
    }

    private void CancelAction()
    {
        if (action != null) StopCoroutine(action);
        action = null;
        CloseFanWarning();
        CloseBellArea();
        CloseFanHitbox();
        EndTeleport();
    }

    private void CloseFanWarning()
    {
        if (fanWarning == null) return;
        fanWarning.gameObject.SetActive(false);
        fanWarning.CancelWarning();
        fanWarning = null;
    }

    private void CloseBellArea()
    {
        if (bellArea == null) return;
        bellArea.gameObject.SetActive(false);
        Destroy(bellArea.gameObject);
        bellArea = null;
    }

    private void FinishAction()
    {
        Play(Idle);
        action = null;
    }

    private void FacePlayer(float horizontalDistance)
    {
        if (Mathf.Abs(horizontalDistance) > 0.01f)
            SetFacing(horizontalDistance > 0f ? 1 : -1);
    }

    private void SetFacing(int direction)
    {
        facing = direction;
        spriteRenderer.flipX = direction < 0;
    }

    private void Play(int state) => animator.Play(state, 0, 0f);
}
