using UnityEngine;

[DisallowMultipleComponent]
public sealed class SkillHitBurst : MonoBehaviour
{
    [Header("Impact Flash")]
    [SerializeField, Min(0.01f)] private float flashSize = 1.4f;
    [SerializeField, Min(0.01f)] private float flashLifetime = 0.07f;
    [SerializeField] private Color flashColor = new(1f, 0.88f, 0.81f);

    [Header("Falling Sparks")]
    [SerializeField, Range(0, 64)] private int sparkCount = 12;
    [SerializeField] private Vector2 sparkSize = new(0.35f, 0.65f);
    [SerializeField] private Vector2 sparkLifetime = new(0.45f, 0.65f);
    [SerializeField] private Vector2 sparkSpeed = new(3.5f, 6f);
    [SerializeField, Min(0f)] private float upwardSpeed = 2f;
    [SerializeField, Min(0f)] private float sparkGravity = 1.0f;
    [SerializeField] private Color sparkColor = new(1f, 0.16f, 0.24f);

    [Header("Rendering and Cleanup")]
    [SerializeField] private string sortingLayer = "Effects";
    [SerializeField] private int sortingOrder = 8;
    [Tooltip("Turn off on a prefab that already destroys itself.")]
    [SerializeField] private bool destroyHostAfterBurst = true;

    private void Start()
    {
        Material material = SlashSparkBurst.GetSparkMaterial();
        if (material == null)
        {
            Debug.LogWarning("Skill Hit Burst could not load the spark material.", this);
            if (destroyHostAfterBurst) Destroy(gameObject);
            return;
        }

        Vector3 origin = transform.position;
        var burst = new GameObject("Skill Hit Burst Particles") { layer = gameObject.layer };
        burst.transform.position = origin;

        ParticleSystem flash = CreateEmitter(burst.transform, "Impact Flash", material, 0f, sortingOrder + 1, 1);
        flash.Emit(new ParticleSystem.EmitParams
        {
            position = origin,
            startLifetime = flashLifetime,
            startSize = flashSize,
            startColor = flashColor
        }, 1);

        float lifetime = flashLifetime;
        if (sparkCount > 0)
        {
            ParticleSystem sparks = CreateEmitter(burst.transform, "Falling Sparks", material, sparkGravity, sortingOrder, sparkCount);
            float startAngle = Random.Range(0f, Mathf.PI * 2f);
            for (int i = 0; i < sparkCount; i++)
            {
                float angle = startAngle + (i + Random.value * 0.5f) / sparkCount * Mathf.PI * 2f;
                Vector3 direction = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                float life = Mathf.Max(0.01f, Random.Range(sparkLifetime.x, sparkLifetime.y));
                sparks.Emit(new ParticleSystem.EmitParams
                {
                    position = origin,
                    velocity = direction * Random.Range(sparkSpeed.x, sparkSpeed.y) + Vector3.up * upwardSpeed,
                    startLifetime = life,
                    startSize = Mathf.Max(0.01f, Random.Range(sparkSize.x, sparkSize.y)),
                    startColor = sparkColor,
                    rotation = Random.Range(0f, 360f)
                }, 1);
                lifetime = Mathf.Max(lifetime, life);
            }
        }

        Destroy(burst, lifetime + 0.05f);
        if (destroyHostAfterBurst) Destroy(gameObject, lifetime + 0.05f);
    }

    private ParticleSystem CreateEmitter(Transform parent, string emitterName, Material material,
        float gravity, int order, int capacity)
    {
        var emitter = new GameObject(emitterName) { layer = gameObject.layer };
        emitter.transform.SetParent(parent, false);
        var particles = emitter.AddComponent<ParticleSystem>();
        particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = particles.main;
        main.playOnAwake = false;
        main.loop = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        main.gravitySource = ParticleSystemGravitySource.Physics2D;
        main.gravityModifier = gravity;
        main.maxParticles = capacity;

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = particles.shape;
        shape.enabled = false;

        Gradient fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.25f), new GradientAlphaKey(0f, 1f) });
        ParticleSystem.ColorOverLifetimeModule color = particles.colorOverLifetime;
        color.enabled = true;
        color.color = fade;

        ParticleSystemRenderer renderer = emitter.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.sortingLayerName = sortingLayer;
        renderer.sortingOrder = order;
        particles.Play(false);
        return particles;
    }
}
