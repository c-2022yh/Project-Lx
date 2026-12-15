using UnityEngine;

/// <summary>
/// 물기둥. 바닥 틈(이 물체 자리 = 바닥 윗면 가운데)에서 박자에 맞춰 솟는다.
///   예고(warnSeconds): 물결 표시가 깜빡인다 → 솟음(riseSeconds): height칸 기둥, 닿으면 피해 → 쉼.
/// 맵 전체가 같은 시계(Time.time)를 쓰므로 phase로 기둥마다 엇갈리게 한다.
/// 구성: 피해 칸(BoxCollider2D, Trigger) + 보이는 것. 보이는 것은 WaterPillarFx(셰이더 · 입자)가 맡고,
/// 예전 임시 그림(warnArt · pillarArt)은 넣어 두면 그대로 쓴다 (비워도 된다).
/// 물체를 180° 돌리면 위에서 아래로 쏟아진다 (그림 · 피해 칸이 같이 돈다).
/// </summary>
public class WaterPillar : MonoBehaviour
{
    [Header("박자")]
    [Min(0f)] public float warnSeconds = 0.8f;
    [Min(0.05f)] public float riseSeconds = 1.2f;
    [Tooltip("한 번 솟고 다시 솟을 때까지 전체 길이 (초). 예고 + 솟음보다 길어야 한다")]
    [Min(0.1f)] public float period = 4f;
    [Tooltip("박자 어긋남 (초)")]
    public float phase;

    [Header("크기 · 피해")]
    [Min(0.1f)] public float height = 6f;
    [Min(0.1f)] public float width = 1.2f;
    [Min(0)] public int damage = 10;
    [Tooltip("솟을 때 · 꺼질 때 걸리는 시간 (초)")]
    [Min(0.01f)] public float growSeconds = 0.12f;
    public SoundCue hitSound = new SoundCue();

    [Header("부품")]
    public SpriteRenderer warnArt;
    public SpriteRenderer pillarArt;
    public BoxCollider2D hurt;

    /// <summary>지금 예고 중인지 (연출 부품이 읽는다)</summary>
    public bool IsWarning { get; private set; }
    /// <summary>예고가 얼마나 지났는지 0~1</summary>
    public float WarnProgress { get; private set; }
    /// <summary>지금 물기둥 높이 (칸). 0이면 꺼져 있다</summary>
    public float CurrentHeight { get; private set; }

    private void Awake()
    {
        if (hurt != null) hurt.isTrigger = true;
    }

    private void Update()
    {
        float t = Mathf.Repeat(Time.time + phase, Mathf.Max(period, warnSeconds + riseSeconds + 0.05f));
        bool warning = t < warnSeconds;
        float up = t - warnSeconds;
        float h = 0f;
        if (!warning && up < riseSeconds)
        {
            float grow = Mathf.Clamp01(up / growSeconds);
            float shrink = Mathf.Clamp01((riseSeconds - up) / growSeconds);
            h = height * Mathf.Min(grow, shrink);
        }
        IsWarning = warning;
        WarnProgress = warning ? Mathf.Clamp01(t / Mathf.Max(0.01f, warnSeconds)) : 0f;
        CurrentHeight = h;

        if (warnArt != null)
        {
            warnArt.enabled = warning;
            if (warning)
            {
                Color c = warnArt.color;
                c.a = 0.35f + 0.65f * Mathf.Abs(Mathf.Sin(t / Mathf.Max(0.01f, warnSeconds) * Mathf.PI * 3f));
                warnArt.color = c;
            }
        }
        SetHeight(h);
    }

    private void SetHeight(float h)
    {
        bool on = h > 0.05f;
        if (pillarArt != null)
        {
            pillarArt.enabled = on;
            if (on && pillarArt.sprite != null)
            {
                Bounds b = pillarArt.sprite.bounds;
                float sx = width / Mathf.Max(0.001f, b.size.x), sy = h / Mathf.Max(0.001f, b.size.y);
                pillarArt.transform.localScale = new Vector3(sx, sy, 1f);
                pillarArt.transform.localPosition = new Vector3(-b.center.x * sx, -b.min.y * sy, 0f);
            }
        }
        if (hurt != null)
        {
            hurt.enabled = on;
            if (on) { hurt.size = new Vector2(width * 0.8f, h); hurt.offset = new Vector2(0f, h * 0.5f); }
        }
    }

    private void OnTriggerEnter2D(Collider2D other) => Hit(other);
    private void OnTriggerStay2D(Collider2D other) => Hit(other);

    private void Hit(Collider2D other)
    {
        if (hurt == null || !hurt.enabled) return;
        HazardTouch.HurtPlayer(other, damage, transform.position, hitSound);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.4f, 0.8f, 1f, 0.5f);
        Gizmos.DrawWireCube(transform.position + Vector3.up * height * 0.5f, new Vector3(width, height, 0f));
    }
}
