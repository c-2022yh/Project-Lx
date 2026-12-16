using ProjectLx.PlayerRuntime;
using UnityEngine;

/// <summary>
/// 유인 잡몹. 정해진 높이(hoverY)에 떠서, 플레이어가 반경 안에 들어오면 천천히 플레이어 쪽(가로)으로 다가오며 느린 물방울을 쏜다.
/// 머리(top: 위에서만 밟히는 발판)를 밟고 설 수 있어서, 혼자서는 닿지 않는 높이로 가는 발판이 된다.
/// 플레이어가 머리 위에 서 있으면 멈추고 쏘지 않는다 (stopWhenRidden).
/// 구성: Rigidbody2D(Kinematic) + 그림 + top(Ground 레이어 BoxCollider2D + PlatformEffector2D) + 쏘는 자리 + 꺼 둔 물방울 원본(TrapArrow).
/// 높이·다니는 범위는 "씬에 놓인 자리" 기준이다. 복사해서 다른 곳에 놓아도 그 자리에서 뜬다.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class LureFloater : MonoBehaviour
{
    [Header("움직임 (놓인 자리 기준)")]
    [Tooltip("놓인 자리에서 왼쪽으로 다닐 수 있는 거리 (칸)")]
    [Min(0f)] public float leftReach = 11.5f;
    [Tooltip("놓인 자리에서 오른쪽으로 다닐 수 있는 거리 (칸)")]
    [Min(0f)] public float rightReach = 10.5f;
    [Tooltip("플레이어를 알아채는 반경 (칸)")]
    [Min(0f)] public float noticeRadius = 16f;
    [Tooltip("다가오는 빠르기 (칸/초)")]
    [Min(0f)] public float speed = 2.2f;
    [Tooltip("위아래로 둥실거리는 높이 · 주기")]
    public float bobHeight = 0.15f;
    [Min(0.1f)] public float bobPeriod = 2.2f;
    [Tooltip("해파리 박자 (JellyPulse). 있으면 위의 둥실거림 대신 이 박자의 솟고 가라앉기를 쓴다. 비우면 자식에서 찾는다")]
    public JellyPulse pulse;

    [Header("태우기")]
    [Tooltip("밟고 서는 면 (위에서만 밟힘)")]
    public Collider2D top;
    [Tooltip("몸 그림. 비우면 자식 중 물방울 원본이 아닌 첫 그림을 쓴다")]
    public SpriteRenderer bodyArt;
    [Tooltip("시작할 때 밟는 면을 몸 그림 윗변에 맞춘다 (그림을 옮겨도 그림 위를 밟게)")]
    public bool fitTopToArt = true;
    [Tooltip("밟는 면 폭 = 그림에서 칠해진 폭 × 이 값")]
    [Range(0.3f, 1f)] public float topWidthRatio = 0.85f;
    [Tooltip("발이 그림 윗변보다 이만큼 파묻혀 보이게 (칸)")]
    [Min(0f)] public float sinkIntoArt = 0.05f;
    [Tooltip("머리 위에 서 있으면 멈추고 쏘지 않는다")]
    public bool stopWhenRidden = true;

    [Header("공격")]
    public TrapArrow shotTemplate;
    public Transform muzzle;
    [Tooltip("쏘기 전에 깜빡이는 표시 (없어도 됨)")]
    public SpriteRenderer aimMark;
    [Min(0.1f)] public float shotInterval = 2.6f;
    [Min(0f)] public float aimSeconds = 0.5f;
    [Min(0.1f)] public float shotSpeed = 5f;
    [Min(0f)] public float shotDamage = 10f;
    [Min(1f)] public float shotRange = 22f;
    [Tooltip("물방울이 부딪혀 사라지는 층")]
    public LayerMask blockers;

    public bool Ridden { get; private set; }

    private Rigidbody2D body;
    private PlayerActor player;
    private float x, timer, bobClock;
    private float hoverY, minX, maxX;   // 시작할 때 놓인 자리에서 정한다
    private float topOffsetX;           // 밟는 면 가운데 - 몸 자리 (그림을 옆으로 옮겨 놓았을 때 그만큼 보정)

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Kinematic;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        x = transform.position.x;
        hoverY = transform.position.y;
        minX = x - leftReach;
        maxX = x + rightReach;
        if (pulse == null) pulse = GetComponentInChildren<JellyPulse>(true);
        if (shotTemplate != null) shotTemplate.gameObject.SetActive(false);
        if (aimMark != null) aimMark.enabled = false;
        timer = shotInterval;
        if (fitTopToArt) FitTopToArt();
        // 플레이어 쪽으로 다가갈 때 몸 자리가 아니라 밟는 면 가운데를 플레이어에 맞춘다
        // (bounds는 물리 동기화 전이라 옛 자리일 수 있어 Transform으로 계산)
        if (top != null) topOffsetX = top.transform.TransformPoint(top.offset).x - transform.position.x;
    }

    /// <summary>밟는 면(top)을 몸 그림의 칠해진 윗변 · 가운데에 맞춘다. 그림이 어디로 옮겨져 있든 그림 위를 밟게 된다.</summary>
    private void FitTopToArt()
    {
        if (bodyArt == null) bodyArt = FindBodyArt();
        if (bodyArt == null || bodyArt.sprite == null || !(top is BoxCollider2D box)) return;

        // 칠해진 부분 (Tight 메시 꼭짓점) → 월드
        Vector2 lo = new Vector2(float.MaxValue, float.MaxValue), hi = new Vector2(float.MinValue, float.MinValue);
        foreach (Vector2 v in bodyArt.sprite.vertices)
        {
            Vector2 w = bodyArt.transform.TransformPoint(bodyArt.flipX ? new Vector2(-v.x, v.y) : v);
            lo = Vector2.Min(lo, w); hi = Vector2.Max(hi, w);
        }
        if (hi.x <= lo.x) return;

        Vector3 s = box.transform.lossyScale;
        float sx = Mathf.Approximately(s.x, 0f) ? 1f : Mathf.Abs(s.x);
        float sy = Mathf.Approximately(s.y, 0f) ? 1f : Mathf.Abs(s.y);
        box.size = new Vector2((hi.x - lo.x) * topWidthRatio / sx, box.size.y);
        float surface = hi.y - sinkIntoArt;                       // 발이 닿을 높이 (월드)
        float centerY = surface - (box.size.y * 0.5f + box.offset.y) * sy;
        box.transform.position = new Vector3((lo.x + hi.x) * 0.5f - box.offset.x * sx, centerY, box.transform.position.z);
    }

    private SpriteRenderer FindBodyArt()
    {
        foreach (SpriteRenderer sr in GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (sr == aimMark) continue;
            if (shotTemplate != null && sr.transform.IsChildOf(shotTemplate.transform)) continue;
            return sr;
        }
        return null;
    }

    private void FixedUpdate()
    {
        if (player == null) player = FindAnyObjectByType<PlayerActor>();
        Ridden = IsRidden();
        bool frozen = Ridden && stopWhenRidden;

        if (!frozen && Noticed())
        {
            float target = Mathf.Clamp(player.transform.position.x - topOffsetX, minX, maxX);
            float thrust = pulse != null ? pulse.Thrust : 1f;   // 해파리: 펴질 때 쭉, 움츠릴 때 거의 멈춤
            x = Mathf.MoveTowards(x, target, speed * thrust * Time.fixedDeltaTime);
        }
        x = Mathf.Clamp(x, minX, maxX);
        float y;
        if (pulse != null)
        {
            pulse.Paused = frozen;   // 머리 위에 서 있으면 박자도 멈춘다
            y = hoverY + pulse.Lift;
        }
        else
        {
            if (!frozen) bobClock += Time.fixedDeltaTime;
            y = hoverY + Mathf.Sin(bobClock / bobPeriod * Mathf.PI * 2f) * bobHeight;
        }
        body.MovePosition(new Vector2(x, y));
    }

    private void Update()
    {
        bool canShoot = shotTemplate != null && Noticed() && !(Ridden && stopWhenRidden);
        if (!canShoot)
        {
            timer = Mathf.Max(timer, aimSeconds);
            if (aimMark != null) aimMark.enabled = false;
            return;
        }
        timer -= Time.deltaTime;
        if (aimMark != null) aimMark.enabled = timer <= aimSeconds && Mathf.Repeat(timer * 10f, 1f) < 0.6f;
        if (timer > 0f) return;
        timer = shotInterval;
        Fire();
    }

    private void Fire()
    {
        Vector3 from = muzzle != null ? muzzle.position : transform.position;
        Vector2 dir = ((Vector2)player.transform.position - (Vector2)from);
        if (dir.sqrMagnitude < 0.01f) return;
        TrapArrow shot = Instantiate(shotTemplate, from, Quaternion.identity);
        shot.Launch(dir.normalized * shotSpeed, shotDamage, shotRange, blockers);
    }

    private bool Noticed()
    {
        if (player == null) return false;
        return ((Vector2)player.transform.position - body.position).sqrMagnitude <= noticeRadius * noticeRadius;
    }

    private bool IsRidden()
    {
        if (player == null || top == null || !player.isGrounded) return false;
        return player.TryGetGroundSupport(out Collider2D ground, out _) && ground == top;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.4f, 0.9f, 1f, 0.6f);
        Vector3 at = Application.isPlaying ? new Vector3(x, hoverY) : transform.position;
        float left = Application.isPlaying ? minX : at.x - leftReach;
        float right = Application.isPlaying ? maxX : at.x + rightReach;
        Gizmos.DrawLine(new Vector3(left, at.y), new Vector3(right, at.y));
        Gizmos.DrawWireSphere(transform.position, noticeRadius);
    }
}
