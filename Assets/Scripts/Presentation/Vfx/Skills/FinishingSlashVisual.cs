using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using ProjectLx.PlayerRuntime;

[DisallowMultipleComponent]
public sealed class FinishingSlashVisual : MonoBehaviour
{
    private const string SwordChargeName = "Q Crimson Charge";
    private const string SwordChargeSortingLayer = "Effects";
    private const int SwordChargeSortOrder = 30;

    [Header("Sprite Sequence")]
    [SerializeField] private AnimationClip sequenceClip;
    [SerializeField] private SpriteRenderer sequenceRenderer;
    [SerializeField, Min(0f)] private float releaseFrameTime = 0.16666667f;
    [Tooltip("Fade during the final part of the sequence, within its total playback time.")]
    [SerializeField, Min(0.01f)] private float residueFadeDuration = 0.28f;

    [Header("Sequence Edge")]
    [SerializeField] private Material sequenceEdgeMaterial;
    [SerializeField, ColorUsage(false, true)] private Color sequenceEdgeColor = new(2f, 0.10f, 0.20f);
    [SerializeField, Min(0.5f)] private float sequenceEdgePixels = 5f;
    [SerializeField, Range(0f, 1f)] private float sequenceEdgeOpacity = 0.8f;
    [Tooltip("Boosts the outline on faint sprite frames without extending the sequence.")]
    [SerializeField, Min(1f)] private float sequenceEdgeStrength = 3.5f;

    [Header("Release Spark Fan")]
    [SerializeField] private bool enableReleaseFan;
    [SerializeField] private Transform releaseFanOrigin;
    [SerializeField, Range(0, 64)] private int releaseFanCount = 24;
    [Tooltip("Time over which the full spark count is emitted. Zero emits them all at once.")]
    [SerializeField, Min(0f)] private float releaseFanEmissionDuration = 0.32f;
    [Tooltip("Minimum and maximum angle above the forward horizontal direction, in degrees.")]
    [SerializeField] private Vector2 releaseFanAngles = new(0f, 30f);
    [SerializeField] private Vector2 releaseFanSpeed = new(6f, 11f);
    [SerializeField] private Vector2 releaseFanSize = new(0.40f, 0.75f);
    [SerializeField] private Vector2 releaseFanLifetime = new(0.36f, 0.65f);
    [SerializeField, Min(0.1f)] private float releaseFanStreakLength = 1.6f;
    [SerializeField, Min(0f)] private float releaseFanGravity = 0.2f;
    [SerializeField] private Color releaseFanColor = new(1f, 0.13f, 0.24f);
    [SerializeField] private string releaseFanSortingLayer = "Effects";
    [SerializeField] private int releaseFanOrderInLayer = 30;

    [Header("Sprites")]
    [SerializeField] private SpriteRenderer downwardArc;
    [SerializeField] private SpriteRenderer contactFlash;
    [SerializeField] private SpriteRenderer horizontalCut;

    [Header("Release Timing")]
    [SerializeField, Min(0.01f)] private float arcDuration = 0.12f;
    [SerializeField, Min(0.01f)] private float flashDuration = 0.07f;
    [SerializeField, Min(0f)] private float cutRevealDuration = 0.045f;
    [SerializeField, Min(0f)] private float cutHoldDuration = 0.075f;
    [SerializeField, Min(0.01f)] private float cutFadeDuration = 0.33f;
    [SerializeField, ColorUsage(false, false)] private Color cutAfterglowColor = new(1f, 0.10f, 0.22f);

    private Color arcColor;
    private Color flashColor;
    private Color cutColor;
    private Vector3 cutScale;
    private float age;
    private float lifetime;
    private bool playing;
    private Color sequenceColor;
    private SpriteRenderer sequenceEdge;
    private MaterialPropertyBlock sequenceEdgeProperties;
    private PlayableGraph sequenceGraph;
    private AnimationClipPlayable sequencePlayable;
    private SpriteRenderer fallingTrace;
    private SpriteRenderer fallingTip;
    private Vector2 strikeOffset;
    private float traceStartsAt, traceDuration, traceLength, traceWidth, traceCurve, traceFacing;
    private Color traceColor;

    internal FinishingSlashSkillData PreparingSkill { get; private set; }

    private bool HasSequence => sequenceClip != null && sequenceRenderer != null && sequenceClip.length > 0f;
    private float ReleaseTime => Mathf.Clamp(releaseFrameTime, 0f, LastSampleTime);
    private float LastSampleTime => Mathf.Max(0f, sequenceClip.length - 0.0001f);

    internal static GameObject CreateSwordCharge(PlayerActor player, FinishingSlashSkillData skill,
        FinishingSlashVisual template, Vector2 offset, FinishingSlashSkillData.SwordChargeStyle style)
    {
        CancelSwordCharge(player);
        SpriteRenderer body = player.sr;
        float facing = player.isFacingRight ? 1f : -1f;
        Vector3 center = body != null && body.sprite != null ? body.bounds.center : player.transform.position;
        center += new Vector3(offset.x * facing, offset.y, 0f);
        int layer = body != null ? body.gameObject.layer : player.gameObject.layer;
        var root = new GameObject(SwordChargeName) { layer = layer };
        root.transform.position = center;
        root.transform.SetParent(player.transform, true);
        float duration = skill.windupTime;
        Destroy(root, duration + 0.05f);

        float bladeAngle = style.bladeAngle * facing;
        float traceDuration = style.enableFallingTrace ? Mathf.Min(style.traceDuration, duration * 0.65f) : 0f;
        float flashDuration = Mathf.Min(style.flashDuration, (duration - traceDuration) * 0.65f);
        float gatherDuration = duration - flashDuration - traceDuration;
        int count = Mathf.Clamp(style.strokeCount, 1, 8);
        for (int i = 0; i < count; i++)
        {
            float spread = Mathf.Lerp(-110f, 110f, count == 1 ? 0.5f : i / (count - 1f));
            float angle = (style.bladeAngle + 180f + spread) * Mathf.Deg2Rad;
            float radius = style.gatherRadius * (i % 2 == 0 ? 1f : 0.76f);
            Vector3 startOffset = new Vector3(Mathf.Cos(angle) * facing, Mathf.Sin(angle), 0f) * radius;
            Vector2 size = style.strokeSize * (i % 2 == 0 ? 1f : 0.75f);
            Color color = i % 2 == 0 ? style.gatherColor : Color.Lerp(style.gatherColor, style.flashColor, 0.4f);
            var stroke = CreateChargeSprite("Q Crimson Gather Stroke", FinisherSprites.Streak, center + startOffset,
                size, size * 0.26f, color, gatherDuration, layer, 1);
            stroke.transform.SetParent(root.transform, true);
            stroke.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(startOffset.y, startOffset.x) * Mathf.Rad2Deg);
            stroke.velocity = -(Vector2)startOffset / gatherDuration;
            stroke.fadeIn = gatherDuration * 0.14f;
            stroke.alphaTo = 0.7f;
        }

        if (flashDuration > 0f)
        {
            var glow = CreateChargeSprite("Q Crimson Blade Glow", FinisherSprites.Streak, center,
                style.flashSize * 1.28f, style.flashSize * 0.70f, style.gatherColor, flashDuration, layer, 1);
            glow.transform.SetParent(root.transform, true);
            glow.transform.rotation = Quaternion.Euler(0f, 0f, bladeAngle);
            glow.delay = gatherDuration;

            var flash = CreateChargeSprite("Q Scarlet Blade Flash", BossFxArt.Diamond, center,
                style.flashSize, new Vector2(style.flashSize.x * 1.13f, style.flashSize.y * 0.18f),
                style.flashColor, flashDuration, layer, 2);
            flash.transform.SetParent(root.transform, true);
            flash.transform.rotation = Quaternion.Euler(0f, 0f, bladeAngle);
            flash.delay = gatherDuration;
        }
        if (traceDuration > 0f)
        {
            Vector2 impact = GetTraceImpact(player, skill, template, facing, style.traceImpactOffset);
            var trace = root.AddComponent<FinishingSlashVisual>();
            trace.BeginFallingTrace(impact - (Vector2)center, facing, duration - traceDuration, traceDuration, style);
        }
        return root;
    }

    private static Vector2 GetTraceImpact(PlayerActor player, FinishingSlashSkillData skill,
        FinishingSlashVisual template, float facing, Vector2 offset)
    {
        Vector2 impact;
        if (template != null && template.releaseFanOrigin != null)
        {
            Transform prefabRoot = skill.slashEffectPrefab.transform;
            Vector3 local = prefabRoot.InverseTransformPoint(template.releaseFanOrigin.position);
            Vector3 scaled = Vector3.Scale(local, skill.effectScale);
            scaled.x *= facing;
            Quaternion rotation = Quaternion.Euler(0f, 0f, skill.slashRotations[0] * facing);
            Vector3 origin = player.transform.position + new Vector3(skill.effectOffset.x * facing, skill.effectOffset.y, 0f);
            impact = origin + rotation * scaled;
        }
        else
        {
            Vector2 feet = player.groundCheck != null ? player.groundCheck.position : player.transform.position;
            float groundY = player.TryGetGroundSupport(out _, out Vector2 ground) ? ground.y : feet.y;
            impact = new Vector2(feet.x + facing * 1.25f, groundY);
        }
        return impact + new Vector2(offset.x * facing, offset.y);
    }

    private void BeginFallingTrace(Vector2 impact, float facing, float startDelay, float duration,
        FinishingSlashSkillData.SwordChargeStyle style)
    {
        strikeOffset = impact;
        traceFacing = facing;
        traceStartsAt = Time.time + startDelay;
        traceDuration = duration;
        traceLength = style.traceLength;
        traceWidth = style.traceWidth;
        traceCurve = style.traceCurve;
        traceColor = style.traceColor;
        fallingTrace = CreateTraceRenderer("Q Falling Blade Trace", FinisherSprites.Streak, 2);
        fallingTip = CreateTraceRenderer("Q Falling Blade Tip", BossFxArt.Diamond, 3);
    }

    private SpriteRenderer CreateTraceRenderer(string name, Sprite sprite, int order)
    {
        var child = new GameObject(name) { layer = gameObject.layer };
        child.transform.SetParent(transform, false);
        var renderer = child.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sharedMaterial = BossFxArt.Unlit;
        renderer.sortingLayerName = SwordChargeSortingLayer;
        renderer.sortingOrder = SwordChargeSortOrder + order;
        renderer.enabled = false;
        return renderer;
    }

    private void DrawFallingTrace()
    {
        float elapsed = Time.time - traceStartsAt;
        if (elapsed < 0f) return;

        float progress = Mathf.Clamp01(elapsed / traceDuration);
        Vector3 head = TracePoint(progress);
        Vector3 tail = TracePoint(Mathf.Max(0f, progress - 0.48f));
        Vector3 path = head - tail;
        float length = Mathf.Min(path.magnitude, traceLength);
        if (length <= 0.001f) return;

        Vector3 axis = path.normalized;
        float angle = Mathf.Atan2(axis.y, axis.x) * Mathf.Rad2Deg;
        DrawTraceSprite(fallingTrace, head - axis * (length * 0.5f), angle, new Vector2(length, traceWidth), traceColor);
        Color tipColor = Color.Lerp(traceColor, new Color(1.6f, 0.22f, 0.28f, traceColor.a), 0.5f);
        DrawTraceSprite(fallingTip, head, angle, new Vector2(traceWidth * 1.65f, traceWidth * 0.85f), tipColor);
    }

    private Vector3 TracePoint(float progress)
    {
        float distance = Mathf.Lerp(progress, progress * progress, 0.58f);
        Vector2 relative = strikeOffset * distance + Vector2.right * (traceFacing * traceCurve * Mathf.Sin(distance * Mathf.PI));
        return transform.position + (Vector3)relative;
    }

    private void DrawTraceSprite(SpriteRenderer renderer, Vector3 position, float angle, Vector2 size, Color color)
    {
        renderer.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, angle));
        Vector3 spriteSize = renderer.sprite.bounds.size;
        Vector3 parentScale = transform.lossyScale;
        renderer.transform.localScale = new Vector3(
            size.x / (spriteSize.x * Mathf.Max(0.001f, Mathf.Abs(parentScale.x))),
            size.y / (spriteSize.y * Mathf.Max(0.001f, Mathf.Abs(parentScale.y))), 1f);
        renderer.color = color;
        renderer.enabled = true;
    }

    internal static void CancelSwordCharge(PlayerActor player)
    {
        Transform preparation = player.transform.Find(SwordChargeName);
        if (preparation != null) EndSwordCharge(preparation.gameObject);
    }

    internal static void EndSwordCharge(GameObject root)
    {
        if (root == null || !root.activeSelf) return;
        root.SetActive(false);
        root.transform.SetParent(null);
        Destroy(root);
    }

    private static BossFxSprite CreateChargeSprite(string name, Sprite sprite, Vector3 position, Vector2 startSize,
        Vector2 endSize, Color color, float duration, int layer, int orderOffset)
    {
        BossFxSprite accent = BossFxSprite.Create(name, sprite, position, SwordChargeSortingLayer, SwordChargeSortOrder + orderOffset);
        accent.gameObject.layer = layer;
        Vector3 spriteSize = sprite.bounds.size;
        accent.scaleFrom = new Vector3(startSize.x / spriteSize.x, startSize.y / spriteSize.y, 1f);
        accent.scaleTo = new Vector3(endSize.x / spriteSize.x, endSize.y / spriteSize.y, 1f);
        accent.color = color;
        accent.life = duration;
        return accent;
    }

    internal FinishingSlashVisual CreatePreparation(PlayerActor player, FinishingSlashSkillData skill)
    {
        if (skill.windupTime <= 0f || !TryResolveSequence(out AnimationClip clip, out SpriteRenderer renderer))
            return null;

        float facing = player.isFacingRight ? 1f : -1f;
        Vector3 skillOrigin = player.transform.position + new Vector3(skill.effectOffset.x * facing, skill.effectOffset.y, 0f);
        Quaternion castRotation = Quaternion.Euler(0f, 0f, skill.slashRotations[0] * facing);
        Transform prefabRoot = skill.slashEffectPrefab.transform;
        Vector3 offset = Vector3.Scale(prefabRoot.InverseTransformPoint(renderer.transform.position), skill.effectScale);
        offset.x *= facing;
        Quaternion localRotation = Quaternion.Inverse(prefabRoot.rotation) * renderer.transform.rotation;
        FinishingSlashVisual visual = CreateSequenceSnapshot(clip, renderer);
        visual.transform.SetPositionAndRotation(skillOrigin + castRotation * offset, castRotation * localRotation);

        Matrix4x4 relativeTransform = prefabRoot.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
        Vector3 scale = Vector3.Scale(relativeTransform.lossyScale, skill.effectScale);
        scale.x *= facing;
        visual.transform.localScale = scale;
        visual.transform.SetParent(player.transform, true);
        visual.PreparingSkill = skill;
        visual.lifetime = skill.windupTime;
        visual.BeginSequence();
        visual.DrawPreparation();
        return visual;
    }

    internal void EndPreparation()
    {
        if (PreparingSkill == null) return;
        PreparingSkill = null;
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    internal void Play(Transform attackRoot, float facing, float windupDuration, FinishingSlashSkillData skill)
    {
        if (!isActiveAndEnabled || playing) return;
        bool playSequence = TryResolveSequence(out AnimationClip clip, out SpriteRenderer renderer);
        Vector3 fanOrigin = releaseFanOrigin != null ? releaseFanOrigin.position : renderer != null ? renderer.transform.position : transform.position;
        SpriteRenderer burstRenderer = playSequence || horizontalCut == null ? renderer : horizontalCut;
        EmitReleaseFan(MirrorPosition(attackRoot, fanOrigin, facing), facing, burstRenderer, skill);

        if (playSequence)
        {
            FinishingSlashVisual visual = CreateSequenceSnapshot(clip, renderer);
            visual.transform.SetPositionAndRotation(MirrorPosition(attackRoot, renderer.transform.position, facing), renderer.transform.rotation);
            Vector3 scale = renderer.transform.lossyScale;
            scale.x *= facing;
            visual.transform.localScale = scale;
            renderer.enabled = false;
            visual.BeginSequence();
            if (skill != null && skill.BurstSequenceStartsOnImpact)
            {
                visual.releaseFrameTime = 0f;
                visual.lifetime = clip.length / skill.BurstPlaybackSpeed;
                visual.residueFadeDuration = skill.BurstFadeDuration;
            }
            else
            {
                // Combined clips keep their authored split between windup and release.
                float timeLeft = clip.length - Mathf.Max(0f, windupDuration);
                visual.lifetime = timeLeft > 0.001f ? timeLeft : clip.length - visual.ReleaseTime;
            }
            visual.playing = true;
            visual.DrawSequence();
            return;
        }

        if (transform == attackRoot || GetComponentInChildren<Collider2D>(true) != null)
        {
            Debug.LogWarning("Finishing Slash Visual needs a Sequence Clip and Sequence Renderer to play the sprite sequence.", this);
            return;
        }

        if (facing < 0f)
        {
            Vector3 offset = transform.localPosition;
            offset.x = -offset.x;
            transform.localPosition = offset;
            Vector3 scale = transform.localScale;
            scale.x = -scale.x;
            transform.localScale = scale;
        }

        transform.SetParent(null, true);
        if (downwardArc != null) arcColor = downwardArc.color;
        if (contactFlash != null) flashColor = contactFlash.color;
        if (horizontalCut != null)
        {
            cutColor = horizontalCut.color;
            cutScale = horizontalCut.transform.localScale;
        }

        lifetime = Mathf.Max(Mathf.Max(arcDuration, flashDuration), cutRevealDuration + cutHoldDuration + cutFadeDuration);
        playing = true;
        Draw();
    }

    private bool TryResolveSequence(out AnimationClip clip, out SpriteRenderer renderer)
    {
        renderer = sequenceRenderer != null ? sequenceRenderer : GetComponent<SpriteRenderer>();
        if (renderer == null) renderer = GetComponentInChildren<SpriteRenderer>();

        clip = sequenceClip;
        if (clip == null && renderer != null)
        {
            Animator animator = renderer.GetComponent<Animator>();
            if (animator == null) animator = GetComponent<Animator>();
            AnimationClip[] clips = animator != null && animator.runtimeAnimatorController != null
                ? animator.runtimeAnimatorController.animationClips : null;
            if (clips != null && clips.Length == 1) clip = clips[0];
        }

        return clip != null && clip.length > 0f && renderer != null;
    }

    private FinishingSlashVisual CreateSequenceSnapshot(AnimationClip clip, SpriteRenderer source)
    {
        var snapshot = new GameObject("Q Finishing Slash Sequence") { layer = source.gameObject.layer };
        SpriteRenderer renderer = snapshot.AddComponent<SpriteRenderer>();
        renderer.sprite = source.sprite;
        renderer.sharedMaterial = source.sharedMaterial;
        renderer.color = source.color;
        renderer.flipX = source.flipX;
        renderer.flipY = source.flipY;
        renderer.sortingLayerID = source.sortingLayerID;
        renderer.sortingOrder = source.sortingOrder;
        renderer.maskInteraction = source.maskInteraction;
        renderer.spriteSortPoint = source.spriteSortPoint;

        FinishingSlashVisual visual = snapshot.AddComponent<FinishingSlashVisual>();
        visual.sequenceClip = clip;
        visual.sequenceRenderer = renderer;
        visual.releaseFrameTime = releaseFrameTime;
        visual.residueFadeDuration = residueFadeDuration;
        visual.sequenceEdgeMaterial = sequenceEdgeMaterial;
        visual.sequenceEdgeColor = sequenceEdgeColor;
        visual.sequenceEdgePixels = sequenceEdgePixels;
        visual.sequenceEdgeOpacity = sequenceEdgeOpacity;
        visual.sequenceEdgeStrength = sequenceEdgeStrength;
        visual.cutAfterglowColor = cutAfterglowColor;
        return visual;
    }

    private static Vector3 MirrorPosition(Transform attackRoot, Vector3 position, float facing)
    {
        if (facing >= 0f) return position;
        Vector3 offset = attackRoot.InverseTransformPoint(position);
        offset.x = -offset.x;
        return attackRoot.TransformPoint(offset);
    }

    private void Update()
    {
        if (fallingTrace != null)
        {
            DrawFallingTrace();
            return;
        }
        if (PreparingSkill != null)
        {
            age += Time.deltaTime;
            DrawPreparation();
            return;
        }
        if (!playing) return;
        age += Time.deltaTime;
        if (age >= lifetime)
        {
            Destroy(gameObject);
            return;
        }
        if (HasSequence) DrawSequence();
        else Draw();
    }

    private void BeginSequence()
    {
        sequenceColor = sequenceRenderer.color;
        // The snapshot has its own Animator so SpriteRenderer object-reference keys use native bindings.
        Animator animator = sequenceRenderer.gameObject.AddComponent<Animator>();
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.fireEvents = false;
        sequenceGraph = PlayableGraph.Create("Q Sprite Sequence");
        sequenceGraph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        sequencePlayable = AnimationClipPlayable.Create(sequenceGraph, sequenceClip);
        sequencePlayable.SetSpeed(0d);
        AnimationPlayableOutput output = AnimationPlayableOutput.Create(sequenceGraph, "Q Sprite Renderer", animator);
        output.SetSourcePlayable(sequencePlayable);
        output.SetWeight(1f);
        sequenceGraph.Play();

        if (sequenceEdgeMaterial == null) return;

        var child = new GameObject("Q Crimson Sequence Edge") { layer = sequenceRenderer.gameObject.layer };
        child.transform.SetParent(sequenceRenderer.transform, false);
        sequenceEdge = child.AddComponent<SpriteRenderer>();
        sequenceEdge.sharedMaterial = sequenceEdgeMaterial;
        sequenceEdge.sortingLayerID = sequenceRenderer.sortingLayerID;
        sequenceEdge.sortingOrder = sequenceRenderer.sortingOrder + 1;
        sequenceEdge.maskInteraction = sequenceRenderer.maskInteraction;
        sequenceEdge.spriteSortPoint = sequenceRenderer.spriteSortPoint;
        sequenceEdgeProperties = new MaterialPropertyBlock();
        sequenceEdgeProperties.SetFloat("_Shape", 2f);
        sequenceEdgeProperties.SetFloat("_EdgePixels", sequenceEdgePixels);
        sequenceEdgeProperties.SetFloat("_EdgeAlphaGain", sequenceEdgeStrength);
        sequenceEdgeProperties.SetColor("_Tint", sequenceEdgeColor);
    }

    private void DrawPreparation()
    {
        float playbackDuration = Mathf.Min(lifetime, ReleaseTime);
        float progress = playbackDuration > 0f
            ? Mathf.Clamp01((age - (lifetime - playbackDuration)) / playbackDuration)
            : 0f;
        float sampleTime = Mathf.Min(ReleaseTime * progress, Mathf.Max(0f, ReleaseTime - 0.0001f));
        SampleSequence(sampleTime);
        SyncSequenceEdge();
    }

    private void DrawSequence()
    {
        float progress = Mathf.Clamp01(age / lifetime);
        float clipAge = Mathf.Lerp(ReleaseTime, sequenceClip.length, progress);
        SampleSequence(Mathf.Min(clipAge, LastSampleTime));
        float fadeDuration = Mathf.Min(lifetime, residueFadeDuration);
        float fade = Mathf.Clamp01((age - (lifetime - fadeDuration)) / fadeDuration);
        Color tint = Color.Lerp(sequenceColor, cutAfterglowColor, fade);
        tint.a = sequenceColor.a;
        Fade(sequenceRenderer, tint, 1f - fade);
        SyncSequenceEdge();
    }

    private void SampleSequence(float sampleTime)
    {
        sequencePlayable.SetTime(sampleTime);
        sequenceGraph.Evaluate(0f);
    }

    private void OnDestroy()
    {
        if (sequenceGraph.IsValid()) sequenceGraph.Destroy();
    }

    private void SyncSequenceEdge()
    {
        if (sequenceEdge == null) return;

        Sprite sprite = sequenceRenderer.sprite;
        sequenceEdge.enabled = sequenceRenderer.enabled && sprite != null;
        if (!sequenceEdge.enabled) return;

        sequenceEdge.transform.localScale = new Vector3(sequenceRenderer.flipX ? -1f : 1f, sequenceRenderer.flipY ? -1f : 1f, 1f);
        if (sequenceEdge.sprite != sprite)
        {
            sequenceEdge.sprite = sprite;
            Texture2D texture = sprite.texture;
            sequenceEdgeProperties.SetTexture("_MainTex", texture);
            sequenceEdgeProperties.SetVector("_MainTex_TexelSize", new Vector4(1f / texture.width, 1f / texture.height, texture.width, texture.height));
        }

        sequenceEdgeProperties.SetFloat("_Opacity", sequenceEdgeOpacity * sequenceRenderer.color.a);
        sequenceEdge.SetPropertyBlock(sequenceEdgeProperties);
    }

    private void EmitReleaseFan(Vector3 origin, float facing, SpriteRenderer burstRenderer, FinishingSlashSkillData skill)
    {
        if (!enableReleaseFan || releaseFanCount <= 0) return;

        Material material = SlashSparkBurst.GetSparkMaterial();
        if (material == null)
        {
            Debug.LogWarning("Finishing Slash Visual could not load the release fan material.", this);
            return;
        }
        var burst = new GameObject("Q Release Spark Fan") { layer = gameObject.layer };
        burst.transform.position = origin;
        ParticleSystem sparks = burst.AddComponent<ParticleSystem>();
        sparks.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = sparks.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = Mathf.Max(0.01f, releaseFanEmissionDuration + Mathf.Max(releaseFanLifetime.x, releaseFanLifetime.y));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        main.gravitySource = ParticleSystemGravitySource.Physics2D;
        main.gravityModifier = releaseFanGravity;
        main.maxParticles = releaseFanCount;

        ParticleSystem.EmissionModule emission = sparks.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = sparks.shape;
        shape.enabled = false;

        Gradient fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.45f), new GradientAlphaKey(0f, 1f) });
        ParticleSystem.ColorOverLifetimeModule color = sparks.colorOverLifetime;
        color.enabled = true;
        color.color = fade;

        ParticleSystemRenderer renderer = burst.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.lengthScale = releaseFanStreakLength;
        renderer.velocityScale = 0f;
        if (skill != null && skill.DrawBurstSparksInFront && burstRenderer != null)
        {
            renderer.sortingLayerID = burstRenderer.sortingLayerID;
            renderer.sortingOrder = Mathf.Min(short.MaxValue, burstRenderer.sortingOrder + skill.BurstSparkSortingOffset);
        }
        else
        {
            renderer.sortingLayerName = releaseFanSortingLayer;
            renderer.sortingOrder = releaseFanOrderInLayer;
        }
        sparks.Play(false);

        float minAngle = Mathf.Min(releaseFanAngles.x, releaseFanAngles.y);
        float maxAngle = Mathf.Max(releaseFanAngles.x, releaseFanAngles.y);
        Vector3 forward = Vector3.right * facing;
        float longestLife = 0f;
        var sparkEmissions = new ParticleSystem.EmitParams[releaseFanCount];
        for (int i = 0; i < releaseFanCount; i++)
        {
            float progress = releaseFanCount > 1 ? (float)i / (releaseFanCount - 1) : 0.5f;
            float angle = Mathf.Lerp(minAngle, maxAngle, progress);
            Vector3 direction = Quaternion.AngleAxis(angle * facing, Vector3.forward) * forward;
            float life = Mathf.Max(0.01f, Random.Range(releaseFanLifetime.x, releaseFanLifetime.y));
            sparkEmissions[i] = new ParticleSystem.EmitParams
            {
                position = origin,
                velocity = direction * Random.Range(releaseFanSpeed.x, releaseFanSpeed.y),
                startLifetime = life,
                startSize = Mathf.Max(0.01f, Random.Range(releaseFanSize.x, releaseFanSize.y)),
                startColor = releaseFanColor
            };
            longestLife = Mathf.Max(longestLife, life);
        }

        // Keep the full angular spread throughout the emission instead of sweeping from low to high.
        for (int i = sparkEmissions.Length - 1; i > 0; i--)
        {
            int swapIndex = Random.Range(0, i + 1);
            (sparkEmissions[i], sparkEmissions[swapIndex]) = (sparkEmissions[swapIndex], sparkEmissions[i]);
        }

        burst.AddComponent<QReleaseFanEmitter>().Play(sparks, sparkEmissions, releaseFanEmissionDuration, longestLife);
    }

    private void Draw()
    {
        Fade(downwardArc, arcColor, 1f - age / arcDuration);
        Fade(contactFlash, flashColor, 1f - age / flashDuration);

        if (horizontalCut == null) return;
        float reveal = cutRevealDuration > 0f ? Mathf.Clamp01(age / cutRevealDuration) : 1f;
        float fade = Mathf.Clamp01((age - cutRevealDuration - cutHoldDuration) / cutFadeDuration);
        Vector3 scale = cutScale;
        scale.x *= Mathf.Max(0.001f, Mathf.SmoothStep(0f, 1f, reveal));
        horizontalCut.transform.localScale = scale;

        Color tint = Color.Lerp(cutColor, cutAfterglowColor, fade);
        tint.a = cutColor.a;
        Fade(horizontalCut, tint, 1f - fade);
    }

    private static void Fade(SpriteRenderer sprite, Color tint, float visibility)
    {
        if (sprite == null) return;
        tint.a *= Mathf.Clamp01(visibility);
        sprite.color = tint;
        sprite.enabled = tint.a > 0f;
    }
}
