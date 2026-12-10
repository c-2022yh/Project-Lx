using UnityEngine;

/// <summary>
/// 이펙트 조각 하나를 잠깐 키우며(또는 늘리며) 흐리게 사라지게 한다. 히트스탑 중에도 움직인다(unscaled).
/// 이펙트 프리팹의 그림 조각마다 하나씩 붙인다.
/// </summary>
public class FxPop : MonoBehaviour
{
    [Min(0f)] public float delay;
    [Min(0.01f)] public float duration = 0.12f;
    public Vector2 scaleFrom = new Vector2(0.5f, 0.5f);
    public Vector2 scaleTo = new Vector2(1.5f, 1.5f);
    [Tooltip("1에서 0으로 사라지는 빠르기 (클수록 끝에 확 사라짐)")]
    [Min(0.1f)] public float fadePower = 1.5f;

    private SpriteRenderer sr;
    private Color baseColor;
    private float startTime;

    private void OnEnable()
    {
        sr = GetComponent<SpriteRenderer>();
        if (sr != null) baseColor = sr.color;
        startTime = Time.unscaledTime + delay;
        Apply(0f, delay > 0f);
    }

    private void Update()
    {
        float t = (Time.unscaledTime - startTime) / duration;
        if (t < 0f) return;
        if (t >= 1f) { if (sr != null) sr.enabled = false; enabled = false; return; }
        Apply(t, false);
    }

    private void Apply(float t, bool hidden)
    {
        float e = 1f - (1f - t) * (1f - t) * (1f - t);   // 빠르게 시작해서 천천히
        Vector2 s = Vector2.LerpUnclamped(scaleFrom, scaleTo, e);
        transform.localScale = new Vector3(s.x, s.y, 1f);
        if (sr == null) return;
        sr.enabled = !hidden;
        Color c = baseColor;
        c.a *= Mathf.Pow(1f - t, fadePower);
        sr.color = c;
    }
}
