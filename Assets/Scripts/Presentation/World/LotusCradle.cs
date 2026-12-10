using System.Collections;
using UnityEngine;

/// <summary>
/// '나'가 깨어나는 연꽃. 처음 시작하면: 닫힌 봉오리 → 번쩍 → 활짝 핌 → 가운데 빛이 서서히 잦아든다.
/// 그 뒤로는 핀 채로 빛만 약하게 남아 단서(ClueSpot)가 된다. 한 번 피면 "story.lotusBloomed" 기록.
/// 그림 두 장(닫힘·핌)은 같은 바탕에서 뽑아 크기·자리가 같다.
/// </summary>
public class LotusCradle : MonoBehaviour
{
    public const string Flag = "story.lotusBloomed";

    public SpriteRenderer flower;
    public Sprite closedSprite;
    public Sprite openSprite;
    [Tooltip("꽃 가운데 빛 번짐 (더하기 그림)")]
    public SpriteRenderer glow;

    [Min(0f)] public float holdClosed = 0.9f;
    [Min(0.1f)] public float fadeTime = 4f;
    [Range(0f, 1f)] public float restGlow = 0.3f;

    private Color glowColor;
    private Vector3 baseScale, glowScale;

    private IEnumerator Start()
    {
        if (flower == null) yield break;
        baseScale = flower.transform.localScale;
        if (glow != null) { glowColor = glow.color; glowScale = glow.transform.localScale; }

        if (RunState.Current != null && RunState.Current.HasFlag(Flag))
        {
            flower.sprite = openSprite;
            SetGlow(restGlow, 1f);
            yield break;
        }

        // 닫힌 봉오리, 안쪽이 희미하게 빛남
        flower.sprite = closedSprite;
        SetGlow(0.35f, 0.6f);
        yield return new WaitForSeconds(holdClosed);

        // 번쩍 → 활짝 (따뜻한 빛이 휘감으며 터진다)
        flower.sprite = openSprite;
        if (glow != null) BloomBurst.Play(glow.transform.position, new Color(1f, 0.74f, 0.4f), 4f);
        CameraShake.Shake(0.12f);
        RunState.Current?.SetFlag(Flag);
        for (float t = 0f; t < 0.3f; t += Time.deltaTime)
        {
            float k = t / 0.3f;
            flower.transform.localScale = baseScale * Mathf.Lerp(1.08f, 1f, k * k);
            SetGlow(Mathf.Lerp(1.8f, 1.2f, k), Mathf.Lerp(1.6f, 1.2f, k));
            yield return null;
        }
        flower.transform.localScale = baseScale;

        // 빛이 서서히 잦아든다
        for (float t = 0f; t < fadeTime; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / fadeTime);
            SetGlow(Mathf.Lerp(1.2f, restGlow, k), Mathf.Lerp(1.2f, 1f, k));
            yield return null;
        }
        SetGlow(restGlow, 1f);
    }

    private void SetGlow(float strength, float size)
    {
        if (glow == null) return;
        Color c = glowColor;
        c.a = Mathf.Clamp01(glowColor.a * strength);
        glow.color = c;
        glow.transform.localScale = glowScale * size;
    }
}
