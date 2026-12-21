using UnityEngine;

public sealed class SeorinAuraFx
{
    private static readonly int Brightness = Shader.PropertyToID("_Brightness");
    private static readonly int AuraColor = Shader.PropertyToID("_AuraColor");
    private static readonly int AuraStrength = Shader.PropertyToID("_AuraStrength");
    private static readonly int AuraWidth = Shader.PropertyToID("_AuraWidth");
    private static readonly int AuraBurstAt = Shader.PropertyToID("_AuraBurstAt");
    private static readonly Color Ice = new(0.59f, 0.86f, 1f);
    private static Material outlineMaterial;

    private readonly SpriteRenderer renderer;
    private readonly MaterialPropertyBlock properties = new();
    private Color appliedColor;
    private float appliedWidth;
    private float appliedStrength = -1f;
    private bool appliedPhaseTwo;

    public SeorinAuraFx(SpriteRenderer renderer)
    {
        this.renderer = renderer;
        if (outlineMaterial != null) return;
        Shader shader = Resources.Load<Shader>("Presentation/Boss/GaksiFoxBody");
        if (shader != null && shader.isSupported)
            outlineMaterial = new Material(shader) { name = "Seorin Outline", hideFlags = HideFlags.DontSave };
    }

    public void SetOutline(Color color, float width, float strength, bool phaseTwo, bool visible)
    {
        if (renderer == null || outlineMaterial == null) return;
        phaseTwo &= visible && strength > 0f;
        float effectiveWidth = Mathf.Min(32f, width * (phaseTwo ? 1.25f : 1f));
        float effectiveStrength = visible ? Mathf.Clamp01(strength * (phaseTwo ? 1.2f : 1f)) : 0f;
        bool materialChanged = renderer.sharedMaterial != outlineMaterial;
        if (!materialChanged && appliedColor == color && Mathf.Approximately(appliedWidth, effectiveWidth) &&
            Mathf.Approximately(appliedStrength, effectiveStrength) && appliedPhaseTwo == phaseTwo) return;

        if (materialChanged) renderer.sharedMaterial = outlineMaterial;
        renderer.GetPropertyBlock(properties);
        properties.SetFloat(Brightness, 1f);
        properties.SetColor(AuraColor, color);
        properties.SetFloat(AuraStrength, effectiveStrength);
        properties.SetFloat(AuraWidth, effectiveWidth);
        if (materialChanged || appliedStrength < 0f || appliedPhaseTwo != phaseTwo)
            properties.SetFloat(AuraBurstAt, phaseTwo ? Time.time : -10f);
        renderer.SetPropertyBlock(properties);
        appliedColor = color;
        appliedWidth = effectiveWidth;
        appliedStrength = effectiveStrength;
        appliedPhaseTwo = phaseTwo;
    }

    public void EnterPhaseTwo(Vector3 ground)
    {
        AddRipple(ground, Ice, 0.65f, 5.4f, 0f, 0.55f);
        AddRipple(ground, new Color(0.3f, 0.61f, 1f), 0.38f, 4.1f, 0.09f, 0.55f);
    }

    private static void AddRipple(Vector3 ground, Color color, float opacity, float width, float delay, float life)
    {
        Sprite sprite = BossFxArt.Ring;
        float widthScale = width / sprite.bounds.size.x;
        BossFxSprite ring = BossFxSprite.Create("Seorin Phase Ripple", sprite, ground, BossFx.Layer, 25);
        ring.color = color;
        ring.alphaFrom = opacity;
        ring.scaleFrom = new Vector3(widthScale * 0.2f, widthScale * 0.055f, 1f);
        ring.scaleTo = new Vector3(widthScale, widthScale * 0.24f, 1f);
        ring.delay = delay;
        ring.life = life;
    }
}
