using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 빛꽃(GlowFlower) 위에 얹는 은은한 파란 빛. GlowFlower는 고치지 않고 상태(IsAwake·IsOpen)만 읽는다.
///   - 번짐 그림(halo) + 반짝이 몇 개 + Light2D 밝기.
///   - 꽃이 피는 순간 한 번 확 밝아졌다가(flash) 열린 동안 은은하게 반짝인다.
///   - 닫혀 있으면 거의 꺼지고, 깨어 있으면 아주 약하게 남는다.
/// GlowFlower가 Update에서 빛 밝기를 정하므로, 여기서는 LateUpdate에서 덮어쓴다.
/// </summary>
public class GlowFlowerShine : MonoBehaviour
{
    public GlowFlower flower;
    public Light2D glow;
    public SpriteRenderer halo;
    public SpriteRenderer[] sparkles;

    [Header("빛")]
    public Color lightColor = new Color(0.45f, 0.72f, 1f, 1f);
    [Min(0f)] public float lightOpen = 1.1f;
    [Min(0f)] public float lightAwake = 0.3f;
    [Min(0f)] public float lightAsleep = 0.08f;
    [Min(0f)] public float flashLight = 1.2f;

    [Header("번짐")]
    [Range(0f, 1f)] public float haloOpen = 0.55f;
    [Range(0f, 1f)] public float haloClosed = 0.12f;

    [Header("피는 순간")]
    [Min(0.05f)] public float flashSeconds = 0.5f;
    [Min(0.1f)] public float fadeSpeed = 5f;

    private float amount, flash;
    private bool wasOpen;
    private Vector3 haloScale;
    private Vector3[] sparkleBase;
    private float seed;

    private void Awake()
    {
        if (halo != null) haloScale = halo.transform.localScale;
        if (sparkles != null)
        {
            sparkleBase = new Vector3[sparkles.Length];
            for (int i = 0; i < sparkles.Length; i++) if (sparkles[i] != null) sparkleBase[i] = sparkles[i].transform.localPosition;
        }
        seed = Random.value * 10f;
        if (glow != null) glow.color = lightColor;
    }

    private void LateUpdate()
    {
        if (flower == null) return;
        bool open = flower.IsOpen;
        if (open && !wasOpen) flash = 1f;
        wasOpen = open;

        float target = open ? 1f : flower.IsAwake ? 0.25f : 0f;
        amount = Mathf.MoveTowards(amount, target, Time.deltaTime * fadeSpeed);
        flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime / flashSeconds);
        float f = flash * flash;
        float t = Time.time + seed;

        if (glow != null)
        {
            glow.color = lightColor;
            float baseI = flower.IsAwake ? Mathf.Lerp(lightAwake, lightOpen, open ? amount : 0f) : lightAsleep;
            glow.intensity = baseI * (1f + 0.06f * Mathf.Sin(t * 2.1f)) + f * flashLight;
        }

        if (halo != null)
        {
            float a = Mathf.Lerp(haloClosed * (flower.IsAwake ? 1f : 0.5f), haloOpen, amount) + f * 0.35f;
            Color c = halo.color; c.a = Mathf.Clamp01(a * (1f + 0.08f * Mathf.Sin(t * 1.7f))); halo.color = c;
            halo.transform.localScale = haloScale * (1f + 0.25f * f + 0.03f * Mathf.Sin(t * 1.3f));
        }

        if (sparkles == null) return;
        for (int i = 0; i < sparkles.Length; i++)
        {
            SpriteRenderer s = sparkles[i];
            if (s == null) continue;
            float ph = t * (1.6f + 0.37f * i) + i * 2.3f;
            float tw = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(ph)), 3f);              // 가끔 반짝
            Color c = s.color; c.a = Mathf.Clamp01(amount * tw * 0.9f + f * 0.9f); s.color = c;
            float sc = 0.6f + 0.5f * tw + 0.6f * f;
            s.transform.localScale = Vector3.one * sc;
            Vector3 b = sparkleBase != null && i < sparkleBase.Length ? sparkleBase[i] : Vector3.zero;
            s.transform.localPosition = b + new Vector3(Mathf.Sin(t * 0.7f + i) * 0.08f, Mathf.Repeat(t * 0.12f + i * 0.3f, 0.3f) + f * 0.25f, 0f);
        }
    }
}
