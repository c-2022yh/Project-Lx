using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(SpriteRenderer))]
public sealed class FoxWaveVisual : MonoBehaviour
{
    [Header("Fox Spirit Edge")]
    [SerializeField] private Material edgeMaterial;
    [SerializeField, ColorUsage(false, true)] private Color edgeColor = new(2f, 0.10f, 0.21f);
    [SerializeField, Min(0.5f)] private float edgePixels = 4f;
    [SerializeField, Range(0f, 1f)] private float edgeOpacity = 0.8f;
    [SerializeField, Range(0f, 1f)] private float sideSpiritEdgeOpacity = 0.55f;

    [Header("Fox Spirit Formation")]
    [SerializeField] private bool enableFoxSpiritFormation;
    [SerializeField] private Vector2 upperSpiritOffset = new(-0.50f, 0.55f);
    [SerializeField] private Vector2 lowerSpiritOffset = new(-0.85f, -0.55f);
    [SerializeField, Range(0f, 1f)] private float sideSpiritOpacity = 0.8f;

    [Header("Flight Embers")]
    [SerializeField, Min(0f)] private float embersPerUnit = 5f;
    [SerializeField] private Vector2 emberSize = new(0.30f, 0.48f);
    [SerializeField] private Vector2 emberLifetime = new(0.30f, 0.52f);
    [SerializeField, Min(0f)] private float emberSpeed = 0.7f;
    [SerializeField, Min(0f)] private float emberSpread = 0.18f;
    [SerializeField] private Color emberColor = new(1f, 0.18f, 0.27f);
    [SerializeField] private Vector2 emberOffset = new(-0.25f, 0f);

    private SpriteRenderer source;
    private SpriteRenderer edge;
    private SpriteRenderer upperSpiritEdge;
    private SpriteRenderer lowerSpiritEdge;
    private MaterialPropertyBlock edgeProperties;
    private Sprite edgeSprite;
    private SpriteRenderer upperSpirit;
    private SpriteRenderer lowerSpirit;
    private ParticleSystem embers;
    private bool pendingEmbers;

    private void OnEnable()
    {
        source = GetComponent<SpriteRenderer>();
        if (enableFoxSpiritFormation)
        {
            upperSpirit = CreateSideSpirit("Upper Fox Spirit", source.sortingOrder - 1);
            lowerSpirit = CreateSideSpirit("Lower Fox Spirit", source.sortingOrder - 2);
        }
        if (edgeMaterial != null)
        {
            edgeProperties = new MaterialPropertyBlock();
            edge = CreateEdge(source);
            upperSpiritEdge = CreateEdge(upperSpirit);
            lowerSpiritEdge = CreateEdge(lowerSpirit);
        }

        SyncVisuals();
        pendingEmbers = embersPerUnit > 0f;
    }

    private void LateUpdate()
    {
        SyncVisuals();
        if (pendingEmbers)
        {
            pendingEmbers = false;
            CreateEmbers();
        }
        if (embers != null) embers.transform.position = EmberPosition();
    }

    private void SyncVisuals()
    {
        SyncSideSpirit(upperSpirit, upperSpiritOffset);
        SyncSideSpirit(lowerSpirit, lowerSpiritOffset);
        SyncEdges();
    }

    private SpriteRenderer CreateSideSpirit(string objectName, int sortingOrder)
    {
        var child = new GameObject(objectName) { layer = gameObject.layer };
        child.transform.SetParent(source.transform, false);
        SpriteRenderer spirit = child.AddComponent<SpriteRenderer>();
        spirit.sharedMaterial = source.sharedMaterial;
        spirit.sortingLayerID = source.sortingLayerID;
        spirit.sortingOrder = sortingOrder;
        spirit.maskInteraction = source.maskInteraction;
        spirit.spriteSortPoint = source.spriteSortPoint;
        return spirit;
    }

    private void SyncSideSpirit(SpriteRenderer spirit, Vector2 offset)
    {
        if (spirit == null) return;
        spirit.transform.localPosition = new Vector3(source.flipX ? -offset.x : offset.x, offset.y, 0f);
        spirit.sprite = source.sprite;
        spirit.enabled = source.enabled && source.sprite != null;
        spirit.flipX = source.flipX;
        spirit.flipY = source.flipY;
        Color tint = source.color;
        tint.a *= sideSpiritOpacity;
        spirit.color = tint;
    }

    private SpriteRenderer CreateEdge(SpriteRenderer spirit)
    {
        if (spirit == null) return null;

        var child = new GameObject("Fox Wave Edge") { layer = spirit.gameObject.layer };
        child.transform.SetParent(spirit.transform, false);
        SpriteRenderer renderer = child.AddComponent<SpriteRenderer>();
        renderer.sharedMaterial = edgeMaterial;
        renderer.sortingLayerID = source.sortingLayerID;
        // All outlines sit above all three bodies, including where the formation overlaps.
        renderer.sortingOrder = source.sortingOrder + 1;
        renderer.maskInteraction = spirit.maskInteraction;
        renderer.spriteSortPoint = spirit.spriteSortPoint;
        return renderer;
    }

    private void SyncEdges()
    {
        if (edge == null) return;

        bool refreshSprite = edgeSprite != source.sprite;
        edgeSprite = source.sprite;
        if (refreshSprite && edgeSprite != null)
        {
            Texture2D texture = edgeSprite.texture;
            edgeProperties.SetTexture("_MainTex", texture);
            edgeProperties.SetVector("_MainTex_TexelSize", new Vector4(1f / texture.width, 1f / texture.height, texture.width, texture.height));
            edgeProperties.SetFloat("_Shape", 2f);
            edgeProperties.SetFloat("_EdgePixels", edgePixels);
            edgeProperties.SetColor("_Tint", edgeColor);
        }

        SyncEdge(edge, edgeOpacity, refreshSprite);
        SyncEdge(upperSpiritEdge, sideSpiritEdgeOpacity, refreshSprite);
        SyncEdge(lowerSpiritEdge, sideSpiritEdgeOpacity, refreshSprite);
    }

    private void SyncEdge(SpriteRenderer renderer, float opacity, bool refreshSprite)
    {
        if (renderer == null) return;
        renderer.enabled = source.enabled && edgeSprite != null;
        renderer.transform.localScale = new Vector3(source.flipX ? -1f : 1f, source.flipY ? -1f : 1f, 1f);
        if (!refreshSprite) return;

        renderer.sprite = edgeSprite;
        if (edgeSprite == null) return;
        edgeProperties.SetFloat("_Opacity", opacity);
        renderer.SetPropertyBlock(edgeProperties);
    }

    private Vector3 EmberPosition()
    {
        float x = source.flipX ? -emberOffset.x : emberOffset.x;
        return source.transform.TransformPoint(new Vector3(x, emberOffset.y, 0f));
    }

    private void CreateEmbers()
    {
        Material material = SlashSparkBurst.GetSparkMaterial();
        if (material == null) return;

        var emitter = new GameObject("Fox Wave Embers") { layer = gameObject.layer };
        emitter.transform.position = EmberPosition();
        embers = emitter.AddComponent<ParticleSystem>();
        embers.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = embers.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        main.startLifetime = new ParticleSystem.MinMaxCurve(emberLifetime.x, emberLifetime.y);
        main.startSize = new ParticleSystem.MinMaxCurve(emberSize.x, emberSize.y);
        main.startSpeed = emberSpeed;
        main.startColor = emberColor;
        main.maxParticles = 128;

        ParticleSystem.EmissionModule emission = embers.emission;
        emission.rateOverTime = 0f;
        emission.rateOverDistance = embersPerUnit;

        ParticleSystem.ShapeModule shape = embers.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = emberSpread;

        ParticleSystem.ColorOverLifetimeModule color = embers.colorOverLifetime;
        color.enabled = true;
        Gradient fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        color.color = fade;

        ParticleSystemRenderer renderer = emitter.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.sortingLayerID = source.sortingLayerID;
        renderer.sortingOrder = source.sortingOrder - 1;
        embers.Play(false);
    }

    private void OnDisable()
    {
        pendingEmbers = false;
        RemoveVisual(upperSpirit);
        RemoveVisual(lowerSpirit);
        RemoveVisual(edge);
        upperSpirit = null;
        lowerSpirit = null;
        upperSpiritEdge = null;
        lowerSpiritEdge = null;
        edge = null;
        edgeSprite = null;

        if (embers == null) return;
        ParticleSystem.MainModule main = embers.main;
        main.stopAction = ParticleSystemStopAction.Destroy;
        embers.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        embers = null;
    }

    private void RemoveVisual(SpriteRenderer spirit)
    {
        if (spirit == null) return;
        spirit.gameObject.SetActive(false);
        Destroy(spirit.gameObject);
    }
}
