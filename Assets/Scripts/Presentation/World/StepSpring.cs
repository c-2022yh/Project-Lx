using ProjectLx.PlayerRuntime;
using UnityEngine;

/// <summary>
/// 밟을 수 있는 식물(연잎 · 나무 가지 등)이 플레이어가 올라서면 반응한다. 스프라이트 없이 코드로만.
///   - 착지하면 그림이 아래로 내려가며 납작하게 눌렸다가, 스프링처럼 팅 튕기며 제자리로 출렁이며 돌아온다.
///   - 서 있는 동안은 살짝 눌린 채로 있고, 내리면 다시 튕겨 올라온다.
///   - bendPivot을 넣으면 그 점(가지 뿌리)을 축으로 휜다 → 가지 끝이 더 많이 내려간다. 끝 쪽에 설수록 더 휜다.
/// 그림(visuals)만 움직이고 밟는 판(platform 충돌체)은 그대로라 착지 판정은 바뀌지 않는다.
/// 플레이 중에만 움직이고, 꺼지면 원래 자세로 돌아간다 (씬에 저장되는 값은 안 바뀐다).
/// 같은 그림에 다른 흔들림(LotusSway 등)이 붙어 있어도 그 위에 얹어서 움직인다.
/// </summary>
public class StepSpring : MonoBehaviour
{
    [Header("무엇을")]
    [Tooltip("움직일 그림들. 비워 두면 밟는 자리 위에 겹친 자식 그림을 자동으로 찾는다")]
    public Transform[] visuals;
    [Tooltip("밟는 판 충돌체 (움직이지 않음). 비워 두면 아래 '밟는 자리' 상자로 판단한다")]
    public Collider2D platform;
    [Tooltip("platform이 없을 때: 이 오브젝트 기준 밟는 면 가운데 (발이 닿는 높이)")]
    public Vector2 standCenter;
    [Tooltip("platform이 없을 때: 밟는 면 너비(칸)")]
    [Min(0.1f)] public float standWidth = 2f;

    [Header("세기")]
    [Tooltip("세게 착지했을 때 내려가는 깊이 (칸)")]
    [Range(0f, 1f)] public float sinkDepth = 0.25f;
    [Tooltip("납작하게 눌리는 정도 (0.1 = 세로 10% 눌림, 가로는 그 반만큼 퍼짐)")]
    [Range(0f, 0.4f)] public float squash = 0.08f;
    [Tooltip("휘는 각도(도). 나무 가지용. bendPivot이 있어야 쓴다")]
    [Range(0f, 30f)] public float bendAngle = 0f;
    [Tooltip("휘는 축 (가지가 줄기에 붙은 자리). 비워 두면 휘지 않는다")]
    public Transform bendPivot;
    [Tooltip("서 있는 동안 눌린 채로 있는 정도 (최대 눌림 대비)")]
    [Range(0f, 1f)] public float holdPress = 0.3f;
    [Tooltip("살짝 걸어 올라와도 이만큼은 반응 (최대 대비)")]
    [Range(0f, 1f)] public float minKick = 0.3f;
    [Tooltip("이 속도(칸/초)로 떨어지면 최대 세기")]
    [Min(0.1f)] public float fullImpactSpeed = 14f;

    [Header("속도")]
    [Tooltip("출렁이는 빠르기 (1초에 몇 번 오르내리나)")]
    [Range(0.3f, 8f)] public float frequency = 2.4f;
    [Tooltip("멈추는 빠르기. 작을수록 여러 번 출렁인다 (0.1 = 오래 출렁, 1 = 출렁임 없음)")]
    [Range(0.02f, 1f)] public float damping = 0.25f;

    // 스프링 상태 (0 = 제자리, 1 = 최대로 눌림, 음수 = 위로 튕김)
    private float press, pressVel, kickScale = 1f;
    private bool standing, active;
    private float vy1, vy2;

    private struct Pose { public Vector3 pos; public Quaternion rot; public Vector3 scale; }
    private Pose[] basePose, written;

    private static PlayerActor player;
    private static Rigidbody2D playerRb;
    private static Collider2D playerCol;
    private static float nextFindTime;

    private void Reset() { AutoSetup(); }

    /// <summary>밟는 판 · 그림을 자식에서 찾아 채운다. 이미 채운 칸은 그대로 둔다.</summary>
    [ContextMenu("밟는 판 · 그림 자동 찾기")]
    public void AutoSetup()
    {
        if (platform == null)
            foreach (Collider2D c in GetComponentsInChildren<Collider2D>(true))
                if (!c.isTrigger) { platform = c; break; }

        if (visuals == null || visuals.Length == 0)
        {
            var list = new System.Collections.Generic.List<Transform>();
            float l, r;
            StandSpan(out l, out r, out _);
            foreach (SpriteRenderer sr in GetComponentsInChildren<SpriteRenderer>(true))
            {
                Bounds b = sr.bounds;
                if (b.max.x > l && b.min.x < r) list.Add(sr.transform);   // 밟는 자리와 겹친 그림만
            }
            visuals = list.ToArray();
        }
    }

    private void OnEnable()
    {
        int n = visuals != null ? visuals.Length : 0;
        basePose = new Pose[n];
        written = new Pose[n];
        for (int i = 0; i < n; i++) if (visuals[i] != null) basePose[i] = written[i] = Read(visuals[i]);
        press = pressVel = 0f;
        standing = active = false;
    }

    private void OnDisable()
    {
        if (basePose == null) return;
        for (int i = 0; i < basePose.Length; i++)
            if (visuals[i] != null && Same(Read(visuals[i]), written[i])) Write(visuals[i], basePose[i]);
    }

    // 밟는 면의 왼쪽 · 오른쪽 끝과 높이 (월드)
    private void StandSpan(out float left, out float right, out float top)
    {
        if (platform != null)
        {
            Bounds b = platform.bounds;
            left = b.min.x; right = b.max.x; top = b.max.y;
            return;
        }
        Vector3 c = transform.TransformPoint(standCenter);
        float half = standWidth * 0.5f * Mathf.Abs(transform.lossyScale.x);
        left = c.x - half; right = c.x + half; top = c.y;
    }

    private static bool FindPlayer()
    {
        if (player != null && playerRb != null && playerCol != null) return true;
        if (Time.time < nextFindTime) return false;
        nextFindTime = Time.time + 0.5f;
        player = Object.FindFirstObjectByType<PlayerActor>();
        if (player == null) return false;
        playerRb = player.GetComponent<Rigidbody2D>();
        playerCol = null;
        foreach (Collider2D c in player.GetComponentsInChildren<Collider2D>())
            if (!c.isTrigger && c.attachedRigidbody == playerRb) { playerCol = c; break; }
        return playerRb != null && playerCol != null;
    }

    private void FixedUpdate()
    {
        if (!FindPlayer()) { standing = false; return; }

        float l, r, top;
        StandSpan(out l, out r, out top);
        Bounds pb = playerCol.bounds;
        float vy = playerRb.linearVelocity.y;
        bool over = pb.center.x > l - 0.1f && pb.center.x < r + 0.1f;
        bool onTop = pb.min.y > top - 0.3f && pb.min.y < top + 0.15f;
        bool now = over && onTop && Mathf.Abs(vy) < 1.5f && playerCol.enabled;

        if (now && !standing)
        {
            float impact = Mathf.Max(0f, -vy1, -vy2);
            float k = Mathf.Lerp(minKick, 1f, Mathf.Clamp01(impact / fullImpactSpeed));

            // 가지: 축에서 멀리(끝 쪽) 설수록 더 휜다
            kickScale = 1f;
            if (bendPivot != null)
            {
                float px = bendPivot.position.x;
                float far = Mathf.Max(Mathf.Abs(l - px), Mathf.Abs(r - px));
                float lever = far > 0.01f ? Mathf.Clamp01(Mathf.Abs(pb.center.x - px) / far) : 1f;
                kickScale = Mathf.Lerp(0.35f, 1f, lever);
            }
            // 떨어지는 힘을 속도로 넣는다 → 내려갔다가 튕겨 오른다 (최고점 ≈ k)
            pressVel += k * kickScale * frequency * Mathf.PI * 2f * 1.25f;
            active = true;
        }
        if (now) active = true;
        standing = now;
        vy2 = vy1; vy1 = vy;
    }

    private void Update()
    {
        if (!active) return;
        float w = frequency * Mathf.PI * 2f;
        float target = standing ? holdPress * kickScale : 0f;
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        int steps = Mathf.CeilToInt(dt / 0.005f);
        float h = dt / Mathf.Max(1, steps);
        for (int i = 0; i < steps; i++)
        {
            float a = -w * w * (press - target) - 2f * damping * w * pressVel;
            pressVel += a * h;
            press += pressVel * h;
        }
        press = Mathf.Clamp(press, -0.8f, 1.4f);

        if (!standing && Mathf.Abs(press) < 0.0005f && Mathf.Abs(pressVel) < 0.005f)
        {
            press = pressVel = 0f;
            active = false;
        }
    }

    private void LateUpdate()
    {
        if (visuals == null || basePose == null) return;
        if (!active && press == 0f && pressVel == 0f && !standing)
        {
            // 쉬는 중: 마지막에 바꿔 둔 자세를 한 번만 원래대로
            for (int i = 0; i < visuals.Length; i++)
            {
                Transform t = visuals[i];
                if (t == null) continue;
                Pose cur = Read(t);
                if (!Same(cur, written[i])) basePose[i] = cur;   // 다른 스크립트·손이 바꿨으면 그걸 기준으로
                if (!Same(cur, basePose[i])) { Write(t, basePose[i]); written[i] = basePose[i]; }
            }
            return;
        }

        float sign = 1f;   // 가지 끝이 오른쪽이면 시계 방향(끝이 아래로)
        if (bendPivot != null)
        {
            float l, r;
            StandSpan(out l, out r, out _);
            sign = (l + r) * 0.5f >= bendPivot.position.x ? 1f : -1f;
        }

        for (int i = 0; i < visuals.Length; i++)
        {
            Transform t = visuals[i];
            if (t == null) continue;
            Pose cur = Read(t);
            if (!Same(cur, written[i])) basePose[i] = cur;   // 이번 프레임에 다른 스크립트가 다시 썼으면 그 위에 얹는다
            Pose b = basePose[i];

            Transform parent = t.parent;
            Vector3 sinkWorld = Vector3.down * (sinkDepth * press);
            Vector3 sinkLocal = parent != null ? parent.InverseTransformVector(sinkWorld) : sinkWorld;

            Vector3 pos = b.pos;
            Quaternion rot = b.rot;
            if (bendPivot != null && bendAngle > 0f)
            {
                Vector3 pivot = parent != null ? parent.InverseTransformPoint(bendPivot.position) : bendPivot.position;
                Quaternion q = Quaternion.Euler(0f, 0f, -sign * bendAngle * press);
                pos = pivot + q * (pos - pivot);
                rot = q * rot;
            }
            pos += sinkLocal;

            float sy = 1f - squash * press;
            float sx = 1f + squash * 0.5f * press;
            Vector3 scale = new Vector3(b.scale.x * sx, b.scale.y * sy, b.scale.z);

            Pose p = new Pose { pos = pos, rot = rot, scale = scale };
            Write(t, p);
            written[i] = p;
        }
    }

    private static Pose Read(Transform t) => new Pose { pos = t.localPosition, rot = t.localRotation, scale = t.localScale };
    private static void Write(Transform t, Pose p) { t.localPosition = p.pos; t.localRotation = p.rot; t.localScale = p.scale; }
    private static bool Same(Pose a, Pose b) => a.pos == b.pos && a.rot == b.rot && a.scale == b.scale;

    private void OnDrawGizmosSelected()
    {
        float l, r, top;
        StandSpan(out l, out r, out top);
        Gizmos.color = new Color(0.4f, 1f, 0.6f, 0.9f);
        Gizmos.DrawLine(new Vector3(l, top), new Vector3(r, top));
        Gizmos.DrawLine(new Vector3(l, top - sinkDepth), new Vector3(r, top - sinkDepth));
        if (bendPivot != null) Gizmos.DrawWireSphere(bendPivot.position, 0.2f);
    }
}
