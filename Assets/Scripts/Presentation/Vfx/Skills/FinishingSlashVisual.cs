using UnityEngine;

[DisallowMultipleComponent]
public sealed class FinishingSlashVisual : MonoBehaviour
{
    [Header("Sprites")]
    [SerializeField] private SpriteRenderer downwardArc;
    [SerializeField] private SpriteRenderer contactFlash;
    [SerializeField] private SpriteRenderer horizontalCut;

    [Header("Release Timing")]
    [SerializeField, Min(0.01f)] private float arcDuration = 0.12f;
    [SerializeField, Min(0.01f)] private float flashDuration = 0.07f;
    [SerializeField, Min(0f)] private float cutRevealDuration = 0.045f;
    [SerializeField, Min(0f)] private float cutHoldDuration = 0.075f;
    [SerializeField, Min(0.01f)] private float cutFadeDuration = 0.33f;
    [SerializeField, ColorUsage(false, false)] private Color cutAfterglowColor = new(1f, 0.10f, 0.22f);

    private Color arcColor;
    private Color flashColor;
    private Color cutColor;
    private Vector3 cutScale;
    private float age;
    private float lifetime;
    private bool playing;

    internal void Play(Transform attackRoot, float facing)
    {
        if (!isActiveAndEnabled || playing) return;
        if (transform == attackRoot || GetComponentInChildren<Collider2D>(true) != null)
        {
            Debug.LogWarning("Finishing Slash Visual needs a visual-only child so it can outlive the hitbox.", this);
            return;
        }

        if (facing < 0f)
        {
            Vector3 offset = transform.localPosition;
            offset.x = -offset.x;
            transform.localPosition = offset;
            Vector3 scale = transform.localScale;
            scale.x = -scale.x;
            transform.localScale = scale;
        }

        transform.SetParent(null, true);
        if (downwardArc != null) arcColor = downwardArc.color;
        if (contactFlash != null) flashColor = contactFlash.color;
        if (horizontalCut != null)
        {
            cutColor = horizontalCut.color;
            cutScale = horizontalCut.transform.localScale;
        }

        lifetime = Mathf.Max(Mathf.Max(arcDuration, flashDuration), cutRevealDuration + cutHoldDuration + cutFadeDuration);
        playing = true;
        Draw();
    }

    private void Update()
    {
        if (!playing) return;
        age += Time.deltaTime;
        if (age >= lifetime)
        {
            Destroy(gameObject);
            return;
        }
        Draw();
    }

    private void Draw()
    {
        Fade(downwardArc, arcColor, 1f - age / arcDuration);
        Fade(contactFlash, flashColor, 1f - age / flashDuration);

        if (horizontalCut == null) return;
        float reveal = cutRevealDuration > 0f ? Mathf.Clamp01(age / cutRevealDuration) : 1f;
        float fade = Mathf.Clamp01((age - cutRevealDuration - cutHoldDuration) / cutFadeDuration);
        Vector3 scale = cutScale;
        scale.x *= Mathf.Max(0.001f, Mathf.SmoothStep(0f, 1f, reveal));
        horizontalCut.transform.localScale = scale;

        Color tint = Color.Lerp(cutColor, cutAfterglowColor, fade);
        tint.a = cutColor.a;
        Fade(horizontalCut, tint, 1f - fade);
    }

    private static void Fade(SpriteRenderer sprite, Color tint, float visibility)
    {
        if (sprite == null) return;
        tint.a *= Mathf.Clamp01(visibility);
        sprite.color = tint;
        sprite.enabled = tint.a > 0f;
    }
}
