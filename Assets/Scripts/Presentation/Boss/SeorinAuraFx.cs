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

    public SeorinAuraFx(SpriteRenderer renderer)
    {
        this.renderer = renderer;
        if (outlineMaterial != null) return;
        Shader shader = Resources.Load<Shader>("Presentation/Boss/GaksiFoxBody");
        if (shader != null && shader.isSupported)
            outlineMaterial = new Material(shader) { name = "Seorin Outline", hideFlags = HideFlags.DontSave };
    }

    public void SetOutline(bool phaseTwo, bool visible = true)
    {
        if (renderer == null || outlineMaterial == null) return;
        renderer.sharedMaterial = outlineMaterial;
        renderer.GetPropertyBlock(properties);
        properties.SetFloat(Brightness, 1f);
        properties.SetColor(AuraColor, Ice);
        properties.SetFloat(AuraStrength, visible ? (phaseTwo ? 0.52f : 0.34f) : 0f);
        properties.SetFloat(AuraWidth, phaseTwo ? 6.5f : 4.5f);
        properties.SetFloat(AuraBurstAt, phaseTwo && visible ? Time.time : -10f);
        renderer.SetPropertyBlock(properties);
    }

    public void EnterPhaseTwo(Vector3 ground)
    {
        SetOutline(phaseTwo: true);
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
