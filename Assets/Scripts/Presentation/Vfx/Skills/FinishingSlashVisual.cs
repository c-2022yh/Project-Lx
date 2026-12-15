using UnityEngine;
using UnityEngine.Rendering;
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
    [Tooltip("Time from the opening burst to the last spark. Zero emits them all at once.")]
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

    [Header("Ground Shockwave")]
    [SerializeField, Min(0f), Tooltip("Seconds the ground ring lasts. Zero disables it.")]
    private float groundShockwaveDuration = 0.12f;
    [SerializeField] private Color groundShockwaveColor = new(1f, 0.26f, 0.09f, 0.9f);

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
    private SpriteRenderer fallingBladeEdge;
    private SpriteRenderer fallingBladeCore;
    private SpriteRenderer bladePoseSource;
    private Vector2 strikeOffset;
    private float traceStartsAt, traceDuration, traceLength, traceWidth, traceCurve, traceFacing, raisedBladeAngle;
    private Color traceColor;
    private GameObject earlyFan;
    private GameObject earlyShockwave;

    internal FinishingSlashSkillData PreparingSkill { get; private set; }
    internal FinishingSlashSkillData EarlyBurstSkill { get; private set; }

    private bool HasSequence => sequenceClip != null && sequenceRenderer != null && sequenceClip.length > 0f;
    private float ReleaseTime => Mathf.Clamp(releaseFrameTime, 0f, LastSampleTime);
    private float LastSampleTime => Mathf.Max(0f, sequenceClip.length - 0.0001f);

    internal static GameObject CreateSwordCharge(PlayerActor player, FinishingSlashSkillData skill,
        FinishingSlashVisual template, Vector2 offset, FinishingSlashSkillData.SwordChargeStyle style, float duration)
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
        var chargeSorting = root.AddComponent<SortingGroup>();
        chargeSorting.sortAtRoot = true;
        SortingGroup playerGroup = body != null ? body.GetComponentInParent<SortingGroup>() : null;
        if (playerGroup != null && !playerGroup.isActiveAndEnabled) playerGroup = null;
        int playerLayer = playerGroup != null ? playerGroup.sortingLayerID : body != null ? body.sortingLayerID : 0;
        int playerOrder = playerGroup != null ? playerGroup.sortingOrder : body != null ? body.sortingOrder : 0;
        int effectsLayer = SortingLayer.NameToID(SwordChargeSortingLayer);
        bool sharesPlayerLayer = SortingLayer.GetLayerValueFromID(playerLayer) >= SortingLayer.GetLayerValueFromID(effectsLayer);
        chargeSorting.sortingLayerID = sharesPlayerLayer ? playerLayer : effectsLayer;
        int baseOrder = sharesPlayerLayer ? playerOrder : SwordChargeSortOrder;
        chargeSorting.sortingOrder = Mathf.Min(short.MaxValue, baseOrder + Mathf.Max(1, style.chargeSortingOffset));
        Destroy(root, duration + 0.05f);

        float bladeAngle = style.bladeAngle * facing;
        float traceDuration = style.enableFallingTrace ? Mathf.Min(style.traceDuration, duration * 0.65f) : 0f;
        float flashDuration = Mathf.Min(style.flashDuration, (duration - traceDuration) * 0.65f);
        float gatherDuration = duration - flashDuration - traceDuration;
        int count = Mathf.Clamp(style.strokeCount, 1, 8);
        float visibility = Mathf.Max(1f, style.gatherVisibility);
        for (int i = 0; i < count; i++)
        {
            float spread = Mathf.Lerp(-110f, 110f, count == 1 ? 0.5f : i / (count - 1f));
            float angle = (style.bladeAngle + 180f + spread) * Mathf.Deg2Rad;
            float radius = style.gatherRadius * (i % 2 == 0 ? 1f : 0.76f);
            Vector3 startOffset = new Vector3(Mathf.Cos(angle) * facing, Mathf.Sin(angle), 0f) * radius;
            Vector2 size = style.strokeSize * (i % 2 == 0 ? 1f : 0.75f);
            size.y *= visibility;
            Color color = Color.Lerp(style.gatherColor, style.flashColor, i % 2 == 0 ? 0.28f : 0.55f);
            var stroke = CreateChargeSprite("Q Crimson Gather Stroke", FinisherSprites.Streak, center + startOffset,
                size, size * 0.55f, color, gatherDuration, layer, 1);
            stroke.transform.SetParent(root.transform, true);
            stroke.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(startOffset.y, startOffset.x) * Mathf.Rad2Deg);
            stroke.velocity = -(Vector2)startOffset / gatherDuration;
            stroke.fadeIn = gatherDuration * 0.05f;
            stroke.alphaTo = 0.92f;

            var highlight = CreateChargeSprite("Q Gather Stroke Highlight", BossFxArt.Diamond, center + startOffset,
                new Vector2(size.x * 0.85f, size.y * 0.36f), size * 0.22f,
                style.flashColor, gatherDuration, layer, 2);
            highlight.transform.SetParent(root.transform, true);
            highlight.transform.rotation = stroke.transform.rotation;
            highlight.velocity = stroke.velocity;
            highlight.fadeIn = stroke.fadeIn;
            highlight.alphaFrom = 0.85f;
            highlight.alphaTo = 0.95f;
        }

        if (flashDuration > 0f && traceDuration <= 0f)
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
            trace.BeginFallingBlade(body, impact - (Vector2)center, facing, gatherDuration, flashDuration + traceDuration, style);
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

    private void BeginFallingBlade(SpriteRenderer body, Vector2 impact, float facing, float startDelay, float duration,
        FinishingSlashSkillData.SwordChargeStyle style)
    {
        bladePoseSource = body;
        strikeOffset = impact;
        traceFacing = facing;
        traceStartsAt = Time.time + startDelay;
        traceDuration = duration;
        traceLength = style.traceLength;
        traceWidth = style.traceWidth;
        traceCurve = style.traceCurve;
        traceColor = style.traceColor;
        raisedBladeAngle = 180f - style.bladeAngle;
        fallingBladeEdge = CreateTraceRenderer("Q Falling Blade Edge", FinisherSprites.Blade, 3);
        fallingBladeCore = CreateTraceRenderer("Q Falling Blade Core", FinisherSprites.Blade, 4);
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

    private void LateUpdate()
    {
        if (fallingBladeEdge == null) return;
        float elapsed = Time.time - traceStartsAt;
        if (elapsed < 0f) return;

        float progress = Mathf.Clamp01(elapsed / traceDuration);
        if (!TryGetAuthoredBladePose(out Vector3 hilt, out Vector3 tip))
        {
            float sweep = progress * progress;
            float impactAngle = Mathf.Atan2(strikeOffset.y, strikeOffset.x * traceFacing) * Mathf.Rad2Deg;
            float angleRadians = Mathf.Lerp(raisedBladeAngle, impactAngle, sweep) * Mathf.Deg2Rad;
            Vector3 axis = new(Mathf.Cos(angleRadians) * traceFacing, Mathf.Sin(angleRadians), 0f);
            hilt = transform.position + Vector3.right * (traceFacing * traceCurve * Mathf.Sin(sweep * Mathf.PI));
            tip = hilt + axis * Mathf.Lerp(traceLength, strikeOffset.magnitude, sweep);
        }

        Vector3 blade = tip - hilt;
        float length = blade.magnitude;
        if (length <= 0.001f) return;

        float angle = Mathf.Atan2(blade.y, blade.x) * Mathf.Rad2Deg;
        float extension = Mathf.Lerp(1f, 1.16f, Mathf.SmoothStep(0f, 1f, progress));
        float width = Mathf.Max(traceWidth, length * 0.11f);
        float opacity = traceColor.a * Mathf.Clamp01(elapsed / 0.035f);
        Color edgeColor = traceColor;
        edgeColor.a = opacity;
        DrawTraceSprite(fallingBladeEdge, hilt + blade * (extension * 0.5f), angle,
            new Vector2(length * extension, width), edgeColor);
        DrawTraceSprite(fallingBladeCore, hilt + blade * (extension * 0.49f), angle,
            new Vector2(length * extension * 0.94f, width * 0.62f), new Color(1f, 0.96f, 0.88f, opacity));
    }

    private bool TryGetAuthoredBladePose(out Vector3 hilt, out Vector3 tip)
    {
        hilt = tip = default;
        Sprite sprite = bladePoseSource != null ? bladePoseSource.sprite : null;
        if (sprite == null) return false;

        // Guard and tip pixels measured on the Q animation sprites, from the top left.
        Vector2 guardPixel;
        Vector2 tipPixel;
        float sourceWidth = 960f;
        switch (sprite.name)
        {
            case "Attack1_2":
                sourceWidth = 640f;
                guardPixel = new Vector2(404f, 271f);
                tipPixel = new Vector2(317f, 301f);
                break;
            case "Attack2_1":
                guardPixel = new Vector2(522f, 134f);
                tipPixel = new Vector2(379f, 79f);
                break;
            case "Attack2_2":
                guardPixel = new Vector2(585f, 261f);
                tipPixel = new Vector2(748f, 235f);
                break;
            case "Attack2_3":
                guardPixel = new Vector2(580f, 316f);
                tipPixel = new Vector2(688f, 417f);
                break;
            default:
                return false;
        }

        hilt = BladePixelToWorld(sprite, guardPixel, sourceWidth);
        tip = BladePixelToWorld(sprite, tipPixel, sourceWidth);
        return true;
    }

    private Vector3 BladePixelToWorld(Sprite sprite, Vector2 pixel, float sourceWidth)
    {
        Vector2 normalized = new(pixel.x / sourceWidth, 1f - pixel.y / 480f);
        Vector2 bottomLeftPixel = Vector2.Scale(normalized, sprite.rect.size);
        Vector2 local = (bottomLeftPixel - sprite.pivot) / sprite.pixelsPerUnit;
        if (bladePoseSource.flipX) local.x = -local.x;
        if (bladePoseSource.flipY) local.y = -local.y;
        return bladePoseSource.transform.TransformPoint(local);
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

        FinishingSlashVisual visual = CreateCastSequenceSnapshot(player, skill, clip, renderer, out _);
        visual.PreparingSkill = skill;
        visual.lifetime = skill.windupTime;
        visual.BeginSequence();
        visual.DrawPreparation();
        return visual;
    }

    private FinishingSlashVisual CreateCastSequenceSnapshot(PlayerActor player, FinishingSlashSkillData skill,
        AnimationClip clip, SpriteRenderer renderer, out Matrix4x4 placement)
    {
        float facing = player.isFacingRight ? 1f : -1f;
        Vector3 skillOrigin = player.transform.position + new Vector3(skill.effectOffset.x * facing, skill.effectOffset.y, 0f);
        Quaternion castRotation = Quaternion.Euler(0f, 0f, skill.slashRotations[0] * facing);
        Transform prefabRoot = skill.slashEffectPrefab.transform;
        Vector3 mirroredScale = skill.effectScale;
        mirroredScale.x *= facing;
        placement = Matrix4x4.TRS(skillOrigin, castRotation, mirroredScale);
        Quaternion localRotation = Quaternion.Inverse(prefabRoot.rotation) * renderer.transform.rotation;
        FinishingSlashVisual visual = CreateSequenceSnapshot(clip, renderer);
        Vector3 localPosition = prefabRoot.InverseTransformPoint(renderer.transform.position);
        visual.transform.SetPositionAndRotation(placement.MultiplyPoint3x4(localPosition), castRotation * localRotation);

        Matrix4x4 relativeTransform = prefabRoot.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
        visual.transform.localScale = Vector3.Scale(relativeTransform.lossyScale, mirroredScale);
        visual.transform.SetParent(player.transform, true);
        return visual;
    }

    internal void EndPreparation()
    {
        if (PreparingSkill == null) return;
        PreparingSkill = null;
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    internal void PlayEarlyBurst(PlayerActor player, FinishingSlashSkillData skill)
    {
        if (!TryResolveSequence(out AnimationClip clip, out SpriteRenderer renderer)) return;

        float facing = player.isFacingRight ? 1f : -1f;
        FinishingSlashVisual visual = CreateCastSequenceSnapshot(player, skill, clip, renderer, out Matrix4x4 placement);
        visual.EarlyBurstSkill = skill;
        var sorting = visual.gameObject.AddComponent<SortingGroup>();
        sorting.sortAtRoot = true;
        sorting.sortingLayerID = renderer.sortingLayerID;
        sorting.sortingOrder = renderer.sortingOrder;

        Transform fanAnchor = releaseFanOrigin != null ? releaseFanOrigin : renderer.transform;
        Vector3 localOrigin = skill.slashEffectPrefab.transform.InverseTransformPoint(fanAnchor.position);
        Vector3 fanOrigin = placement.MultiplyPoint3x4(localOrigin);
        visual.earlyShockwave = EmitGroundShockwave(fanOrigin, facing, renderer);
        visual.earlyFan = EmitReleaseFan(fanOrigin, facing, renderer, skill);
        visual.StartBurstSequence(skill, skill.windupTime);
    }

    internal float GetEarlyBurstLead(FinishingSlashSkillData skill, float requestedLead)
    {
        if (!enabled || !TryResolveSequence(out AnimationClip clip, out _)) return 0f;
        float maximumLead = Mathf.Min(skill.windupTime * 0.25f, clip.length / skill.BurstPlaybackSpeed * 0.5f);
        return Mathf.Clamp(requestedLead, 0f, maximumLead);
    }

    internal void CancelEarlyBurst()
    {
        if (earlyFan != null)
            earlyFan.SetActive(false);
        if (earlyShockwave != null)
            earlyShockwave.SetActive(false);
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    internal void Play(Transform attackRoot, float facing, float windupDuration, FinishingSlashSkillData skill, PlayerActor player)
    {
        if (!isActiveAndEnabled || playing) return;
        bool playSequence = TryResolveSequence(out AnimationClip clip, out SpriteRenderer renderer);
        if (playSequence && skill != null && skill.UsesEarlyBurst && player != null)
        {
            foreach (FinishingSlashVisual visual in player.GetComponentsInChildren<FinishingSlashVisual>())
            {
                if (visual.EarlyBurstSkill != skill) continue;
                visual.EarlyBurstSkill = null;
                visual.earlyFan = null;
                visual.earlyShockwave = null;
                visual.transform.SetParent(null, true);
                renderer.enabled = false;
                return;
            }
        }
        Vector3 fanOrigin = releaseFanOrigin != null ? releaseFanOrigin.position : renderer != null ? renderer.transform.position : transform.position;
        Vector3 burstOrigin = MirrorPosition(attackRoot, fanOrigin, facing);
        SpriteRenderer burstRenderer = playSequence || horizontalCut == null ? renderer : horizontalCut;
        if (skill != null)
            EmitGroundShockwave(burstOrigin, facing, burstRenderer);
        EmitReleaseFan(burstOrigin, facing, burstRenderer, skill);

        if (playSequence)
        {
            FinishingSlashVisual visual = CreateSequenceSnapshot(clip, renderer);
            visual.transform.SetPositionAndRotation(MirrorPosition(attackRoot, renderer.transform.position, facing), renderer.transform.rotation);
            Vector3 scale = renderer.transform.lossyScale;
            scale.x *= facing;
            visual.transform.localScale = scale;
            renderer.enabled = false;
            visual.StartBurstSequence(skill, windupDuration);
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

    private void StartBurstSequence(FinishingSlashSkillData skill, float windupDuration)
    {
        BeginSequence();
        if (skill != null && skill.BurstSequenceStartsOnImpact)
        {
            releaseFrameTime = 0f;
            lifetime = sequenceClip.length / skill.BurstPlaybackSpeed;
            residueFadeDuration = skill.BurstFadeDuration;
        }
        else
        {
            float timeLeft = sequenceClip.length - Mathf.Max(0f, windupDuration);
            lifetime = timeLeft > 0.001f ? timeLeft : sequenceClip.length - ReleaseTime;
        }
        playing = true;
        DrawSequence();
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
        if (earlyFan != null) Destroy(earlyFan);
        if (earlyShockwave != null) Destroy(earlyShockwave);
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

    private GameObject EmitGroundShockwave(Vector3 origin, float facing, SpriteRenderer burstRenderer)
    {
        if (groundShockwaveDuration <= 0f) return null;

        Sprite ring = BossFxArt.Ring;
        var shockwave = BossFxSprite.Create("Q Ground Shockwave", ring, origin, releaseFanSortingLayer, releaseFanOrderInLayer);
        shockwave.gameObject.layer = gameObject.layer;
        if (burstRenderer != null)
        {
            shockwave.sr.sortingLayerID = burstRenderer.sortingLayerID;
            shockwave.sr.sortingOrder = Mathf.Min(short.MaxValue, burstRenderer.sortingOrder + 2);
        }

        Vector3 size = ring.bounds.size;
        shockwave.scaleFrom = new Vector3(0.45f / size.x, 0.12f / size.y, 1f);
        shockwave.scaleTo = new Vector3(3.4f / size.x, 0.24f / size.y, 1f);
        shockwave.color = groundShockwaveColor;
        shockwave.life = Mathf.Max(0.01f, groundShockwaveDuration);
        shockwave.velocity = Vector2.right * (facing * 1.05f / shockwave.life);
        shockwave.transform.localScale = shockwave.scaleFrom;
        shockwave.sr.color = shockwave.color;
        shockwave.sr.enabled = true;
        return shockwave.gameObject;
    }

    private GameObject EmitReleaseFan(Vector3 origin, float facing, SpriteRenderer burstRenderer, FinishingSlashSkillData skill)
    {
        if (!enableReleaseFan || releaseFanCount <= 0) return null;

        Material material = SlashSparkBurst.GetSparkMaterial();
        if (material == null)
        {
            Debug.LogWarning("Finishing Slash Visual could not load the release fan material.", this);
            return null;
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
        float minSize = Mathf.Min(releaseFanSize.x, releaseFanSize.y);
        float maxSize = Mathf.Max(releaseFanSize.x, releaseFanSize.y);
        float minSpeed = Mathf.Min(releaseFanSpeed.x, releaseFanSpeed.y);
        float maxSpeed = Mathf.Max(releaseFanSpeed.x, releaseFanSpeed.y);
        Vector3 forward = Vector3.right * facing;
        float longestLife = 0f;
        int openingCount = Mathf.Max(1, Mathf.RoundToInt(releaseFanCount / 3f));
        float upperFanStart = Mathf.Lerp(minAngle, maxAngle, 0.6f);
        var sparkEmissions = new ParticleSystem.EmitParams[releaseFanCount];
        for (int i = 0; i < releaseFanCount; i++)
        {
            bool strongSpark = i < openingCount && i % 2 == 0;
            float angle = Random.Range(strongSpark ? upperFanStart : minAngle, maxAngle);
            Vector3 direction = Quaternion.AngleAxis(angle * facing, Vector3.forward) * forward;
            float life = Mathf.Max(0.01f, Random.Range(releaseFanLifetime.x, releaseFanLifetime.y));
            float minimumSize = strongSpark ? Mathf.Lerp(minSize, maxSize, 0.65f) : minSize;
            float minimumSpeed = strongSpark ? Mathf.Lerp(minSpeed, maxSpeed, 0.55f) : minSpeed;
            sparkEmissions[i] = new ParticleSystem.EmitParams
            {
                position = origin,
                velocity = direction * Random.Range(minimumSpeed, maxSpeed),
                startLifetime = life,
                startSize = Mathf.Max(0.01f, Random.Range(minimumSize, maxSize)),
                startColor = releaseFanColor
            };
            longestLife = Mathf.Max(longestLife, life);
        }

        burst.AddComponent<QReleaseFanEmitter>().Play(sparks, sparkEmissions, openingCount, releaseFanEmissionDuration, longestLife);
        return burst;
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
