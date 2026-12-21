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
    private const float FanStrikeClipTime = 0.4f;
    private static readonly int FanChop = Animator.StringToHash("Base Layer.FanChop");
    public const float FanChopWindup = 0.72f;
    private const float FanChopActiveTime = 0.16f;
    private const float FanChopRecovery = 0.6f;
    private static readonly int BellCast = Animator.StringToHash("Base Layer.BellCast");
    private static readonly int Hit = Animator.StringToHash("Base Layer.Hit");
    private static readonly int Death = Animator.StringToHash("Base Layer.Death");
    private static readonly int Brightness = Shader.PropertyToID("_Brightness");
    private static readonly int AuraStrength = Shader.PropertyToID("_AuraStrength");
    private static readonly int AuraWidth = Shader.PropertyToID("_AuraWidth");
    private static readonly int AuraColor = Shader.PropertyToID("_AuraColor");
    private static readonly int AuraBurstAt = Shader.PropertyToID("_AuraBurstAt");
    private static Material bodyMaterial;

    [Header("Visual")]
    [SerializeField] private Animator animator;
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField, Min(0f)] private float bobHeight = 0.1f;
    [SerializeField, Min(0f)] private float bobFrequency = 1f;
    [SerializeField, Min(0.01f)] private float deathDuration = 0.8f;
    [SerializeField, Min(0f)] private float deathDrop = 0.6f;
    [SerializeField, Range(0f, 1f)] private float foregroundMistOpacity = 0.42f;
    [SerializeField, Range(1f, 2f)] private float spriteBrightness = 1.25f;
    [SerializeField, Range(0f, 1f)] private float bodyAuraStrength = 0.72f;
    [SerializeField, Range(2f, 32f)] private float bodyAuraWidth = 18f;
    [SerializeField] private Color bodyAuraColor = new(1f, 0.47f, 0.76f);
    [SerializeField, Min(0.4f)] private float bodyAuraBurstInterval = 1.8f;

    [Header("Encounter")]
    [SerializeField] private bool autoBegin;
    [SerializeField] private Vector2 standaloneArenaSize = new(14f, 8f);
    [SerializeField, Min(0f)] private float openingDelay = 0.5f;
    [SerializeField, Min(0f)] private float patternPause = 0.4f;
    [SerializeField, Min(0f)] private float moveSpeed = 3.5f;
    [SerializeField, Min(0f)] private float idleDriftSpeed = 1.35f;
    [SerializeField] private LayerMask landingObstacles;

    [Header("Fan")]
    [SerializeField] private EnemyAttackHitbox fanHitboxPrefab;
    [SerializeField] private Transform fanAttackOrigin;
    [SerializeField, Min(0.01f)] private float fanRange = 1.75f;
    [SerializeField, Min(0.01f)] private float fanHitboxScale = 1f;
    [SerializeField, Min(0.01f)] private float fanWindup = 0.4f;
    [SerializeField, Min(0.1f)] private float parryWarningTime = 0.85f;
    [SerializeField, Min(0.01f)] private float fanActiveTime = 0.12f;
    [SerializeField, Min(0f)] private float fanRecovery = 0.4f;
    [SerializeField, Min(0f)] private float fanCooldown = 1.4f;
    [SerializeField, Min(0.01f)] private float parryPunishTime = 1.3f;
    [SerializeField, Min(0f)] private float parryKnockbackDistance = 0.85f;
    [SerializeField, Min(0.01f)] private float parryKnockbackTime = 0.16f;
    [SerializeField] private AttackDamageSpec fanDamage = new()
    {
        damageType = DamageType.Physical,
        damageMultiplier = 1f,
        canBeParried = true
    };

    [Header("Fan Slash Visual")]
    [SerializeField, Min(0.01f)] private float fanSlashScale = 1f;
    [SerializeField] private bool flipFanSlashArtwork = true;
    [SerializeField, Tooltip("Visual offset in world units. Positive X follows the attack direction.")]
    private Vector2 fanSlashOffset;
    [SerializeField, Min(0.01f)] private float chopSlashScale = 1.4f;
    [SerializeField, Tooltip("Visual offset in world units. Positive X follows the attack direction.")]
    private Vector2 chopSlashOffset;

    [Header("Bell")]
    [SerializeField] private SoundCue bellSound = new();
    [SerializeField, Min(0.01f)] private float bellWindup = 0.25f;
    [SerializeField, Min(0f)] private float bellRecovery = 0.45f;
    [SerializeField, Min(0.01f)] private float bellCooldown = 5f;
    [SerializeField, Min(0.05f)] private float bellRadius = 1.15f;
    [SerializeField, Min(0.05f)] private float bellWarningTime = 0.75f;
    [SerializeField, Min(0.02f)] private float bellBurstTime = 0.12f;
    [SerializeField, Min(0f)] private float bellDamage = 12f;
    [SerializeField, Min(0.05f)] private float bellRepeatInterval = 0.35f;
    [SerializeField] private LayerMask bellTargetLayers = 1 << 7;

    [Header("Safe Zone Bell")]
    [SerializeField, Range(0.05f, 0.95f)] private float safeZoneHealthThreshold = 0.5f;
    [SerializeField, Min(0.05f)] private float safeZoneWarningTime = 1.5f;
    [SerializeField, Min(0.1f)] private float safeZoneDomeRadius = 2.1f;
    [SerializeField, ColorUsage(false)] private Color safeZoneFillColor = new Color(0.08f, 0.34f, 0.92f);
    [SerializeField, ColorUsage(false)] private Color safeZoneRimColor = new Color(0.61f, 0.90f, 1f);
    [SerializeField, Min(0.02f)] private float safeZoneRimWidth = 0.22f;
    [SerializeField, Range(1, 120)] private int safeZoneBladeCount = 48;
    [SerializeField] private GameObject safeZoneExecutionPrefab;
    [SerializeField, Min(0.1f)] private float safeZoneEffectScale = 1.35f;
    [SerializeField, Min(0.1f)] private float safeZoneEffectLifetime = 0.45f;
    [SerializeField, Min(0f)] private float safeZoneOffset = 3.5f;
    [SerializeField, Min(0f)] private float safeZoneDamage = 35f;
    [SerializeField, Min(0f)] private float safeZoneRecovery = 0.9f;
    [SerializeField, Min(0.01f)] private float safeZoneCooldown = 13f;

    [Header("Ground Fan Wave")]
    [SerializeField, Min(0.1f)] private float groundWaveSpeed = 6f;
    [SerializeField, Min(0.1f)] private float groundWaveWarningTime = 0.95f;
    [SerializeField, Min(0.1f)] private float groundWaveWidth = 1.2f;
    [SerializeField, Min(0.1f)] private float groundWaveHeight = 0.55f;
    [SerializeField, Min(0f)] private float groundWaveDamage = 18f;
    [SerializeField, Min(0f)] private float groundWaveRecovery = 0.55f;
    [SerializeField, Min(0.01f)] private float groundWaveCooldown = 7f;

    [Header("Close Teleport")]
    [SerializeField, Min(0.05f)] private float teleportTriggerDistance = 1.15f;
    [SerializeField, Min(0.01f)] private float behindOffset = 2f;
    [SerializeField, Min(0.1f)] private float minimumRetreatDistance = 4f;
    [SerializeField, Min(0.01f)] private float teleportHiddenTime = 0.52f;
    [SerializeField, Min(0.01f)] private float teleportRecovery = 0.35f;
    [SerializeField, Min(0.01f)] private float closeTeleportCooldown = 2.4f;

    [Header("Pattern Audio")]
    [SerializeField] private SoundCue fanWarningSound = new();
    [SerializeField] private SoundCue fanSwingSound = new();
    [SerializeField] private SoundCue fanChopWarningSound = new();
    [SerializeField] private SoundCue fanChopImpactSound = new();
    [SerializeField] private SoundCue groundWaveWarningSound = new();
    [SerializeField] private SoundCue groundWaveLaunchSound = new();
    [SerializeField] private SoundCue bellBurstSound = new();
    [SerializeField] private SoundCue safeZoneChargeSound = new();
    [SerializeField] private SoundCue safeZoneChimeSound = new();
    [SerializeField] private SoundCue safeZoneVolleySound = new();
    [SerializeField] private SoundCue teleportDepartSound = new();
    [SerializeField] private SoundCue teleportArriveSound = new();
    [SerializeField] private SoundCue parrySuccessSound = new();

    private readonly List<Collider2D> overlaps = new();
    private EnemyHealth health;
    private EnemyStats stats;
    private Rigidbody2D body;
    private CapsuleCollider2D bodyCollider;
    private IPlayerHealth player;
    private Bounds arena;
    private Vector3 visualRestPosition;
    private Color visualRestColor;
    private MaterialPropertyBlock bodyProperties;
    private float appliedBrightness = -1f;
    private float appliedAuraStrength = -1f;
    private float appliedAuraWidth = -1f;
    private Color appliedAuraColor;
    private float nextBodyAuraBurst;
    private GaksiFoxAura aura;
    private Coroutine action;
    private EnemyAttackHitbox activeHitbox;
    private GolemBossArea fanWarning;
    private readonly List<(GolemBossArea Area, float MarkedAt)> bellAreas = new(2);
    private GaksiFoxSafeZoneFx safeZoneWarning;
    private SoundHandle safeZoneChargeVoice;
    private float? previousAnimationSpeed;
    private AttackParryContext activeParry;
    private bool engaged;
    private bool damageSuppressedByTeleport;
    private int facing = 1;
    private float actionReadyAt;
    private float fanReadyAt;
    private bool nextFanIsChop;
    private float bellReadyAt;
    private float safeZoneReadyAt;
    private float groundWaveReadyAt;
    private float teleportReadyAt;
    private bool lastTeleportWasBehind;
    private bool retreatAttackPending;
    private float nextPlayerSearch;

    public bool IsPlayingDeath { get; private set; }
    public Vector2 StandaloneArenaSize => standaloneArenaSize;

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
        health.SuppressHitReaction = true;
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
        visualRestColor = new Color(1f, 1f, 1f, spriteRenderer.color.a);
        if (bodyMaterial == null)
        {
            Shader shader = Resources.Load<Shader>("Presentation/Boss/GaksiFoxBody");
            bodyMaterial = shader != null && shader.isSupported
                ? new Material(shader) { name = "Gaksi Fox Body", hideFlags = HideFlags.DontSave }
                : BossFxArt.Unlit;
        }
        spriteRenderer.sharedMaterial = bodyMaterial;
        UpdateBodyMaterial();
        aura = new GaksiFoxAura(spriteRenderer);
        aura.SetForegroundOpacity(foregroundMistOpacity);
    }

    private void OnEnable()
    {
        health.DeathPresentationRequested += HandleDeath;
        spriteRenderer.enabled = true;
        spriteRenderer.color = visualRestColor;
        animator.transform.localPosition = visualRestPosition;
        SetFacing(1);
        Play(Idle);
        aura.Play();

        GaksiFoxStoryDetection detection = GetComponent<GaksiFoxStoryDetection>();
        if (autoBegin && (detection == null || !detection.ControlsEncounter))
            BeginEncounter(new Bounds(transform.position,
                new Vector3(standaloneArenaSize.x, standaloneArenaSize.y, 0f)));
    }

    private void OnDisable()
    {
        health.DeathPresentationRequested -= HandleDeath;
        CancelAction();
        aura?.Stop(true);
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
        nextBodyAuraBurst = Time.time + 0.35f;
        actionReadyAt = Time.time + openingDelay;
        fanReadyAt = bellReadyAt = teleportReadyAt = actionReadyAt;
        safeZoneReadyAt = actionReadyAt;
        groundWaveReadyAt = actionReadyAt + 2f;
        nextFanIsChop = false;
        lastTeleportWasBehind = false;
        retreatAttackPending = false;
    }

    public void BeginEncounter(Bounds combatBounds, IPlayerHealth target)
    {
        BeginEncounter(combatBounds);
        if (engaged) player = target;
    }

    public void StopEncounter()
    {
        if (!isActiveAndEnabled || health == null || health.IsDead) return;
        engaged = false;
        CancelAction();
        player = null;
        nextPlayerSearch = 0f;
        spriteRenderer.enabled = true;
        aura.Play();
        Play(Idle);
        body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
    }

    private void LateUpdate()
    {
        UpdateBodyMaterial();
        aura.SyncSorting(spriteRenderer);
        aura.SetForegroundOpacity(foregroundMistOpacity);
        if (health.IsDead) return;
        if (engaged && spriteRenderer.enabled && bodyAuraStrength > 0f && Time.time >= nextBodyAuraBurst)
        {
            spriteRenderer.GetPropertyBlock(bodyProperties);
            bodyProperties.SetFloat(AuraBurstAt, Time.time);
            spriteRenderer.SetPropertyBlock(bodyProperties);
            aura.BurstBody(bodyAuraColor, bodyAuraStrength);
            nextBodyAuraBurst = Time.time + bodyAuraBurstInterval;
        }
        float bob = Mathf.Sin(Time.time * bobFrequency * (2f * Mathf.PI)) * bobHeight;
        animator.transform.localPosition = visualRestPosition + Vector3.up * bob;
    }

    private void UpdateBodyMaterial()
    {
        if (Mathf.Approximately(appliedBrightness, spriteBrightness) &&
            Mathf.Approximately(appliedAuraStrength, bodyAuraStrength) &&
            Mathf.Approximately(appliedAuraWidth, bodyAuraWidth) && appliedAuraColor == bodyAuraColor) return;
        bodyProperties ??= new MaterialPropertyBlock();
        spriteRenderer.GetPropertyBlock(bodyProperties);
        bodyProperties.SetFloat(Brightness, spriteBrightness);
        bodyProperties.SetFloat(AuraStrength, bodyAuraStrength);
        bodyProperties.SetFloat(AuraWidth, bodyAuraWidth);
        bodyProperties.SetColor(AuraColor, bodyAuraColor);
        spriteRenderer.SetPropertyBlock(bodyProperties);
        appliedBrightness = spriteBrightness;
        appliedAuraStrength = bodyAuraStrength;
        appliedAuraWidth = bodyAuraWidth;
        appliedAuraColor = bodyAuraColor;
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
                aura.Play();
                Play(Idle);
            }
            return;
        }

        if (action != null) return;

        Vector2 toPlayer = (Vector2)player.transform.position - body.position;
        FacePlayer(toPlayer.x);

        float horizontalDistance = Mathf.Abs(toPlayer.x);
        bool chop = nextFanIsChop && animator.HasState(0, FanChop);
        float attackRange = chop ? fanRange * 0.8f : fanRange;
        bool canSwing = fanHitboxPrefab != null && fanAttackOrigin != null && Time.time >= fanReadyAt;
        Bounds bodyBounds = bodyCollider.bounds;
        Collider2D playerCollider = player.GetComponent<Collider2D>();
        Bounds playerBounds = playerCollider != null ? playerCollider.bounds : new Bounds(player.transform.position, Vector3.zero);
        float bodyGap = Mathf.Max(0f, Mathf.Abs(playerBounds.center.x - bodyBounds.center.x) -
            bodyBounds.extents.x - playerBounds.extents.x);
        bool playerIsClose = bodyGap <= teleportTriggerDistance &&
            playerBounds.min.y <= bodyBounds.max.y + 0.3f && playerBounds.max.y >= bodyBounds.min.y - 0.3f;
        if (playerIsClose && Time.time >= teleportReadyAt && TryGetLanding(out _, out _))
        {
            action = StartCoroutine(Teleport());
            return;
        }

        if (Time.time < actionReadyAt)
        {
            DriftWhileIdle(toPlayer.x, attackRange);
            return;
        }

        if (playerIsClose)
        {
            if (canSwing && horizontalDistance <= attackRange)
            {
                retreatAttackPending = false;
                action = StartCoroutine(SwingFan(chop));
                return;
            }
            DriftWhileIdle(toPlayer.x, attackRange);
            return;
        }

        if (retreatAttackPending)
        {
            retreatAttackPending = false;
            if (Time.time >= groundWaveReadyAt && TryGetGroundWave(out Vector2 retreatStart, out Vector2 retreatEnd,
                    out Vector3 retreatScale))
                action = StartCoroutine(SweepGround(retreatStart, retreatEnd, retreatScale));
            else
                action = StartCoroutine(ShakeBell());
            return;
        }

        if (safeZoneExecutionPrefab != null && Time.time >= safeZoneReadyAt &&
            health.CurrentHp <= health.MaxHp * safeZoneHealthThreshold &&
            arena.size.x > 0.2f && arena.size.y > 0.2f)
            action = StartCoroutine(CastSafeZone());
        else if (canSwing && horizontalDistance <= attackRange)
            action = StartCoroutine(SwingFan(chop));
        else if (horizontalDistance > attackRange && Time.time >= groundWaveReadyAt &&
                 TryGetGroundWave(out Vector2 waveStart, out Vector2 waveEnd, out Vector3 waveScale))
            action = StartCoroutine(SweepGround(waveStart, waveEnd, waveScale));
        else if (Time.time >= bellReadyAt)
            action = StartCoroutine(ShakeBell());
        else
            DriftWhileIdle(toPlayer.x, attackRange);
    }

    private bool TryGetGroundWave(out Vector2 start, out Vector2 end, out Vector3 scale)
    {
        start = end = default;
        scale = Vector3.one;
        if (fanHitboxPrefab == null || !fanHitboxPrefab.TryGetComponent(out BoxCollider2D area) ||
            area.size.x <= 0f || area.size.y <= 0f)
            return false;

        float startX = body.position.x + facing * 0.7f;
        float endX = facing > 0 ? arena.max.x : arena.min.x;
        if ((endX - startX) * facing <= groundWaveWidth) return false;

        var origin = new Vector2(startX, bodyCollider.bounds.center.y);
        var ground = Physics2D.Raycast(origin, Vector2.down, Mathf.Max(2f, arena.size.y), LayerMask.GetMask("Ground"));
        if (ground.collider == null) return false;

        float centerY = ground.point.y + groundWaveHeight * 0.5f;
        start = new Vector2(startX, centerY);
        end = new Vector2(endX - facing * groundWaveWidth * 0.5f, centerY);
        scale = new Vector3(facing * groundWaveWidth / area.size.x, groundWaveHeight / area.size.y, 1f);
        return true;
    }

    private IEnumerator SweepGround(Vector2 start, Vector2 end, Vector3 scale)
    {
        int direction = facing;
        float travel = Mathf.Abs(end.x - start.x);
        Vector2 size = new Vector2(travel + groundWaveWidth, groundWaveHeight);
        fanWarning = GolemBossArea.Create((start + end) * 0.5f, size,
            GolemBossArea.DefaultAttackWarningColor, null, null);
        fanWarning.name = "Gaksi Fox Ground Wave Warning";
        fanWarning.SetProgress(0f, minimumFillAlpha: 0.32f);
        GameAudio.Play(groundWaveWarningSound, transform.position, transform);

        Play(FanAttack);
        SetTemporaryAnimationSpeed(FanStrikeClipTime / groundWaveWarningTime);
        float startedAt = Time.time;
        do
        {
            yield return null;
            if (fanWarning != null)
                fanWarning.SetProgress((Time.time - startedAt) / groundWaveWarningTime, minimumFillAlpha: 0.32f);
        } while (Time.time - startedAt < groundWaveWarningTime);

        RestoreAnimationSpeed();
        animator.Play(FanAttack, 0, FanStrikeClipTime / 0.52f);
        CloseFanWarning();
        GameAudio.Play(groundWaveLaunchSound, start, transform);
        BoxCollider2D prefabArea = fanHitboxPrefab.GetComponent<BoxCollider2D>();
        Vector2 pivotOffset = Vector2.Scale(prefabArea.offset, scale);
        activeHitbox = Instantiate(fanHitboxPrefab, start - pivotOffset, Quaternion.identity);
        activeHitbox.transform.localScale = scale;
        var trail = GaksiFoxAttackFx.GroundTrail(activeHitbox.transform, prefabArea.offset, prefabArea.size);
        var waveBody = activeHitbox.GetComponent<Rigidbody2D>();
        if (waveBody == null) waveBody = activeHitbox.gameObject.AddComponent<Rigidbody2D>();
        waveBody.bodyType = RigidbodyType2D.Kinematic;
        waveBody.interpolation = RigidbodyInterpolation2D.Interpolate;

        var attack = new AttackDamageSpec { damageType = DamageType.Magical, flatDamage = groundWaveDamage };
        DamageInfo damage = DamageInfo.Create(stats.Offense, attack, gameObject);
        activeHitbox.Init(damage, Vector2.right * direction, travel / groundWaveSpeed + 2f * Time.fixedDeltaTime);

        Vector2 destination = end - pivotOffset;
        var nextStep = new WaitForFixedUpdate();
        while (activeHitbox != null && (waveBody.position - destination).sqrMagnitude > 0.0001f)
        {
            waveBody.MovePosition(Vector2.MoveTowards(waveBody.position, destination, groundWaveSpeed * Time.fixedDeltaTime));
            yield return nextStep;
        }

        GaksiFoxAttackFx.FinishGroundTrail(trail);
        CloseFanHitbox();
        groundWaveReadyAt = Time.time + groundWaveRecovery + groundWaveCooldown;
        yield return new WaitForSeconds(groundWaveRecovery);
        FinishAction();
    }

    private void DriftWhileIdle(float toPlayerX, float attackRange)
    {
        float distance = Mathf.Abs(toPlayerX);
        float desiredDistance = attackRange * (0.78f + 0.12f * Mathf.Sin(Time.time * 2.4f));
        float speed = distance > attackRange + 1f ? moveSpeed : idleDriftSpeed;
        if (Time.time < actionReadyAt) speed = Mathf.Min(speed, idleDriftSpeed);
        float adjustment = Mathf.Clamp(distance - desiredDistance, -speed * Time.fixedDeltaTime, speed * Time.fixedDeltaTime);
        if (Mathf.Abs(adjustment) > 0.001f) MoveHorizontally(facing * adjustment);
    }

    private bool MoveHorizontally(float distance)
    {
        Bounds shape = bodyCollider.bounds;
        Vector2 nextPosition = body.position + Vector2.right * distance;
        float centerX = nextPosition.x + shape.center.x - body.position.x;
        if (centerX - shape.extents.x < arena.min.x || centerX + shape.extents.x > arena.max.x ||
            !IsSpaceClear(nextPosition))
            return false;
        body.MovePosition(nextPosition);
        return true;
    }

    private IEnumerator SwingFan(bool chop)
    {
        int attackFacing = facing;
        AttackDamageSpec attack = fanDamage;
        if (chop) attack.canBeParried = false;
        float windup = chop ? FanChopWindup : attack.canBeParried ? parryWarningTime : fanWindup;
        float activeTime = chop ? FanChopActiveTime : fanActiveTime;
        float recovery = chop ? FanChopRecovery : fanRecovery;
        Vector3 offset = fanAttackOrigin.position - transform.position;
        offset.x *= attackFacing;
        Vector3 attackPosition = transform.position + offset;
        Vector3 scale = fanHitboxPrefab.transform.localScale;
        scale.x *= attackFacing * fanHitboxScale * (chop ? 0.7f : 1f);
        scale.y *= fanHitboxScale * (chop ? 1.45f : 1f);

        if (fanHitboxPrefab.TryGetComponent(out BoxCollider2D area))
        {
            Vector2 center = (Vector2)attackPosition + Vector2.Scale(area.offset, scale);
            Vector2 size = Vector2.Scale(area.size, new Vector2(Mathf.Abs(scale.x), Mathf.Abs(scale.y)));
            Color color = GolemBossArea.AttackWarningColor(attack, GolemBossArea.DefaultAttackWarningColor);
            fanWarning = GolemBossArea.Create(center, size, color, null, null);
            fanWarning.name = "Gaksi Fox Fan Warning";
            if (attack.canBeParried) fanWarning.SetProgress(0f, minimumFillAlpha: 0.34f);
        }

        Play(chop ? FanChop : FanAttack);
        GameAudio.Play(chop ? fanChopWarningSound : fanWarningSound, transform.position, transform);
        if (!chop) SetTemporaryAnimationSpeed(FanStrikeClipTime / windup);
        float startedAt = Time.time;
        do
        {
            yield return null;
            if (fanWarning != null)
                fanWarning.SetProgress((Time.time - startedAt) / windup,
                    minimumFillAlpha: attack.canBeParried ? 0.34f : 0.18f);
        } while (Time.time - startedAt < windup);

        if (!chop)
        {
            RestoreAnimationSpeed();
            animator.Play(FanAttack, 0, FanStrikeClipTime / 0.52f);
        }
        CloseFanWarning();
        GameAudio.Play(chop ? fanChopImpactSound : fanSwingSound, attackPosition, transform);
        DamageInfo damage = DamageInfo.Create(stats.Offense, attack, gameObject);
        activeParry = damage.parryContext;
        if (activeParry != null) activeParry.OnParried += HandleParry;
        activeHitbox = Instantiate(fanHitboxPrefab, attackPosition, Quaternion.identity);
        activeHitbox.transform.localScale = scale;
        Vector2 slashOffset = chop ? chopSlashOffset : fanSlashOffset;
        slashOffset.x *= attackFacing;
        GaksiFoxFanEffect.Play(activeHitbox, activeTime, chop, chop ? chopSlashScale : fanSlashScale,
            slashOffset, !chop && flipFanSlashArtwork);
        nextFanIsChop = !chop;
        activeHitbox.Init(damage, Vector2.right * attackFacing, activeTime);
        yield return new WaitForSeconds(activeTime);

        CloseFanHitbox();
        fanReadyAt = Time.time + recovery + fanCooldown;
        yield return new WaitForSeconds(recovery);
        FinishAction();
    }

    private IEnumerator ShakeBell()
    {
        Play(BellCast);
        GameAudio.Play(bellSound, transform.position, transform);
        yield return new WaitForSeconds(bellWindup);
        if (!HasPlayer)
        {
            FinishAction();
            yield break;
        }

        int burstCount = health.CurrentHp <= health.MaxHp * safeZoneHealthThreshold ? 2 : 1;
        MarkBellArea();
        int nextBurst = 0;
        while (nextBurst < burstCount)
        {
            yield return null;
            if (!HasPlayer)
            {
                CloseBellAreas();
                FinishAction();
                yield break;
            }

            if (bellAreas.Count < burstCount && Time.time - bellAreas[0].MarkedAt >= bellRepeatInterval)
            {
                animator.Play(BellCast, 0, 0.25f / 0.7f);
                MarkBellArea();
            }

            for (int i = nextBurst; i < bellAreas.Count; i++)
            {
                var (area, markedAt) = bellAreas[i];
                float elapsed = Time.time - markedAt;
                area.SetProgress(elapsed / bellWarningTime);
                if (elapsed < bellWarningTime) continue;

                var attack = new AttackDamageSpec { damageType = DamageType.Magical, flatDamage = bellDamage };
                GaksiFoxAttackFx.BellBurst(area.Center, area.Size.x * 0.5f);
                GameAudio.Play(bellBurstSound, area.Center, transform);
                area.Commit(DamageInfo.Create(stats.Offense, attack, gameObject), bellTargetLayers, bellBurstTime, null);
                nextBurst++;
            }
        }
        yield return new WaitForSeconds(bellBurstTime);
        CloseBellAreas();
        bellReadyAt = Time.time + bellRecovery + bellCooldown;
        yield return new WaitForSeconds(bellRecovery);
        FinishAction();
    }

    private void MarkBellArea()
    {
        aura.RingBell(facing);
        var area = GolemBossArea.CreateCircle(PlayerBodyCenter(), bellRadius, GolemBossArea.DefaultAttackWarningColor);
        area.name = "Gaksi Fox Bell Warning";
        bellAreas.Add((area, Time.time));
    }

    private IEnumerator CastSafeZone()
    {
        float playerX = PlayerBodyCenter().x;
        float radius = Mathf.Min(safeZoneDomeRadius, arena.size.x * 0.25f);
        float direction = playerX <= arena.center.x ? 1f : -1f;
        float centerX = Mathf.Clamp(playerX + direction * safeZoneOffset,
            arena.min.x + radius, arena.max.x - radius);
        var groundOrigin = new Vector2(centerX, bodyCollider.bounds.center.y);
        var ground = Physics2D.Raycast(groundOrigin, Vector2.down, arena.size.y, LayerMask.GetMask("Ground"));
        float floorY = ground.collider != null ? ground.point.y : arena.min.y;
        safeZoneWarning = GaksiFoxSafeZoneFx.Create(new Vector2(centerX, floorY), radius,
            safeZoneFillColor, safeZoneRimColor, safeZoneRimWidth);

        Play(BellCast);
        GameAudio.Play(bellSound, transform.position, transform);
        animator.Update(0f);
        SetTemporaryAnimationSpeed(0f);
        aura.GatherBellSparks(facing, safeZoneWarningTime);
        safeZoneChargeVoice = GameAudio.Play(safeZoneChargeSound, transform.position, transform, stopWithOwner: true);

        float startedAt = Time.time;
        float chimeAt = safeZoneWarningTime - Mathf.Min(0.2f, safeZoneWarningTime * 0.5f);
        bool chimePlayed = false;
        do
        {
            yield return null;
            float elapsed = Time.time - startedAt;
            safeZoneWarning.SetProgress(elapsed / safeZoneWarningTime);
            if (!chimePlayed && elapsed >= chimeAt)
            {
                chimePlayed = true;
                GameAudio.Play(safeZoneChimeSound, transform.position, transform);
            }
        } while (Time.time - startedAt < safeZoneWarningTime);

        safeZoneChargeVoice.Stop();
        RestoreAnimationSpeed();
        animator.Play(BellCast, 0, 0.25f / 0.7f);
        aura.RingBell(facing);
        safeZoneWarning.PlayBarrage(arena, safeZoneExecutionPrefab,
            Mathf.Max(1, safeZoneBladeCount), safeZoneEffectScale, safeZoneEffectLifetime, safeZoneVolleySound, transform);
        bool tookDamage = false;
        do
        {
            if (!tookDamage && HasPlayer)
            {
                Vector2 playerCenter = PlayerBodyCenter();
                if (!safeZoneWarning.Contains(playerCenter))
                {
                    var attack = new AttackDamageSpec { damageType = DamageType.Magical, flatDamage = safeZoneDamage };
                    DamageInfo damage = DamageInfo.Create(stats.Offense, attack, gameObject);
                    float hp = player.CurrentHealth;
                    player.TakeDamage(damage, (playerCenter - body.position).normalized);
                    tookDamage = player.CurrentHealth < hp;
                }
            }
            yield return null;
        } while (safeZoneWarning.BarrageActive);
        CloseSafeZoneWarning();
        safeZoneReadyAt = Time.time + safeZoneRecovery + safeZoneCooldown;
        yield return new WaitForSeconds(safeZoneRecovery);
        FinishAction();
    }

    private Vector2 PlayerBodyCenter()
    {
        Collider2D playerBody = player.GetComponent<Collider2D>();
        return playerBody != null ? playerBody.bounds.center : player.transform.position;
    }

    private void SetTemporaryAnimationSpeed(float speed)
    {
        previousAnimationSpeed ??= animator.speed;
        animator.speed = speed;
    }

    private void RestoreAnimationSpeed()
    {
        if (!previousAnimationSpeed.HasValue) return;
        animator.speed = previousAnimationSpeed.Value;
        previousAnimationSpeed = null;
    }

    private bool TryGetLanding(out Vector2 destination, out bool retreat)
    {
        destination = default;
        retreat = false;
        float playerX = player.transform.position.x;
        Bounds shape = bodyCollider.bounds;
        float minX = body.position.x + arena.min.x - shape.min.x + 0.02f;
        float maxX = body.position.x + arena.max.x - shape.max.x - 0.02f;
        if (minX >= maxX) return false;

        if (lastTeleportWasBehind && TryGetRetreatLanding(playerX, minX, maxX, out destination))
        {
            retreat = true;
            return true;
        }

        PlayerActor actor = player.transform.GetComponentInParent<PlayerActor>();
        if (actor != null && TryGetBehindLanding(playerX, actor.isFacingRight ? -1 : 1, minX, maxX,
                shape.extents.x, out destination))
            return true;

        retreat = !lastTeleportWasBehind && TryGetRetreatLanding(playerX, minX, maxX, out destination);
        return retreat;
    }

    private bool TryGetBehindLanding(float playerX, int direction, float minX, float maxX, float halfBodyWidth,
        out Vector2 destination)
    {
        destination = default;
        float clearance = Mathf.Max(0.85f, halfBodyWidth + 0.45f);
        float behindX = Mathf.Clamp(playerX + direction * Mathf.Max(behindOffset, clearance), minX, maxX);
        float available = (behindX - playerX) * direction;
        if (available < clearance) return false;

        for (int attempt = 0; attempt < 3; attempt++)
        {
            float distance = Mathf.Lerp(available, clearance, attempt * 0.5f);
            destination = new Vector2(playerX + direction * distance, body.position.y);
            if (Mathf.Abs(destination.x - body.position.x) >= 0.35f && IsSafeLanding(destination)) return true;
        }
        return false;
    }

    private bool TryGetRetreatLanding(float playerX, float minX, float maxX, out Vector2 destination)
    {
        destination = default;
        float direction = playerX <= (minX + maxX) * 0.5f ? 1f : -1f;
        for (int side = 0; side < 2; side++, direction *= -1f)
        {
            float edge = direction > 0f ? maxX : minX;
            float available = (edge - playerX) * direction;
            if (available < minimumRetreatDistance) continue;

            for (int attempt = 0; attempt < 4; attempt++)
            {
                float distance = Mathf.Lerp(available, minimumRetreatDistance, attempt / 3f);
                destination = new Vector2(playerX + direction * distance, body.position.y);
                if (Mathf.Abs(destination.x - body.position.x) >= 0.35f && IsSafeLanding(destination)) return true;
            }
        }
        return false;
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
        teleportReadyAt = Time.time + closeTeleportCooldown;
        GameAudio.Play(teleportDepartSound, transform.position, transform);
        GaksiFoxAttackFx.TeleportDeparture(bodyCollider.bounds.center);
        spriteRenderer.enabled = false;
        aura.Stop(true);
        damageSuppressedByTeleport = !health.IsDamageSuppressed;
        health.IsDamageSuppressed = true;
        yield return new WaitForSeconds(teleportHiddenTime);

        if (HasPlayer && TryGetLanding(out Vector2 destination, out bool retreat))
        {
            body.position = destination;
            lastTeleportWasBehind = !retreat;
            retreatAttackPending = retreat;
            FacePlayer(player.transform.position.x - destination.x);
        }

        EndTeleport();
        spriteRenderer.enabled = true;
        GameAudio.Play(teleportArriveSound, transform.position, transform);
        aura.Reappear();
        yield return new WaitForSeconds(teleportRecovery);
        FinishAction();
    }

    private void EndTeleport()
    {
        if (!damageSuppressedByTeleport) return;
        health.IsDamageSuppressed = false;
        damageSuppressedByTeleport = false;
    }

    private void HandleParry(PlayerActor parryingPlayer)
    {
        CancelAction();
        GameAudio.Play(parrySuccessSound, parryingPlayer.transform.position, transform);
        float offset = body.position.x - parryingPlayer.transform.position.x;
        int direction = Mathf.Abs(offset) > 0.01f ? (offset > 0f ? 1 : -1) : -facing;
        action = StartCoroutine(PlayParryStagger(direction));
    }

    private IEnumerator PlayParryStagger(int direction)
    {
        Play(Hit);
        float startedAt = Time.time;
        float pushDuration = parryKnockbackTime;
        float moved = 0f;
        if (parryKnockbackDistance > 0f)
        {
            var fixedStep = new WaitForFixedUpdate();
            while (Time.time - startedAt < pushDuration)
            {
                yield return fixedStep;
                float progress = Mathf.Clamp01((Time.time - startedAt) / pushDuration);
                float target = parryKnockbackDistance * (1f - (1f - progress) * (1f - progress));
                if (!MoveHorizontally(direction * (target - moved))) break;
                moved = target;
            }
            if (moved > 0f) yield return fixedStep;
        }
        yield return new WaitForSeconds(parryPunishTime);
        fanReadyAt = Time.time + fanCooldown;
        FinishAction();
    }

    private void HandleDeath(Action finishDeath)
    {
        CancelAction();
        engaged = false;
        IsPlayingDeath = true;
        spriteRenderer.enabled = true;
        aura.Stop(false);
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
        RestoreAnimationSpeed();
        CloseSafeZoneWarning();
        CloseFanWarning();
        CloseBellAreas();
        CloseFanHitbox();
        EndTeleport();
    }

    private void CloseSafeZoneWarning()
    {
        safeZoneChargeVoice.Stop();
        if (safeZoneWarning == null) return;
        safeZoneWarning.gameObject.SetActive(false);
        Destroy(safeZoneWarning.gameObject);
        safeZoneWarning = null;
    }

    private void CloseFanWarning()
    {
        if (fanWarning == null) return;
        fanWarning.gameObject.SetActive(false);
        fanWarning.CancelWarning();
        fanWarning = null;
    }

    private void CloseBellAreas()
    {
        foreach (var (area, _) in bellAreas)
        {
            if (area == null) continue;
            area.gameObject.SetActive(false);
            Destroy(area.gameObject);
        }
        bellAreas.Clear();
    }

    private void FinishAction()
    {
        Play(Idle);
        actionReadyAt = Time.time + patternPause;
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
