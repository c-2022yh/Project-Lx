using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 물 위에 얹는 잔연출. WaterSurface와 같은 물체에 붙인다.
///   - 물결 고리: 옆에서 본 납작한 타원의 아래쪽 반만 얇은 선으로 그린다 (2D 선 느낌)
///     선은 수면 물결을 따라 휘고, 퍼질수록 가늘어지며 양끝은 흐려진다. Ripple()은 고리 두 겹이 차례로 퍼진다
///   - 물길(Streak): 대쉬처럼 빠르게 지나간 자리에 수면을 따라 길게 빛나는 줄이 가늘어지며 사라진다
///   - 물방울: 튀어 올랐다가 떨어지면 그 자리에 작은 고리를 하나 더 만든다
///   - 반짝임: 수면 선을 따라 천천히 떠다니며 깜빡이는 작은 빛
/// 그림 파일 없이 코드로 그리고, 조각은 모아 두었다 다시 쓴다. 플레이 중에만 움직인다.
/// </summary>
[RequireComponent(typeof(WaterSurface))]
public class WaterFx : MonoBehaviour
{
    [Header("색")]
    public Color ringColor = new Color(0.85f, 1f, 1f, 0.95f);
    [Tooltip("고리를 감싸는 은은한 빛 번짐")]
    public Color ringGlowColor = new Color(0.55f, 0.95f, 1f, 0.35f);
    public Color dropColor = new Color(0.8f, 1f, 1f, 0.9f);
    public Color glintColor = new Color(0.85f, 1f, 1f, 0.8f);

    [Header("고리")]
    [Tooltip("고리를 옆에서 본 납작함 (세로/가로). 작을수록 더 눕는다")]
    [Range(0.04f, 0.5f)] public float ringFlatness = 0.12f;
    [Tooltip("고리 선 굵기 (칸): 처음 → 끝. 퍼질수록 가늘어진다. 선 굵기는 크기와 상관없이 이 값 그대로")]
    public Vector2 ringWidth = new Vector2(0.06f, 0.025f);
    [Tooltip("선을 감싸는 빛 번짐 세기 (0 = 번짐 없이 선만)")]
    [Range(0f, 1f)] public float ringGlow = 0.3f;
    [Tooltip("파장이 퍼지는 거리 배율 (클수록 멀리, 그만큼 천천히)")]
    [Min(0.5f)] public float spread = 1.7f;
    [Tooltip("다른 파장과 겹친 동안 초당 흐려지는 정도 (겹친 파장은 천천히 사라진다)")]
    [Range(0f, 2f)] public float overlapFade = 0.7f;
    [Tooltip("두 번째 고리: 늦게 출발하는 정도(수명 비율) · 크기 · 진하기")]
    public Vector3 secondRing = new Vector3(0.24f, 0.72f, 0.6f);

    [Header("반짝임")]
    [Tooltip("1칸마다 몇 개")]
    [Range(0f, 2f)] public float glintsPerUnit = 0.35f;

    [Tooltip("더하기 섞기 재질 (없으면 ProjectLx/Mood Additive Sprite로 만든다)")]
    public Material additive;

    private const int MaxRings = 28, MaxDrops = 48, MaxStreaks = 4;

    private const int ArcPoints = 25;   // 반 타원 선을 이루는 점 수
    private static Sprite dotSprite, lineSprite;
    private static Material fallback;
    private static Texture2D strokeTex;   // 고리 선 그림: 가운데는 꽉 차고 가장자리 1~2픽셀만 부드럽다 (2D 선 느낌)
    private Material strokeMat;

    private class RingPiece
    {
        public LineRenderer line, glow;
        public readonly Vector3[] pts = new Vector3[ArcPoints];
        public readonly Gradient lineColor = new Gradient(), glowColor = new Gradient();
        public float x, start, duration, r0, r1, alpha, w0, w1, fade, rad;
        public bool live;
    }
    private static readonly GradientAlphaKey[] alphaKeys = new GradientAlphaKey[4];
    private static readonly GradientColorKey[] colorKeys = new GradientColorKey[2];
    private class StreakPiece { public SpriteRenderer sr, glow; public float x0, x1, start, duration, alpha; public bool live; }
    private class DropPiece { public SpriteRenderer sr; public Vector2 pos, vel; public float size; public bool live; }
    private class GlintPiece { public SpriteRenderer sr; public float x, speed, phase, rate; }

    private WaterSurface surface;
    private readonly List<RingPiece> rings = new List<RingPiece>();
    private readonly List<DropPiece> drops = new List<DropPiece>();
    private readonly List<StreakPiece> streaks = new List<StreakPiece>();
    private readonly List<GlintPiece> glints = new List<GlintPiece>();
    private Transform holder;
    private int order;

    // ───────────── 바깥에서 부르는 것 ─────────────

    /// <summary>수면에 고리 하나. size = 다 퍼졌을 때 반지름(칸). thin = 선 굵기 배율.</summary>
    public void Ring(float worldX, float size, float duration = 0.9f, float delay = 0f, float alpha = 1f, float thin = 1f)
    {
        if (!Ready()) return;
        RingPiece r = TakeRing();
        r.x = worldX;
        r.start = Time.time + delay;
        r.duration = duration * Mathf.Lerp(1f, spread, 0.6f);
        r.r0 = size * 0.12f;
        r.r1 = size * spread;
        r.fade = 1f;
        r.rad = r.r0;
        r.alpha = alpha * Crowd(worldX);
        r.w0 = ringWidth.x * thin * Mathf.Lerp(0.7f, 1.2f, Mathf.Clamp01(size / 1.6f));
        r.w1 = ringWidth.y * thin;
        r.live = true;
        r.line.enabled = false;
        r.glow.enabled = false;
    }

    /// <summary>고리 두 겹: 먼저 하나가 퍼지고, 조금 뒤 더 작고 옅고 가는 고리가 따라 퍼진다.</summary>
    public void Ripple(float worldX, float size, float duration = 1.1f, float alpha = 1f)
    {
        Ring(worldX, size, duration, 0f, alpha);
        Ring(worldX, size * secondRing.y, duration * 0.92f, duration * secondRing.x, alpha * secondRing.z, 0.7f);
    }

    /// <summary>x0 → x1 사이 수면에 빛나는 물길 한 줄 (대쉬 자국). 가늘어지며 사라진다.</summary>
    public void Streak(float x0, float x1, float duration = 0.7f, float alpha = 1f)
    {
        if (!Ready()) return;
        float left = transform.position.x;
        x0 = Mathf.Clamp(x0, left, left + surface.Width);
        x1 = Mathf.Clamp(x1, left, left + surface.Width);
        if (Mathf.Abs(x1 - x0) < 0.5f) return;
        StreakPiece k = null;
        foreach (StreakPiece p in streaks) if (!p.live) { k = p; break; }
        if (k == null)
        {
            if (streaks.Count < MaxStreaks) { k = new StreakPiece { sr = Piece("물길", lineSprite, order + 2), glow = Piece("물길 빛", lineSprite, order + 1) }; streaks.Add(k); }
            else k = streaks[0];
        }
        k.x0 = Mathf.Min(x0, x1); k.x1 = Mathf.Max(x0, x1);
        k.start = Time.time; k.duration = duration; k.alpha = alpha; k.live = true;
    }

    /// <summary>지금 살아 있는 고리 수 (너무 많으면 부르는 쪽에서 줄인다)</summary>
    public int LiveRings { get { int n = 0; foreach (RingPiece r in rings) if (r.live) n++; return n; } }

    // 근처에 고리가 많으면 새 고리를 옅게 (겹친 곳이 하얗게 타지 않게)
    private float Crowd(float x)
    {
        int n = 0;
        float now = Time.time;
        foreach (RingPiece r in rings)
            if (r.live && Mathf.Abs(r.x - x) < r.r1 + 0.6f && now - r.start < r.duration * 0.6f) n++;
        return 1f / (1f + 0.22f * n);
    }

    /// <summary>물방울 count개를 튀긴다. dir.x로 기울기, power로 세기.</summary>
    public void Splash(float worldX, int count, float power, float dirX = 0f)
    {
        if (!Ready()) return;
        float y = surface.SurfaceY(worldX);
        for (int i = 0; i < count; i++)
        {
            DropPiece d = Take(drops, MaxDrops, MakeDrop);
            d.pos = new Vector2(worldX + Random.Range(-0.15f, 0.15f), y + 0.02f);
            float ang = Random.Range(-40f, 40f) + dirX * 25f;
            float spd = Random.Range(2.4f, 4.6f) * power;
            d.vel = new Vector2(Mathf.Sin(ang * Mathf.Deg2Rad), Mathf.Cos(ang * Mathf.Deg2Rad)) * spd;
            d.size = Random.Range(0.035f, 0.07f) * Mathf.Lerp(1f, 1.4f, power - 1f);
            d.live = true;
            d.sr.enabled = true;
        }
    }

    // ───────────── 준비 ─────────────

    private bool Ready()
    {
        if (!Application.isPlaying) return false;
        if (surface == null) surface = GetComponent<WaterSurface>();
        if (holder == null)
        {
            holder = new GameObject("물 잔연출").transform;
            holder.SetParent(transform, false);
            order = surface.sortingOrder;
            if (lineSprite == null) lineSprite = MakeLineSprite(128, 64);
            if (dotSprite == null) dotSprite = MakeSprite(32, (d) => Mathf.Pow(Mathf.Clamp01(1f - d), 1.6f));
            if (additive == null)
            {
                if (fallback == null)
                {
                    Shader sh = Shader.Find("ProjectLx/Mood Additive Sprite");
                    if (sh != null) fallback = new Material(sh);
                }
                additive = fallback;
            }
            if (additive != null && strokeMat == null)
            {
                if (strokeTex == null) strokeTex = MakeStrokeTexture(64);
                strokeMat = new Material(additive) { name = "물결 선 (" + name + ")" };
                strokeMat.SetTexture("_MainTex", strokeTex);   // 더하기 재질의 둥근 점 그림 대신 선 그림
            }
            BuildGlints();
        }
        return additive != null;
    }

    private void Start() => Ready();

    private void OnDestroy()
    {
        if (strokeMat != null) Destroy(strokeMat);
    }

    private RingPiece MakeRing() => new RingPiece { line = Arc("고리", order + 2), glow = Arc("고리 빛", order + 1) };

    // 반 타원 선 한 줄. 가운데가 굵고 양끝으로 갈수록 가늘어지는 붓선
    private LineRenderer Arc(string name, int sortOrder)
    {
        var go = new GameObject(name);
        go.transform.SetParent(holder, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.sharedMaterial = strokeMat;
        lr.useWorldSpace = true;
        lr.loop = false;
        lr.positionCount = ArcPoints;
        lr.alignment = LineAlignment.View;
        lr.textureMode = LineTextureMode.Stretch;
        lr.numCapVertices = 0;
        lr.numCornerVertices = 1;
        lr.widthCurve = new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(0.5f, 1f), new Keyframe(1f, 0.35f));
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.sortingLayerName = surface.sortingLayer;
        lr.sortingOrder = sortOrder;
        lr.enabled = false;
        return lr;
    }

    // 양끝(수면에 닿는 곳)은 흐리게, 가운데(앞쪽 물결)는 또렷하게
    private static void Tint(LineRenderer lr, Gradient g, Color c)
    {
        colorKeys[0] = new GradientColorKey(c, 0f);
        colorKeys[1] = new GradientColorKey(c, 1f);
        alphaKeys[0] = new GradientAlphaKey(0f, 0f);
        alphaKeys[1] = new GradientAlphaKey(c.a, 0.28f);
        alphaKeys[2] = new GradientAlphaKey(c.a, 0.72f);
        alphaKeys[3] = new GradientAlphaKey(0f, 1f);
        g.SetKeys(colorKeys, alphaKeys);
        lr.colorGradient = g;
    }

    // 빈 조각이 없으면 가장 많이 흐려진(오래된) 고리를 다시 쓴다 → 갑자기 사라지는 고리가 눈에 안 띈다
    private RingPiece TakeRing()
    {
        foreach (RingPiece r in rings) if (!r.live) return r;
        if (rings.Count < MaxRings) { RingPiece n = MakeRing(); rings.Add(n); return n; }
        RingPiece oldest = rings[0];
        float best = -1f, now = Time.time;
        foreach (RingPiece r in rings)
        {
            float t = (now - r.start) / r.duration;
            if (t > best) { best = t; oldest = r; }
        }
        return oldest;
    }
    private DropPiece MakeDrop() => new DropPiece { sr = Piece("물방울", dotSprite, order + 3) };

    private SpriteRenderer Piece(string name, Sprite s, int sortOrder)
    {
        var go = new GameObject(name);
        go.transform.SetParent(holder, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s;
        sr.sharedMaterial = additive;
        sr.sortingLayerName = surface.sortingLayer;
        sr.sortingOrder = sortOrder;
        sr.enabled = false;
        return sr;
    }

    private static T Take<T>(List<T> list, int max, System.Func<T> make) where T : class
    {
        foreach (T item in list)
        {
            bool live = item is RingPiece r ? r.live : item is DropPiece d && d.live;
            if (!live) return item;
        }
        if (list.Count < max) { T n = make(); list.Add(n); return n; }
        return list[Random.Range(0, list.Count)];   // 꽉 차면 아무거나 다시 쓴다
    }

    private void BuildGlints()
    {
        int n = Mathf.RoundToInt(surface.Width * glintsPerUnit);
        for (int i = 0; i < n; i++)
        {
            glints.Add(new GlintPiece
            {
                sr = Piece("반짝임", dotSprite, order + 2),
                x = Random.Range(0.4f, surface.Width - 0.4f),
                speed = Random.Range(-0.12f, 0.12f),
                phase = Random.Range(0f, 10f),
                rate = Random.Range(0.6f, 1.4f),
            });
        }
    }

    // ───────────── 매 프레임 ─────────────

    private void Update()
    {
        if (!Application.isPlaying || holder == null) return;
        float now = Time.time;
        float dt = Time.deltaTime;
        bool visible = surface.IsVisible;
        float left = transform.position.x;

        foreach (RingPiece r in rings)
        {
            if (!r.live) continue;
            float t = (now - r.start) / r.duration;
            if (t < 0f) continue;
            if (t >= 1f) { r.live = false; r.line.enabled = false; r.glow.enabled = false; continue; }
            r.line.enabled = visible;
            r.glow.enabled = visible && ringGlow > 0f;
            float e = 1f - Mathf.Pow(1f - t, 2.6f);             // 빨리 퍼지다 느려짐
            float rad = Mathf.Lerp(r.r0, r.r1, e);
            r.rad = rad;
            // 다른 파장과 겹치면 겹친 동안 천천히 투명해진다 (다시 진해지지는 않는다)
            foreach (RingPiece o in rings)
            {
                if (o == r || !o.live || now < o.start) continue;
                if (Mathf.Abs(o.x - r.x) < rad + o.rad && Mathf.Abs(o.x - r.x) > Mathf.Abs(rad - o.rad) * 0.5f)
                {
                    r.fade = Mathf.MoveTowards(r.fade, 0f, overlapFade * dt);
                    break;
                }
            }
            // 옆에서 본 타원의 아래쪽 반만 그린다. 양끝은 수면에 붙고, 선은 그 자리의 물결 높이를 따라 휜다
            float halfH = rad * ringFlatness;
            for (int i = 0; i < ArcPoints; i++)
            {
                float a = Mathf.PI * (1f + i / (float)(ArcPoints - 1));   // 180° → 360°
                float px = r.x + Mathf.Cos(a) * rad;
                r.pts[i] = new Vector3(px, surface.SurfaceY(px) - 0.03f + Mathf.Sin(a) * halfH, 0f);
            }
            r.line.SetPositions(r.pts);
            r.glow.SetPositions(r.pts);
            // 선 굵기: 퍼질수록 가늘어진다 (크기와 상관없이 칸 단위 그대로)
            float width = Mathf.Lerp(r.w0, r.w1, Mathf.Pow(t, 0.7f));
            r.line.widthMultiplier = width;
            r.glow.widthMultiplier = width * 4f;

            // 물 양끝 밖으로 나간 부분은 흐리게
            float edgeIn = Mathf.Clamp01(Mathf.Min(r.x - left, left + surface.Width - r.x) / Mathf.Max(0.3f, rad));
            float fadeIn = Mathf.Clamp01(t * 14f);
            float k = r.alpha * fadeIn * Mathf.Lerp(0.4f, 1f, edgeIn) * r.fade;
            Color c = ringColor;
            c.a *= k * Mathf.Pow(1f - t, 1.6f);
            Tint(r.line, r.lineColor, c);
            if (r.glow.enabled)
            {
                Color g = ringGlowColor;
                g.a *= k * ringGlow * (1f - t) * (1f - t);
                Tint(r.glow, r.glowColor, g);
            }
        }

        foreach (StreakPiece k in streaks)
        {
            if (!k.live) continue;
            float t = (now - k.start) / k.duration;
            if (t >= 1f) { k.live = false; k.sr.enabled = false; k.glow.enabled = false; continue; }
            float mid = (k.x0 + k.x1) * 0.5f, len = k.x1 - k.x0;
            float y = surface.SurfaceY(mid) - 0.06f;
            float thick = Mathf.Lerp(0.16f, 0.03f, Mathf.Pow(t, 0.6f));
            k.sr.enabled = k.glow.enabled = visible;
            k.sr.transform.position = new Vector3(mid, y, 0f);
            k.sr.transform.localScale = new Vector3((len + 0.6f) * 0.5f, thick, 1f);   // 줄 그림은 너비 2칸
            k.glow.transform.position = new Vector3(mid, y, 0f);
            k.glow.transform.localScale = new Vector3((len + 1.4f) * 0.5f, thick * 4f, 1f);
            Color c = ringColor; c.a *= k.alpha * Mathf.Pow(1f - t, 1.4f) * Mathf.Clamp01(t * 20f);
            k.sr.color = c;
            Color g = ringGlowColor; g.a *= k.alpha * (1f - t) * (1f - t);
            k.glow.color = g;
        }

        foreach (DropPiece d in drops)
        {
            if (!d.live) continue;
            d.vel.y -= 16f * dt;
            d.pos += d.vel * dt;
            if (d.vel.y < 0f && (d.pos.y <= surface.SurfaceY(d.pos.x) || !surface.Contains(d.pos.x, 0.5f)))
            {
                d.live = false;
                d.sr.enabled = false;
                if (surface.Contains(d.pos.x))
                {
                    Ring(d.pos.x, Random.Range(0.18f, 0.3f), 0.45f, 0f, 0.6f);
                    surface.Push(d.pos.x, -0.006f, 0.12f);
                }
                continue;
            }
            // 날아가는 쪽으로 살짝 늘린다
            float spd = d.vel.magnitude;
            d.sr.transform.SetPositionAndRotation(new Vector3(d.pos.x, d.pos.y, 0f),
                Quaternion.Euler(0f, 0f, Mathf.Atan2(d.vel.y, d.vel.x) * Mathf.Rad2Deg));
            d.sr.transform.localScale = new Vector3(d.size * (1f + spd * 0.35f), d.size, 1f);
            d.sr.color = dropColor;
            d.sr.enabled = visible;
        }

        foreach (GlintPiece g in glints)
        {
            g.x += g.speed * dt;
            if (g.x < 0.3f || g.x > surface.Width - 0.3f) g.speed = -g.speed;
            float wx = left + g.x;
            float tw = Mathf.Sin(now * g.rate * 2.2f + g.phase);
            tw = Mathf.Pow(Mathf.Max(0f, tw), 6f);                  // 대부분 꺼져 있다가 잠깐 반짝
            g.sr.enabled = visible && tw > 0.02f;
            if (!g.sr.enabled) continue;
            g.sr.transform.position = new Vector3(wx, surface.SurfaceY(wx) - 0.08f, 0f);
            float s = 0.06f + 0.1f * tw;
            g.sr.transform.localScale = new Vector3(s * 2.2f, s, 1f);
            Color c = glintColor;
            c.a *= tw;
            g.sr.color = c;
        }
    }

    // 고리 선 그림 (가로 = 선 길이 방향, 세로 = 선 굵기 방향)
    private static Texture2D MakeStrokeTexture(int h)
    {
        var tex = new Texture2D(4, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color[4 * h];
        for (int y = 0; y < h; y++)
        {
            float v = Mathf.Abs((y + 0.5f) / h * 2f - 1f);           // 0 = 가운데, 1 = 가장자리
            float a = Mathf.SmoothStep(0f, 1f, (1f - v) / 0.35f);     // 가장자리만 살짝 부드럽게
            for (int x = 0; x < 4; x++) px[y * 4 + x] = new Color(1f, 1f, 1f, a);
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    // 가로로 긴 빛 줄: 세로는 부드럽게, 양끝은 서서히 흐려진다. 크기 1×1칸
    private static Sprite MakeLineSprite(int w, int h)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float u = (x + 0.5f) / w, v = (y + 0.5f) / h * 2f - 1f;
            float ends = Mathf.SmoothStep(0f, 1f, Mathf.Min(u, 1f - u) / 0.18f);
            px[y * w + x] = new Color(1f, 1f, 1f, Mathf.Exp(-v * v * 5f) * ends);
        }
        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), h);   // 높이 1칸, 너비 w/h칸
    }

    private static Sprite MakeSprite(int n, System.Func<float, float> alphaByDistance)
    {
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[n * n];
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
            px[y * n + x] = new Color(1f, 1f, 1f, alphaByDistance(Mathf.Sqrt(dx * dx + dy * dy)));
        }
        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);   // 크기 1 = 1칸
    }
}
