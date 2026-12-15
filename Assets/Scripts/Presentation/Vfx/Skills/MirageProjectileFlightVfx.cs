using UnityEngine;

internal sealed class MirageProjectileFlightVfx : MonoBehaviour
{
    private const float TrailInterval = 0.045f;
    private const float TrailLifetime = 0.08f;
    private const float SweepDuration = 0.25f;
    private static readonly int SweepProgressId = Shader.PropertyToID("_SweepProgress");
    private static readonly int SweepSpanId = Shader.PropertyToID("_SweepSpan");
    private static Sprite impactCrescent;

    private ProjectileHitbox hitbox;
    private SpriteRenderer source;
    private MaterialPropertyBlock sweepProperties;
    private float facing;
    private float age;
    private float nextTrail;
    private bool sweeping;

    internal static void Attach(ProjectileHitbox projectile, bool mysticShot, float facing)
    {
        var effect = projectile.gameObject.AddComponent<MirageProjectileFlightVfx>();
        effect.hitbox = projectile;
        effect.source = projectile.GetComponentInChildren<SpriteRenderer>();
        effect.facing = facing;
        effect.sweeping = mysticShot;
        effect.nextTrail = 0.025f;
        if (!mysticShot) return;

        projectile.OnEnemyHit += effect.PlayImpact;
        if (effect.source != null && effect.source.sharedMaterial != null && effect.source.sharedMaterial.HasProperty(SweepProgressId))
        {
            effect.sweepProperties = new MaterialPropertyBlock();
            effect.SetSweepProgress(0f);
        }
    }

    private void LateUpdate()
    {
        age += Time.deltaTime;
        if (sweeping)
        {
            if (sweepProperties == null) return;
            if (age >= SweepDuration)
            {
                SetSweepProgress(-1f);
                sweepProperties = null;
                return;
            }
            SetSweepProgress(age / SweepDuration);
            return;
        }

        if (age < nextTrail || source == null || !source.enabled || source.sprite == null) return;

        nextTrail = age + TrailInterval;
        var trail = BossFxSprite.Create("Mirage Triple Shot Afterimage", source.sprite, source.transform.position,
            source.sortingLayerName, source.sortingOrder - 1);
        trail.gameObject.layer = source.gameObject.layer;
        trail.transform.rotation = source.transform.rotation;
        trail.sr.flipX = source.flipX;
        trail.sr.flipY = source.flipY;
        trail.sr.maskInteraction = source.maskInteraction;
        trail.color = new Color(0.33f, 0.68f, 1f, 0.34f);
        trail.life = TrailLifetime;
        trail.scaleFrom = source.transform.lossyScale;
        trail.scaleTo = trail.scaleFrom * 0.89f;
    }

    private void SetSweepProgress(float progress)
    {
        if (source == null) return;

        source.GetPropertyBlock(sweepProperties);
        sweepProperties.SetFloat(SweepProgressId, progress);
        if (source.sprite != null)
        {
            Bounds bounds = source.sprite.bounds;
            sweepProperties.SetVector(SweepSpanId, new Vector4(bounds.min.x, bounds.size.x, bounds.center.y, 0f));
        }
        source.SetPropertyBlock(sweepProperties);
    }

    private void PlayImpact(Vector2 point)
    {
        if (impactCrescent == null)
        {
            Texture2D texture = FinisherSprites.NewCrescentTexture();
            FinisherSprites.DrawCrescent(texture, FinisherSprites.NewCrescentBuffer(), 0.26f, true);
            impactCrescent = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f),
                texture.width, 0, SpriteMeshType.FullRect);
            impactCrescent.hideFlags = HideFlags.DontSave;
        }

        var origin = new Vector3(point.x, point.y, transform.position.z);
        var flash = BossFxSprite.Create("Mirage Mystic Shot Impact", impactCrescent, origin, "Effects", 10);
        flash.gameObject.layer = source != null ? source.gameObject.layer : gameObject.layer;
        flash.sr.sharedMaterial = MirageProjectileReleaseVfx.GetGlowMaterial();
        flash.sr.flipX = facing > 0f;
        flash.transform.rotation = Quaternion.Euler(0f, 0f, 11f * facing);
        flash.color = new Color(0.62f, 0.84f, 1f);
        flash.life = 0.10f;
        flash.scaleFrom = new Vector3(0.72f, 1.15f, 1f);
        flash.scaleTo = new Vector3(1.25f, 1.85f, 1f);
    }

    private void OnDisable()
    {
        if (hitbox != null) hitbox.OnEnemyHit -= PlayImpact;
        if (sweepProperties != null) SetSweepProgress(-1f);
    }
}
