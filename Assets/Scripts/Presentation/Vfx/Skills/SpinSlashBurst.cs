using UnityEngine;

[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(ParticleSystem))]
public abstract class SlashSparkBurst : MonoBehaviour
{
    private const string SparkShaderPath = "Presentation/SpinSlashSpark";
    private static Material sparkMaterial;

    [SerializeField] private bool useProjectSparkMaterial = true;

    internal abstract void Play(Transform slashRoot, float facing, bool isFinisher);

#if UNITY_EDITOR
    private double materialRetryDeadline;
#endif

    protected void OnEnable()
    {
        if (TryApplySparkMaterial()) return;
#if UNITY_EDITOR
        materialRetryDeadline = UnityEditor.EditorApplication.timeSinceStartup + 10.0;
        UnityEditor.EditorApplication.update += RetrySparkMaterialAfterImport;
#else
        Debug.LogError("[SpinSlashBurst] Could not load the spin slash particle shader.", this);
#endif
    }

#if UNITY_EDITOR
    protected void OnDisable()
    {
        UnityEditor.EditorApplication.update -= RetrySparkMaterialAfterImport;
    }

    private void RetrySparkMaterialAfterImport()
    {
        if (UnityEditor.EditorApplication.isCompiling || UnityEditor.EditorApplication.isUpdating) return;
        if (!TryApplySparkMaterial())
        {
            if (UnityEditor.EditorApplication.timeSinceStartup < materialRetryDeadline) return;
            Debug.LogError("[SpinSlashBurst] Could not load the spin slash particle shader after import.", this);
        }

        UnityEditor.EditorApplication.update -= RetrySparkMaterialAfterImport;
    }
#endif

    private bool TryApplySparkMaterial()
    {
        ParticleSystemRenderer renderer = GetComponent<ParticleSystemRenderer>();
        if (renderer == null) return true;

        Material assignedMaterial = renderer.sharedMaterial;
        Shader assignedShader = assignedMaterial != null ? assignedMaterial.shader : null;
        if (!useProjectSparkMaterial && assignedShader != null && assignedShader.isSupported
            && assignedShader.name != "Hidden/InternalErrorShader")
            return true;

        Material material = GetSparkMaterial();
        if (material == null) return false;

        ParticleSystem particles = GetComponent<ParticleSystem>();
        ParticleSystem.TextureSheetAnimationModule sheet = particles.textureSheetAnimation;
        sheet.enabled = false;
        renderer.sharedMaterial = material;
        return true;
    }

    internal static Material GetSparkMaterial()
    {
        if (sparkMaterial != null) return sparkMaterial;

        Shader shader = Resources.Load<Shader>(SparkShaderPath);
#if UNITY_EDITOR
        if (shader == null)
            shader = UnityEditor.AssetDatabase.LoadAssetAtPath<Shader>("Assets/Resources/" + SparkShaderPath + ".shader");
#endif
        if (shader == null || !shader.isSupported) return null;
        sparkMaterial = new Material(shader)
        {
            name = "Spin Slash Spark",
            hideFlags = HideFlags.HideAndDontSave
        };
        return sparkMaterial;
    }

    protected void DetachVisual(Transform slashRoot, ParticleSystem.MainModule main)
    {
        // Only the visual child can outlive the attack; the root still owns the hitbox.
        if (transform == slashRoot || GetComponentInChildren<Collider2D>(true) != null) return;

        transform.SetParent(null, true);
        main.loop = false;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        main.stopAction = ParticleSystemStopAction.Destroy;
    }

    protected virtual void Reset()
    {
        ParticleSystem particles = GetComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = particles.main;
        main.duration = 0.25f;
        main.loop = false;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Local;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.48f, 0.88f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.40f, 0.70f);
        main.startColor = Color.white;
        main.maxParticles = 32;

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;
        emission.rateOverDistance = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)18) });

        ParticleSystem.ShapeModule shape = particles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.2f;
        shape.arc = 360f;

        Gradient fade = new Gradient();
        fade.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.84f, 0.79f), 0f),
                new GradientColorKey(new Color(1f, 0.13f, 0.23f), 0.4f),
                new GradientColorKey(new Color(0.65f, 0.03f, 0.09f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(0.85f, 0.35f),
                new GradientAlphaKey(0f, 1f)
            });
        ParticleSystem.ColorOverLifetimeModule color = particles.colorOverLifetime;
        color.enabled = true;
        color.color = fade;

        ParticleSystemRenderer renderer = GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sortingLayerName = "Effects";
        renderer.sortingOrder = 6;
        TryApplySparkMaterial();
    }
}

public sealed class SpinSlashBurst : SlashSparkBurst
{
    internal override void Play(Transform slashRoot, float facing, bool isFinisher)
    {
        if (!isActiveAndEnabled) return;

        ParticleSystem particles = GetComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        DetachVisual(slashRoot, particles.main);
        particles.Play(true);
    }
}
