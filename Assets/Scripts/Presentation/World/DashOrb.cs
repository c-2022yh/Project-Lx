using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 대시 오브: 플레이어가 닿으면 중심으로 끌려 들어가 잠깐 멈췄다가, 8방향 입력 쪽으로 튕겨 나간다.
///   입력이 없으면 들어온 방향 그대로 나간다. 쓰고 나면 어둡게 꺼졌다가 rechargeTime 뒤 다시 켜진다.
///   쓸 때 공중 대시 · 공중 점프 횟수를 되돌려 준다.
/// 플레이어 쪽 움직임은 DashOrbRider가 맡는다 (실행 중에 플레이어에 붙는다. Player 프리팹은 그대로).
/// 필요한 것: 트리거 Collider2D (CircleCollider2D 권장), 그림은 SpriteRenderer, 빛은 Light2D(선택).
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class DashOrb : MonoBehaviour
{
    [Header("진입")]
    [Tooltip("오브 안에서 멈춰 있는 시간(초). 이 안에서 중심으로 끌려 들어간다.")]
    [Range(0.05f, 0.3f)] public float holdTime = 0.12f;
    [Tooltip("중심까지 끌려 들어가는 시간(초). holdTime보다 짧게.")]
    [Range(0.01f, 0.2f)] public float pullTime = 0.05f;

    [Header("발사")]
    [Tooltip("튕겨 나가는 속도 (칸/초). 참고: 이동 10, 점프 15, 최대 낙하 25")]
    [Min(1f)] public float launchSpeed = 22f;
    [Tooltip("이 시간(초) 동안은 중력 없이 정해진 속도 그대로 날아간다.")]
    [Range(0f, 0.5f)] public float carryTime = 0.16f;
    [Tooltip("입력이 없을 때 들어온 방향을 8방향으로 맞출지")]
    public bool snapEntryDirection = false;

    [Header("관성")]
    [Tooltip("발사가 끝난 뒤 남는 세로 속도 비율 (위로 쏘면 조금 더 솟는다)")]
    [Range(0f, 1f)] public float keepVertical = 0.6f;
    [Tooltip("발사가 끝난 뒤 가로 속도가 입력 속도로 돌아오는 빠르기 (작을수록 오래 미끄러진다)")]
    [Range(0.5f, 20f)] public float horizontalEase = 3.5f;
    [Tooltip("관성이 남아 있는 최대 시간(초). 땅에 닿거나 벽에 막히면 먼저 끝난다.")]
    [Range(0f, 2f)] public float tailTime = 0.7f;

    [Header("재사용")]
    [Range(0.2f, 5f)] public float rechargeTime = 1.5f;
    public bool refillAirDash = true;
    public bool refillAirJumps = true;

    [Header("모습")]
    public SpriteRenderer body;
    public Light2D glow;
    public Color readyColor = new Color(1f, 0.85f, 0.55f, 1f);
    public Color usedColor = new Color(0.35f, 0.32f, 0.4f, 0.35f);
    [Min(0f)] public float readyLight = 1.2f;
    [Min(0f)] public float usedLight = 0.1f;
    [Tooltip("켜져 있을 때 숨 쉬듯 커졌다 작아지는 정도")]
    [Range(0f, 0.3f)] public float pulse = 0.08f;

    [Header("소리 (비워 두면 조용)")]
    public SoundCue enterSound = new SoundCue();
    public SoundCue launchSound = new SoundCue();
    public SoundCue rechargeSound = new SoundCue();

    public bool IsReady => readyAt <= Time.time;
    public Vector2 Center => transform.position;

    /// <summary>플레이어를 잡아 끌어들이는 순간.</summary>
    public event System.Action Caught;
    /// <summary>튕겨 내보내는 순간.</summary>
    public event System.Action Launched;

    private float readyAt = float.NegativeInfinity;
    private float usedAt = float.NegativeInfinity;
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
            Debug.LogWarning($"[DashOrb] {name}: 콜라이더가 트리거가 아니어서 트리거로 바꿨어요.", this);
            col.isTrigger = true;
        }
        if (GetComponent<OrbRingFx>() == null) gameObject.AddComponent<OrbRingFx>();
    }

    private void OnDisable()
    {
        readyAt = float.NegativeInfinity;
        wasReady = true;
        ApplyLook(0f, readyLight);
    }

    private void OnTriggerEnter2D(Collider2D other) => TryCatch(other);
    // 대시 중에 닿으면 대시가 끝난 다음 프레임에 잡는다.
    private void OnTriggerStay2D(Collider2D other) => TryCatch(other);

    private void TryCatch(Collider2D other)
    {
        if (!IsReady || other.isTrigger) return;
        Rigidbody2D rb = other.attachedRigidbody;
        if (rb == null) return;
        var player = rb.GetComponent<ProjectLx.PlayerRuntime.PlayerActor>();
        if (player == null) return;

        var rider = player.GetComponent<DashOrbRider>();
        if (rider == null) rider = player.gameObject.AddComponent<DashOrbRider>();
        if (rider.TryEnter(this)) Consume();
    }

    private void Consume()
    {
        readyAt = Time.time + rechargeTime;
        usedAt = Time.time;
        wasReady = false;
        GameAudio.Play(enterSound, transform.position, transform);
        Caught?.Invoke();
    }

    /// <summary>DashOrbRider가 발사하는 순간 부른다.</summary>
    public void NotifyLaunched()
    {
        GameAudio.Play(launchSound, transform.position, transform);
        Launched?.Invoke();
    }

    private void Update()
    {
        float t = Time.time;
        if (!wasReady && IsReady)
        {
            wasReady = true;
            GameAudio.Play(rechargeSound, transform.position, transform);
        }

        if (IsReady)
        {
            // 다시 켜진 직후 살짝 번쩍
            float flash = Mathf.Clamp01(1f - (t - readyAt) / 0.25f);
            float breathe = 1f + Mathf.Sin((t + pulseOffset) * 4f) * pulse;
            ApplyLook(0f, readyLight * (1f + flash * 0.6f), breathe + flash * 0.25f);
        }
        else
        {
            // 쓰는 순간 톡 커졌다가 꺼진 크기로
            float since = t - usedAt;
            float pop = since < 0.15f ? Mathf.Sin(since / 0.15f * Mathf.PI) * 0.35f : 0f;
            float fade = Mathf.Clamp01(since / 0.2f);
            // 다시 켜지기 직전에 조금씩 밝아진다
            float charge = Mathf.Clamp01(1f - (readyAt - t) / Mathf.Max(0.01f, rechargeTime)) * 0.25f;
            float used = fade * (1f - charge);
            ApplyLook(used, Mathf.Lerp(readyLight, usedLight, used), 0.8f + 0.2f * (1f - fade) + pop);
        }
    }

    private void ApplyLook(float usedAmount, float lightIntensity, float scale = 1f)
    {
        if (body != null)
        {
            body.color = Color.Lerp(readyColor, usedColor, usedAmount);
            if (baseScale != Vector3.zero) body.transform.localScale = baseScale * scale;
        }
        if (glow != null) glow.intensity = lightIntensity;
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.8f, 0.4f, 0.6f);
        Gizmos.DrawWireSphere(transform.position, 0.15f);
        // 8방향 표시
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI / 4f;
            Vector3 d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            Gizmos.DrawLine(transform.position + d * 0.3f, transform.position + d * 0.55f);
        }
    }

    private void OnDrawGizmosSelected()
    {
        // 대략 날아가는 거리 (관성 제외)
        Gizmos.color = new Color(1f, 0.6f, 0.2f, 0.35f);
        Gizmos.DrawWireSphere(transform.position, launchSpeed * carryTime);
    }
}
