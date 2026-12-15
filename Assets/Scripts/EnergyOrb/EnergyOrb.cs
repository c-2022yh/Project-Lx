using ProjectLx.PlayerRuntime;
using UnityEngine;
using UnityEngine.Rendering.Universal;

[RequireComponent(typeof(OrbFollower))]
public class EnergyOrb : MonoBehaviour
{
    [Header("Orb Components")]
    [SerializeField] private OrbLight orbLight;

    [Header("Orb Sprite")]
    [Tooltip("Renderer for the in-game orb. Defaults to the SpriteRenderer on this object.")]
    [SerializeField] private SpriteRenderer orbSpriteRenderer;

    [Header("One Strike Full Energy")]
    [SerializeField] private Color fullEnergyColor = new Color(1f, 0.12f, 0.08f);
    [SerializeField, Min(0f)] private float fullEnergyLightIntensity = 2.5f;
    [SerializeField, Min(0f)] private float fullEnergyLightRadius = 1.2f;
    [SerializeField, Min(0f)] private float fullEnergySparksPerSecond = 26f;
    [SerializeField, Min(0f)] private float fullEnergySparkSize = 0.26f;
    [SerializeField, Min(0.01f)] private float fullEnergySparkLifetime = 0.5f;

    private OrbFollower follower;
    private Sprite defaultSprite;
    private Color defaultOrbColor;
    private PlayerRelicManager relicManager;
    private PlayerActor player;
    private GameObject fullEnergyEffect;
    private Light2D fullEnergyLight;
    private ParticleSystem fullEnergySparks;
    private ParticleSystemRenderer fullEnergySparkRenderer;
    private float fullEnergyStartedAt;

    public OrbFollower Follower => follower;
    public SpriteRenderer SpriteRenderer => orbSpriteRenderer;

    private void Awake()
    {
        follower = GetComponent<OrbFollower>();
        if (orbSpriteRenderer == null) orbSpriteRenderer = GetComponent<SpriteRenderer>();
        if (orbSpriteRenderer == null) orbSpriteRenderer = GetComponentInChildren<SpriteRenderer>(true);
        if (orbSpriteRenderer != null)
        {
            defaultSprite = orbSpriteRenderer.sprite;
            defaultOrbColor = orbSpriteRenderer.color;
        }
    }

    public void Initialize(Transform target)
    {
        UnsubscribeRelics();
        HideMirageEffect();
        shownMirageStacks = 0;
        seenMirageHit = 0;
        mirageFlashAt = mirageTransferAt = float.NegativeInfinity;
        follower.Initialize(target);
        relicManager = target != null ? target.GetComponent<PlayerRelicManager>() : null;
        player = target != null ? target.GetComponent<PlayerActor>() : null;
        if (isActiveAndEnabled) SubscribeRelics();
        RefreshSprite();
    }

    private void OnEnable()
    {
        SubscribeRelics();
        RefreshSprite();
    }

    private void OnDisable()
    {
        UnsubscribeRelics();
        StopFullEnergyEffect();
        HideMirageEffect();
    }

    private void LateUpdate()
    {
        UpdateMirageEffect();
        if (player == null || !player.ClassSkills.IsFullEnergyPresentationActive)
        {
            StopFullEnergyEffect();
            return;
        }

        if (fullEnergyEffect == null) CreateFullEnergyEffect();
        if (orbSpriteRenderer != null)
        {
            fullEnergyEffect.transform.position = orbSpriteRenderer.bounds.center;
            if (fullEnergySparkRenderer != null)
            {
                fullEnergySparkRenderer.sortingLayerID = orbSpriteRenderer.sortingLayerID;
                fullEnergySparkRenderer.sortingOrder = orbSpriteRenderer.sortingOrder + 1;
            }
        }

        if (fullEnergySparks != null)
        {
            var main = fullEnergySparks.main;
            main.startColor = fullEnergyColor;
            main.startSize = fullEnergySparkSize;
            main.startLifetime = fullEnergySparkLifetime;
            var emission = fullEnergySparks.emission;
            emission.rateOverTime = fullEnergySparksPerSecond;
        }

        if (!fullEnergyEffect.activeSelf)
        {
            fullEnergyStartedAt = Time.time;
            fullEnergyEffect.SetActive(true);
            if (fullEnergySparks != null) fullEnergySparks.Play();
        }

        float pulse = 0.8f + 0.2f * Mathf.Cos((Time.time - fullEnergyStartedAt) * 10f);
        fullEnergyLight.color = fullEnergyColor;
        fullEnergyLight.intensity = fullEnergyLightIntensity * pulse;
        fullEnergyLight.pointLightOuterRadius = fullEnergyLightRadius;
    }

    private void CreateFullEnergyEffect()
    {
        fullEnergyEffect = new GameObject("One Strike Full Energy");
        fullEnergyEffect.layer = orbSpriteRenderer != null ? orbSpriteRenderer.gameObject.layer : gameObject.layer;
        fullEnergyEffect.transform.SetParent(transform, false);
        fullEnergyEffect.SetActive(false);

        fullEnergyLight = fullEnergyEffect.AddComponent<Light2D>();
        fullEnergyLight.lightType = Light2D.LightType.Point;
        fullEnergyLight.pointLightInnerRadius = 0.1f;
        fullEnergyLight.targetSortingLayers = new[] {
            orbSpriteRenderer != null ? orbSpriteRenderer.sortingLayerID : SortingLayer.NameToID("Default"),
            SortingLayer.NameToID("Ground")
        };

        Material material = SlashSparkBurst.GetSparkMaterial();
        if (material == null) return;

        fullEnergySparks = fullEnergyEffect.AddComponent<ParticleSystem>();
        var main = fullEnergySparks.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.1f);
        main.gravityModifier = -0.12f;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;

        var shape = fullEnergySparks.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.22f;

        var fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        var colorOverLifetime = fullEnergySparks.colorOverLifetime;
        colorOverLifetime.enabled = true;
        colorOverLifetime.color = new ParticleSystem.MinMaxGradient(fade);

        fullEnergySparkRenderer = fullEnergySparks.GetComponent<ParticleSystemRenderer>();
        fullEnergySparkRenderer.sharedMaterial = material;
        fullEnergySparkRenderer.renderMode = ParticleSystemRenderMode.Billboard;
    }

    private void StopFullEnergyEffect()
    {
        if (fullEnergyEffect == null || !fullEnergyEffect.activeSelf) return;
        if (fullEnergySparks != null)
            fullEnergySparks.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        fullEnergyEffect.SetActive(false);
    }

    private void SubscribeRelics()
    {
        if (player != null)
        {
            player.ClassSkills.MoonPhaseChanged -= RefreshSprite;
            player.ClassSkills.MoonPhaseChanged += RefreshSprite;
        }
        if (relicManager == null) return;
        relicManager.OnRelicsChanged -= RefreshSprite;
        relicManager.OnRelicsChanged += RefreshSprite;
    }

    private void UnsubscribeRelics()
    {
        if (player != null) player.ClassSkills.MoonPhaseChanged -= RefreshSprite;
        if (relicManager != null) relicManager.OnRelicsChanged -= RefreshSprite;
    }

    private void RefreshSprite()
    {
        if (orbSpriteRenderer == null) return;

        RelicData orbRelic = player?.ClassSkills.MoonOrbDesign
            ?? (relicManager != null ? relicManager.EquippedOrbRelic : null);
        orbSpriteRenderer.color = player?.ClassSkills.MoonOrbColor ?? defaultOrbColor;
        orbSpriteRenderer.sprite = orbRelic != null && orbRelic.OrbSprite != null
            ? orbRelic.OrbSprite
            : defaultSprite;
    }

    public void SetLight(float intensity, float radius, Color color)
    {
        orbLight.SetLight(intensity, radius, color);
    }

    private static readonly Color MirageBlue = new(0.48f, 0.79f, 1f);
    private const float MirageFlashDuration = 0.23f;
    private const float MirageTransferDuration = 0.20f;

    private GameObject mirageRoot;
    private SpriteRenderer[] mirageMarks;
    private SpriteRenderer mirageFlash, mirageTransfer;
    private int shownMirageStacks;
    private uint seenMirageHit;
    private float mirageFlashAt = float.NegativeInfinity;
    private float mirageTransferAt = float.NegativeInfinity;

    private void UpdateMirageEffect()
    {
        MirageStackBuff buff = player != null && player.isActiveAndEnabled ? player.ClassSkills.MirageBuff : null;
        if (buff == null || buff.Stacks == 0)
        {
            shownMirageStacks = 0;
            mirageFlashAt = mirageTransferAt = float.NegativeInfinity;
            HideMirageEffect();
            return;
        }

        float now = Time.time;
        if (seenMirageHit != buff.HitVersion)
        {
            seenMirageHit = buff.HitVersion;
            mirageFlashAt = now;
            if (shownMirageStacks < buff.MaxStacks && buff.Stacks == buff.MaxStacks)
                mirageTransferAt = now;
        }
        shownMirageStacks = buff.Stacks;

        if (orbSpriteRenderer == null || !orbSpriteRenderer.enabled || orbSpriteRenderer.forceRenderingOff ||
            !orbSpriteRenderer.gameObject.activeInHierarchy || orbSpriteRenderer.sprite == null ||
            orbSpriteRenderer.color.a <= 0f)
        {
            HideMirageEffect();
            return;
        }

        if (mirageRoot == null) CreateMirageEffect(buff.MaxStacks);
        if (!mirageRoot.activeSelf) mirageRoot.SetActive(true);

        Bounds orb = orbSpriteRenderer.bounds;
        float radius = Mathf.Max(0.23f, Mathf.Max(orb.extents.x, orb.extents.y) + 0.12f);
        float flash = 1f - Mathf.Clamp01((now - mirageFlashAt) / MirageFlashDuration);
        for (int i = 0; i < mirageMarks.Length; i++)
        {
            SpriteRenderer mark = mirageMarks[i];
            mark.enabled = i < shownMirageStacks;
            if (!mark.enabled) continue;

            float angle = Mathf.PI * 0.5f - i * (Mathf.PI * 2f / mirageMarks.Length);
            Vector3 offset = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * radius;
            float emphasis = i == shownMirageStacks - 1 ? flash : 0f;
            DrawMirageDot(mark, orb.center + offset, 0.20f * (1f + emphasis * 0.55f),
                Mathf.Lerp(0.85f, 1f, emphasis));
        }

        mirageFlash.enabled = flash > 0f;
        if (mirageFlash.enabled)
            DrawMirageDot(mirageFlash, orb.center, radius * Mathf.Lerp(3.4f, 1.8f, flash), flash * flash * 0.85f);

        float travel = Mathf.Clamp01((now - mirageTransferAt) / MirageTransferDuration);
        SpriteRenderer body = player.sr;
        mirageTransfer.enabled = travel < 1f && body != null && body.enabled &&
            body.gameObject.activeInHierarchy && body.sprite != null && !body.forceRenderingOff && body.color.a > 0f;
        if (mirageTransfer.enabled)
        {
            Vector3 position = Vector3.Lerp(orb.center, body.bounds.center, travel);
            position.y += Mathf.Sin(travel * Mathf.PI) * 0.28f;
            DrawMirageDot(mirageTransfer, position, 0.40f, Mathf.Lerp(1f, 0.25f, travel));
        }
    }

    private void CreateMirageEffect(int slots)
    {
        mirageRoot = new GameObject("Mirage Stack Lights (Runtime)");
        mirageRoot.transform.SetParent(transform, false);
        mirageMarks = new SpriteRenderer[slots];
        for (int i = 0; i < slots; i++) mirageMarks[i] = CreateMirageDot("Stack Light");
        mirageFlash = CreateMirageDot("Orb Flash");
        mirageTransfer = CreateMirageDot("Glow Transfer");
    }

    private SpriteRenderer CreateMirageDot(string effectName)
    {
        var child = new GameObject(effectName);
        child.transform.SetParent(mirageRoot.transform, false);
        var dot = child.AddComponent<SpriteRenderer>();
        dot.sprite = FinisherSprites.Dot;
        dot.sharedMaterial = BossFxArt.Unlit;
        return dot;
    }

    private void DrawMirageDot(SpriteRenderer dot, Vector3 position, float size, float alpha)
    {
        dot.gameObject.layer = orbSpriteRenderer.gameObject.layer;
        dot.sortingLayerID = orbSpriteRenderer.sortingLayerID;
        dot.sortingOrder = Mathf.Min(short.MaxValue, orbSpriteRenderer.sortingOrder + 1);
        dot.transform.position = position;
        Vector3 scale = mirageRoot.transform.lossyScale;
        dot.transform.localScale = new Vector3(size / Mathf.Max(0.001f, Mathf.Abs(scale.x)),
            size / Mathf.Max(0.001f, Mathf.Abs(scale.y)), 1f);
        Color color = MirageBlue;
        color.a = alpha * orbSpriteRenderer.color.a;
        dot.color = color;
    }

    private void HideMirageEffect()
    {
        if (mirageRoot != null && mirageRoot.activeSelf) mirageRoot.SetActive(false);
    }
}
