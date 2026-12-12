using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 물폭탄: 이무기 구역에서 가시 대신 놓는 장애물. (민서 결정: "다가가면 부풀다 터짐")
///   대기   : 물방울이 떠서 출렁인다.
///   부풂   : 플레이어가 감지 반경(triggerRadius)에 들어오면 fuseTime 동안 부풀며 깜빡이고, 터질 범위 고리가 보인다.
///   터짐   : burstRadius 안의 플레이어에게 피해. 부푸는 동안 범위 밖으로 피하면 안 맞는다.
///   미리 치기: 플레이어 공격에 맞으면 바로 터진다 (safePopOnHit이면 플레이어는 안 다친다).
///   다시 생김: regrowTime 뒤 다시 차오른다.
/// 구성: 이 물체(감지용 트리거 CircleCollider2D) + Body(그림) + Ring(범위 고리) + Splash(물보라)
///       + Hurtbox(WaterBombHurtbox, 공격을 받는 작은 트리거).
/// </summary>
[RequireComponent(typeof(CircleCollider2D))]
public class WaterBomb : MonoBehaviour
{
    [Header("감지 · 터짐")]
    [Tooltip("플레이어가 이 반경(칸)에 들어오면 부풀기 시작")]
    [Min(0.3f)] public float triggerRadius = 2.2f;
    [Tooltip("부푸는 시간(초) = 피할 시간")]
    [Min(0.1f)] public float fuseTime = 0.8f;
    [Tooltip("터질 때 피해가 닿는 반지름 (칸)")]
    [Min(0.1f)] public float burstRadius = 1.8f;
    [Min(0)] public int damage = 20;   // 가시(ThornBush)와 같은 값
    [Tooltip("공격으로 미리 터뜨리면 플레이어는 안 다친다")]
    public bool safePopOnHit = true;

    [Header("다시 생김")]
    [Min(0.1f)] public float regrowTime = 3f;
    [Min(0.05f)] public float growTime = 0.4f;

    [Header("모습")]
    public Transform body;
    public SpriteRenderer bodyRenderer;
    public SpriteRenderer ring;
    public SpriteRenderer splash;
    [Range(0f, 0.4f)] public float bob = 0.08f;
    [Tooltip("다 부풀었을 때 크기 배율")]
    [Range(1f, 2.5f)] public float swell = 1.6f;
    public Color warnColor = new Color(1f, 0.55f, 0.45f, 1f);
    [Min(0.1f)] public float splashTime = 0.35f;

    [Header("소리 (비워 두면 조용)")]
    public SoundCue armSound = new SoundCue();
    public SoundCue burstSound = new SoundCue();

    public bool IsReady => state == State.Ready;

    private enum State { Ready, Arming, Gone, Growing }
    private State state = State.Ready;
    private float stateAt, splashAt = -10f;
    private Vector3 bodyPos, bodyScale;
    private Color bodyColor = Color.white;
    private float phase;
    private CircleCollider2D sensor;
    private static readonly List<Collider2D> Hits = new List<Collider2D>();

    private void Awake()
    {
        sensor = GetComponent<CircleCollider2D>();
        sensor.isTrigger = true;
        sensor.radius = triggerRadius;
        if (body != null) { bodyPos = body.localPosition; bodyScale = body.localScale; }
        if (bodyRenderer != null) bodyColor = bodyRenderer.color;
        if (ring != null) { ring.enabled = false; ring.transform.localScale = Vector3.one * burstRadius * 2f; }
        if (splash != null) splash.enabled = false;
        phase = Random.value * 10f;
    }

    private void OnTriggerEnter2D(Collider2D other) => TryArm(other);
    private void OnTriggerStay2D(Collider2D other) => TryArm(other);

    private void TryArm(Collider2D other)
    {
        if (state != State.Ready || PlayerSensor2D.PlayerOf(other) == null) return;
        Go(State.Arming);
        GameAudio.Play(armSound, transform.position);
    }

    /// <summary>플레이어 공격에 맞았을 때 (WaterBombHurtbox가 부른다).</summary>
    public void OnHitByAttack()
    {
        if (state == State.Ready || state == State.Arming) Burst(!safePopOnHit);
    }

    /// <summary>터뜨린다. hurt가 false면 피해 없이 물보라만.</summary>
    public void Burst(bool hurt = true)
    {
        if (state != State.Ready && state != State.Arming) return;
        Vector2 c = transform.position;
        if (hurt && damage > 0)
        {
            Hits.Clear();
            Physics2D.OverlapCircle(c, burstRadius, ContactFilter2D.noFilter, Hits);
            var done = new HashSet<Object>();
            foreach (Collider2D h in Hits)
            {
                var hp = h != null ? h.GetComponentInParent<ProjectLx.PlayerRuntime.PlayerHealthComponent>() : null;
                if (hp == null || !done.Add(hp)) continue;
                HazardTouch.HurtPlayer(h, damage, c, null);
            }
        }
        GameAudio.Play(burstSound, c);
        splashAt = Time.time;
        if (splash != null) splash.enabled = true;
        Go(State.Gone);
    }

    private void Go(State s)
    {
        state = s;
        stateAt = Time.time;
        sensor.enabled = s == State.Ready;
        if (body != null) body.gameObject.SetActive(s != State.Gone);
        if (ring != null) ring.enabled = s == State.Arming;
        if (bodyRenderer != null && s != State.Arming) bodyRenderer.color = bodyColor;
    }

    private void Update()
    {
        float t = Time.time - stateAt;
        switch (state)
        {
            case State.Ready:
                if (body != null)
                {
                    float w = Time.time * 2.2f + phase;
                    body.localPosition = bodyPos + Vector3.up * (Mathf.Sin(w) * bob);
                    float k = 1f + Mathf.Sin(w * 1.7f) * 0.05f;
                    body.localScale = new Vector3(bodyScale.x * k, bodyScale.y / k, bodyScale.z);
                }
                break;

            case State.Arming:
            {
                float u = Mathf.Clamp01(t / fuseTime);
                if (body != null)
                {
                    float shake = u * 0.06f;
                    body.localPosition = bodyPos + new Vector3(Random.Range(-shake, shake), Random.Range(-shake, shake), 0f);
                    body.localScale = bodyScale * Mathf.Lerp(1f, swell, u * u);
                }
                if (bodyRenderer != null)   // 점점 빨라지는 깜빡임
                {
                    float blink = Mathf.PingPong(t * Mathf.Lerp(4f, 18f, u), 1f);
                    bodyRenderer.color = Color.Lerp(bodyColor, warnColor, blink);
                }
                if (ring != null) { Color rc = ring.color; rc.a = Mathf.Lerp(0.15f, 0.7f, u); ring.color = rc; }
                if (t >= fuseTime) Burst(true);
                break;
            }

            case State.Gone:
                if (t >= regrowTime) { Go(State.Growing); if (body != null) body.localScale = Vector3.zero; }
                break;

            case State.Growing:
                if (body != null) { body.localPosition = bodyPos; body.localScale = bodyScale * Mathf.SmoothStep(0f, 1f, t / growTime); }
                if (t >= growTime) Go(State.Ready);
                break;
        }

        if (splash != null && splash.enabled)
        {
            float u = (Time.time - splashAt) / splashTime;
            if (u >= 1f) splash.enabled = false;
            else
            {
                splash.transform.localScale = Vector3.one * Mathf.Lerp(0.6f, burstRadius * 2f, u);
                Color col = splash.color; col.a = 1f - u; splash.color = col;
            }
        }
    }

    private void OnValidate()
    {
        var c = GetComponent<CircleCollider2D>();
        if (c != null) c.radius = triggerRadius;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, triggerRadius);
        Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.7f);
        Gizmos.DrawWireSphere(transform.position, burstRadius);
    }
}
