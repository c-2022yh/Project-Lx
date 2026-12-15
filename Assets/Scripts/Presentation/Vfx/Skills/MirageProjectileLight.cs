using UnityEngine;
using UnityEngine.Rendering.Universal;

[DisallowMultipleComponent]
[AddComponentMenu("Project Lx/VFX/Mirage Projectile Light")]
public sealed class MirageProjectileLight : MonoBehaviour
{
    private const int AdditiveLightBlendStyle = 1; // Matches Renderer2D.asset.
    private static readonly int[] LitLayers =
    {
        SortingLayer.NameToID("Default"),
        SortingLayer.NameToID("Ground"),
        SortingLayer.NameToID("Player"),
        SortingLayer.NameToID("Enemy")
    };

    [Header("Nearby Light")]
    [SerializeField] private Color lightColor = new(0.24f, 0.54f, 1f);
    [SerializeField, Min(0.01f)] private float lightRadius = 2.1f;
    [SerializeField, Min(0f)] private float lightIntensity = 0.67f;

    [Header("Halo")]
    [SerializeField, Range(0f, 1f)] private float haloOpacity = 0.38f;
    [SerializeField, Min(0f), Tooltip("Halo diameter in multiples of the light radius.")]
    private float haloSizeMultiplier = 1.7f;

    private GameObject glow;
    private Light2D nearbyLight;
    private SpriteRenderer halo;
    private bool settingsChanged;

    private void OnEnable()
    {
        if (glow == null) CreateVisuals();
        ApplySettings();
        glow.SetActive(true);
    }

    private void OnValidate() => settingsChanged = true;

    private void LateUpdate()
    {
        if (settingsChanged) ApplySettings();
    }

    private void CreateVisuals()
    {
        SpriteRenderer source = GetComponentInChildren<SpriteRenderer>();
        int visualLayer = source != null ? source.gameObject.layer : gameObject.layer;
        glow = new GameObject("Projectile Light (Runtime)") { layer = visualLayer };
        glow.SetActive(false);
        glow.transform.position = transform.position;
        glow.transform.SetParent(transform, true);

        nearbyLight = glow.AddComponent<Light2D>();
        nearbyLight.lightType = Light2D.LightType.Point;
        nearbyLight.blendStyleIndex = AdditiveLightBlendStyle;
        nearbyLight.shadowsEnabled = false;
        nearbyLight.targetSortingLayers = LitLayers;

        var haloObject = new GameObject("Halo") { layer = visualLayer };
        haloObject.transform.SetParent(glow.transform, false);
        halo = haloObject.AddComponent<SpriteRenderer>();
        halo.sprite = BossFxArt.SoftDot;
        halo.sharedMaterial = MirageProjectileReleaseVfx.GetGlowMaterial();
        halo.sortingLayerID = source != null ? source.sortingLayerID : SortingLayer.NameToID("Effects");
        halo.sortingOrder = source != null ? source.sortingOrder - 1 : 7;
    }

    private void ApplySettings()
    {
        settingsChanged = false;
        nearbyLight.color = lightColor;
        nearbyLight.intensity = lightIntensity;
        nearbyLight.pointLightOuterRadius = lightRadius;
        nearbyLight.pointLightInnerRadius = lightRadius * 0.12f;
        nearbyLight.enabled = lightIntensity > 0f;
        halo.color = new Color(lightColor.r, lightColor.g, lightColor.b, haloOpacity);
        halo.transform.localScale = Vector3.one * (lightRadius * haloSizeMultiplier);
        halo.enabled = haloOpacity > 0f && haloSizeMultiplier > 0f;
    }

    private void OnDisable()
    {
        if (glow != null) glow.SetActive(false);
    }

    private void OnDestroy()
    {
        if (glow != null) Destroy(glow);
    }
}
