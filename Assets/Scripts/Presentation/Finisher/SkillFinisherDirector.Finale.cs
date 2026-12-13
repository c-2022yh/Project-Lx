using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 쇄도 연출 (막타 · 연타 · 빗나감). HTML 시안 "쇄도 막타 빛 모으기 시안"의 'C. 입자 + 빛줄기' + '달 연출'을 그대로 옮겼다.
/// 시안처럼 FinisherCanvas에 매 프레임 다시 그린다. 가운데 = 막타는 처치된 적이 맞은 자리, 나머지는 대시 끝 플레이어 자리.
///
///  빨아들이기: 남색으로 어두워짐, 번진 빛 고리 2개, 둥근 빛 입자(소용돌이 + 잔광 꼬리),
///             가운데가 굵고 양 끝이 뾰족한 빛 조각(거의 곧게), 3제곱 가속. (막타만: 보름달 → 초승달)
///  멈춤     : 가운데 빛 핵. (막타만: 작고 밝은 초승달)
///  폭발     : 화면 섬광, 칼날 가로선 + 아래 잔상선, 십자 별빛, 충격파 고리 2개, 불티, 화면 전체 흔들림.
///             (막타만: 큰·작은 초승달 칼자국, 보라 섬광 그림) 그을음 없음.
///
/// 막타가 시안 그대로(세기 1.25)이고, 연타(0.6)·빗나감(0.4)은 같은 코드를 세기 비율 r = 세기 / 1.25로 줄여 그린다.
///  - 크기(반지름·빛 크기·퍼지는 거리·흔들림 폭)  × r
///  - 선 두께·입자 크기                          × (0.5 + 0.5r)  (너무 가늘어 안 보이지 않게)
///  - 진하기                                     × (0.4 + 0.6r)
///  - 화면 어두움 최대치                         0.6 × (0.55 + 0.45r)
/// 가로선 길이는 세기와 상관없이 화면 끝까지 간다 (예전 연타·빗나감과 같다).
///
/// 시안 숫자 중 "px"로 쓴 선 두께는 시안 화면 높이(약 680px) 기준이라 finaleMockupHeight로 나눠 쓴다.
/// 나머지 크기는 시안처럼 화면 높이(H)·너비(W)에 곱한다.
/// </summary>
public partial class SkillFinisherDirector
{
    [Header("막타 (처치): 새 시안 C안 + 달")]
    [Tooltip("시안 그대로의 세기. 연타·빗나감은 이 값에 대한 비율로 줄여 그린다.")]
    [SerializeField] private float finalePower = 1.25f;
    // 모든 움직임(빨려 드는 3제곱 가속, 달 깎임, 가로선이 그어지는 속도, 고리·불티·흔들림)은
    // 각 단계 시간에 대한 비율로 계산하므로, 아래 세 값만 바꾸면 순서·모양은 그대로 빠르기만 바뀐다.
    [Tooltip("빨아들이기 시간 (시안 원본 0.95초 → 0.55초 → 0.35초)")]
    [SerializeField] private float finaleAbsorbTime = 0.35f;
    [Tooltip("멈춤 시간 (시안 원본 0.14초)")]
    [SerializeField] private float finaleHoldTime = 0.08f;
    [Tooltip("폭발 시간 (시안 원본 1.25초). 가로선은 이 시간의 8% 동안 그어진다.")]
    [SerializeField] private float finaleExplodeTime = 0.85f;
    [SerializeField] private bool finaleMoon = true;
    [Tooltip("빨아들이기 + 멈춤 동안 게임 시간을 멈출지")]
    [SerializeField] private bool finaleFreeze = true;
    [SerializeField] private float finaleFreezeRamp = 0.06f;
    [Tooltip("같이 맞은 다른 적이 가운데 쪽으로 끌려오는 비율")]
    [SerializeField, Range(0f, 1f)] private float finaleEnemyPull = 0.35f;
    [SerializeField] private int finaleMoteCount = 50;
    [SerializeField] private int finaleStreakCount = 30;
    [Tooltip("막타 빛 입자가 출발하는 때 (빨아들이기 진행 비율, 최소~최대). 시안 원본 0~0.42.\n" +
             "빨아들이기가 짧아도 잘 보이게, 음수면 시작 순간 이미 날아드는 중으로 보인다.")]
    [SerializeField] private Vector2 finaleMoteDelay = new Vector2(-0.12f, 0.34f);
    [Tooltip("막타 빛 조각이 출발하는 때 (빨아들이기 진행 비율, 최소~최대). 시안 원본 0~0.4.")]
    [SerializeField] private Vector2 finaleStreakDelay = new Vector2(-0.1f, 0.32f);
    [SerializeField] private int finaleSparkCount = 70;
    [Tooltip("시안 화면 높이(px). 시안의 선 두께(px)를 화면 비율로 바꿀 때 쓴다.")]
    [SerializeField] private float finaleMockupHeight = 680f;

    [Header("막타: 보라 섬광 그림 (팔레트 killFlash)")]
    [Tooltip("원본 그림(flash2.png, 높이 900px) 틀의 높이 = 화면 높이 × 이 값. 시안 1.3")]
    [SerializeField] private float finaleFlashSize = 1.3f;
    [Tooltip("원본 그림 틀 높이(px). 새 그림은 원본을 늘리거나 줄이지 않고 잘라 만들었다.")]
    [SerializeField] private float finaleFlashSourceHeight = 900f;

    [Header("흔들림 (화면 전체, 막타 기준)")]
    [Tooltip("흔들림 폭 = 화면 높이 × 이 값 (시안 0.045). 연타·빗나감은 세기 비율만큼 줄어든다.")]
    [SerializeField] private float finaleShake = 0.045f;
    [Tooltip("흔들림이 잦아드는 시간 = 폭발 시간 × 이 값 (시안 0.3)")]
    [SerializeField] private float finaleShakeSpan = 0.3f;
    [Tooltip("흔들리는 동안 화면을 살짝 키워 가장자리가 비지 않게 (시안 1.03)")]
    [SerializeField] private float finaleShakeZoom = 1.03f;

    [Header("연타 (맞혔지만 안 죽음)")]
    [SerializeField] private float hitPower = 0.6f;
    [SerializeField] private float hitAbsorbTime = 0.2f;
    [SerializeField] private float hitHoldTime = 0.08f;
    [SerializeField] private float hitExplodeTime = 0.6f;
    [Tooltip("맞은 적이 가운데 쪽으로 끌려오는 비율. 멈춤 동안 하얗게 된다.")]
    [SerializeField, Range(0f, 1f)] private float hitEnemyPull = 0.1f;
    [SerializeField] private int hitMoteCount = 24;
    [SerializeField] private int hitStreakCount = 14;
    [SerializeField] private int hitSparkCount = 30;
    [Tooltip("연타 때 시간을 멈출지 (빨아들이기 + 멈춤 동안)")]
    [SerializeField] private bool hitFreeze = true;
    [Tooltip("멈춤 동안 플레이어 흰 실루엣")]
    [SerializeField] private bool hitPlayerFlash = true;

    [Header("빗나감 (시간 멈춤·흰 실루엣 없음)")]
    [SerializeField] private float missPower = 0.4f;
    [SerializeField] private float missAbsorbTime = 0.16f;
    [SerializeField] private float missHoldTime = 0.06f;
    [SerializeField] private float missExplodeTime = 0.5f;
    [SerializeField] private int missMoteCount = 16;
    [SerializeField] private int missStreakCount = 10;
    [SerializeField] private int missSparkCount = 20;

    // 시안 색 (spr)
    private static readonly Color32 PUR = new Color32(176, 120, 255, 255);
    private static readonly Color32 LAV = new Color32(215, 195, 255, 255);
    private static readonly Color32 BLU = new Color32(120, 130, 255, 255);
    private static readonly Color32 WHT = new Color32(255, 245, 255, 255);
    private static readonly Color FinaleVoid = new Color32(7, 10, 34, 255);      // #070a22
    private static readonly Color FinaleFlash = new Color32(233, 224, 255, 255); // #e9e0ff

    /// <summary>모드별 값. 막타는 시안 그대로, 연타·빗나감은 세기 비율로 줄인다.</summary>
    private struct Style
    {
        public bool kill;
        public float r;          // 세기 비율 (막타 1)
        public float thick;      // 선 두께·입자 크기 비율
        public float ia;         // 진하기 비율
        public float abs, hold, exp;
        public int motes, streaks, sparks;
        public bool freeze;
        public float freezeRamp;
        public bool pullEnemies;
        public float enemyPull;
        public bool playerFlash;
        public float dark;       // 화면 어두움 최대치 (시안 0.6)
    }

    private Style MakeStyle(Grade g)
    {
        var s = new Style { kill = g == Grade.Kill };
        float power;
        switch (g)
        {
            case Grade.Kill:
                power = finalePower;
                s.abs = finaleAbsorbTime; s.hold = finaleHoldTime; s.exp = finaleExplodeTime;
                s.motes = finaleMoteCount; s.streaks = finaleStreakCount; s.sparks = finaleSparkCount;
                s.freeze = finaleFreeze; s.freezeRamp = finaleFreezeRamp;
                s.pullEnemies = true; s.enemyPull = finaleEnemyPull;
                break;
            case Grade.Hit:
                power = hitPower;
                s.abs = hitAbsorbTime; s.hold = hitHoldTime; s.exp = hitExplodeTime;
                s.motes = hitMoteCount; s.streaks = hitStreakCount; s.sparks = hitSparkCount;
                s.freeze = hitFreeze; s.freezeRamp = 0.03f;
                s.pullEnemies = true; s.enemyPull = hitEnemyPull;
                s.playerFlash = hitPlayerFlash;
                break;
            default:
                power = missPower;
                s.abs = missAbsorbTime; s.hold = missHoldTime; s.exp = missExplodeTime;
                s.motes = missMoteCount; s.streaks = missStreakCount; s.sparks = missSparkCount;
                break;
        }
        s.r = s.kill ? 1f : Mathf.Clamp01(finalePower > 0f ? power / finalePower : 0.5f);
        s.thick = 0.5f + 0.5f * s.r;
        s.ia = 0.4f + 0.6f * s.r;
        s.dark = 0.6f * (0.55f + 0.45f * s.r);
        s.abs = Mathf.Max(0.05f, s.abs);
        s.hold = Mathf.Max(0f, s.hold);
        s.exp = Mathf.Max(0.1f, s.exp);
        return s;
    }

    private struct Mote { public float a, r, c, d, u, s; public Texture2D k; }
    private struct Streak { public float a, r, c, d, u; public bool k; }
    private struct Spark { public float a, v, s, l; }

    private Mote[] motes;
    private Streak[] streaks;
    private Spark[] sparks;
    private float flRot;

    private FinisherCanvas finaleCanvas;
    private Material canvasMat;
    private Texture2D moonTexA, moonTexB;
    private Color32[] moonBuf;
    private float moonOffA = -99f, moonOffB = -99f;
    private bool moonThinA, moonThinB;
    private readonly Vector2[] slashPts = new Vector2[6];
    private readonly Vector3[] streakPts = new Vector3[14];

    // 화면 전체 흔들림 (카메라 행렬을 그릴 때만 바꾼다)
    private float shakeAmp, shakeZoom = 1f;
    private Vector2 shakeOffset;
    private Camera shakenCam;
    private bool renderHooked;

    /// <summary>더하기 + 알파 2.2제곱 재질 (FinisherCanvas용).</summary>
    private Material CanvasMat
    {
        get
        {
            if (canvasMat != null) return canvasMat;
            canvasMat = MakeMat(BlendMode.SrcAlpha, BlendMode.One, 0f, false);
            if (canvasMat != null) canvasMat.SetFloat("_AlphaPow", 2.2f);
            return canvasMat;
        }
    }

    private static float Rnd(float a, float b) => Random.Range(a, b);
    private static float Clamp01(float x) => x < 0f ? 0f : x > 1f ? 1f : x; // 시안의 ease (자르기)
    private static float Sq(float x) => x * x;

    /// <summary>시안 seed(): 입자·빛 조각·불티를 새로 뽑는다.</summary>
    private void FinaleSeed(in Style st)
    {
        Texture2D pur = FinisherSprites.Glow(PUR), lav = FinisherSprites.Glow(LAV), blu = FinisherSprites.Glow(BLU);
        flRot = Rnd(-0.35f, 0.35f);
        motes = new Mote[Mathf.Max(0, st.motes)];
        for (int i = 0; i < motes.Length; i++)
            motes[i] = new Mote
            {
                a = Rnd(0f, 7f), r = Rnd(0.55f, 1.25f), c = Rnd(0.6f, 1.4f) * (Random.value < 0.5f ? -1f : 1f),
                d = st.kill ? Rnd(finaleMoteDelay.x, finaleMoteDelay.y) : Rnd(0f, 0.42f), u = Rnd(0.38f, 0.55f), s = Rnd(0.6f, 1.4f),
                k = Random.value < 0.3f ? pur : Random.value < 0.5f ? lav : blu
            };
        streaks = new Streak[Mathf.Max(0, st.streaks)];
        for (int i = 0; i < streaks.Length; i++)
            streaks[i] = new Streak
            {
                a = Rnd(0f, 7f), r = Rnd(0.6f, 1.2f), c = Rnd(0.4f, 1.1f) * (Random.value < 0.5f ? -1f : 1f),
                d = st.kill ? Rnd(finaleStreakDelay.x, finaleStreakDelay.y) : Rnd(0f, 0.4f), u = Rnd(0.4f, 0.55f), k = Random.value < 0.5f
            };
        sparks = new Spark[Mathf.Max(0, st.sparks)];
        for (int i = 0; i < sparks.Length; i++)
            sparks[i] = new Spark { a = Rnd(0f, 7f), v = Rnd(0.4f, 1.6f), s = Rnd(0.5f, 1.3f), l = Rnd(0.5f, 1f) };
    }

    // ───────────────────────── 순서 ─────────────────────────

    private IEnumerator FinaleSequence(Cast cast, Vector3 end, Grade grade)
    {
        Style st = MakeStyle(grade);
        Camera cam = Camera.main;
        float abs = st.abs, hold = st.hold, exp = st.exp;
        float total = abs + hold + exp;
        Material mat = CanvasMat;
        if (mat == null) yield break;

        FinaleSeed(st);
        CleanupFinale(); // 앞 쇄도의 연출이 아직 남아 있으면 끊는다
        var cv = new FinisherCanvas(mat, sortingLayer, sortingOrder + 4) { Center = end };
        finaleCanvas = cv;
        HookRender(true);

        if (st.freeze) HitStop.Freeze(abs + hold, st.freezeRamp);
        if (st.pullEnemies) foreach (Enemy e in cast.hits) SpawnKillEnemy(e, end, abs, hold, st.enemyPull);

        // 남색 어두움 (시안: 빨아들이기 dark·min(p·2, 1), 멈춤 dark, 폭발 dark·(1-q)²)
        float dark = st.dark;
        SpawnScreenRect("쇄도_어둠", cam, AlphaMat, -15, total, t =>
        {
            float a = t < abs ? dark * Mathf.Min(t / abs * 2f, 1f)
                    : t < abs + hold ? dark
                    : dark * Sq(1f - (t - abs - hold) / exp);
            return WithAlpha(FinaleVoid, LinearDark(a));
        });
        TickFx(); // 새로 만든 그림이 한 프레임 하얗게 보이지 않게 바로 한 번 맞춘다.

        float start = Time.unscaledTime;
        bool holdStarted = false, boomStarted = false;
        while (finaleCanvas == cv)
        {
            float t = Time.unscaledTime - start;
            if (t >= total) break;
            if (cam == null) cam = Camera.main;
            float H = cam != null && cam.orthographic ? cam.orthographicSize * 2f : 10f;
            float W = H * (cam != null ? cam.aspect : 16f / 9f);
            float px = H / Mathf.Max(1f, finaleMockupHeight);

            cv.Begin();
            if (t < abs) FinaleAbsorb(cv, st, t / abs, H, W, px);
            else if (t < abs + hold)
            {
                if (!holdStarted)
                {
                    holdStarted = true;
                    if (st.playerFlash) { SpawnPlayerFlash(hold); TickFx(); }
                }
                FinaleHold(cv, st, (t - abs) / hold, H, W);
            }
            else
            {
                if (!boomStarted)
                {
                    boomStarted = true;
                    if (cast.trailFadeAt < 0f) cast.trailFadeAt = Time.unscaledTime; // 대시 띠는 0.15초에 걸쳐 사라진다
                }
                Vector3 camPos = cam != null ? cam.transform.position : end;
                FinaleBoom(cv, st, (t - abs - hold) / exp, H, W, px, camPos.x - end.x, -(camPos.y - end.y));
            }
            cv.End();

            // 시안: bq < 0.3 동안 (1 - bq/0.3)^1.5 × H × 0.045 폭으로 매 프레임 무작위로 흔든다.
            float bq = (t - abs - hold) / exp;
            float span = Mathf.Max(0.01f, finaleShakeSpan);
            shakeAmp = bq >= 0f && bq < span && GameSettings.CameraShake ? Mathf.Pow(1f - bq / span, 1.5f) * H * finaleShake * st.r : 0f;
            shakeZoom = 1f + (Mathf.Max(1f, finaleShakeZoom) - 1f) * st.r;
            shakeOffset = new Vector2(Rnd(-1f, 1f), Rnd(-1f, 1f)) * shakeAmp;
            yield return null;
        }

        if (finaleCanvas == cv) CleanupFinale();
    }

    /// <summary>캔버스와 흔들림을 정리한다 (끝났을 때, 새 쇄도가 시작될 때, 꺼질 때).</summary>
    private void CleanupFinale()
    {
        shakeAmp = 0f;
        if (finaleCanvas != null) { finaleCanvas.Dispose(); finaleCanvas = null; }
    }

    private void DestroyFinaleAssets()
    {
        CleanupFinale();
        CleanupTrail();
        HookRender(false);
        DestroyMat(canvasMat);
        if (moonTexA != null) Destroy(moonTexA);
        if (moonTexB != null) Destroy(moonTexB);
    }

    // ───────────────────────── 빨아들이기 (시안 absorb, mode 3 + 달) ─────────────────────────

    private void FinaleAbsorb(FinisherCanvas cv, in Style st, float p, float H, float W, float px)
    {
        float R = H * 0.62f * st.r, ia = st.ia;
        // 번진 빛 고리 2개
        for (int k = 0; k < 2; k++)
        {
            float q = Clamp01(p * 1.05f - k * 0.2f);
            if (q <= 0f || q >= 1f) continue;
            float rr = R * 0.9f * (1f - q * q), s = Mathf.Sin(q * 3.14f);
            cv.Ring(0f, 0f, rr, 18f * px * st.thick, new Color32(150, 110, 255, 255), 0.18f * s * ia);
            cv.Ring(0f, 0f, rr, 2f * px * st.thick, new Color32(225, 210, 255, 255), 0.35f * s * ia);
        }

        FinaleStreaks(cv, st, p, R, H, px);

        // 둥근 빛 입자: 지금 자리 + 잔광 5개
        foreach (Mote m in motes)
        {
            float q = (p - m.d) / m.u;
            if (q <= 0f || q >= 1.02f) continue;
            for (int j = 5; j >= 0; j--)
            {
                float qq = Clamp01(q - j * 0.035f);
                if (qq <= 0f) continue;
                float e = qq * qq * qq, r = R * m.r * (1f - e), a = m.a + m.c * e;
                float sz = H * 0.045f * m.s * 0.6f * (1f - j * 0.13f) * st.thick;
                cv.Glow(m.k, Mathf.Cos(a) * r, Mathf.Sin(a) * r, sz, sz, (j > 0 ? 0.22f : 0.95f) * Mathf.Min(qq * 4f, 1f) * (1f - j / 7f) * ia);
            }
        }

        // 달 (막타만): 거의 투명한 보름달 → 진해지며 작아지고 초승달로
        if (st.kill && finaleMoon)
        {
            float mp = p * p;
            MoonAt(cv, 0, 0f, 0f, H * (0.62f - 0.32f * mp), 0.02f + 0.88f * p * p * p, 2f - 1.65f * mp, -0.5f, false);
        }

        // 가운데 빛
        float c = H * (0.04f + 0.16f * p * p) * st.r, pl = 1f + 0.08f * Mathf.Sin(p * 30f);
        cv.Glow(FinisherSprites.Glow(PUR), 0f, 0f, c * 2.6f * pl, c * 2.6f * pl, 0.55f * p * ia);
        cv.Glow(FinisherSprites.Glow(WHT), 0f, 0f, c * pl, c * pl, (0.4f + 0.6f * p) * ia);
        cv.Glow(FinisherSprites.Glow(LAV), 0f, 0f, W * 0.5f * p * p * st.r, H * 0.018f * st.thick, 0.8f * p * ia);
    }

    /// <summary>시안 drawStreaks: 가운데가 굵고 양 끝이 뾰족한 빛 조각 (번개 없음, 4겹).</summary>
    private void FinaleStreaks(FinisherCanvas cv, in Style st, float p, float R, float H, float px)
    {
        const int N = 14;
        const float Len = 0.38f;
        float unit = H / 500f * st.thick;
        for (int si = 0; si < streaks.Length; si++)
        {
            Streak s = streaks[si];
            float q = (p - s.d) / s.u;
            if (q <= 0f || q >= 1.1f) continue;
            float fade = Mathf.Min(q * 3f, 1f) * (q > 1f ? Mathf.Max(0f, 1f - (q - 1f) * 10f) : 1f) * st.ia;
            if (fade <= 0f) continue;
            for (int i = 0; i < N; i++)
            {
                float qq = Clamp01(q - Len * (1f - i / (float)(N - 1)));
                float e = qq * qq * qq, r = R * s.r * (1f - e), a = s.a + s.c * 0.18f * e;
                streakPts[i] = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, r);
            }
            for (int pass = 0; pass < 4; pass++)
            {
                float wd; Color32 col; float al;
                switch (pass)
                {
                    case 0: wd = 20f; col = s.k ? new Color32(140, 95, 255, 255) : new Color32(105, 115, 255, 255); al = 0.07f; break;
                    case 1: wd = 8f; col = s.k ? new Color32(170, 120, 255, 255) : new Color32(130, 140, 255, 255); al = 0.18f; break;
                    case 2: wd = 2.6f; col = new Color32(215, 195, 255, 255); al = 0.55f; break;
                    default: wd = 1f; col = new Color32(255, 250, 255, 255); al = 0.9f; break;
                }
                for (int i = 1; i < N; i++)
                {
                    if (streakPts[i].z < px && streakPts[i - 1].z < px) continue;
                    float tp = (i - 0.5f) / (N - 1);
                    float pf = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Min(1f, tp * 1.1f)), 0.8f);
                    cv.Line(streakPts[i - 1].x, streakPts[i - 1].y, streakPts[i].x, streakPts[i].y,
                        wd * (0.15f + pf) * unit, col, al * fade * pf);
                }
            }
        }
    }

    // ───────────────────────── 멈춤 (시안 hold) ─────────────────────────

    private void FinaleHold(FinisherCanvas cv, in Style st, float q, float H, float W)
    {
        float c = H * 0.2f * (1f - 0.35f * q) * st.r;
        cv.Glow(FinisherSprites.Glow(PUR), 0f, 0f, c * 2.6f, c * 2.6f, 0.6f * st.ia);
        cv.Glow(FinisherSprites.Glow(WHT), 0f, 0f, c, c, st.ia);
        if (st.kill && finaleMoon) MoonAt(cv, 0, 0f, 0f, H * 0.3f, 0.9f, 0.35f, -0.5f, false);
        cv.Glow(FinisherSprites.Glow(LAV), 0f, 0f, W * 0.5f * (1f - 0.4f * q) * st.r, H * 0.018f * st.thick, 0.8f * st.ia);
    }

    // ───────────────────────── 폭발 (시안 boom) ─────────────────────────

    /// <param name="sx">화면 가운데의 시안 좌표 x (가운데 = 폭발 자리)</param>
    /// <param name="sy">화면 가운데의 시안 좌표 y (아래로 +)</param>
    private void FinaleBoom(FinisherCanvas cv, in Style st, float q, float H, float W, float px, float sx, float sy)
    {
        float f = 1f - q, ia = st.ia, S = H * st.r;
        // 화면 섬광 (흔들려도 비지 않게 크게)
        float fl = Mathf.Max(0f, 1f - q * 7f);
        cv.Rect(sx, sy, W * 1.3f, H * 1.3f, FinaleFlash, 0.55f * fl * st.r);

        float o = 1f - Mathf.Pow(1f - Clamp01(q * 3f), 3f);
        cv.Glow(FinisherSprites.Glow(PUR), 0f, 0f, S * 1.3f * o, S * 1.3f * o, 0.8f * f * f * ia);
        cv.Glow(FinisherSprites.Glow(WHT), 0f, 0f, S * 0.35f * o, S * 0.35f * o, f * f * f * ia);

        // 칼날 가로선은 화면 끝까지 (세기와 상관없이), 두께·번짐만 줄인다.
        FinaleSlash(cv, st, q, 0f, 0f, false, H, W, px);
        FinaleSlash(cv, st, q - 0.025f, 0f, H * 0.016f * st.thick, true, H, W, px);

        if (st.kill && finaleMoon)
        {
            float m = Clamp01(q / 0.35f);
            MoonAt(cv, 0, 0f, 0f, H * (0.5f + 0.9f * (1f - Mathf.Pow(1f - m, 3f))), Mathf.Max(0f, 1f - m) * 0.95f, 0.22f, -0.5f + 1.1f * m, true);
            MoonAt(cv, 1, 0f, 0f, H * (0.35f + 0.6f * m), Mathf.Max(0f, 1f - Clamp01(q / 0.25f)) * 0.5f, 0.3f, 0.9f - 0.8f * m, true);
        }

        Star(cv, 0f, 0f, S * 0.45f * o, f * f * ia, 0f, FinisherSprites.Glow(LAV));
        Star(cv, 0f, 0f, S * 0.28f * o, 0.7f * f * f * ia, Mathf.PI / 4f, FinisherSprites.Glow(PUR));

        // 보라 섬광 그림 (막타만)
        Sprite fl2 = st.kill && palette != null ? palette.killFlash : null;
        if (fl2 != null && fl2.texture != null)
        {
            float frame = H * finaleFlashSize * (0.85f + 0.15f * o);
            float hgt = frame * fl2.rect.height / Mathf.Max(1f, finaleFlashSourceHeight);
            float wid = hgt * fl2.rect.width / Mathf.Max(1f, fl2.rect.height);
            float fa = q < 0.03f ? q / 0.03f : Mathf.Max(0f, 1f - (q - 0.03f) / 0.25f);
            cv.Glow(fl2.texture, 0f, 0f, wid, hgt, fa * 1.1f, flRot);
        }

        // 충격파 고리 2개
        for (int k = 0; k < 2; k++)
        {
            float s = Clamp01(q * 1.6f - k * 0.12f);
            if (s <= 0f || s >= 1f) continue;
            float rr = S * (0.08f + 0.5f * (1f - Mathf.Pow(1f - s, 3f)));
            cv.Ring(0f, 0f, rr, (14f * (1f - s) + 2f) * px * st.thick, new Color32(160, 120, 255, 255), 0.25f * (1f - s) * ia);
            cv.Ring(0f, 0f, rr, 1.5f * px * st.thick, new Color32(235, 225, 255, 255), 0.6f * (1f - s) * ia);
        }

        // 불티
        Texture2D lav = FinisherSprites.Glow(LAV), wht = FinisherSprites.Glow(WHT);
        foreach (Spark s in sparks)
        {
            float life = Clamp01(q / s.l);
            if (life >= 1f) continue;
            float d = S * 0.6f * s.v * (1f - Mathf.Pow(1f - life, 2.2f));
            float x = Mathf.Cos(s.a) * d, y = Mathf.Sin(s.a) * d, len = H * 0.06f * s.s * (1f - life) * st.thick;
            cv.Glow(lav, x, y, len, H * 0.008f * s.s * st.thick, (1f - life) * ia, s.a);
            cv.Glow(wht, x, y, H * 0.012f * st.thick, H * 0.012f * st.thick, 0.8f * (1f - life) * ia);
        }
    }

    /// <summary>시안 slash: 칼날처럼 끝이 뾰족한 흰 가로선. 폭발의 8% 동안 왼쪽에서 오른쪽 끝까지 그어진다.</summary>
    private void FinaleSlash(FinisherCanvas cv, in Style st, float q, float cx, float cy, bool echo, float H, float W, float px)
    {
        if (q <= 0f) return;
        float L = W * 1.35f, w = Clamp01(q / 0.08f), th = Mathf.Max(0f, 1f - q / (echo ? 0.3f : 0.45f));
        if (th <= 0f) return;
        const float Rot = -0.06f;
        float cs = Mathf.Cos(Rot), sn = Mathf.Sin(Rot), T = H * st.thick, ia = st.ia;
        float x0 = -L / 2f, x1 = x0 + L * w, mid = (x0 + x1) / 2f, len = x1 - x0;
        // 돌린 좌표계에서 (lx, 0) → 캔버스 좌표
        float Mx(float lx) => cx + lx * cs;
        float My(float lx) => cy + lx * sn;
        cv.Glow(FinisherSprites.Glow(PUR), Mx(mid), My(mid), len * 1.1f, T * 0.09f * th, (echo ? 0.25f : 0.5f) * th * ia, Rot);
        cv.Glow(FinisherSprites.Glow(LAV), Mx(mid), My(mid), len * 1.05f, T * 0.035f * th, (echo ? 0.4f : 0.9f) * th * ia, Rot);
        float h = Mathf.Max(0.8f * px, T * (echo ? 0.0025f : 0.006f) * th);
        slashPts[0] = new Vector2(x0, 0f);
        slashPts[1] = new Vector2(x0 + len * 0.08f, -h);
        slashPts[2] = new Vector2(x1 - len * 0.04f, -h * 0.6f);
        slashPts[3] = new Vector2(x1, 0f);
        slashPts[4] = new Vector2(x1 - len * 0.04f, h * 0.6f);
        slashPts[5] = new Vector2(x0 + len * 0.08f, h);
        cv.Poly(slashPts, cx, cy, Rot, Color.white, th);
        if (w < 1f) cv.Glow(FinisherSprites.Glow(WHT), Mx(x1), My(x1), T * 0.18f, T * 0.05f, ia, Rot);
    }

    /// <summary>시안 star: 가로·세로로 긴 빛 + 가운데 흰 빛.</summary>
    private static void Star(FinisherCanvas cv, float x, float y, float r, float a, float rot, Texture2D tex)
    {
        cv.Glow(tex, x, y, r * 2.2f, r * 0.12f, a, rot);
        cv.Glow(tex, x, y, r * 0.12f, r * 2.2f, a, rot);
        cv.Glow(FinisherSprites.Glow(WHT), x, y, r * 0.5f, r * 0.5f, a);
    }

    /// <summary>시안 moonAt: 보라 후광 + 초승달 그림 (slot마다 그림 한 장). 막타 전용.</summary>
    private void MoonAt(FinisherCanvas cv, int slot, float x, float y, float size, float a, float off, float rot, bool thin)
    {
        if (a <= 0f) return;
        cv.Glow(FinisherSprites.Glow(PUR), x, y, size * 1.6f, size * 1.6f, a * 0.35f);
        if (moonBuf == null) moonBuf = FinisherSprites.NewCrescentBuffer();
        Texture2D tex;
        if (slot == 0)
        {
            if (moonTexA == null) { moonTexA = FinisherSprites.NewCrescentTexture(); moonTexA.name = "막타_달A"; moonOffA = -99f; }
            if (Mathf.Abs(moonOffA - off) > 0.002f || moonThinA != thin) { FinisherSprites.DrawCrescent(moonTexA, moonBuf, off, thin); moonOffA = off; moonThinA = thin; }
            tex = moonTexA;
        }
        else
        {
            if (moonTexB == null) { moonTexB = FinisherSprites.NewCrescentTexture(); moonTexB.name = "막타_달B"; moonOffB = -99f; }
            if (Mathf.Abs(moonOffB - off) > 0.002f || moonThinB != thin) { FinisherSprites.DrawCrescent(moonTexB, moonBuf, off, thin); moonOffB = off; moonThinB = thin; }
            tex = moonTexB;
        }
        cv.Glow(tex, x, y, size, size, Mathf.Min(a, 1f), rot);
    }

    // ───────────────────────── 화면 전체 흔들림 ─────────────────────────
    // 카메라 위치(Cinemachine)를 옮기면 카메라를 따라다니는 배경은 덜 흔들린다.
    // 시안처럼 배경까지 통째로 흔들리게, 메인 카메라를 그리기 직전에만 보기 행렬을 밀고 살짝 키운 뒤, 다 그리면 되돌린다.

    private void HookRender(bool on)
    {
        if (on == renderHooked) return;
        renderHooked = on;
        if (on)
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCameraShake;
            RenderPipelineManager.endCameraRendering += OnEndCameraShake;
        }
        else
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraShake;
            RenderPipelineManager.endCameraRendering -= OnEndCameraShake;
            if (shakenCam != null) { shakenCam.ResetWorldToCameraMatrix(); shakenCam = null; }
        }
    }

    private void OnBeginCameraShake(ScriptableRenderContext ctx, Camera cam)
    {
        if (shakeAmp <= 0f || cam == null || cam.cameraType != CameraType.Game || cam != Camera.main) return;
        cam.ResetWorldToCameraMatrix();
        Matrix4x4 view = cam.worldToCameraMatrix;
        float z = Mathf.Max(1f, shakeZoom);
        cam.worldToCameraMatrix = Matrix4x4.Scale(new Vector3(z, z, 1f)) * Matrix4x4.Translate(new Vector3(shakeOffset.x, shakeOffset.y, 0f)) * view;
        shakenCam = cam;
    }

    private void OnEndCameraShake(ScriptableRenderContext ctx, Camera cam)
    {
        if (cam == null || cam != shakenCam) return;
        cam.ResetWorldToCameraMatrix();
        shakenCam = null;
    }
}
