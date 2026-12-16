using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 튕김 구슬: 공중에 떠 있는 구슬에 닿아 있는 동안 버튼(공격 · 점프, 설정으로 고름)을 누르면
///   좌우 입력 방향(입력이 없으면 바라보는 방향)의 앞쪽 위로 튕겨 나간다. 조준은 없다.
///   멈춤 없이 바로 튕기고, 쓰면 공중 대시 · 공중 점프를 다시 채워 준다.
///   대시 오브(DashOrb · 8방향 발사)와는 별개다.
/// 닿기 판정은 넉넉하게: 트리거 반지름 + 닿기 직전에 누른 것(earlyGrace) + 막 빠져나온 직후 누른 것(lateGrace)까지 인정.
/// 플레이어 쪽 움직임은 BounceOrbRider가 맡는다 (실행 중에 플레이어에 붙는다. Player 프리팹은 그대로).
/// 필요한 것: 트리거 Collider2D (CircleCollider2D 권장), 그림은 SpriteRenderer, 빛은 Light2D(선택).
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class BounceOrb : MonoBehaviour
{
    public enum TriggerButton { AttackOrJump, Attack, Jump }

    [Header("발동")]
    [Tooltip("어느 버튼으로 튕길지 (둘 다 / 공격만 / 점프만)")]
    public TriggerButton button = TriggerButton.AttackOrJump;
    [Tooltip("닿기 직전에 눌러도 인정하는 시간 (초)")]
    [Range(0f, 0.25f)] public float earlyGrace = 0.12f;
    [Tooltip("구슬에서 막 빠져나온 직후 눌러도 인정하는 시간 (초)")]
    [Range(0f, 0.2f)] public float lateGrace = 0.08f;

    [Header("튕김")]
    [Tooltip("앞으로 나가는 속도 (칸/초). 참고: 걷기 10, 공중 8")]
    [Min(0f)] public float forwardSpeed = 14f;
    [Tooltip("위로 솟는 속도 (칸/초). 참고: 점프 20 (약 4.2칸)")]
    [Min(1f)] public float upSpeed = 22f;
    [Tooltip("앞으로 나가는 속도를 그대로 유지하는 시간 (초)")]
    [Range(0f, 0.6f)] public float keepForwardTime = 0.22f;
    [Tooltip("그 뒤 가로 속도가 입력 속도로 돌아오는 빠르기 (작을수록 오래 미끄러진다)")]
    [Range(0.5f, 20f)] public float horizontalEase = 5f;
    [Tooltip("관성이 남아 있는 최대 시간 (초). 땅에 닿거나 벽에 막히면 먼저 끝난다.")]
    [Range(0.1f, 2f)] public float tailTime = 0.9f;
    [Tooltip("튕기는 순간 플레이어를 구슬 중심으로 옮긴다 (어디서 눌러도 같은 길로 날아가서 구슬을 이어 타기 쉽다)")]
    public bool snapToCenter = true;

    [Header("재사용")]
    [Range(0.2f, 5f)] public float rechargeTime = 1f;
    public bool refillAirDash = true;
    public bool refillAirJumps = true;

    [Header("모습")]
    public SpriteRenderer body;
    public Light2D glow;
    public Color readyColor = new Color(0.55f, 1f, 0.6f, 1f);
    [Tooltip("플레이어가 닿아 있어 지금 누르면 튕기는 순간의 색")]
    public Color hotColor = new Color(0.85f, 1f, 0.85f, 1f);
    public Color usedColor = new Color(0.25f, 0.35f, 0.3f, 0.35f);
    [Min(0f)] public float readyLight = 1.1f;
    [Min(0f)] public float hotLight = 2f;
    [Min(0f)] public float usedLight = 0.1f;
    [Range(0f, 0.3f)] public float pulse = 0.07f;

    [Header("소리 (비워 두면 조용)")]
    public SoundCue bounceSound = new SoundCue();
    public SoundCue rechargeSound = new SoundCue();

    public bool IsReady => readyAt <= Time.time;
    public Vector2 Center => transform.position;

    /// <summary>튕겨 나가는 순간.</summary>
    public event System.Action Launched;

    private float readyAt = float.NegativeInfinity;
    private float usedAt = float.NegativeInfinity;
    private float lastInsideTime = float.NegativeInfinity;
    private float insideSince = float.PositiveInfinity;
    private BounceOrbRider rider;
    private bool wasReady = true;
    private Vector3 baseScale;
    private float pulseOffset;

    private void Reset()
    {
        var col = GetComponent<Collider2D>();
        if (col != null) col.isTrigger = true;
        body = GetComponentInChildren<SpriteRenderer>();
        glow = GetComponentInChildren<Light2D>();
    }

    private void Awake()
    {
        baseScale = body != null ? body.transform.localScale : Vector3.one;
        pulseOffset = Random.value * 10f;
        var col = GetComponent<Collider2D>();
        if (col != null && !col.isTrigger)
        {
            Debug.LogWarning($"[BounceOrb] {name}: 콜라이더가 트리거가 아니어서 트리거로 바꿨어요.", this);
            col.isTrigger = true;
        }
        if (GetComponent<OrbRingFx>() == null) gameObject.AddComponent<OrbRingFx>();
    }

    private void Start()
    {
        // 처음 닿기 전에 누른 버튼도 기억하도록, 미리 플레이어에 붙여 둔다 (없으면 처음 닿을 때 붙인다).
        var player = FindAnyObjectByType<ProjectLx.PlayerRuntime.PlayerActor>();
        if (player != null && player.GetComponent<BounceOrbRider>() == null) player.gameObject.AddComponent<BounceOrbRider>();
    }

    private void OnDisable()
    {
        readyAt = float.NegativeInfinity;
        wasReady = true;
        lastInsideTime = float.NegativeInfinity;
        insideSince = float.PositiveInfinity;
        ApplyLook(0f, readyLight, 1f, false);
    }

    private void OnTriggerEnter2D(Collider2D other) => Touch(other);
    private void OnTriggerStay2D(Collider2D other) => Touch(other);

    private void Touch(Collider2D other)
    {
        if (other.isTrigger) return;
        Rigidbody2D rb = other.attachedRigidbody;
        if (rb == null) return;
        var player = rb.GetComponent<ProjectLx.PlayerRuntime.PlayerActor>();
        if (player == null) return;

        if (rider == null || rider.gameObject != player.gameObject)
        {
            rider = player.GetComponent<BounceOrbRider>();
            if (rider == null) rider = player.gameObject.AddComponent<BounceOrbRider>();
        }
        if (Time.time - lastInsideTime > lateGrace + 0.05f) insideSince = Time.time;
        lastInsideTime = Time.time;
    }

    private bool PlayerNear => rider != null && Time.time - lastInsideTime <= lateGrace + Time.fixedDeltaTime;

    private void Update()
    {
        if (IsReady && PlayerNear)
        {
            // 닿기 직전(earlyGrace)부터 지금까지 누른 것이 있으면 튕긴다.
            float since = Mathf.Min(insideSince, Time.time) - earlyGrace;
            if (rider.ConsumePress(button, since) && rider.TryBounce(this)) Consume();
        }
        UpdateLook();
    }

    private void Consume()
    {
        readyAt = Time.time + rechargeTime;
        usedAt = Time.time;
        wasReady = false;
        GameAudio.Play(bounceSound, transform.position, transform);
        Launched?.Invoke();
    }

    private void UpdateLook()
    {
        float t = Time.time;
        if (!wasReady && IsReady)
        {
            wasReady = true;
            GameAudio.Play(rechargeSound, transform.position, transform);
        }

        if (IsReady)
        {
            float flash = Mathf.Clamp01(1f - (t - readyAt) / 0.25f);
            float breathe = 1f + Mathf.Sin((t + pulseOffset) * 4f) * pulse;
            bool hot = PlayerNear;
            float light = hot ? hotLight : readyLight * (1f + flash * 0.6f);
            ApplyLook(0f, light, (hot ? 1.12f : breathe) + flash * 0.25f, hot);
        }
        else
        {
            float since = t - usedAt;
            float pop = since < 0.15f ? Mathf.Sin(since / 0.15f * Mathf.PI) * 0.4f : 0f;
            float fade = Mathf.Clamp01(since / 0.2f);
            float charge = Mathf.Clamp01(1f - (readyAt - t) / Mathf.Max(0.01f, rechargeTime)) * 0.25f;
            float used = fade * (1f - charge);
            ApplyLook(used, Mathf.Lerp(readyLight, usedLight, used), 0.8f + 0.2f * (1f - fade) + pop, false);
        }
    }

    private void ApplyLook(float usedAmount, float lightIntensity, float scale, bool hot)
    {
        if (body != null)
        {
            Color ready = hot ? hotColor : readyColor;
            body.color = Color.Lerp(ready, usedColor, usedAmount);
            if (baseScale != Vector3.zero) body.transform.localScale = baseScale * scale;
        }
        if (glow != null) glow.intensity = lightIntensity;
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.5f, 1f, 0.6f, 0.7f);
        Gizmos.DrawWireSphere(transform.position, 0.15f);
        // 앞쪽 위 두 방향 표시
        Gizmos.DrawLine(transform.position, transform.position + new Vector3(forwardSpeed, upSpeed, 0f).normalized * 0.7f);
        Gizmos.DrawLine(transform.position, transform.position + new Vector3(-forwardSpeed, upSpeed, 0f).normalized * 0.7f);
    }

    private void OnDrawGizmosSelected()
    {
        // 대략 날아가는 길 (오른쪽으로, 입력을 계속 누른 경우). 실제 이동 코드와 같은 식으로 그린다.
        Gizmos.color = new Color(0.5f, 1f, 0.6f, 0.5f);
        float g = Mathf.Abs(Physics2D.gravity.y) * 5f, dt = 0.02f;
        Vector3 p = transform.position;
        float vx = forwardSpeed, vy = upSpeed;
        for (float t = 0f; t < 1.2f; t += dt)
        {
            if (t >= keepForwardTime) vx = Mathf.Lerp(vx, 8f, 1f - Mathf.Exp(-horizontalEase * dt));
            vy -= (vy > 0f && vy <= 2f ? g * 0.3f : g) * dt;
            Vector3 n = p + new Vector3(vx, vy, 0f) * dt;
            Gizmos.DrawLine(p, n);
            p = n;
        }
    }
}
