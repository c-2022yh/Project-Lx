using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 해파리 헤엄 한 박자: ① 납작하게 움츠림(천천히, 살짝 가라앉음) → ② 쫙 펴지며(빠르게) 위로 솟음 → ③ 원래 모양으로 풀리며 천천히 가라앉음.
///   1. 몸 그림이 납작 ↔ 길쭉으로 바뀐다 (이 오브젝트의 크기).
///   2. 촉수(tentacles, 따로 된 그림이 있을 때만)가 몸보다 한 박자 늦게 늘었다 줄고 살랑인다.
///   3. 빛(glow, 있을 때만)이 펴지는 순간 밝아졌다가 서서히 잦아든다.
///   4. Thrust: 펴질 때 크고 움츠릴 때 작은 앞으로 나아가는 힘 (평균 약 1). LureFloater가 다가오는 빠르기에 곱한다.
/// 솟고 가라앉는 높이는 Lift로 내놓는다 (LureFloater가 몸 자리에 더한다). Paused 동안은 멈춘다 (예: 플레이어가 머리 위에 서 있을 때).
/// </summary>
public class JellyPulse : MonoBehaviour
{
    [Tooltip("한 박자 길이 (초)")]
    [Min(0.3f)] public float period = 1.8f;

    [Header("1. 모양")]
    [Tooltip("움츠릴 때 납작해지는 정도 (0.12 = 가로 +12%, 세로 -12%)")]
    [Range(0f, 0.4f)] public float flatten = 0.12f;
    [Tooltip("펴질 때 길쭉해지는 정도")]
    [Range(0f, 0.4f)] public float stretch = 0.1f;
    [Tooltip("① 움츠리는 데 쓰는 비율 (한 박자 중)")]
    [Range(0.05f, 0.8f)] public float squashPart = 0.35f;
    [Tooltip("② 쫙 펴지는 데 쓰는 비율 (짧을수록 힘차게)")]
    [Range(0.03f, 0.5f)] public float pushPart = 0.12f;
    [Tooltip("펴질 때 솟는 높이 (칸)")]
    [Min(0f)] public float rise = 0.35f;
    [Tooltip("움츠릴 때 가라앉는 깊이 (칸)")]
    [Min(0f)] public float dip = 0.05f;

    [Header("2. 촉수 (따로 된 그림이 있을 때)")]
    [Tooltip("촉수 그림. 갓(몸)과 촉수를 따로 받으면 촉수 오브젝트를 넣는다. 비우면 이 기능은 쉰다")]
    public Transform tentacles;
    [Tooltip("몸보다 늦게 따라오는 정도 (초)")]
    [Min(0.01f)] public float tentacleLag = 0.18f;
    [Tooltip("촉수가 늘었다 줄어드는 정도 (몸 모양의 몇 배)")]
    [Range(0f, 3f)] public float tentacleStretch = 1.6f;
    [Tooltip("촉수가 좌우로 살랑이는 각도 (도)")]
    [Range(0f, 20f)] public float tentacleSway = 5f;

    [Header("3. 빛 (있을 때)")]
    [Tooltip("몸에서 나오는 빛. 비우면 이 기능은 쉰다")]
    public Light2D glow;
    [Tooltip("펴질 때 빛이 더 밝아지는 정도 (0.6 = 60% 더 밝게)")]
    [Range(0f, 2f)] public float glowBoost = 0.6f;

    [Header("4. 나아가기")]
    [Tooltip("움츠리는 동안의 나아가는 힘 (펴질 때는 이것의 여러 배)")]
    [Range(0f, 1f)] public float restThrust = 0.2f;
    [Tooltip("쫙 펴지는 순간의 나아가는 힘")]
    [Range(1f, 5f)] public float pushThrust = 2.5f;

    [Tooltip("여러 마리가 똑같이 움직이지 않게 시작 시점을 흩뜨린다")]
    public bool randomPhase = true;
    [Tooltip("모양이 바뀌어도 그림 윗변(갓 꼭대기)이 제자리에 있게 한다. 머리를 밟는 발판과 그림이 어긋나지 않게")]
    public bool keepTop = true;

    /// <summary>놓인 높이에서 위아래로 더할 거리 (칸).</summary>
    public float Lift { get; private set; }
    /// <summary>지금 나아가는 힘 (한 박자 평균 약 1). 다가오는 빠르기에 곱한다.</summary>
    public float Thrust { get; private set; } = 1f;
    public bool Paused { get; set; }

    private Vector3 baseScale, basePos, tentacleBaseScale;
    private float topY;   // 그림 윗변 (그림 안 좌표)
    private Quaternion tentacleBaseRot;
    private float baseGlow;
    private float clock, tentacleShape, tentacleVel;

    private void Awake()
    {
        baseScale = transform.localScale;
        basePos = transform.localPosition;
        var sr = GetComponent<SpriteRenderer>();
        topY = sr != null && sr.sprite != null ? sr.sprite.bounds.max.y : 0f;
        if (tentacles != null) { tentacleBaseScale = tentacles.localScale; tentacleBaseRot = tentacles.localRotation; }
        if (glow != null) baseGlow = glow.intensity;
        if (randomPhase) clock = Random.value * period;
    }

    private void OnDisable()
    {
        transform.localScale = baseScale;
        if (keepTop) transform.localPosition = basePos;
        if (tentacles != null) { tentacles.localScale = tentacleBaseScale; tentacles.localRotation = tentacleBaseRot; }
        if (glow != null) glow.intensity = baseGlow;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (!Paused) clock += dt;
        float t = Mathf.Repeat(clock / period, 1f);
        float a = squashPart, b = Mathf.Min(0.95f, squashPart + pushPart);

        float shape;    // +면 납작, -면 길쭉
        float bright;   // 0 ~ 1
        if (t < a)
        {
            float u = Mathf.SmoothStep(0f, 1f, t / a);
            shape = u;
            Lift = -dip * u;
            Thrust = restThrust;
            bright = 0f;
        }
        else if (t < b)
        {
            float u = 1f - Mathf.Pow(1f - (t - a) / (b - a), 3f);   // 빠르게 시작해 끝에서 느려짐
            shape = Mathf.Lerp(1f, -1f, u);
            Lift = Mathf.Lerp(-dip, rise, u);
            Thrust = pushThrust;
            bright = u;
        }
        else
        {
            float u = Mathf.SmoothStep(0f, 1f, (t - b) / (1f - b));
            shape = Mathf.Lerp(-1f, 0f, u);
            Lift = Mathf.Lerp(rise, 0f, u);
            Thrust = Mathf.Lerp(pushThrust, restThrust, u);
            bright = 1f - u;
        }
        if (Paused) Thrust = 0f;

        // 1. 몸
        float k = shape >= 0f ? flatten * shape : stretch * shape;
        transform.localScale = new Vector3(baseScale.x * (1f + k), baseScale.y * (1f - k), baseScale.z);
        if (keepTop) transform.localPosition = basePos + new Vector3(0f, topY * baseScale.y * k, 0f);

        // 2. 촉수: 몸 모양을 늦게 따라간다 (몸이 납작하면 촉수는 줄고, 펴지면 길게 늘어난다)
        if (tentacles != null)
        {
            tentacleShape = Mathf.SmoothDamp(tentacleShape, k, ref tentacleVel, tentacleLag, Mathf.Infinity, dt);
            float tk = tentacleShape * tentacleStretch;
            tentacles.localScale = new Vector3(tentacleBaseScale.x * (1f + tk * 0.5f), tentacleBaseScale.y * (1f - tk), tentacleBaseScale.z);
            float sway = Mathf.Sin(clock / period * Mathf.PI * 2f - 1.2f) * tentacleSway;
            tentacles.localRotation = tentacleBaseRot * Quaternion.Euler(0f, 0f, sway);
        }

        // 3. 빛
        if (glow != null) glow.intensity = baseGlow * (1f + glowBoost * bright);
    }
}
