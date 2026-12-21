using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using ProjectLx.PlayerRuntime;

/// <summary>
/// 가람 추격 구간 (그레이박스). 맵1~2처럼 가람에게 쫓기는 곳에 놓는다.
///
/// 놓는 법: 빈 오브젝트에 붙이면 BoxCollider2D(트리거)가 같이 붙는다.
///   - 플레이어가 그 상자에 들어오면 등 뒤에서 가람이 나타나 쫓아온다.
///   - endPoint를 지나면 가람이 흩어지며 추격이 끝난다.
///   - 잡히면 히트스탑·흔들림·암전 뒤 respawnPoint로 돌아가 다시 쫓긴다.
///
/// 가람은 플레이어가 지나간 길(발자국)을 그대로 따라온다. 그래서 발판·계단·점프 구간도
/// 지형 계산 없이 따라온다. 멀면 빨라지고 가까우면 느려져서 늘 등 뒤에 붙어 있다.
///
/// 씬·프리팹·플레이어 코드는 고치지 않는다. 입력은 Player 액션 맵을 잠깐 끄는 것으로만 막는다.
/// </summary>
[RequireComponent(typeof(BoxCollider2D))]
public class GaramChaseSection : MonoBehaviour
{
    public const string RemovedStoryScene = "Test_F01_Story";
    [Header("구간")]
    [Tooltip("플레이어가 이 지점(x)을 지나면 추격이 끝난다. 비우면 끝나지 않는다.")]
    [SerializeField] private Transform endPoint;
    [Tooltip("잡혔을 때 돌아갈 곳. 비우면 이 오브젝트 위치.")]
    [SerializeField] private Transform respawnPoint;
    [Tooltip("오른쪽으로 도망가는 구간이면 켠다. 끄면 왼쪽으로 도망간다.")]
    [SerializeField] private bool runToRight = true;
    [Tooltip("한 번 끝낸 구간을 다시 띄우지 않으려면 이름을 적는다 (RunState 플래그). 비우면 씬에 올 때마다 다시 시작한다.")]
    [SerializeField] private string onceFlag = "";

    [Header("가람")]
    [Tooltip("시작할 때 플레이어 등 뒤 몇 칸에서 나타나는지.")]
    [SerializeField, Min(1f)] private float spawnBehind = 7f;
    [Tooltip("이 거리 안으로 들어오면 잡힌다.")]
    [SerializeField, Min(0.2f)] private float catchRadius = 0.9f;
    [Tooltip("플레이어 달리기 속도는 10이다. 가까울 때는 이보다 느려야 도망칠 수 있다.")]
    [SerializeField, Min(0f)] private float nearSpeed = 8.6f;
    [SerializeField, Min(0f)] private float midSpeed = 10.5f;
    [SerializeField, Min(0f)] private float farSpeed = 15f;
    [Tooltip("이보다 가까우면 nearSpeed.")]
    [SerializeField, Min(0f)] private float nearDistance = 4f;
    [Tooltip("이보다 멀면 farSpeed.")]
    [SerializeField, Min(0f)] private float farDistance = 10f;
    [Tooltip("시작하거나 되돌아간 뒤 가람이 출발하기까지 기다리는 시간 (초).")]
    [SerializeField, Min(0f)] private float startDelay = 0.8f;

    [Header("잡혔을 때")]
    [SerializeField, Min(0f)] private float catchHitStop = 0.18f;
    [SerializeField, Min(0f)] private float catchRampUp = 0.12f;
    [SerializeField, Min(0f)] private float fadeOutTime = 0.25f;
    [SerializeField, Min(0f)] private float holdBlackTime = 0.3f;
    [SerializeField, Min(0f)] private float fadeInTime = 0.35f;

    private const string FlagPrefix = "chase.";

    private static readonly List<GaramChaseSection> sections = new List<GaramChaseSection>();

    private PlayerActor player;
    private IPlayerHealth health;
    private InputActionMap playerMap;
    private GaramGreybox garam;
    private Image black;
    private bool running;
    private bool finished;
    private bool catching;
    private bool locked;

    public bool IsRunning => running;

    /// <summary>앞 연출(GaramFirstMeeting)이 끝날 때까지 상자에 들어와도 시작하지 않는다.</summary>
    public bool HeldForIntro { get; set; }

    private float Back => runToRight ? 1f : -1f;

    private void Reset()
    {
        BoxCollider2D box = GetComponent<BoxCollider2D>();
        box.isTrigger = true;
        box.size = new Vector2(2f, 4f);
    }

    private void Awake()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;
        if (gameObject.scene.name == RemovedStoryScene)
        {
            finished = true;
            enabled = false;
            return;
        }
        if (!string.IsNullOrEmpty(onceFlag) && RunState.Current != null && RunState.Current.HasFlag(FlagPrefix + onceFlag))
            finished = true;
    }

    private void OnEnable()
    {
        if (!sections.Contains(this)) sections.Add(this);
    }

    /// <summary>쫓기는 중인 구간을 모두 끝낸다 (GaramChaseEndZone이 부른다). 잡히는 중이면 건드리지 않는다.</summary>
    public static void EndAllRunning()
    {
        foreach (GaramChaseSection s in sections.ToArray())
            if (s != null && s.running && !s.catching) s.End(true);
    }

    private void OnDisable()
    {
        sections.Remove(this);
        StopAllCoroutines();
        catching = false;
        if (locked) SetLocked(false);
        SetBlack(0f);
        if (garam != null) Destroy(garam.gameObject);
        garam = null;
        running = false;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (running || finished || HeldForIntro) return;
        PlayerActor p = other.GetComponentInParent<PlayerActor>();
        if (p == null) return;
        Begin(p);
    }

    /// <summary>추격을 시작한다. 보통은 상자에 들어오면 저절로, 앞 연출이 있으면 연출 끝에 부른다.</summary>
    public void Begin(PlayerActor p)
    {
        if (running || finished || p == null) return;
        player = p;
        health = p.Health;
        PlayerInput input = p.GetComponent<PlayerInput>();
        playerMap = input != null && input.actions != null ? input.actions.FindActionMap("Player", false) : null;

        SpriteRenderer psr = p.sr;
        int layer = psr != null ? psr.sortingLayerID : 0;
        int order = psr != null ? psr.sortingOrder - 1 : 0;

        Vector3 pp = p.transform.position;
        garam = GaramGreybox.Create(new Vector2(pp.x - Back * spawnBehind, pp.y), pp.z, layer, order);
        garam.Configure(nearSpeed, midSpeed, farSpeed, nearDistance, farDistance);
        garam.Begin(p.transform, startDelay);
        running = true;
    }

    private void Update()
    {
        if (!running || catching) return;
        if (player == null || garam == null) { End(false); return; }
        if (health != null && health.IsDead) { End(false); return; }

        Vector2 pp = player.transform.position;
        if (endPoint != null && (runToRight ? pp.x >= endPoint.position.x : pp.x <= endPoint.position.x))
        {
            End(true);
            return;
        }

        if (garam.Ready && !SceneFader.IsTransitioning && Vector2.Distance(garam.Position, pp) <= catchRadius)
            StartCoroutine(Caught());
    }

    private IEnumerator Caught()
    {
        catching = true;
        SetLocked(true);
        garam.Hold();
        garam.Strike();
        HitStop.Freeze(catchHitStop, catchRampUp);
        CameraShake.Shake(CameraShake.Medium);
        yield return new WaitForSecondsRealtime(catchHitStop + catchRampUp);

        EnsureOverlay();
        yield return Fade(0f, 1f, fadeOutTime);

        Vector2 rp = respawnPoint != null ? (Vector2)respawnPoint.position : (Vector2)transform.position;
        if (player != null)
        {
            player.transform.position = new Vector3(rp.x, rp.y, player.transform.position.z);
            if (player.rb != null)
            {
                player.rb.position = rp;
                player.rb.linearVelocity = Vector2.zero;
            }
        }
        if (garam != null) garam.ResetTo(new Vector2(rp.x - Back * spawnBehind, rp.y));

        yield return new WaitForSecondsRealtime(holdBlackTime);
        yield return Fade(1f, 0f, fadeInTime);

        SetLocked(false);
        if (garam != null && player != null) garam.Begin(player.transform, startDelay);
        catching = false;
    }

    private void End(bool done)
    {
        running = false;
        if (done)
        {
            finished = true;
            if (!string.IsNullOrEmpty(onceFlag) && RunState.Current != null) RunState.Current.SetFlag(FlagPrefix + onceFlag);
        }
        if (garam != null) garam.Vanish(0.8f);
        garam = null;
    }

    // ── 입력 잠그기 (Act1Opening과 같은 방식) ──

    private void SetLocked(bool value)
    {
        locked = value;
        if (player != null)
        {
            player.moveInput = Vector2.zero;
            player.ClearBufferedActionInputs();
            if (player.rb != null) player.rb.linearVelocity = new Vector2(0f, player.rb.linearVelocity.y);
        }
        if (playerMap == null) return;

        if (value) playerMap.Disable();
        else if (UIManager.Instance != null) UIManager.Instance.RefreshInputBlock();   // 창이 떠 있으면 계속 막힌다
        else playerMap.Enable();
    }

    // ── 암전 ──

    private void EnsureOverlay()
    {
        if (black != null) return;
        GameObject root = new GameObject("GaramChase_Overlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        root.transform.SetParent(transform, false);
        Canvas c = root.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 480;   // 획득 알림(500)·대화창(505) 아래

        GameObject go = new GameObject("Black", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(root.transform, false);
        black = go.GetComponent<Image>();
        black.color = new Color(0f, 0f, 0f, 0f);
        black.raycastTarget = false;
        RectTransform r = black.rectTransform;
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = new Vector2(-60f, -60f);
        r.offsetMax = new Vector2(60f, 60f);
    }

    private IEnumerator Fade(float from, float to, float time)
    {
        if (black == null) yield break;
        for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
        {
            SetBlack(Mathf.Lerp(from, to, t / time));
            yield return null;
        }
        SetBlack(to);
    }

    private void SetBlack(float a)
    {
        if (black == null) return;
        Color c = black.color;
        c.a = a;
        black.color = c;
    }

    private void OnDrawGizmos()
    {
        BoxCollider2D box = GetComponent<BoxCollider2D>();
        Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.8f);
        if (box != null) Gizmos.DrawWireCube(transform.TransformPoint(box.offset), Vector3.Scale(box.size, transform.lossyScale));

        if (endPoint != null)
        {
            Gizmos.color = new Color(0.3f, 1f, 0.4f, 0.9f);
            Vector3 e = endPoint.position;
            Gizmos.DrawLine(e + Vector3.down * 6f, e + Vector3.up * 6f);
        }

        Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.9f);
        Gizmos.DrawWireSphere(respawnPoint != null ? respawnPoint.position : transform.position, 0.4f);
    }
}

/// <summary>
/// 추격 가람. 플레이어가 지나간 길을 따라온다.
/// Resources/Story/GaramChaseLook 이 있으면 가람 그림(걷기, 잡을 때 공격)으로 보이고,
/// 없으면 그레이박스(검은 상자와 붉은 눈)로 보인다.
/// </summary>
public class GaramGreybox : MonoBehaviour
{
    private const float SampleInterval = 0.05f;
    private const float MinStep = 0.12f;
    private const float Width = 0.9f;
    private const float Height = 2.1f;

    private static readonly Color BodyColor = new Color(0.05f, 0.05f, 0.07f, 0.92f);
    private static readonly Color StrikeColor = new Color(0.75f, 0.12f, 0.1f, 0.95f);
    private static readonly Color EyeColor = new Color(1f, 0.22f, 0.16f, 1f);
    private static Sprite white;
    private static Material unlit;

    private readonly Queue<Vector2> trail = new Queue<Vector2>();
    private Transform target;
    private SpriteRenderer body;
    private SpriteRenderer[] eyeRenderers;
    private Transform eyes;
    private float near = 8.6f, mid = 10.5f, far = 15f, nearDist = 4f, farDist = 10f;
    private float sampleTimer, waitTimer, strike, alpha = 1f;
    private Vector2 lastSample;
    private bool moving;

    // 그림 모드 (look이 있을 때)
    private GaramChaseLook look;
    private float strideTravel;
    private int walkIndex;
    private float strikeElapsed = -1f;

    public bool Ready => moving && waitTimer <= 0f;
    public Vector2 Position => transform.position;

#if UNITY_EDITOR
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        white = null;
        unlit = null;
    }
#endif

    public static GaramGreybox Create(Vector2 pos, float z, int layer, int order)
    {
        GaramChaseLook look = GaramChaseLook.Load();
        if (look != null && look.IsValid)
        {
            GameObject a = new GameObject("Garam_Chaser");
            a.transform.position = new Vector3(pos.x, pos.y, z);
            GaramGreybox ga = a.AddComponent<GaramGreybox>();
            ga.look = look;
            ga.body = NewArt("Body", a.transform, look.walkFrames[0], layer, order);
            return ga;
        }

        GameObject go = new GameObject("Garam_Greybox");
        go.transform.position = new Vector3(pos.x, pos.y, z);
        GaramGreybox g = go.AddComponent<GaramGreybox>();
        g.body = NewBox("Body", go.transform, Vector2.zero, new Vector2(Width, Height), BodyColor, layer, order);

        GameObject e = new GameObject("Eyes");
        e.transform.SetParent(go.transform, false);
        e.transform.localPosition = new Vector3(0f, Height * 0.32f, 0f);
        g.eyes = e.transform;
        g.eyeRenderers = new[]
        {
            NewBox("EyeL", e.transform, new Vector2(0.06f, 0f), new Vector2(0.12f, 0.07f), EyeColor, layer, order + 1),
            NewBox("EyeR", e.transform, new Vector2(0.26f, 0f), new Vector2(0.12f, 0.07f), EyeColor, layer, order + 1),
        };
        return g;
    }

    public void Configure(float nearSpeed, float midSpeed, float farSpeed, float nearDistance, float farDistance)
    {
        near = nearSpeed;
        mid = midSpeed;
        far = farSpeed;
        nearDist = nearDistance;
        farDist = Mathf.Max(nearDistance, farDistance);
    }

    /// <summary>쫓기 시작한다. delay 동안은 길만 기억하고 움직이지 않는다.</summary>
    public void Begin(Transform t, float delay)
    {
        target = t;
        trail.Clear();
        lastSample = t.position;
        trail.Enqueue(lastSample);
        sampleTimer = 0f;
        waitTimer = delay;
        moving = true;

        if (look != null)
        {
            // 플레이어 기준점에서 발밑까지 내려 그린다 (가람은 플레이어 기준점이 지나간 길을 따라온다).
            body.transform.localPosition = new Vector3(0f, FeetOffset(t), 0f);
            strikeElapsed = -1f;
            strideTravel = 0f;
            walkIndex = 0;
            body.sprite = look.walkFrames[0];
        }
    }

    private static float FeetOffset(Transform t)
    {
        foreach (Collider2D c in t.GetComponentsInChildren<Collider2D>())
            if (c.enabled && !c.isTrigger) return c.bounds.min.y - t.position.y;
        return 0f;
    }

    public void Hold() => moving = false;

    public void ResetTo(Vector2 pos)
    {
        transform.position = new Vector3(pos.x, pos.y, transform.position.z);
        trail.Clear();
    }

    /// <summary>베는 순간: 그림이면 공격 그림을 한 번 보여 주고, 상자면 붉게 번쩍이며 키가 커진다.</summary>
    public void Strike()
    {
        strike = 1f;
        if (look != null && look.strikeFrames != null && look.strikeFrames.Length > 0) strikeElapsed = 0f;
    }

    /// <summary>그을음처럼 옆으로 퍼지며 사라진다.</summary>
    public void Vanish(float time)
    {
        moving = false;
        StartCoroutine(VanishRoutine(Mathf.Max(0.01f, time)));
    }

    private IEnumerator VanishRoutine(float time)
    {
        Vector3 s = transform.localScale;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float k = t / time;
            alpha = 1f - k;
            transform.localScale = new Vector3(s.x * (1f + k * 0.6f), s.y * (1f - k * 0.3f), s.z);
            yield return null;
        }
        Destroy(gameObject);
    }

    private void Update()
    {
        if (strike > 0f) strike = Mathf.Max(0f, strike - Time.unscaledDeltaTime * 2.5f);
        ApplyLook();

        float dt = Time.deltaTime;
        if (!moving || target == null || dt <= 0f) return;

        // 플레이어가 지나간 길을 적어 둔다 (기다리는 동안에도)
        sampleTimer -= dt;
        if (sampleTimer <= 0f)
        {
            sampleTimer = SampleInterval;
            Vector2 p = target.position;
            if ((p - lastSample).sqrMagnitude >= MinStep * MinStep)
            {
                trail.Enqueue(p);
                lastSample = p;
            }
        }

        if (waitTimer > 0f)
        {
            waitTimer -= dt;
            return;
        }

        Vector2 pos = transform.position;
        Vector2 goal = target.position;
        float d = Vector2.Distance(pos, goal);
        float speed = d > farDist ? far : d > nearDist ? mid : near;
        float step = speed * dt;

        while (step > 0f && trail.Count > 0)
        {
            Vector2 next = trail.Peek();
            float seg = Vector2.Distance(pos, next);
            if (seg <= step)
            {
                pos = next;
                step -= seg;
                trail.Dequeue();
            }
            else
            {
                pos = Vector2.MoveTowards(pos, next, step);
                step = 0f;
            }
        }
        if (step > 0f) pos = Vector2.MoveTowards(pos, goal, step);

        float dx = goal.x - pos.x;
        if (Mathf.Abs(dx) > 0.05f)
        {
            if (eyes != null) eyes.localScale = new Vector3(Mathf.Sign(dx), 1f, 1f);
            if (look != null) body.flipX = look.facesRight ? dx < 0f : dx > 0f;
        }
        if (look != null && strikeElapsed < 0f) StepWalk(Vector2.Distance(transform.position, pos));
        transform.position = new Vector3(pos.x, pos.y, transform.position.z);
    }

    // 움직인 거리만큼 걷기 그림을 넘긴다. 서 있으면 첫 장.
    private void StepWalk(float travelled)
    {
        Sprite[] f = look.walkFrames;
        if (travelled <= 0.0001f) return;
        strideTravel += travelled;
        while (strideTravel >= look.strideLength)
        {
            strideTravel -= look.strideLength;
            walkIndex = (walkIndex + 1) % f.Length;
        }
        body.sprite = f[walkIndex];
    }

    private void ApplyLook()
    {
        if (body == null) return;
        if (look != null)
        {
            // 공격 그림: 히트스탑(시간 멈춤) 중에도 흐르도록 실제 시간으로 넘기고 마지막 장에서 멈춘다.
            if (strikeElapsed >= 0f)
            {
                Sprite[] s = look.strikeFrames;
                strikeElapsed += Time.unscaledDeltaTime;
                int i = Mathf.Min(s.Length - 1, (int)(strikeElapsed / look.strikeFrameTime));
                if (s[i] != null) body.sprite = s[i];
            }
            Color tint = Color.Lerp(Color.white, look.strikeTint, strike);
            tint.a *= alpha;
            body.color = tint;
            return;
        }
        Color c = Color.Lerp(BodyColor, StrikeColor, strike);
        c.a *= alpha;
        body.color = c;
        body.transform.localScale = new Vector3(Width, Height * (1f + 0.12f * strike), 1f);

        if (eyeRenderers == null) return;
        foreach (SpriteRenderer e in eyeRenderers)
        {
            if (e == null) continue;
            Color ec = EyeColor;
            ec.a *= alpha;
            e.color = ec;
        }
    }

    private static SpriteRenderer NewBox(string name, Transform parent, Vector2 local, Vector2 size, Color color, int layer, int order)
    {
        if (white == null)
        {
            Texture2D tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            Color32[] px = new Color32[16];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
            tex.SetPixels32(px);
            tex.filterMode = FilterMode.Point;
            tex.Apply();
            white = Sprite.Create(tex, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f), 4f);
        }
        EnsureUnlit();

        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = local;
        go.transform.localScale = new Vector3(size.x, size.y, 1f);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = white;
        sr.color = color;
        if (unlit != null) sr.sharedMaterial = unlit;
        sr.sortingLayerID = layer;
        sr.sortingOrder = order;
        return sr;
    }

    private static SpriteRenderer NewArt(string name, Transform parent, Sprite sprite, int layer, int order)
    {
        EnsureUnlit();
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        if (unlit != null) sr.sharedMaterial = unlit;
        sr.sortingLayerID = layer;
        sr.sortingOrder = order;
        return sr;
    }

    private static void EnsureUnlit()
    {
        if (unlit != null) return;
        // 어두운 맵에서도 보이도록 빛을 안 받는 재질을 쓴다. 못 찾으면 기본 재질 그대로.
        Shader s = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (s != null) unlit = new Material(s);
    }
}
