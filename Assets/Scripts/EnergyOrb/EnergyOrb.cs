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
        if (orbSpriteRenderer != null) defaultSprite = orbSpriteRenderer.sprite;
    }

    public void Initialize(Transform target)
    {
        UnsubscribeRelics();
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
    }

    private void LateUpdate()
    {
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
        if (relicManager == null) return;
        relicManager.OnRelicsChanged -= RefreshSprite;
        relicManager.OnRelicsChanged += RefreshSprite;
    }

    private void UnsubscribeRelics()
    {
        if (relicManager != null) relicManager.OnRelicsChanged -= RefreshSprite;
    }

    private void RefreshSprite()
    {
        if (orbSpriteRenderer == null) return;

        RelicData orbRelic = relicManager != null ? relicManager.EquippedOrbRelic : null;
        orbSpriteRenderer.sprite = orbRelic != null && orbRelic.OrbSprite != null
            ? orbRelic.OrbSprite
            : defaultSprite;
    }

    public void SetLight(float intensity, float radius, Color color)
    {
        orbLight.SetLight(intensity, radius, color);
    }
}
