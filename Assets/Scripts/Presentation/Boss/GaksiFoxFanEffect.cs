using UnityEngine;

internal sealed class GaksiFoxFanEffect : MonoBehaviour
{
    private static readonly int Sweep = Shader.PropertyToID("_Sweep");
    private static readonly int Downward = Shader.PropertyToID("_Downward");
    private static readonly int FlipArtwork = Shader.PropertyToID("_FlipArtwork");
    private static Material sweepMaterial;
    private MaterialPropertyBlock properties;
    private SpriteRenderer slash;
    private ParticleSystem sparks;
    private float elapsed, duration;
    private bool emitted;
    private bool downward;

    public static void Play(EnemyAttackHitbox hitbox, float duration, bool downward, float scale, Vector2 offset,
        bool flipArtwork)
    {
        var slash = hitbox.transform.Find("Slash")?.GetComponent<SpriteRenderer>();
        if (slash == null) return;
        slash.transform.position += (Vector3)offset;
        slash.transform.localScale *= scale;
        // The parent handles boss facing. This corrects the source image in its local space.
        slash.flipX = flipArtwork;
        if (downward)
        {
            float originalWidth = slash.sprite != null ? slash.sprite.bounds.size.x : 1f;
            slash.sprite = BossFxArt.StraightCut;
            slash.transform.localScale *= originalWidth / slash.sprite.bounds.size.x;
            slash.transform.localRotation = Quaternion.Euler(0f, 0f, -56f);
            slash.color = new Color(1f, 0.48f, 0.46f, slash.color.a);
        }

        if (sweepMaterial == null)
        {
            var shader = Resources.Load<Shader>("Presentation/Boss/GaksiFoxFanSweep");
            if (shader != null)
                sweepMaterial = new Material(shader) { name = "Gaksi Fox Fan Sweep", hideFlags = HideFlags.DontSave };
        }

        var effect = hitbox.gameObject.AddComponent<GaksiFoxFanEffect>();
        effect.slash = slash;
        effect.duration = Mathf.Max(0.02f, duration);
        effect.downward = downward;
        effect.sparks = GaksiFoxAura.CreateFanSparks(hitbox.transform, slash);
        if (sweepMaterial != null)
        {
            slash.sharedMaterial = sweepMaterial;
            effect.SetSweep(0f);
        }
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        float progress = Mathf.Clamp01(elapsed / duration);
        SetSweep(progress);
        if (progress < 0.32f || emitted || sparks == null) return;

        emitted = true;
        sparks.Play(false);
        for (int i = 0; i < 14; i++)
        {
            bool ink = i % 3 == 0;
            var particle = new ParticleSystem.EmitParams
            {
                position = new Vector3(Random.Range(0.1f, 0.6f), Random.Range(-0.35f, 0.03f)),
                velocity = new Vector3(Random.Range(1.5f, 4f), Random.Range(-2.5f, -0.6f)),
                startLifetime = duration * Random.Range(0.35f, 0.65f),
                startSize = ink ? 0.22f : 0.15f,
                startColor = ink ? new Color(0.10f, 0.13f, 0.23f) : new Color(0.67f, 0.86f, 1f)
            };
            sparks.Emit(particle, 1);
        }
    }

    private void SetSweep(float progress)
    {
        if (sweepMaterial == null || slash == null) return;
        properties ??= new MaterialPropertyBlock();
        slash.GetPropertyBlock(properties);
        properties.SetFloat(Sweep, progress);
        properties.SetFloat(Downward, downward ? 1f : 0f);
        properties.SetFloat(FlipArtwork, slash.flipX ? 1f : 0f);
        slash.SetPropertyBlock(properties);
    }
}
