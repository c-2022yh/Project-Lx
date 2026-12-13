using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 타격 순간에 겹쳐 띄우는 화려한 층. HitFx가 프리팹 이펙트를 띄운 뒤 부른다.
///   번쩍(코어) → 네 갈래 별빛 → 베기 선 → 퍼지는 고리(쾅이면 한 번 더 "쿵") → 튀는 불꽃 → (쾅·처치) 화면 번쩍
/// 박자(HitBeat)에 따라 크기·개수가 달라진다: 탁은 짧고 또렷하게, 쾅은 크고 두 번 울리게.
/// 연타를 오래 이을수록(Heat) 조금씩 커진다.
///
/// 그림 파일 없이 코드로 그리고, 조각은 모아 두었다 다시 쓴다(매번 만들지 않아 가볍다).
/// 모든 움직임은 실제 시간(unscaled)이라 히트스탑으로 세상이 멈춘 동안에도 이펙트는 터진다.
/// </summary>
public class HitFlourish : MonoBehaviour
{
    private const string Layer = "Effects";
    private const int Order = 40;
    private const int MaxPieces = 64;

    private static readonly Color Core = new Color(1f, 0.98f, 0.92f);
    private static readonly Color Gold = new Color(1f, 0.8f, 0.42f);
    private static readonly Color Pearl = new Color(0.62f, 1f, 0.94f);   // 치명타: 자개빛
    private static readonly Color Ember = new Color(1f, 0.52f, 0.3f);    // 처치

    private static HitFlourish instance;
    private static Material additive;
    private static Sprite dot, star, slash, ring;

    private class Piece
    {
        public SpriteRenderer sr;
        public float start, duration, fade, spin;
        public Vector2 from, to;
        public Color color;
        public bool live;
    }

    private readonly List<Piece> pieces = new List<Piece>();
    private ParticleSystem sparks;
    private Image screen;
    private float screenStart, screenTime, screenAlpha;
    private Color screenColor;

#if UNITY_EDITOR
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => instance = null;
#endif

    /// <param name="point">맞은 자리</param>
    /// <param name="side">공격 방향 (+1 오른쪽, -1 왼쪽)</param>
    public static void Play(Vector3 point, float side, HitFxKind kind, HitBeat beat)
    {
        HitFlourish f = Ensure();
        if (f == null) return;
        f.Spawn(point, side >= 0f ? 1f : -1f, kind, beat);
    }

    private void Spawn(Vector3 p, float side, HitFxKind kind, HitBeat beat)
    {
        bool killed = kind == HitFxKind.Kill;
        bool crit = kind == HitFxKind.Critical;
        bool boss = kind == HitFxKind.Boss;
        bool big = beat.Accent || killed || crit;
        float heat = 1f + beat.Heat * 0.35f;

        // 같은 베기에서 두 번째로 맞은 적: 가볍게만 (화면이 너무 어지러워지지 않게)
        if (beat.SameSwing && !killed)
        {
            Add(dot, p, Core, 0f, 0.06f, new Vector2(0.4f, 0.4f), new Vector2(1.1f, 1.1f), 2f, 0f, 0f, 3);
            Add(star, p, Core, Random.Range(0f, 90f), 0.07f, new Vector2(0.3f, 0.3f), new Vector2(1.1f, 1.1f), 1.6f, 0f, 0f, 4);
            Sparks(p, side, beat.Rapid ? 3 : 5, Gold, 0.8f);
            return;
        }

        Color tint = killed ? Ember : crit ? Pearl : Gold;
        float s = (big ? 1.45f : 1f) * heat * (boss ? 1.2f : 1f);

        // 1) 코어 번쩍
        Add(dot, p, Core, 0f, big ? 0.1f : 0.07f, Vector2.one * 0.5f * s, Vector2.one * (big ? 2.4f : 1.5f) * s, 2.2f, 0f, 0f, 3);

        // 2) 네 갈래 별빛 (쾅이면 45도 돌린 작은 별을 하나 더)
        float a0 = Random.Range(-12f, 12f);
        Add(star, p, Core, a0, big ? 0.12f : 0.085f, Vector2.one * 0.35f * s, Vector2.one * (big ? 2.2f : 1.4f) * s, 1.4f, 0f, side * 90f, 4);
        if (big)
            Add(star, p, tint, a0 + 45f, 0.1f, Vector2.one * 0.3f * s, Vector2.one * 1.4f * s, 1.6f, 0.02f, -side * 120f, 4);

        // 3) 베기 선: 탁은 위·아래로 번갈아 기울고, 쾅은 크게 내려친다 → 눈으로도 박자가 보인다
        float slashAngle;
        if (beat.Accent) slashAngle = -side * 52f;
        else slashAngle = (beat.Chain % 2 == 0 ? 24f : -18f) * side + Random.Range(-6f, 6f);
        float len = (big ? 4.2f : 3f) * heat;
        Add(slash, p, Core, slashAngle, big ? 0.14f : 0.1f, new Vector2(0.4f * len, 2.4f * s), new Vector2(len, 0.7f * s), 1.2f, 0f, 0f, 2);
        Add(slash, p, tint, slashAngle, big ? 0.17f : 0.12f, new Vector2(0.5f * len, 3.6f * s), new Vector2(len * 1.1f, 1.1f * s), 1.5f, 0f, 0f, 1);

        // 4) 퍼지는 고리. 쾅·처치는 조금 늦게 한 번 더 울린다 ("쾅-쿵")
        Add(ring, p, tint, 0f, big ? 0.22f : 0.15f, Vector2.one * 0.3f * s, Vector2.one * (big ? 2.6f : 1.6f) * s, 1.3f, 0f, 0f, 0);
        if (big || boss)
            Add(ring, p, Core, 0f, 0.24f, Vector2.one * 0.5f * s, Vector2.one * 3.4f * s, 1.8f, 0.06f, 0f, 0);

        // 5) 불꽃: 공격 방향으로 쏟아진다
        int count = big ? 16 : 8;
        if (killed) count = 24;
        count += Mathf.RoundToInt(beat.Heat * 6f);
        if (beat.Rapid) count = Mathf.Max(3, count / 3);
        Sparks(p, side, count, tint, big ? 1.3f : 1f);

        // 6) 화면 번쩍 (쾅·처치·치명타만, 아주 짧게)
        if (killed) ScreenFlash(new Color(1f, 0.92f, 0.82f), 0.16f, 0.09f);
        else if (beat.Accent || crit) ScreenFlash(Color.white, 0.08f, 0.06f);

        // 7) 처치: 빛 터짐을 작게 하나 더
        if (killed) BloomBurst.Play(p, new Color(1f, 0.7f, 0.45f), 2.2f, Layer, Order + 6);
    }

    // ── 조각 ───────────────────────────────────

    private void Add(Sprite sprite, Vector3 pos, Color color, float angle, float duration,
                     Vector2 from, Vector2 to, float fade, float delay, float spin, int orderOffset)
    {
        Piece piece = Take();
        if (piece == null) return;
        piece.sr.sprite = sprite;
        piece.sr.sortingOrder = Order + orderOffset;
        piece.sr.transform.SetPositionAndRotation(new Vector3(pos.x, pos.y, 0f), Quaternion.Euler(0f, 0f, angle));
        piece.start = Time.unscaledTime + delay;
        piece.duration = duration;
        piece.fade = fade;
        piece.spin = spin;
        piece.from = from;
        piece.to = to;
        piece.color = color;
        piece.live = true;
        Apply(piece, 0f, delay > 0f);
    }

    private Piece Take()
    {
        Piece oldest = null;
        foreach (Piece pc in pieces)
        {
            if (!pc.live) return pc;
            if (oldest == null || pc.start < oldest.start) oldest = pc;
        }
        if (pieces.Count < MaxPieces)
        {
            var go = new GameObject("조각");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sharedMaterial = additive;
            sr.sortingLayerName = Layer;
            sr.enabled = false;
            var pc = new Piece { sr = sr };
            pieces.Add(pc);
            return pc;
        }
        return oldest;   // 너무 많으면 가장 오래된 조각을 다시 쓴다
    }

    private static void Apply(Piece pc, float t, bool hidden)
    {
        pc.sr.enabled = !hidden;
        if (hidden) return;
        float e = 1f - (1f - t) * (1f - t) * (1f - t);   // 확 퍼지고 천천히 멈춤
        Vector2 sc = Vector2.LerpUnclamped(pc.from, pc.to, e);
        pc.sr.transform.localScale = new Vector3(sc.x, sc.y, 1f);
        Color c = pc.color;
        c.a *= Mathf.Pow(1f - t, pc.fade);
        pc.sr.color = c;
    }

    private void Update()
    {
        float now = Time.unscaledTime;
        float dt = Time.unscaledDeltaTime;
        foreach (Piece pc in pieces)
        {
            if (!pc.live) continue;
            float t = (now - pc.start) / pc.duration;
            if (t < 0f) continue;
            if (t >= 1f) { pc.live = false; pc.sr.enabled = false; continue; }
            if (pc.spin != 0f) pc.sr.transform.Rotate(0f, 0f, pc.spin * dt);
            Apply(pc, t, false);
        }

        if (screen != null && screen.enabled)
        {
            float k = (now - screenStart) / screenTime;
            if (k >= 1f) screen.enabled = false;
            else
            {
                Color c = screenColor;
                c.a = screenAlpha * (1f - k) * (1f - k);
                screen.color = c;
            }
        }
    }

    // ── 불꽃 (하나의 파티클 시스템을 같이 쓴다) ─────────

    private void Sparks(Vector3 p, float side, int count, Color tint, float power)
    {
        if (sparks == null || count <= 0) return;
        var ep = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        for (int i = 0; i < count; i++)
        {
            // 대부분은 공격 방향 ±55도, 몇 개는 사방으로
            float spread = i % 4 == 0 ? 180f : 55f;
            float ang = Random.Range(-spread, spread) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(ang) * side, Mathf.Sin(ang));
            ep.position = new Vector3(p.x, p.y, 0f);
            ep.velocity = dir * Random.Range(7f, 17f) * power;
            ep.startSize = Random.Range(0.05f, 0.11f) * power;
            ep.startLifetime = Random.Range(0.14f, 0.3f);
            ep.startColor = Color.Lerp(Core, tint, Random.Range(0.2f, 1f));
            sparks.Emit(ep, 1);
        }
    }

    // ── 화면 번쩍 ───────────────────────────

    private void ScreenFlash(Color color, float alpha, float time)
    {
        if (screen == null) return;
        screenColor = color;
        screenAlpha = Mathf.Max(alpha, screen.enabled ? screen.color.a : 0f);
        screenTime = time;
        screenStart = Time.unscaledTime;
        Color c = color;
        c.a = screenAlpha;
        screen.color = c;
        screen.enabled = true;
    }

    // ── 준비 ───────────────────────────────

    private static HitFlourish Ensure()
    {
        if (instance != null) return instance;
        if (additive == null)
        {
            Shader sh = Shader.Find("ProjectLx/Mood Additive Sprite");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            if (sh == null) return null;
            additive = new Material(sh);
        }
        if (dot == null) dot = MakeSprite(64, 64, (x, y) => Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y)), 2.2f));
        if (ring == null) ring = MakeSprite(128, 128, (x, y) =>
        {
            float d = Mathf.Sqrt(x * x + y * y);
            return Mathf.Exp(-Mathf.Pow((d - 0.86f) / 0.06f, 2f));
        });
        if (star == null) star = MakeSprite(128, 128, (x, y) =>
        {
            // 가는 마름모 두 개를 십자로 겹친 네 갈래 별 + 가운데 빛
            float ax = Mathf.Abs(x), ay = Mathf.Abs(y);
            float h = Mathf.Clamp01(1f - ax - ay * 9f);
            float v = Mathf.Clamp01(1f - ay - ax * 9f);
            float core = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y) * 2.2f), 2f);
            return Mathf.Clamp01(Mathf.Max(Mathf.Max(h, v) * 1.2f, core));
        });
        if (slash == null) slash = MakeSprite(256, 32, (x, y) =>
        {
            // 가운데가 두껍고 양끝이 뾰족한 칼빛
            float half = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(x)), 0.8f);
            if (half <= 0f) return 0f;
            float k = Mathf.Abs(y) / half;
            return Mathf.Pow(Mathf.Clamp01(1f - k), 1.6f);
        }, 256);

        var go = new GameObject("[HitFlourish]");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<HitFlourish>();
        instance.BuildSparks();
        instance.BuildScreen();
        return instance;
    }

    private void BuildSparks()
    {
        var go = new GameObject("불꽃");
        go.transform.SetParent(transform, false);
        sparks = go.AddComponent<ParticleSystem>();
        sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = sparks.main;
        main.loop = false;
        main.playOnAwake = false;
        main.useUnscaledTime = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 300;
        main.startSpeed = 0f;
        main.gravityModifier = 1.2f;
        var em = sparks.emission;
        em.enabled = false;
        var shape = sparks.shape;
        shape.enabled = false;
        var lim = sparks.limitVelocityOverLifetime;
        lim.enabled = true;
        lim.limit = 0f;
        lim.drag = 6f;
        lim.dampen = 0f;
        var size = sparks.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f)));
        var col = sparks.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var r = sparks.GetComponent<ParticleSystemRenderer>();
        var mat = new Material(additive) { mainTexture = dot.texture };
        r.sharedMaterial = mat;
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.035f;
        r.lengthScale = 1.5f;
        r.sortingLayerName = Layer;
        r.sortingOrder = Order + 5;
        sparks.Play();
    }

    private void BuildScreen()
    {
        var go = new GameObject("화면 번쩍");
        go.transform.SetParent(transform, false);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 440;   // 안내 패널(460)·수록 정보(490)보다 아래
        var img = new GameObject("빛").AddComponent<Image>();
        img.transform.SetParent(go.transform, false);
        img.raycastTarget = false;
        RectTransform rt = img.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        img.enabled = false;
        screen = img;
    }

    /// <param name="f">-1~1 좌표 (x, y) → 0~1 밝기</param>
    private static Sprite MakeSprite(int w, int h, System.Func<float, float, float> f, int ppu = 0)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float u = (x + 0.5f) / w * 2f - 1f, v = (y + 0.5f) / h * 2f - 1f;
            px[y * w + x] = new Color(1f, 1f, 1f, f(u, v));
        }
        tex.SetPixels(px);
        tex.Apply();
        // 크기 1 = 월드 1칸 (긴 쪽 기준)
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), ppu > 0 ? ppu : Mathf.Max(w, h));
    }
}
