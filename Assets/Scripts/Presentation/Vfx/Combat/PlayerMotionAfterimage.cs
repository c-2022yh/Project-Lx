using ProjectLx.PlayerRuntime;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.U2D;

[DisallowMultipleComponent]
[DefaultExecutionOrder(100)]
public sealed class PlayerMotionAfterimage : MonoBehaviour
{
    [SerializeField] private SpriteRenderer source;
    [SerializeField] private bool includeSkills = true;

    [Header("Front Sweep")]
    [SerializeField] private bool enableFrontSweep = true;
    [SerializeField] private Color sweepTint = new(0.73f, 0.89f, 1f, 0.28f);
    [SerializeField, Min(0.01f)] private float sweepDuration = 0.1f;
    [SerializeField, Range(1, 10)] private int sweepSortingOffset = 1;

    [Header("Basic Attack Sparks")]
    [SerializeField] private bool enableAttackSparks = true;
    [SerializeField] private Color sparkTint = new(0.64f, 0.85f, 1f, 1f);
    [SerializeField, Range(1, 64)] private int sparkCount = 28;
    [SerializeField, Min(0.01f)] private float sparkSize = 0.24f;
    [SerializeField, Min(0.01f)] private float sparkLifetime = 0.23f;
    [SerializeField, Min(0f)] private float sparkSpeed = 5.5f;
    [Tooltip("Center angle relative to the facing direction. Positive angles aim upward.")]
    [SerializeField, Range(-180f, 180f)] private float sparkAngle;
    [SerializeField, Range(0f, 90f)] private float sparkSpread = 50f;

    [Header("Basic Attack Spark Overrides")]
    [SerializeField] private SparkOverride firstGroundAttack = new();
    [SerializeField] private SparkOverride secondGroundAttack = new();
    [SerializeField] private SparkOverride airAttack = new();

    [Header("Jump Ring")]
    [SerializeField] private bool enableJumpRing = true;
    [SerializeField] private Color jumpRingTint = new(0.62f, 0.87f, 1f, 0.9f);
    [SerializeField, Range(3, 64)] private int jumpRingCount = 32;
    [SerializeField, Min(0f)] private float jumpRingRadius = 0.22f;
    [SerializeField, Min(0f)] private float jumpRingSpeed = 3.8f;
    [SerializeField, Min(0.01f)] private float jumpRingSize = 0.22f;
    [SerializeField, Min(0.01f)] private float jumpRingLifetime = 0.30f;

    [Header("Double Jump Air Ring")]
    [SerializeField] private bool enableDoubleJumpAirRing = true;
    [SerializeField] private Color airRingTint = new(0.65f, 0.90f, 1f, 0.85f);
    [SerializeField, Min(0.01f)] private float airRingSize = 1.15f;
    [SerializeField, Min(0.01f)] private float airRingLifetime = 0.24f;

    [Header("Landing Dust")]
    [SerializeField] private bool enableLandingDust = true;
    [SerializeField] private Color landingDustTint = new(0.87f, 0.77f, 0.62f, 0.72f);
    [SerializeField, Min(0.01f)] private float landingDustSize = 0.70f;
    [SerializeField, Min(0f)] private float landingDustSpeed = 2.8f;

    [Header("Basic Attack Hit Sparks")]
    [SerializeField] private bool enableAttackHitSparks = true;
    [SerializeField] private Color hitSparkTint = new(0.90f, 0.96f, 1f);
    [SerializeField, Range(1, 64)] private int hitSparkCount = 24;
    [SerializeField, Min(0.01f)] private float hitSparkSize = 0.30f;
    [SerializeField, Min(0f)] private float hitSparkSpeed = 7f;

    [Header("Afterimages")]
    [SerializeField] private bool enableAfterimages = true;
    [SerializeField] private Shader blurShader;
    [SerializeField] private Color tint = new(0.42f, 0.68f, 1f, 0.24f);
    [SerializeField, Min(0.01f)] private float interval = 0.04f;
    [SerializeField, Min(0.01f)] private float lifetime = 0.12f;
    [SerializeField, Range(0f, 8f)] private float blurPixels = 2.5f;
    [SerializeField, Min(0f)] private float minimumGroundSpeed = 0.15f;

    private const int PoolSize = 3;
    private static readonly int BlurPixelsId = Shader.PropertyToID("_BlurPixels");
    private static readonly int SpriteUvRectId = Shader.PropertyToID("_SpriteUVRect");

    [System.Serializable]
    private sealed class SparkOverride
    {
        public bool overrideSharedSettings;
        public Color tint = new(0.64f, 0.85f, 1f, 1f);
        [Tooltip("Set to zero to hide sparks for this attack.")]
        [Range(0, 64)] public int count = 28;
        [Min(0.01f)] public float size = 0.24f;
        [Min(0.01f)] public float lifetime = 0.23f;
        [Min(0f)] public float speed = 5.5f;
        [Tooltip("Center angle relative to the facing direction. Positive angles aim upward.")]
        [Range(-180f, 180f)] public float angle;
        [Range(0f, 90f)] public float spread = 50f;
    }

    private struct Pose
    {
        public Sprite Sprite;
        public Vector3 Position, Scale;
        public Quaternion Rotation;
        public Vector2 Size;
        public bool FlipX, FlipY;
        public float Alpha;
    }

    private struct Echo
    {
        public SpriteRenderer Renderer;
        public float StartedAt, Opacity;
    }

    private readonly Echo[] echoes = new Echo[PoolSize];
    private PlayerActor player;
    private SpriteRenderer lastSource;
    private SortingGroup sortingGroup;
    private GameObject pool;
    private Material blurMaterial;
    private MaterialPropertyBlock properties;
    private SpriteRenderer sweep;
    private ParticleSystem motionSparks;
    private ParticleSystemRenderer motionSparkRenderer;
    private Vector3 sweepAnchor;
    private Vector2 sweepSize;
    private float sweepStartedAt, sweepFacing;
    private Pose previous;
    private PlayerActionType? previousMotion;
    private bool wasLeavingAfterimages;
    private int nextEcho;
    private float nextCapture;

    private void Awake() => player = GetComponentInParent<PlayerActor>();

    private void OnEnable()
    {
        if (player == null) return;
        player.JumpStarted += EmitJumpRing;
        player.Landed += EmitLandingDust;
        player.BasicAttackEffectReleased += EmitAttackSparks;
        player.BasicAttackDamageApplied += EmitAttackHitSparks;
    }

    private void EmitAttackSparks(int attackIndex, float facing)
    {
        if (!enableAttackSparks) return;
        SparkOverride settings = attackIndex switch
        {
            0 => firstGroundAttack,
            1 => secondGroundAttack,
            -1 => airAttack,
            _ => null
        };
        if (settings?.overrideSharedSettings != true) settings = null;
        int count = settings?.count ?? sparkCount;
        if (count <= 0 || !PrepareSparks(out SpriteRenderer sprite)) return;

        float centerAngle = settings?.angle ?? sparkAngle;
        float spread = settings?.spread ?? sparkSpread;
        float speed = settings?.speed ?? sparkSpeed;
        float sizeScale = settings?.size ?? sparkSize;
        float particleLifetime = settings?.lifetime ?? sparkLifetime;
        Color color = settings?.tint ?? sparkTint;

        Bounds body = sprite.bounds;
        Vector3 origin = body.center + new Vector3(body.extents.x * 0.55f * facing, -body.extents.y * 0.12f, 0f);

        for (int i = 0; i < count; i++)
        {
            float angle = centerAngle + Random.Range(-spread, spread);
            float radians = angle * Mathf.Deg2Rad;
            Vector3 direction = new(Mathf.Cos(radians) * facing, Mathf.Sin(radians), 0f);
            float size = sizeScale * Random.Range(0.55f, 1.25f);
            motionSparks.Emit(new ParticleSystem.EmitParams
            {
                position = origin + Random.Range(0f, body.extents.x * 0.35f) * direction,
                velocity = direction * (speed * Random.Range(0.45f, 1.15f)),
                rotation = angle * facing,
                startColor = color,
                startSize3D = new Vector3(size, size * 0.45f, 1f),
                startLifetime = particleLifetime * Random.Range(0.55f, 1.15f)
            }, 1);
        }
    }

    private void EmitJumpRing(bool isAirJump)
    {
        SpriteRenderer sprite = GetVisibleSource();
        if (sprite == null) return;

        Bounds body = sprite.bounds;
        Transform feet = player.groundCheck;
        Vector3 origin = feet != null ? feet.position : new Vector3(body.center.x, body.min.y, body.center.z);
        origin.z = body.center.z;
        if (isAirJump && enableDoubleJumpAirRing)
        {
            var ring = SpawnMotionSprite("Double Jump Air Ring", FinisherSprites.Ring, origin, sprite);
            ring.color = airRingTint;
            ring.scaleFrom = new Vector3(airRingSize * 0.55f, airRingSize * 0.23f, 1f);
            ring.scaleTo = new Vector3(airRingSize * 1.6f, airRingSize * 0.40f, 1f);
            ring.velocity = Vector2.down * 2.2f;
            ring.life = airRingLifetime;
        }

        if (!enableJumpRing || !PrepareSparks(out _)) return;
        float phase = Random.Range(0f, 360f);
        for (int i = 0; i < jumpRingCount; i++)
        {
            float angle = phase + i * (360f / jumpRingCount);
            float radians = angle * Mathf.Deg2Rad;
            Vector3 outward = new(Mathf.Cos(radians), Mathf.Sin(radians), 0f);
            motionSparks.Emit(new ParticleSystem.EmitParams
            {
                position = origin + outward * jumpRingRadius,
                velocity = outward * jumpRingSpeed,
                rotation = angle,
                startColor = jumpRingTint,
                startSize3D = new Vector3(jumpRingSize, jumpRingSize * 0.65f, 1f),
                startLifetime = jumpRingLifetime
            }, 1);
        }
    }

    private void EmitLandingDust(Vector2 surfacePoint, float fallSpeed)
    {
        if (!enableLandingDust) return;
        SpriteRenderer sprite = GetVisibleSource();
        if (sprite == null) return;

        float impact = Mathf.InverseLerp(3f, 16f, fallSpeed);
        float size = landingDustSize * Mathf.Lerp(0.65f, 1.45f, impact);
        float speed = landingDustSpeed * Mathf.Lerp(0.65f, 1.5f, impact);
        Vector3 center = new(surfacePoint.x, surfacePoint.y + size * 0.12f, sprite.bounds.center.z);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 position = center + Vector3.right * (side * size * 0.18f);
            var dust = SpawnMotionSprite("Landing Dust", FinisherSprites.Smoke, position, sprite);
            dust.color = landingDustTint;
            dust.sr.flipX = side < 0;
            dust.velocity = new Vector2(side * speed, 0.35f);
            dust.drag = 3f;
            dust.scaleFrom = new Vector3(size * 0.65f, size * 0.40f, 1f);
            dust.scaleTo = new Vector3(size * 1.7f, size * 0.74f, 1f);
            dust.life = Mathf.Lerp(0.22f, 0.38f, impact);
        }

        if (!PrepareSparks(out _)) return;
        int count = Mathf.RoundToInt(Mathf.Lerp(8f, 20f, impact));
        for (int i = 0; i < count; i++)
        {
            float side = i % 2 == 0 ? -1f : 1f;
            float grainSize = size * Random.Range(0.13f, 0.23f);
            motionSparks.Emit(new ParticleSystem.EmitParams
            {
                position = center + Vector3.right * (side * size * Random.Range(0f, 0.22f)),
                velocity = new Vector3(side * speed * Random.Range(0.55f, 1.2f), Random.Range(0.25f, 0.85f), 0f),
                rotation = side * Random.Range(8f, 20f),
                startColor = Color.Lerp(landingDustTint, Color.white, 0.28f),
                startSize3D = new Vector3(grainSize, grainSize * 0.54f, 1f),
                startLifetime = Random.Range(0.14f, 0.23f)
            }, 1);
        }
    }

    private void EmitAttackHitSparks(Vector2 point, Vector2 direction, bool critical)
    {
        if (!enableAttackHitSparks || !PrepareSparks(out SpriteRenderer sprite)) return;
        Vector3 origin = new(point.x, point.y, sprite.bounds.center.z);
        float bearing = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        int count = critical ? hitSparkCount + hitSparkCount / 2 : hitSparkCount;
        for (int i = 0; i < count; i++)
        {
            float angle = bearing + Random.Range(-34f, 34f);
            float radians = angle * Mathf.Deg2Rad;
            Vector3 outward = new(Mathf.Cos(radians), Mathf.Sin(radians), 0f);
            float size = hitSparkSize * Random.Range(0.60f, 1.2f) * (critical ? 1.2f : 1f);
            motionSparks.Emit(new ParticleSystem.EmitParams
            {
                position = origin,
                velocity = outward * (hitSparkSpeed * Random.Range(0.45f, 1.15f)),
                rotation = angle,
                startColor = critical ? Color.Lerp(hitSparkTint, Color.white, 0.45f) : hitSparkTint,
                startSize3D = new Vector3(size, size * 0.38f, 1f),
                startLifetime = Random.Range(0.12f, 0.23f)
            }, 1);
        }
    }

    private static BossFxSprite SpawnMotionSprite(string name, Sprite art, Vector3 position, SpriteRenderer body)
    {
        SortingGroup group = body.GetComponentInParent<SortingGroup>();
        bool grouped = group != null && group.isActiveAndEnabled;
        string layer = grouped ? group.sortingLayerName : body.sortingLayerName;
        int order = grouped ? group.sortingOrder : body.sortingOrder;
        var effect = BossFxSprite.Create(name, art, position, layer, Mathf.Min(short.MaxValue, order + 1));
        effect.gameObject.layer = body.gameObject.layer;
        return effect;
    }

    private SpriteRenderer GetVisibleSource()
    {
        SpriteRenderer sprite = source != null ? source : player != null ? player.sr : null;
        if (player == null || !player.isActiveAndEnabled || player.Health?.IsDead == true ||
            sprite == null || !sprite.enabled || !sprite.gameObject.activeInHierarchy || sprite.forceRenderingOff ||
            sprite.sprite == null || sprite.color.a <= 0f) return null;
        return sprite;
    }

    private bool PrepareSparks(out SpriteRenderer sprite)
    {
        sprite = GetVisibleSource();
        if (sprite == null) return false;
        if (motionSparks == null && !CreateMotionSparks()) return false;

        motionSparks.gameObject.layer = sprite.gameObject.layer;
        motionSparkRenderer.sortingLayerID = sprite.sortingLayerID;
        motionSparkRenderer.sortingOrder = Mathf.Min(short.MaxValue, sprite.sortingOrder + sweepSortingOffset + 1);
        if (!motionSparks.isPlaying) motionSparks.Play(false);
        return true;
    }

    private bool CreateMotionSparks()
    {
        Material material = SlashSparkBurst.GetSparkMaterial();
        if (material == null) return false;
        var child = new GameObject("Player Motion Sparks (Runtime)");
        child.SetActive(false);
        child.transform.SetParent(transform, false);
        motionSparks = child.AddComponent<ParticleSystem>();
        var main = motionSparks.main;
        main.playOnAwake = false;
        main.loop = true;
        main.startSize3D = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Local;
        main.maxParticles = 192;
        var emission = motionSparks.emission;
        emission.enabled = false;
        var shape = motionSparks.shape;
        shape.enabled = false;
        var fade = motionSparks.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.25f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;
        motionSparkRenderer = child.GetComponent<ParticleSystemRenderer>();
        motionSparkRenderer.sharedMaterial = material;
        motionSparkRenderer.renderMode = ParticleSystemRenderMode.Billboard;
        child.SetActive(true);
        return true;
    }

    private void LateUpdate()
    {
        SpriteRenderer sprite = source != null ? source : player != null ? player.sr : null;
        if (player == null || !player.isActiveAndEnabled || player.Health?.IsDead == true ||
            sprite == null || !sprite.enabled || !sprite.gameObject.activeInHierarchy || sprite.forceRenderingOff ||
            sprite.sprite == null || sprite.color.a <= 0f)
        {
            Clear();
            return;
        }

        if (sprite != lastSource)
        {
            if (lastSource != null) Clear();
            lastSource = sprite;
            sortingGroup = sprite.GetComponentInParent<SortingGroup>();
        }

        float now = Time.time;
        FadeEchoes(now);

        IPlayerActionState state = player.ActionState;
        bool inAction = state != null && (state.isAttacking || state.isDashing ||
            (includeSkills && state.isSkillActive));
        PlayerActionType? motion = inAction ? state.CurrentState : null;
        if (Time.deltaTime > 0f && enableFrontSweep && motion.HasValue && motion != previousMotion)
            BeginSweep(sprite, now);
        UpdateSweep(sprite, now);
        if (Time.deltaTime <= 0f) return;

        Rigidbody2D bodyPhysics = player.rb;
        bool movingOnGround = bodyPhysics != null && Mathf.Abs(bodyPhysics.linearVelocity.x) > minimumGroundSpeed;
        bool leaveAfterimages = state?.isDead != true && (includeSkills || state?.isSkillActive != true) &&
            (!player.isGrounded || movingOnGround || (state != null && !state.isNormal));

        Transform body = sprite.transform;
        var current = new Pose
        {
            Sprite = sprite.sprite, Position = body.position, Rotation = body.rotation,
            Scale = body.lossyScale, Size = sprite.size, FlipX = sprite.flipX, FlipY = sprite.flipY,
            Alpha = sprite.color.a
        };

        float travel = (current.Position - previous.Position).sqrMagnitude;
        bool newPose = current.Sprite != previous.Sprite || current.FlipX != previous.FlipX ||
            current.FlipY != previous.FlipY || travel > 0.0001f;
        if (enableAfterimages && leaveAfterimages && previous.Sprite != null && newPose &&
            (now >= nextCapture || !wasLeavingAfterimages))
        {
            Emit(sprite, previous, now);
            nextCapture = now + Mathf.Max(0.01f, interval);
        }

        previous = current;
        previousMotion = motion;
        wasLeavingAfterimages = leaveAfterimages;
    }

    private void BeginSweep(SpriteRenderer sprite, float now)
    {
        if (sweep == null)
        {
            var child = new GameObject("Player Front Sweep (Runtime)");
            sweep = child.AddComponent<SpriteRenderer>();
            sweep.sprite = FinisherSprites.Streak;
            sweep.sharedMaterial = BossFxArt.Unlit;
        }
        Transform body = sprite.transform;
        sweep.transform.SetParent(body, false);
        Bounds bounds = sprite.bounds;
        sweepAnchor = body.InverseTransformPoint(bounds.center - Vector3.up * (bounds.size.y * 0.06f));
        sweepSize = new Vector2(Mathf.Max(0.01f, bounds.size.x), Mathf.Max(0.01f, bounds.size.y));
        sweepFacing = player.isFacingRight ? 1f : -1f;
        sweepStartedAt = now;
        sweep.enabled = true;
    }

    private void UpdateSweep(SpriteRenderer sprite, float now)
    {
        if (sweep == null || !sweep.enabled) return;
        float progress = (now - sweepStartedAt) / Mathf.Max(0.01f, sweepDuration);
        if (!enableFrontSweep || progress >= 1f)
        {
            sweep.enabled = false;
            return;
        }

        Transform body = sprite.transform;
        Vector3 position = body.TransformPoint(sweepAnchor);
        position.x += sweepFacing * sweepSize.x * Mathf.Lerp(0.05f, 0.50f, progress);
        position.y += sweepSize.y * progress * 0.12f;
        sweep.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, 13f * sweepFacing));
        Vector3 scale = body.lossyScale;
        Vector3 streak = sweep.sprite.bounds.size;
        sweep.transform.localScale = new Vector3(
            sweepSize.x * Mathf.Lerp(0.72f, 1.25f, progress) / Mathf.Max(0.001f, Mathf.Abs(scale.x) * streak.x),
            sweepSize.y * 0.25f / Mathf.Max(0.001f, Mathf.Abs(scale.y) * streak.y), 1f);
        sweep.gameObject.layer = sprite.gameObject.layer;
        sweep.sortingLayerID = sprite.sortingLayerID;
        sweep.sortingOrder = Mathf.Min(short.MaxValue, sprite.sortingOrder + sweepSortingOffset);
        sweep.maskInteraction = sprite.maskInteraction;
        Color color = sweepTint;
        float remaining = 1f - progress;
        color.a *= remaining * remaining * sprite.color.a;
        sweep.color = color;
    }

    private void Emit(SpriteRenderer sprite, Pose pose, float now)
    {
        EnsurePool();
        ref Echo echo = ref echoes[nextEcho];
        nextEcho = (nextEcho + 1) % PoolSize;
        SpriteRenderer ghost = echo.Renderer;
        ghost.gameObject.layer = sprite.gameObject.layer;
        ghost.transform.SetPositionAndRotation(pose.Position, pose.Rotation);
        ghost.transform.localScale = pose.Scale;
        ghost.sprite = pose.Sprite;
        ghost.flipX = pose.FlipX;
        ghost.flipY = pose.FlipY;
        ghost.drawMode = sprite.drawMode;
        ghost.size = pose.Size;
        ghost.spriteSortPoint = sprite.spriteSortPoint;
        ghost.maskInteraction = sprite.maskInteraction;
        bool grouped = sortingGroup != null && sortingGroup.isActiveAndEnabled;
        ghost.sortingLayerID = grouped ? sortingGroup.sortingLayerID : sprite.sortingLayerID;
        ghost.sortingOrder = Mathf.Max(short.MinValue,
            (grouped ? sortingGroup.sortingOrder : sprite.sortingOrder) - 1);
        ghost.sharedMaterial = blurMaterial != null ? blurMaterial : sprite.sharedMaterial;
        if (blurMaterial != null)
        {
            Vector2 min = Vector2.one, max = Vector2.zero;
            var uvs = pose.Sprite.GetVertexAttribute<Vector2>(VertexAttribute.TexCoord0);
            for (int i = 0; i < uvs.Length; i++)
            {
                Vector2 uv = uvs[i];
                min = Vector2.Min(min, uv);
                max = Vector2.Max(max, uv);
            }
            properties.SetVector(SpriteUvRectId, new Vector4(min.x, min.y, max.x, max.y));
            properties.SetFloat(BlurPixelsId, blurPixels);
            ghost.SetPropertyBlock(properties);
        }
        echo.StartedAt = now;
        echo.Opacity = pose.Alpha;
        ghost.color = EchoColor(echo.Opacity);
        ghost.enabled = true;
    }

    private void EnsurePool()
    {
        if (pool != null) return;
        pool = new GameObject("Player Afterimages (Runtime)");
        if (pool.scene != gameObject.scene && gameObject.scene.isLoaded)
            SceneManager.MoveGameObjectToScene(pool, gameObject.scene);
        if (blurMaterial == null && blurShader != null && blurShader.isSupported)
        {
            blurMaterial = new Material(blurShader);
            properties = new MaterialPropertyBlock();
        }

        for (int i = 0; i < echoes.Length; i++)
        {
            var child = new GameObject("Afterimage");
            child.transform.SetParent(pool.transform, false);
            echoes[i].Renderer = child.AddComponent<SpriteRenderer>();
            echoes[i].Renderer.enabled = false;
        }
    }

    private void FadeEchoes(float now)
    {
        foreach (Echo echo in echoes)
        {
            SpriteRenderer ghost = echo.Renderer;
            if (ghost == null || !ghost.enabled) continue;
            float remaining = 1f - Mathf.Clamp01((now - echo.StartedAt) / Mathf.Max(0.01f, lifetime));
            ghost.enabled = enableAfterimages && remaining > 0f;
            if (ghost.enabled) ghost.color = EchoColor(echo.Opacity * remaining * remaining);
        }
    }

    private Color EchoColor(float opacity) => new(tint.r, tint.g, tint.b, tint.a * opacity);

    private void Clear()
    {
        previous = default;
        previousMotion = null;
        wasLeavingAfterimages = false;
        nextCapture = float.NegativeInfinity;
        if (sweep != null) sweep.enabled = false;
        if (motionSparks != null && motionSparks.isPlaying)
            motionSparks.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        foreach (Echo echo in echoes)
            if (echo.Renderer != null) echo.Renderer.enabled = false;
    }

    private void OnDisable()
    {
        if (player != null)
        {
            player.JumpStarted -= EmitJumpRing;
            player.Landed -= EmitLandingDust;
            player.BasicAttackEffectReleased -= EmitAttackSparks;
            player.BasicAttackDamageApplied -= EmitAttackHitSparks;
        }
        Clear();
    }

    private void OnDestroy()
    {
        if (sweep != null) Destroy(sweep.gameObject);
        if (motionSparks != null) Destroy(motionSparks.gameObject);
        if (pool != null) Destroy(pool);
        if (blurMaterial != null) Destroy(blurMaterial);
    }
}
