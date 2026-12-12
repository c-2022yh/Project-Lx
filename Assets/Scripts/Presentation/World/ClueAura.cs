using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 단서 자리에만 비추는 힌트 빛: 은은한 빛(Light2D) + 빛 번짐 그림 + 떠오르는 빛가루.
/// 아직 안 살핀 단서는 숨 쉬듯 밝아졌다 어두워지고, 살핀 뒤에는 아주 약하게 남는다.
/// Burst()를 부르면 빛이 확 터진다 (관찰할 때).
/// 같은 물체의 ClueSpot을 보고 살폈는지 안다. 부품들은 만드는 도구(StoryWorldDresser)가 붙여 준다.
/// </summary>
public class ClueAura : MonoBehaviour
{
    public Light2D glowLight;
    public SpriteRenderer halo;
    public ParticleSystem sparkles;

    [Min(0f)] public float intensity = 0.9f;
    [Range(0f, 1f)] public float seenLevel = 0.15f;
    public float pulseSpeed = 2.4f;

    private ClueSpot clue;
    private float level = 1f, burst;
    private Color haloColor;
    private Vector3 haloScale;

    private void Awake()
    {
        clue = GetComponent<ClueSpot>();
        if (halo != null) { haloColor = halo.color; haloScale = halo.transform.localScale; }
        if (clue != null && clue.Seen) level = seenLevel;
    }

    /// <summary>관찰하는 순간 빛이 터진다.</summary>
    public void Burst()
    {
        burst = 1f;
        Vector3 at = sparkles != null ? sparkles.transform.position : transform.position;
        BloomBurst.Play(at, new Color(1f, 0.86f, 0.6f), 2.4f);
        if (sparkles == null) return;
        var p = new ParticleSystem.EmitParams { applyShapeToPosition = true };
        for (int i = 0; i < 26; i++)
        {
            Vector2 dir = Random.insideUnitCircle.normalized * Random.Range(2.5f, 6f);
            p.velocity = new Vector3(dir.x, dir.y, 0f);
            p.startLifetime = Random.Range(0.4f, 0.8f);
            p.startSize = Random.Range(0.08f, 0.18f);
            sparkles.Emit(p, 1);
        }
    }

    private void Update()
    {
        bool seen = clue != null && clue.Seen;
        level = Mathf.MoveTowards(level, seen ? seenLevel : 1f, Time.unscaledDeltaTime * 0.8f);
        burst = Mathf.MoveTowards(burst, 0f, Time.unscaledDeltaTime * 1.8f);

        float pulse = 0.72f + 0.28f * Mathf.Sin(Time.time * pulseSpeed);
        float k = level * pulse + burst * 3f;

        if (glowLight != null) glowLight.intensity = intensity * k;
        if (halo != null)
        {
            Color c = haloColor;
            c.a = Mathf.Clamp01(haloColor.a * (level * pulse + burst * 1.5f));
            halo.color = c;
            halo.transform.localScale = haloScale * (1f + burst * 1.2f);
        }
        if (sparkles != null)
        {
            var e = sparkles.emission;
            e.enabled = level > seenLevel + 0.05f;
        }
    }
}
