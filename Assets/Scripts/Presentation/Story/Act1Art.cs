using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 1막 시작 연출의 그림과 도우미.
///
/// 그림은 Resources/Story/Act1/ 에 아래 이름의 PNG(Sprite)로 넣으면 바로 쓴다. 없으면 임시 도형으로 그린다.
///   Act1_BudClosed     닫힌 꽃봉오리 (밑동이 그림 아래쪽 끝)
///   Act1_BudOpen       터져서 벌어진 꽃봉오리 (같은 밑동)
///   Act1_BudPov        봉오리 안에서 본 화면 (1920×1080, 가운데가 반투명하게 비치는 꽃잎 테두리)
///   Act1_Petal         꽃잎 한 장
///   Act1_Puddle        물웅덩이 (가로로 긴 타원)
///   Act1_Guide1~4      해치 날갯짓(둥실) 그림. 오른쪽을 보게. 1장만 있어도 된다
///   Act1_GaramIdle     검은 검사 서 있기 (발끝이 그림 아래쪽 끝, 오른쪽을 보게)
///   Act1_GaramRaise    검은 검사 칼 들기
///   Act1_GaramRun1~4   검은 검사 달리기
///   Act1_GuidePortrait, Act1_GaramPortrait   대화창 초상화 (화자 이름 "해치", "검은 검사" 줄에 붙는다)
/// 크기는 그림 크기와 상관없이 정해진 높이(아래 상수)로 맞춘다.
/// 보주는 기존 Resources/Story/Intro_Orb 를 쓴다.
/// </summary>
public static class Act1Art
{
    public const string Folder = "Story/Act1/";

    public const float GuideHeight = 1.2f;
    public const float GaramHeight = 3.1f;

    // ── 그림 ───────────────────────────────

    public static Sprite BudClosed => Load("Act1_BudClosed") ?? Make("BudClosed", 160, 220, new Vector2(0.5f, 0f), BudClosedPixel);
    public static Sprite BudOpen => Load("Act1_BudOpen") ?? Make("BudOpen", 200, 220, new Vector2(0.5f, 0f), BudOpenPixel);
    public static Sprite BudPov => Load("Act1_BudPov") ?? Make("BudPov", 256, 144, new Vector2(0.5f, 0.5f), PovPixel);
    public static Sprite Petal => Load("Act1_Petal") ?? Make("Petal", 32, 20, new Vector2(0.5f, 0.5f), PetalPixel);
    public static Sprite Puddle => Load("Act1_Puddle") ?? Make("Puddle", 192, 30, new Vector2(0.5f, 0.5f), PuddlePixel);
    public static Sprite Soft => Make("Soft", 64, 64, new Vector2(0.5f, 0.5f), SoftPixel);
    public static Sprite Ring => Make("Ring", 128, 128, new Vector2(0.5f, 0.5f), RingPixel);
    public static Sprite Orb => Resources.Load<Sprite>("Story/Intro_Orb") ?? Make("Orb", 64, 64, new Vector2(0.5f, 0.5f), OrbPixel);

    public static Sprite[] GuideFrames
    {
        get
        {
            Sprite[] loaded = LoadFrames("Act1_Guide");
            if (loaded.Length > 0) return loaded;
            return new[]
            {
                Make("Guide1", 96, 96, new Vector2(0.5f, 0.5f), (u, v) => GuidePixel(u, v, 1f)),
                Make("Guide2", 96, 96, new Vector2(0.5f, 0.5f), (u, v) => GuidePixel(u, v, 0.92f)),
            };
        }
    }

    public static Sprite GaramIdle => Load("Act1_GaramIdle") ?? Make("GaramIdle", 90, 220, new Vector2(0.5f, 0f), (u, v) => GaramPixel(u, v, false));
    public static Sprite GaramRaise => Load("Act1_GaramRaise") ?? Make("GaramRaise", 90, 220, new Vector2(0.5f, 0f), (u, v) => GaramPixel(u, v, true));
    public static Sprite[] GaramRun => LoadFrames("Act1_GaramRun");

    public static Sprite Load(string name) => Resources.Load<Sprite>(Folder + name);

    private static Sprite[] LoadFrames(string prefix)
    {
        var list = new List<Sprite>();
        for (int i = 1; i <= 8; i++)
        {
            Sprite s = Load(prefix + i);
            if (s == null) break;
            list.Add(s);
        }
        return list.ToArray();
    }

    // ── 지형 ───────────────────────────────

    /// <summary>
    /// x에서 서 있는 높이. TutorialMapBuilder.Layout()의 Floor 값 + 1과 같다.
    /// 맵 빌더에서 바닥을 바꾸면 여기도 같이 고친다.
    /// </summary>
    public static float GroundAt(float x)
    {
        int ix = Mathf.FloorToInt(x);
        if (ix <= 21) return 1f;
        if (ix <= 29) return 3f;
        if (ix <= 35) return 5f;
        if (ix <= 39) return 3f;
        if (ix <= 47) return 5f;
        if (ix <= 53) return 3f;
        if (ix <= 77) return 5f;
        if (ix <= 81) return 11f;
        if (ix <= 113) return 3f;
        if (ix <= 117) return 15f;
        return 5f;
    }

    // ── 오브젝트 ───────────────────────────

    /// <summary>그림을 정해진 높이로 맞춰 놓는다. parent가 없으면 맨 위에 만든다.</summary>
    public static SpriteRenderer NewSprite(string name, Transform parent, Sprite sprite, float height, int layer, int order)
    {
        GameObject go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sortingLayerID = layer;
        sr.sortingOrder = order;
        SetSprite(sr, sprite, height);
        return sr;
    }

    public static void SetSprite(SpriteRenderer sr, Sprite sprite, float height)
    {
        sr.sprite = sprite;
        float h = sprite != null ? sprite.bounds.size.y : 1f;
        float k = h > 0.0001f ? height / h : 1f;
        sr.transform.localScale = new Vector3(k, k, 1f);
    }

    /// <summary>그림 아래쪽 끝이 부모 위치(발끝)에 오게 한다. 그림 기준점이 가운데여도 맞는다.</summary>
    public static void AnchorFeet(SpriteRenderer sr)
    {
        if (sr.sprite == null) return;
        float bottom = sr.sprite.bounds.min.y * sr.transform.localScale.y;
        sr.transform.localPosition = new Vector3(0f, -bottom, 0f);
    }

    public static IEnumerator Shake(Transform t, float time, float amount)
    {
        Vector3 home = t.localPosition;
        for (float e = 0f; e < time; e += Time.deltaTime)
        {
            t.localPosition = home + new Vector3(UnityEngine.Random.Range(-amount, amount), 0f, 0f);
            yield return null;
        }
        t.localPosition = home;
    }

    /// <summary>캐릭터·바닥 쪽만 비추는 점 조명 (배경·UI 제외).</summary>
    public static Light2D AddLight(GameObject go, Color color, float intensity, float radius)
    {
        Light2D l = go.AddComponent<Light2D>();
        l.lightType = Light2D.LightType.Point;
        l.color = color;
        l.intensity = intensity;
        l.pointLightOuterRadius = radius;
        l.pointLightInnerRadius = 0f;
        l.falloffIntensity = 0.6f;
        l.shadowsEnabled = false;
        var ids = new List<int>();
        foreach (SortingLayer sl in SortingLayer.layers)
            if (sl.name != "UI" && sl.name != "BackGround") ids.Add(sl.id);
        l.targetSortingLayers = ids.ToArray();
        return l;
    }

    // ── 임시 도형 ───────────────────────────

    private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    private static Sprite Make(string key, int w, int h, Vector2 pivot, Func<float, float, Color> pixel)
    {
        if (cache.TryGetValue(key, out Sprite cached) && cached != null) return cached;

        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            name = "Act1_" + key,
        };
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                px[y * w + x] = pixel((x + 0.5f) / w, (y + 0.5f) / h);
        tex.SetPixels(px);
        tex.Apply();

        Sprite s = Sprite.Create(tex, new Rect(0, 0, w, h), pivot, Mathf.Max(w, h));
        s.name = tex.name;
        cache[key] = s;
        return s;
    }

    private static float Smooth(float edge0, float edge1, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(edge0, edge1, x));

    private static Color SoftPixel(float u, float v)
    {
        float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f;
        float a = Mathf.Clamp01(1f - d);
        return new Color(1f, 1f, 1f, a * a);
    }

    private static Color RingPixel(float u, float v)
    {
        float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f;
        float a = Mathf.Clamp01(1f - Mathf.Abs(d - 0.86f) / 0.12f);
        return new Color(1f, 1f, 1f, a);
    }

    private static Color OrbPixel(float u, float v)
    {
        float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f;
        float a = Smooth(1f, 0.85f, d);
        Color c = Color.Lerp(new Color(0.95f, 0.98f, 1f), new Color(0.45f, 0.65f, 1f), d);
        c.a = a;
        return c;
    }

    // 닫힌 봉오리: 아래가 둥글고 위로 갈수록 뾰족한 물방울 모양. 밑은 푸른빛, 끝은 연분홍
    private static Color BudClosedPixel(float u, float v)
    {
        float x = (u - 0.5f) * 2f;
        float half = 0.9f * Mathf.Sin(Mathf.PI * Mathf.Pow(Mathf.Clamp01(v * 0.97f), 0.72f));
        if (half <= 0f) return Color.clear;
        float k = Mathf.Abs(x) / half;
        float a = Smooth(1f, 0.92f, k);
        Color c = Color.Lerp(new Color(0.32f, 0.47f, 0.66f), new Color(0.96f, 0.82f, 0.9f), Mathf.Pow(v, 0.8f));
        c *= Mathf.Lerp(1f, 0.72f, k * k);           // 가장자리 어둡게
        if (Mathf.Abs(x) < 0.02f && v > 0.25f) c *= 1.15f;   // 꽃잎 겹친 선
        c.a = a;
        return c;
    }

    // 벌어진 봉오리: 가운데 꽃받침 + 양옆으로 벌어진 꽃잎
    private static Color BudOpenPixel(float u, float v)
    {
        float cup = Ellipse(u, v, 0.5f, 0.2f, 0.32f, 0.2f);
        float left = Ellipse(Rotate(u, v, 0.3f, 0.3f, 35f), 0.3f, 0.48f, 0.12f, 0.3f);
        float right = Ellipse(Rotate(u, v, 0.7f, 0.3f, -35f), 0.7f, 0.48f, 0.12f, 0.3f);
        float a = Mathf.Max(cup, Mathf.Max(left, right));
        if (a <= 0f) return Color.clear;
        Color c = Color.Lerp(new Color(0.32f, 0.47f, 0.66f), new Color(0.98f, 0.86f, 0.93f), Mathf.Clamp01(v * 1.4f));
        c.a = a;
        return c;
    }

    private static float Ellipse(float u, float v, float cx, float cy, float rx, float ry)
    {
        float dx = (u - cx) / rx, dy = (v - cy) / ry;
        return Smooth(1f, 0.9f, Mathf.Sqrt(dx * dx + dy * dy));
    }

    private static float Ellipse(Vector2 p, float cx, float cy, float rx, float ry) => Ellipse(p.x, p.y, cx, cy, rx, ry);

    private static Vector2 Rotate(float u, float v, float cx, float cy, float degrees)
    {
        float r = degrees * Mathf.Deg2Rad;
        float dx = u - cx, dy = v - cy;
        return new Vector2(cx + dx * Mathf.Cos(r) - dy * Mathf.Sin(r), cy + dx * Mathf.Sin(r) + dy * Mathf.Cos(r));
    }

    // 봉오리 안 시점: 가장자리는 꽃잎으로 막히고 가운데만 반투명하게 비친다
    private static Color PovPixel(float u, float v)
    {
        Vector2 d = new Vector2((u - 0.5f) * 1.78f, v - 0.5f) * 2f;
        float r = d.magnitude;
        float ang = Mathf.Atan2(d.y, d.x);
        float seams = 0.08f * Mathf.Cos(ang * 5f);
        float a = Mathf.Lerp(0.35f, 1f, Smooth(0.55f, 1.25f, r + seams));
        Color c = Color.Lerp(new Color(0.55f, 0.35f, 0.48f), new Color(0.2f, 0.12f, 0.2f), Smooth(0.6f, 1.6f, r));
        c.a = a;
        return c;
    }

    private static Color PetalPixel(float u, float v)
    {
        float a = Ellipse(u, v, 0.5f, 0.5f, 0.48f, 0.42f);
        return new Color(1f, 1f, 1f, a);
    }

    private static Color PuddlePixel(float u, float v)
    {
        float a = Ellipse(u, v, 0.5f, 0.5f, 0.5f, 0.45f) * 0.55f;
        return new Color(0.45f, 0.62f, 0.85f, a);
    }

    // 해치 임시 그림: 동그란 몸, 밝은 배, 뿔 하나, 까만 눈 둘 (오른쪽을 본다)
    private static Color GuidePixel(float u, float v, float squash)
    {
        float vy = 0.5f + (v - 0.5f) / squash;
        float bodyA = Ellipse(u, vy, 0.5f, 0.45f, 0.36f, 0.34f);
        float horn = (vy > 0.74f && vy < 0.93f && Mathf.Abs(u - 0.55f) < (0.93f - vy) * 0.35f) ? 1f : 0f;
        float a = Mathf.Max(bodyA, horn);
        if (a <= 0f) return Color.clear;

        Color c = new Color(1f, 0.62f, 0.28f);
        float belly = Ellipse(u, vy, 0.52f, 0.36f, 0.2f, 0.17f);
        c = Color.Lerp(c, new Color(1f, 0.92f, 0.6f), belly);
        if (horn > 0f && bodyA < 0.5f) c = new Color(0.98f, 0.85f, 0.55f);
        float eye = Mathf.Max(Ellipse(u, vy, 0.53f, 0.55f, 0.04f, 0.055f), Ellipse(u, vy, 0.7f, 0.55f, 0.04f, 0.055f));
        c = Color.Lerp(c, new Color(0.08f, 0.06f, 0.06f), eye);
        c.a = a;
        return c;
    }

    // 검은 검사 임시 그림: 두건 쓴 검은 실루엣, 붉은 눈, 칼
    private static Color GaramPixel(float u, float v, bool raised)
    {
        float head = Ellipse(u, v, 0.5f, 0.86f, 0.17f, 0.075f);
        float width = Mathf.Lerp(0.36f, 0.24f, Mathf.InverseLerp(0.02f, 0.8f, v));
        float tatter = v < 0.12f ? 0.08f * Mathf.Sin(u * 60f) : 0f;
        float bodyA = (v > 0.02f + Mathf.Max(0f, tatter) && v < 0.82f && Mathf.Abs(u - 0.5f) < width) ? 1f : 0f;
        float sword = raised
            ? Segment(u, v, 0.66f, 0.62f, 0.86f, 0.99f, 0.02f)
            : Segment(u, v, 0.72f, 0.12f, 0.76f, 0.55f, 0.02f);
        float a = Mathf.Max(Mathf.Max(head, bodyA), sword);
        if (a <= 0f) return Color.clear;

        Color c = new Color(0.05f, 0.05f, 0.07f);
        if (sword > 0f && head < 0.5f && bodyA < 0.5f) c = new Color(0.55f, 0.58f, 0.62f);
        float eye = Mathf.Max(Ellipse(u, v, 0.52f, 0.865f, 0.03f, 0.008f), Ellipse(u, v, 0.6f, 0.865f, 0.03f, 0.008f));
        c = Color.Lerp(c, new Color(1f, 0.2f, 0.15f), eye);
        c.a = a;
        return c;
    }

    private static float Segment(float u, float v, float ax, float ay, float bx, float by, float thick)
    {
        Vector2 p = new Vector2(u, v), a = new Vector2(ax, ay), b = new Vector2(bx, by);
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
        float d = Vector2.Distance(p, a + ab * t);
        return d < thick ? 1f : 0f;
    }
}
