using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 누가 물을 밟는지 보고 물결을 낸다. WaterSurface · WaterFx와 같은 물체에 붙인다.
///   - 들어올 때(떨어지며): 첨벙 → 큰 고리 두 겹 + 물방울 + 수면 크게 눌림
///   - 걸을 때: 걸음마다 두 겹 고리 + 작은 물방울(가는 쪽으로) + 수면이 밀려 앞으로 물결이 간다
///   - 달릴 때: 고리가 쌓이지 않게 걸음 간격을 넓히고, 작고 가는 고리 한 겹만 발 뒤에 남긴다 (물길처럼 이어짐)
///              달리다 멈추면 그 자리에 두 겹 고리 하나
///   - 대쉬: 지나가는 동안은 고리를 만들지 않고, 출발·도착에만 두 겹 고리 + 그 사이에 빛나는 물길 한 줄
///   - 서 있을 때: 가끔 잔잔한 두 겹 고리
///   - 뛰어 나갈 때: 물방울이 위로
/// 플레이어·적 코드는 건드리지 않는다. 물 위 상자 안의 몸(Rigidbody2D가 달린 충돌체)을 매 프레임 찾아본다.
/// 트리거를 쓰지 않으므로 땅 판정·레이어 설정과 부딪히지 않는다.
/// </summary>
[RequireComponent(typeof(WaterSurface), typeof(WaterFx))]
public class WaterWading : MonoBehaviour
{
    [Tooltip("걸음 간격(칸). 이만큼 움직일 때마다 고리 하나")]
    public float stepLength = 0.65f;
    [Tooltip("이 속도(칸/초)부터 '달리기': 걸음 간격을 넓히고 작은 고리 한 겹만")]
    public float runSpeed = 6f;
    [Tooltip("달릴 때 걸음 간격(칸)")]
    public float runStepLength = 1.4f;
    [Tooltip("이 속도부터 '대쉬': 지나는 동안 고리 대신 물길 한 줄")]
    public float dashSpeed = 22f;
    [Tooltip("가만히 서 있을 때 고리 간격(초)")]
    public float idleInterval = 1.3f;
    [Tooltip("수면 위 몇 칸까지 '물 위에 있다'고 볼지 (점프 첨벙 계산용)")]
    public float lookAbove = 2.5f;

    // 물이 곧 바닥이라 발이 수면 바로 위에 있다. 이만큼 위까지는 물을 밟고 있다고 본다
    private const float SurfaceTolerance = 0.15f;

    private class Wader
    {
        public float lastFeet, lastX, stepAcc, idle, seen, dashFrom;
        public bool inWater, running, dashing;
    }

    private WaterSurface surface;
    private WaterFx fx;
    private readonly Dictionary<Rigidbody2D, Wader> waders = new Dictionary<Rigidbody2D, Wader>();
    private readonly Dictionary<Rigidbody2D, Collider2D> bodies = new Dictionary<Rigidbody2D, Collider2D>();
    private readonly List<Collider2D> hits = new List<Collider2D>();
    private readonly List<Rigidbody2D> gone = new List<Rigidbody2D>();
    private ContactFilter2D filter;

    private void Awake()
    {
        surface = GetComponent<WaterSurface>();
        fx = GetComponent<WaterFx>();
        filter = ContactFilter2D.noFilter;
        filter.useTriggers = false;
    }

    private void Update()
    {
        if (!surface.IsVisible && waders.Count == 0) return;

        Vector2 p = transform.position;
        Vector2 center = new Vector2(p.x + surface.width * 0.5f, p.y + (lookAbove - surface.depth) * 0.5f);
        Vector2 size = new Vector2(surface.width, lookAbove + surface.depth);
        hits.Clear();
        Physics2D.OverlapBox(center, size, 0f, filter, hits);

        // 몸 하나에 충돌체가 여럿이면 가장 아래쪽 것(발)을 쓴다
        bodies.Clear();
        foreach (Collider2D c in hits)
        {
            Rigidbody2D rb = c.attachedRigidbody;
            if (rb == null || rb.bodyType == RigidbodyType2D.Static) continue;
            if (!bodies.TryGetValue(rb, out Collider2D best) || c.bounds.min.y < best.bounds.min.y) bodies[rb] = c;
        }

        float now = Time.time;
        foreach (var kv in bodies)
        {
            Rigidbody2D rb = kv.Key;
            Bounds b = kv.Value.bounds;
            float x = b.center.x;
            if (!surface.Contains(x)) continue;
            float feet = b.min.y;
            float water = surface.SurfaceY(x);
            Vector2 v = rb.linearVelocity;
            // 위치를 직접 옮기는 대쉬도 잡히도록 실제로 움직인 거리로도 속도를 본다
            if (waders.TryGetValue(rb, out Wader prev) && Time.deltaTime > 0f)
            {
                float moved = (x - prev.lastX) / Time.deltaTime;
                if (Mathf.Abs(moved) > Mathf.Abs(v.x)) v.x = moved;
            }

            if (!waders.TryGetValue(rb, out Wader w))
            {
                w = new Wader { lastFeet = feet, lastX = x, inWater = feet < water + SurfaceTolerance };
                waders[rb] = w;
            }
            w.seen = now;
            bool inWater = feet < water + SurfaceTolerance;   // 수면 위에 서 있어도 "밟고 있다"

            if (inWater && !w.inWater) Enter(x, v);
            else if (!inWater && w.inWater && v.y > 1.5f) Leave(x, v);

            float speed = Mathf.Abs(v.x);
            float dir = Mathf.Sign(v.x);

            // 대쉬: 시작·끝에만 연출, 지나는 동안은 아무것도 만들지 않는다
            if (inWater && speed >= dashSpeed)
            {
                if (!w.dashing) { w.dashing = true; w.dashFrom = w.lastX; DashStart(w.lastX, dir); }
                w.stepAcc = 0f; w.idle = 0f;
                w.inWater = inWater; w.lastFeet = feet; w.lastX = x;
                continue;
            }
            if (w.dashing)
            {
                w.dashing = false;
                DashEnd(w.dashFrom, inWater ? x : w.lastX, dir, inWater);
                w.stepAcc = 0f;
            }

            if (inWater)
            {
                float moved = Mathf.Abs(x - w.lastX);
                w.stepAcc += moved;
                bool running = speed >= runSpeed;
                if (w.running && speed < 1f) Stop(x);   // 달리다 멈춤
                w.running = running;
                if (speed > 0.3f)
                {
                    // 몸이 물을 밀고 간다: 앞쪽은 살짝 올리고 뒤는 눌러서 물결이 따라 퍼지게
                    surface.Push(x + dir * 0.3f, 0.0009f * speed, 0.3f);
                    surface.Push(x - dir * 0.2f, -0.0011f * speed, 0.3f);
                    w.idle = 0f;
                }
                if (w.stepAcc >= (running ? runStepLength : stepLength))
                {
                    w.stepAcc = 0f;
                    if (running) RunStep(x, v);
                    else Step(x, v);
                }
                else if (speed <= 0.3f)
                {
                    w.idle += Time.deltaTime;
                    if (w.idle >= idleInterval)
                    {
                        w.idle = Random.Range(-0.3f, 0.3f);
                        fx.Ripple(x + Random.Range(-0.2f, 0.2f), Random.Range(0.6f, 0.85f), 1.6f, 0.5f);
                        surface.Push(x, -0.006f, 0.3f);
                    }
                }
            }
            else { w.stepAcc = stepLength * 0.6f; w.running = false; }   // 들어오자마자 첫걸음이 빨리 나오게

            w.inWater = inWater;
            w.lastFeet = feet;
            w.lastX = x;
        }

        // 한동안 안 보인 몸은 잊는다
        gone.Clear();
        foreach (var kv in waders) if (kv.Key == null || now - kv.Value.seen > 0.5f) gone.Add(kv.Key);
        foreach (Rigidbody2D rb in gone) waders.Remove(rb);
    }

    private void Enter(float x, Vector2 v)
    {
        float fall = Mathf.Clamp01(-v.y / 18f);          // 0 = 걸어 들어옴, 1 = 높이서 떨어짐
        if (fall < 0.15f) { Step(x, v); return; }

        surface.Push(x, -Mathf.Lerp(0.04f, 0.16f, fall), Mathf.Lerp(0.35f, 0.7f, fall));
        fx.Ripple(x, Mathf.Lerp(1.0f, 2.0f, fall), Mathf.Lerp(1.2f, 1.5f, fall), 1f);
        fx.Ring(x, Mathf.Lerp(1.4f, 2.8f, fall), 1.8f, 0.3f, 0.3f, 0.5f);   // 멀리 퍼지는 아주 옅은 바깥 고리
        fx.Splash(x, Mathf.RoundToInt(Mathf.Lerp(6f, 16f, fall)), Mathf.Lerp(1f, 1.7f, fall), Mathf.Clamp(v.x * 0.15f, -1f, 1f));
    }

    private void Leave(float x, Vector2 v)
    {
        surface.Push(x, 0.03f, 0.35f);
        fx.Ripple(x, 0.75f, 0.9f, 0.7f);
        fx.Splash(x, 5, 0.9f, Mathf.Clamp(v.x * 0.2f, -1f, 1f));
    }

    // 달리기: 발 조금 뒤에 작고 가는 고리 한 겹 (여러 개가 줄지어 물길처럼 보인다)
    private void RunStep(float x, Vector2 v)
    {
        float dir = Mathf.Sign(v.x);
        surface.Push(x, -0.02f, 0.3f);
        fx.Ring(x - dir * 0.3f, Random.Range(0.5f, 0.65f), 0.75f, 0f, 0.55f, 0.75f);
        fx.Splash(x, 2, 0.75f, dir * 0.9f);
    }

    private void Stop(float x)
    {
        surface.Push(x, -0.02f, 0.35f);
        fx.Ripple(x, 0.9f, 1.3f, 0.8f);
    }

    private void DashStart(float x, float dir)
    {
        surface.Push(x, -0.05f, 0.45f);
        fx.Ripple(x, 1.0f, 1.0f, 0.9f);
        fx.Splash(x, 5, 1.1f, -dir);
    }

    private void DashEnd(float from, float to, float dir, bool landedInWater)
    {
        fx.Streak(from, to, 0.75f, 1f);
        if (!landedInWater) return;
        surface.Push(to, -0.06f, 0.5f);
        fx.Ripple(to, 1.25f, 1.2f, 1f);
        fx.Splash(to, 6, 1.15f, dir);
    }

    private void Step(float x, Vector2 v)
    {
        float speed = Mathf.Abs(v.x);
        float k = Mathf.Clamp01(speed / 9f);
        surface.Push(x, -Mathf.Lerp(0.012f, 0.03f, k), 0.3f);
        fx.Ripple(x, Mathf.Lerp(0.65f, 1.0f, k), 1.15f, Mathf.Lerp(0.7f, 0.9f, k));
        if (k > 0.2f) fx.Splash(x, Mathf.RoundToInt(Mathf.Lerp(1f, 4f, k)), Mathf.Lerp(0.6f, 0.9f, k), Mathf.Sign(v.x) * 0.8f);
    }
}
