using UnityEngine;

/// <summary>
/// 막타 연출에 쓰는 그림을 코드로 만든다 (다른 게임 그림 없이, 하얀 모양 + 알파만).
/// 색은 SpriteRenderer.color로 입힌다. 모든 그림은 가로 1유닛 크기.
/// </summary>
public static class FinisherSprites
{
    private static Sprite ring, dot, streak, blade, smoke, spark, square, disc, fadeH;

    /// <summary>꽉 찬 흰 사각형 (화면 플래시).</summary>
    public static Sprite Square => square != null ? square : square = Make(8, 8, (u, v) => 1f);

    /// <summary>왼쪽 투명 → 오른쪽 불투명 가로 그라데이션 (시안의 대시 잔상 띠).</summary>
    public static Sprite FadeH => fadeH != null ? fadeH : fadeH = Make(64, 4, (u, v) => Mathf.Clamp01((u + 1f) * 0.5f));

    /// <summary>얇은 고리 (가장자리가 부드러움).</summary>
    public static Sprite Ring => ring != null ? ring : ring = Make(256, 256, (u, v) =>
    {
        float r = Mathf.Sqrt(u * u + v * v);
        float band = 1f - Mathf.Abs(r - 0.9f) / 0.05f;
        return Mathf.Clamp01(band) * Mathf.Clamp01(band);
    });

    /// <summary>가장자리만 살짝 부드러운 꽉 찬 원 (그을음 덩어리).</summary>
    public static Sprite Disc => disc != null ? disc : disc = Make(64, 64, (u, v) =>
        Mathf.Clamp01((1f - Mathf.Sqrt(u * u + v * v)) / 0.06f));

    /// <summary>가운데가 밝은 둥근 빛.</summary>
    public static Sprite Dot => dot != null ? dot : dot = Make(64, 64, (u, v) =>
    {
        float r = Mathf.Clamp01(Mathf.Sqrt(u * u + v * v));
        float a = 1f - r;
        return a * a;
    });

    /// <summary>가로로 긴 빛 줄기 (양 끝이 뾰족). 십자 섬광·가는 선에 쓴다.</summary>
    public static Sprite Streak => streak != null ? streak : streak = Make(256, 16, (u, v) =>
    {
        float along = 1f - Mathf.Abs(u);
        float across = 1f - Mathf.Abs(v);
        return Mathf.Clamp01(Mathf.Pow(along, 0.6f) * across * across);
    });

    public static Sprite Blade => blade != null ? blade : blade = Make(256, 48, (u, v) =>
    {
        float along = (u + 1f) * 0.5f;
        float width = Mathf.Min(Mathf.Lerp(0.70f, 0.83f, Mathf.Clamp01(along * 4f)), (1f - along) * 4.3f);
        return Mathf.Clamp01((width - Mathf.Abs(v)) * 16f) * Mathf.Clamp01(along * 55f);
    });

    /// <summary>불티: 짧고 굵은 빛 조각.</summary>
    public static Sprite Spark => spark != null ? spark : spark = Make(32, 12, (u, v) =>
    {
        float along = 1f - Mathf.Abs(u);
        float across = 1f - Mathf.Abs(v);
        return Mathf.Clamp01(along * across * 1.6f);
    });

    /// <summary>울퉁불퉁한 연기 덩어리.</summary>
    public static Sprite Smoke => smoke != null ? smoke : smoke = Make(96, 96, (u, v) =>
    {
        float r = Mathf.Sqrt(u * u + v * v);
        float n = Mathf.PerlinNoise(u * 2.6f + 3.1f, v * 2.6f + 7.7f) * 0.7f
                + Mathf.PerlinNoise(u * 6f + 11f, v * 6f + 5f) * 0.3f;
        float edge = 0.55f + n * 0.45f;
        float a = Mathf.Clamp01((edge - r) / 0.35f);
        return a * (0.65f + n * 0.35f);
    });

    // ───────── 막타 캔버스(FinisherCanvas)용 텍스처: HTML 시안의 그림과 같다 ─────────

    private static readonly System.Collections.Generic.Dictionary<int, Texture2D> glows = new System.Collections.Generic.Dictionary<int, Texture2D>();
    private static Texture2D lineTex;

    /// <summary>
    /// 시안의 spr(rgb): 128px 둥근 빛. 가운데 흰색 → 0.15에서 rgb(0.9) → 0.45에서 rgb(0.28) → 가장자리 투명.
    /// 색이 들어간 그림이라 정점 색은 흰색으로 쓴다.
    /// </summary>
    public static Texture2D Glow(Color32 rgb)
    {
        int key = rgb.r << 16 | rgb.g << 8 | rgb.b;
        if (glows.TryGetValue(key, out Texture2D t) && t != null) return t;
        const int S = 128;
        var c = new Color(rgb.r / 255f, rgb.g / 255f, rgb.b / 255f);
        // (위치, 색, 알파). 캔버스처럼 미리 곱한 색으로 섞는다.
        float[] at = { 0f, 0.15f, 0.45f, 1f };
        Color[] col = { Color.white, c, c, c };
        float[] al = { 1f, 0.9f, 0.28f, 0f };
        t = NewTex(S, S, false);
        var px = new Color32[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float dx = x + 0.5f - S * 0.5f, dy = y + 0.5f - S * 0.5f;
                float r = Mathf.Sqrt(dx * dx + dy * dy) / (S * 0.5f);
                int i = 0;
                while (i < at.Length - 2 && r > at[i + 1]) i++;
                float f = Mathf.Clamp01((r - at[i]) / (at[i + 1] - at[i]));
                float a = Mathf.Lerp(al[i], al[i + 1], f);
                Color pre = Color.Lerp(col[i] * al[i], col[i + 1] * al[i + 1], f);
                Color straight = a > 0.0001f ? pre / a : Color.clear;
                straight.a = r >= 1f ? 0f : a;
                px[y * S + x] = straight;
            }
        t.SetPixels32(px);
        t.Apply(false, true);
        glows[key] = t;
        return t;
    }

    /// <summary>선 그림: 가로로는 꽉 차고, 세로(두께) 방향 가장자리만 1px쯤 부드럽다 (캔버스의 선 긋기).</summary>
    public static Texture2D Line
    {
        get
        {
            if (lineTex != null) return lineTex;
            const int W = 4, H = 32;
            lineTex = NewTex(W, H, false);
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
            {
                float v = Mathf.Abs((y + 0.5f) / H * 2f - 1f);
                byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01((1f - v) * H * 0.5f) * 255f);
                for (int x = 0; x < W; x++) px[y * W + x] = new Color32(255, 255, 255, a);
            }
            lineTex.SetPixels32(px);
            lineTex.Apply(false, true);
            return lineTex;
        }
    }

    /// <summary>초승달을 그릴 빈 텍스처 (256px). 매 프레임 DrawCrescent로 다시 그린다.</summary>
    public static Texture2D NewCrescentTexture() => NewTex(CrescentSize, CrescentSize, true);

    private const int CrescentSize = 256;

    /// <summary>
    /// 시안의 crescent(off, thin): 보름달(왼쪽이 밝은 흰보라 → 가장자리 보라)에서
    /// (중심 + off·r, 중심 - off·r·0.12)에 같은 크기(thin이면 1.02배) 원을 지워 초승달을 만든다. off ≥ 2면 보름달.
    /// 시안 캔버스는 y가 아래로 커지므로 텍스처 줄을 뒤집어 같은 모양이 되게 한다.
    /// </summary>
    public static void DrawCrescent(Texture2D tex, Color32[] buffer, float off, bool thin)
    {
        const int S = CrescentSize;
        float r = S * 0.36f, c = S * 0.5f;
        // 그라데이션: 시작 원 (c - 0.3r, c) 반지름 0 → 끝 원 (c, c) 반지름 r
        float x0 = c - r * 0.3f, y0 = c, dX = r * 0.3f;
        float qa = dX * dX - r * r;
        Color32 c0 = new Color32(255, 250, 255, 255), c1 = new Color32(225, 205, 255, 255), c2 = new Color32(185, 150, 255, 255);
        bool bite = off < 2f;
        float bx = c + off * r, by = c - off * r * 0.12f, br = r * (thin ? 1.02f : 1f);
        for (int row = 0; row < S; row++)
        {
            float py = S - 1 - row + 0.5f; // 시안 좌표 (아래로 +)
            for (int x = 0; x < S; x++)
            {
                float pxx = x + 0.5f;
                float ddx = pxx - c, ddy = py - c;
                float dist = Mathf.Sqrt(ddx * ddx + ddy * ddy);
                float cover = Mathf.Clamp01(r - dist + 0.5f);
                if (bite && cover > 0f)
                {
                    float ex = pxx - bx, ey = py - by;
                    float bd = Mathf.Sqrt(ex * ex + ey * ey);
                    cover *= 1f - Mathf.Clamp01(br - bd + 0.5f);
                }
                if (cover <= 0f) { buffer[row * S + x] = default; continue; }
                // 두 원 그라데이션의 t
                float qx = pxx - x0, qy = py - y0;
                float qb = -2f * (qx * dX);
                float qc = qx * qx + qy * qy;
                float disc = Mathf.Max(0f, qb * qb - 4f * qa * qc);
                float t = Mathf.Clamp01((-qb - Mathf.Sqrt(disc)) / (2f * qa));
                Color32 col = t < 0.7f ? Color32.Lerp(c0, c1, t / 0.7f) : Color32.Lerp(c1, c2, (t - 0.7f) / 0.3f);
                col.a = (byte)Mathf.RoundToInt(cover * 255f);
                buffer[row * S + x] = col;
            }
        }
        tex.SetPixels32(buffer);
        tex.Apply(false, false);
    }

    public static Color32[] NewCrescentBuffer() => new Color32[CrescentSize * CrescentSize];

    private static Texture2D NewTex(int w, int h, bool dynamic)
    {
        return new Texture2D(w, h, TextureFormat.RGBA32, false, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.DontSave,
            name = dynamic ? "FinisherCrescent" : "FinisherFx"
        };
    }

    private static Sprite Make(int w, int h, System.Func<float, float, float> alpha)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.DontSave,
            name = "FinisherFx"
        };
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            float v = (y + 0.5f) / h * 2f - 1f;
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w * 2f - 1f;
                byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha(u, v)) * 255f);
                px[y * w + x] = new Color32(255, 255, 255, a);
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        var s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), w);
        s.hideFlags = HideFlags.DontSave;
        return s;
    }
}
