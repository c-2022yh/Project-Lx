using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// 땅 타일맵 모양을 따라 "손으로 그린 듯한" 땅 그림을 구워 낸다 (할로우 나이트·나인 솔즈식 시안용).
///   - 충돌은 타일맵 그대로 쓰고, 보이는 그림만 이 그림으로 바꾼다.
///   - 굵은 외곽선 + 단색 2~3단 명암 + 윗면 풀/이끼/눈 + 안쪽으로 갈수록 검게.
///   - 32칸씩 잘라 PNG로 저장한다 (Assets/Sprites/Story/Generated/Terrain).
/// 나중에 진짜 그림이 오면: 이 그림을 끄고 그 자리에 그린 덩어리 그림을 놓으면 된다.
/// </summary>
public static class TerrainSkinBaker
{
    public const string OutDir = "Assets/Sprites/Story/Generated/Terrain";
    public const int PxPerCell = 32;
    private const int Chunk = 32;            // 그림 한 장 = 32x32칸
    private const int MaxDist = 8;           // 이보다 깊으면 그냥 까맣게
    private const float Outline = 0.09f;     // 외곽선 두께 (칸)
    private const float RimWidth = 0.14f;    // 외곽선 안쪽 밝은 띠

    public enum Cap { None, Grass, Moss, Snow }

    /// <summary>구역별 땅 색.</summary>
    public class Palette
    {
        public Color32 ink, rim, b1, b2, b3, deep, cap, capDark, grass;
        public Cap capKind;
        public float capThick = 0.4f;
        public float bladeHeight = 0.4f;
        public bool bark;
    }

    /// <summary>칸 사각형(x0,y0 포함 ~ x1,y1 미포함) 안이면 이 색. 겹치면 priority 큰 쪽.</summary>
    public struct Region
    {
        public RectInt cells;
        public int priority;
        public Palette palette;
        public Region(int x0, int y0, int x1, int y1, int priority, Palette palette)
        {
            cells = new RectInt(x0, y0, x1 - x0, y1 - y0);
            this.priority = priority;
            this.palette = palette;
        }
    }

    public struct Piece
    {
        public string path;
        public Vector3 position;   // 그림 왼쪽 아래 (월드)
    }

    private static Color32 C(int r, int g, int b) => new Color32((byte)r, (byte)g, (byte)b, 255);

    public static readonly Palette Cave = new Palette
    {
        ink = C(5, 12, 14), rim = C(36, 70, 70), b1 = C(20, 40, 43), b2 = C(13, 27, 30), b3 = C(9, 19, 22), deep = C(6, 13, 15),
        cap = C(48, 98, 84), capDark = C(24, 56, 50), grass = C(54, 110, 94), capKind = Cap.Moss, capThick = 0.24f, bladeHeight = 0.16f
    };
    // 수문 물레터: 젖은 검푸른 돌, 윗면에 짙은 물이끼
    public static readonly Palette Sluice = new Palette
    {
        ink = C(5, 11, 16), rim = C(48, 82, 92), b1 = C(22, 40, 50), b2 = C(15, 28, 36), b3 = C(10, 19, 26), deep = C(5, 11, 15),
        cap = C(42, 96, 92), capDark = C(20, 52, 54), grass = C(50, 112, 104), capKind = Cap.Moss, capThick = 0.22f, bladeHeight = 0.12f
    };
    public static readonly Palette Forest = new Palette
    {
        ink = C(10, 14, 20), rim = C(56, 70, 80), b1 = C(31, 41, 50), b2 = C(22, 30, 37), b3 = C(15, 21, 27), deep = C(10, 14, 19),
        cap = C(72, 106, 84), capDark = C(38, 62, 52), grass = C(80, 118, 90), capKind = Cap.Grass, capThick = 0.3f, bladeHeight = 0.36f
    };
    public static readonly Palette Cold = new Palette
    {
        ink = C(12, 16, 24), rim = C(92, 110, 132), b1 = C(52, 64, 82), b2 = C(36, 46, 62), b3 = C(24, 32, 46), deep = C(14, 18, 28),
        cap = C(205, 220, 235), capDark = C(128, 148, 172), grass = C(205, 220, 235), capKind = Cap.Snow, capThick = 0.3f, bladeHeight = 0f
    };
    public static readonly Palette Mine = new Palette
    {
        ink = C(10, 6, 6), rim = C(74, 48, 40), b1 = C(42, 28, 24), b2 = C(30, 20, 17), b3 = C(21, 14, 12), deep = C(12, 8, 7),
        cap = C(74, 48, 40), capDark = C(30, 20, 17), grass = C(0, 0, 0), capKind = Cap.None
    };
    public static readonly Palette Bark = new Palette
    {
        ink = C(16, 12, 9), rim = C(96, 74, 56), b1 = C(72, 56, 42), b2 = C(58, 45, 34), b3 = C(44, 34, 26), deep = C(26, 20, 15),
        cap = C(72, 106, 84), capDark = C(38, 62, 52), grass = C(80, 118, 90), capKind = Cap.Moss, capThick = 0.2f, bladeHeight = 0.18f, bark = true
    };

    // ───────── 굽기 ─────────

    private static bool[,] solid;
    private static float[,] sdf;
    private static int[,] up;
    private static Palette[,] pal;
    private static int gx0, gy0, gw, gh;

    /// <summary>땅 타일맵을 그림으로 굽는다. 저장한 그림 조각 목록을 돌려준다.</summary>
    public static List<Piece> Bake(Tilemap ground, Region[] regions, Palette fallback, string subFolder = null)
    {
        // 맵마다 그림이 섞이지 않게 하위 폴더를 쓴다 (1막 테스트 맵은 OutDir 바로 아래)
        string outDir = string.IsNullOrEmpty(subFolder) ? OutDir : OutDir + "/" + subFolder;
        var pieces = new List<Piece>();
        ground.CompressBounds();
        BoundsInt b = ground.cellBounds;
        const int pad = 2;
        gx0 = b.xMin - pad;
        gy0 = b.yMin - pad;
        gw = b.size.x + pad * 2;
        gh = b.size.y + pad * 2;

        solid = new bool[gw, gh];
        for (int i = 0; i < gw; i++)
        for (int j = 0; j < gh; j++)
            solid[i, j] = ground.HasTile(new Vector3Int(gx0 + i, gy0 + j, 0));

        BuildSdf();
        BuildUp();
        BuildPalettes(regions, fallback);

        if (!Directory.Exists(outDir)) Directory.CreateDirectory(outDir);
        int size = Chunk * PxPerCell;
        var px = new Color32[size * size];
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);

        try
        {
            int total = Mathf.CeilToInt(gw / (float)Chunk) * Mathf.CeilToInt(gh / (float)Chunk), done = 0;
            for (int cy = 0; cy < gh; cy += Chunk)
            for (int cx = 0; cx < gw; cx += Chunk)
            {
                done++;
                EditorUtility.DisplayProgressBar("땅 그림 굽는 중", $"{done}/{total}", done / (float)total);
                if (!AnySolidNear(cx, cy)) continue;
                PaintChunk(cx, cy, px, size);
                tex.SetPixels32(px);
                tex.Apply(false);
                string path = $"{outDir}/Terrain_{gx0 + cx}_{gy0 + cy}.png".Replace("_-", "_m");
                File.WriteAllBytes(path, tex.EncodeToPNG());
                pieces.Add(new Piece { path = path, position = ground.CellToWorld(new Vector3Int(gx0 + cx, gy0 + cy, 0)) });
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            Object.DestroyImmediate(tex);
        }

        AssetDatabase.Refresh();
        return pieces;
    }

    private static bool AnySolidNear(int cx, int cy)
    {
        for (int i = Mathf.Max(0, cx - 1); i < Mathf.Min(gw, cx + Chunk + 1); i++)
        for (int j = Mathf.Max(0, cy - 1); j < Mathf.Min(gh, cy + Chunk + 1); j++)
            if (solid[i, j]) return true;
        return false;
    }

    // 칸 가운데 기준 거리: 땅 안 +, 밖 -, 경계에서 0
    private static void BuildSdf()
    {
        sdf = new float[gw, gh];
        for (int i = 0; i < gw; i++)
        for (int j = 0; j < gh; j++)
        {
            bool s = solid[i, j];
            int best = int.MaxValue;
            for (int r = 1; r <= MaxDist && best > r * r; r++)
            {
                for (int dx = -r; dx <= r; dx++)
                for (int dy = -r; dy <= r; dy++)
                {
                    if (Mathf.Abs(dx) != r && Mathf.Abs(dy) != r) continue;
                    int x = Mathf.Clamp(i + dx, 0, gw - 1), y = Mathf.Clamp(j + dy, 0, gh - 1);
                    if (solid[x, y] == s) continue;
                    int d2 = dx * dx + dy * dy;
                    if (d2 < best) best = d2;
                }
            }
            float d = best == int.MaxValue ? MaxDist : Mathf.Sqrt(best) - 0.5f;
            sdf[i, j] = s ? d : -d;
        }
    }

    // 위로 몇 칸이 더 땅인지 (바로 위가 빈칸이면 0)
    private static void BuildUp()
    {
        up = new int[gw, gh];
        for (int i = 0; i < gw; i++)
        for (int j = gh - 1; j >= 0; j--)
            up[i, j] = j + 1 < gh && solid[i, j + 1] ? up[i, j + 1] + 1 : 0;
    }

    private static void BuildPalettes(Region[] regions, Palette fallback)
    {
        pal = new Palette[gw, gh];
        for (int i = 0; i < gw; i++)
        for (int j = 0; j < gh; j++)
        {
            // 경계가 반듯하지 않게 살짝 흔든다
            float jx = (Mathf.PerlinNoise((gx0 + i) * 0.13f, (gy0 + j) * 0.13f + 40f) - 0.5f) * 5f;
            float jy = (Mathf.PerlinNoise((gx0 + i) * 0.13f + 70f, (gy0 + j) * 0.13f) - 0.5f) * 5f;
            Vector2Int c = new Vector2Int(Mathf.RoundToInt(gx0 + i + jx), Mathf.RoundToInt(gy0 + j + jy));
            Vector2Int exact = new Vector2Int(gx0 + i, gy0 + j);
            Palette p = fallback;
            int pri = int.MinValue;
            foreach (Region r in regions)
            {
                // 나무껍질처럼 좁은 곳은 흔들지 않는다
                Vector2Int test = r.palette.bark ? exact : c;
                if (r.priority > pri && r.cells.Contains(test)) { p = r.palette; pri = r.priority; }
            }
            pal[i, j] = p;
        }
    }

    private static float Sample(float u, float v)
    {
        float fx = u - 0.5f, fy = v - 0.5f;
        int ix = Mathf.FloorToInt(fx), iy = Mathf.FloorToInt(fy);
        float tx = fx - ix, ty = fy - iy;
        float a = S(ix, iy), b = S(ix + 1, iy), c = S(ix, iy + 1), d = S(ix + 1, iy + 1);
        return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
    }

    private static float S(int i, int j) => sdf[Mathf.Clamp(i, 0, gw - 1), Mathf.Clamp(j, 0, gh - 1)];
    private static bool Solid(int i, int j) => i >= 0 && j >= 0 && i < gw && j < gh && solid[i, j];

    private static float Hash(int n)
    {
        n = (n << 13) ^ n;
        return ((n * (n * n * 15731 + 789221) + 1376312589) & 0x7fffffff) / 2147483647f;
    }

    private static void PaintChunk(int cx, int cy, Color32[] px, int size)
    {
        var clear = new Color32(0, 0, 0, 0);
        for (int py = 0; py < size; py++)
        for (int pxl = 0; pxl < size; pxl++)
        {
            float u = cx + (pxl + 0.5f) / PxPerCell;
            float v = cy + (py + 0.5f) / PxPerCell;
            px[py * size + pxl] = Shade(u, v, clear);
        }
    }

    private static Color32 Shade(float u, float v, Color32 clear)
    {
        float raw = Sample(u, v);
        if (raw < -0.9f) return clear;
        int ci = Mathf.Clamp(Mathf.FloorToInt(u), 0, gw - 1), cj = Mathf.Clamp(Mathf.FloorToInt(v), 0, gh - 1);
        Palette p = pal[ci, cj];
        if (raw > 3.6f) return p.deep;

        float wu = gx0 + u, wv = gy0 + v;   // 월드 칸 좌표 (다시 구워도 무늬가 같게)
        float n = (Mathf.PerlinNoise(wu * 0.55f + 31f, wv * 0.55f + 7f) - 0.5f) * 0.36f
                + (Mathf.PerlinNoise(wu * 2.3f + 3f, wv * 2.3f + 91f) - 0.5f) * 0.12f;
        float d = raw + n;

        if (d < 0f) return Blade(p, u, d, ci, cj, wu, clear);
        if (d < Outline) return p.ink;

        // 윗면 덮개 (풀·이끼·눈)
        if (p.capKind != Cap.None && Solid(ci, cj))
        {
            float topDist = up[ci, cj] + (cj + 1 - v) + n;
            float capT = p.capThick * (0.75f + 0.5f * Mathf.PerlinNoise(wu * 1.7f, 5f));
            if (topDist < capT) return topDist > capT - 0.07f ? p.capDark : p.cap;
        }

        if (d < Outline + RimWidth)
        {
            float gy = Sample(u, v + 0.25f) - Sample(u, v - 0.25f);   // + 이면 아래가 바깥 (천장)
            return gy > 0.15f ? p.b3 : p.rim;
        }

        if (p.bark)
        {
            float stripe = Mathf.PerlinNoise(wu * 3.2f, wv * 0.25f);
            return stripe > 0.56f ? p.b1 : stripe > 0.42f ? p.b2 : p.b3;
        }

        float depth = d + (Mathf.PerlinNoise(wu * 0.8f + 11f, wv * 0.8f) - 0.5f) * 0.9f;
        // 땅굴처럼: 가장자리만 그림이 있고 안쪽은 금방 어둠에 묻힌다 (화면 밖 어둠과 이어지게)
        Color32 c = depth < 0.9f ? p.b1 : depth < 1.7f ? p.b2 : depth < 2.6f ? p.b3 : p.deep;
        if (depth < 1.7f && Mathf.PerlinNoise(wu * 4.1f, wv * 4.1f + 50f) > 0.72f)
            c = Color32.Lerp(c, p.rim, 0.28f);   // 돌 얼룩
        return c;
    }

    // 윗면 위로 솟은 풀잎
    private static Color32 Blade(Palette p, float u, float d, int ci, int cj, float wu, Color32 clear)
    {
        if (p.bladeHeight <= 0f || p.capKind == Cap.None) return clear;
        bool surface = (Solid(ci, cj) && !Solid(ci, cj + 1)) || (!Solid(ci, cj) && Solid(ci, cj - 1));
        if (!surface) return clear;

        float bu = wu * 7f;
        int bi = Mathf.FloorToInt(bu);
        float local = bu - bi;
        float h = p.bladeHeight * (0.3f + 0.7f * Hash(bi));
        float prof = 1f - Mathf.Abs(local - 0.5f) * 2f;
        float top = h * Mathf.Pow(prof, 0.6f);
        float above = -d;
        if (above >= top) return clear;
        return top - above < 0.045f || prof < 0.18f ? p.ink : p.grass;
    }
}
