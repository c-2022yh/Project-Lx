using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// 자연물 맵 땅을 "먹선 손그림 흙덩이"로 덮는 그림을 굽는다.
///   - 땅 타일맵 칸 모양 → 거리장(SDF) → 울퉁불퉁하게 흔든 외곽선.
///   - 굵은 검은 먹선 + 맵 색(흑녹·청록) 2~4단 + 윗면 이끼·풀 띠 + 안쪽 먹 갈라짐.
///   - 충돌(Tilemap Collider)·타일은 건드리지 않는다. 보이는 그림만 바꾼다.
///   - keep 마스크 칸은 예전 구운 그림(TerrainSkinBaker) 픽셀을 그대로 옮긴다 (손대지 말아야 할 구간).
/// </summary>
public static class TerrainInkBaker
{
    public const string GroupName = "Art_Terrain_Auto";
    private const int Px = TerrainSkinBaker.PxPerCell;   // 1칸 = 32px
    private const int Chunk = 32;
    private const int MaxDist = 8;

    public enum Cap { None, Moss, Snow }

    public class Style
    {
        public Color32 ink, rim, b1, b2, b3, deep, cap, capDark, capHi, grass;
        public Cap cap_ = Cap.Moss;
        public float outline = 0.17f;    // 먹선 두께 (칸)
        public float capThick = 0.3f;
        public float blade = 0.3f;
        public float bump = 1f;          // 울퉁불퉁 세기 (얇은 발판은 작게)
    }

    public struct Area
    {
        public RectInt cells; public int priority; public Style style;
        public Area(int x0, int y0, int x1, int y1, int priority, Style style)
        { cells = new RectInt(x0, y0, x1 - x0, y1 - y0); this.priority = priority; this.style = style; }
    }

    private static Color32 C(int r, int g, int b) => new Color32((byte)r, (byte)g, (byte)b, 255);

    // 맵1·2 숲: 흑녹
    public static readonly Style Forest = new Style
    {
        ink = C(7, 11, 10), rim = C(52, 88, 72), b1 = C(32, 60, 50), b2 = C(24, 46, 40), b3 = C(17, 35, 31), deep = C(12, 26, 24),
        cap = C(60, 108, 62), capDark = C(30, 62, 40), capHi = C(96, 146, 82), grass = C(66, 120, 66)
    };
    // 튜토리얼 동굴: 어두운 청록
    public static readonly Style Cave = new Style
    {
        ink = C(6, 11, 12), rim = C(46, 84, 82), b1 = C(27, 54, 54), b2 = C(20, 42, 43), b3 = C(14, 31, 33), deep = C(10, 23, 25),
        cap = C(48, 98, 78), capDark = C(24, 56, 48), capHi = C(78, 134, 104), grass = C(52, 108, 84), capThick = 0.24f, blade = 0.18f
    };
    // 추운 구간: 흑녹 몸 + 눈
    public static readonly Style Cold = new Style
    {
        ink = C(8, 12, 14), rim = C(70, 96, 100), b1 = C(36, 58, 60), b2 = C(27, 45, 48), b3 = C(19, 34, 38), deep = C(13, 25, 29),
        cap = C(206, 220, 232), capDark = C(126, 146, 168), capHi = C(236, 244, 250), grass = C(206, 220, 232), cap_ = Cap.Snow, blade = 0f
    };
    // 맵9·10 물가: 어두운 청록 + 물이끼
    public static readonly Style Water = new Style
    {
        ink = C(5, 11, 13), rim = C(48, 92, 92), b1 = C(26, 54, 56), b2 = C(19, 42, 45), b3 = C(13, 31, 35), deep = C(9, 22, 26),
        cap = C(52, 106, 74), capDark = C(24, 60, 48), capHi = C(88, 146, 96), grass = C(58, 116, 80), capThick = 0.26f, blade = 0.2f
    };

    // ───────── 굽기 ─────────

    private static bool[,] solid;
    private static float[,] sdf;
    private static int[,] up;
    private static Style[,] sty;
    private static bool[,] keep;
    private static int gx0, gy0, gw, gh;

    /// <summary>
    /// 굽고 장면에 놓는다. parent 밑에 Art_Terrain_Auto 묶음을 만들고(있으면 안의 조각만 새로), old 묶음은 끈다.
    /// keepCell(x,y): true면 그 칸은 oldDir의 예전 그림 픽셀을 그대로 쓴다.
    /// </summary>
    public static int BakeAndPlace(Tilemap ground, Area[] areas, Style fallback, string subFolder,
        System.Func<int, int, bool> keepCell, string oldDir, Transform parent, GameObject oldGroup, string sortingLayer, int sortingOrder,
        string groupName = GroupName)
    {
        string outDir = TerrainSkinBaker.OutDir + "/" + subFolder;
        ground.CompressBounds();
        BoundsInt b = ground.cellBounds;
        const int pad = 2;
        gx0 = b.xMin - pad; gy0 = b.yMin - pad; gw = b.size.x + pad * 2; gh = b.size.y + pad * 2;

        solid = new bool[gw, gh];
        keep = new bool[gw, gh];
        for (int i = 0; i < gw; i++)
        for (int j = 0; j < gh; j++)
        {
            solid[i, j] = ground.HasTile(new Vector3Int(gx0 + i, gy0 + j, 0));
            keep[i, j] = keepCell != null && keepCell(gx0 + i, gy0 + j);
        }
        BuildSdf(); BuildUp(); BuildStyles(areas, fallback);

        if (!Directory.Exists(outDir)) Directory.CreateDirectory(outDir);
        int size = Chunk * Px;
        var px = new Color32[size * size];
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var old = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        var pieces = new List<(string path, Vector3 pos)>();
        try
        {
            int total = Mathf.CeilToInt(gw / (float)Chunk) * Mathf.CeilToInt(gh / (float)Chunk), done = 0;
            for (int cy = 0; cy < gh; cy += Chunk)
            for (int cx = 0; cx < gw; cx += Chunk)
            {
                done++;
                EditorUtility.DisplayProgressBar("먹선 땅 그림 굽는 중", $"{done}/{total}", done / (float)total);
                if (!AnySolidNear(cx, cy)) continue;
                string name = $"Terrain_{gx0 + cx}_{gy0 + cy}.png".Replace("_-", "_m");
                Color32[] oldPx = null;
                if (oldDir != null && File.Exists(oldDir + "/" + name) && AnyKeep(cx, cy))
                {
                    old.LoadImage(File.ReadAllBytes(oldDir + "/" + name));
                    if (old.width == size && old.height == size) oldPx = old.GetPixels32();
                }
                Paint(cx, cy, px, size, oldPx);
                tex.SetPixels32(px); tex.Apply(false);
                string path = outDir + "/" + name;
                File.WriteAllBytes(path, tex.EncodeToPNG());
                pieces.Add((path, ground.CellToWorld(new Vector3Int(gx0 + cx, gy0 + cy, 0))));
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            Object.DestroyImmediate(tex); Object.DestroyImmediate(old);
        }
        AssetDatabase.Refresh();

        // 장면에 놓기
        Transform group = parent != null ? parent.Find(groupName) : null;
        if (parent == null)
            foreach (GameObject r in ground.gameObject.scene.GetRootGameObjects())
                if (r.name == groupName) { group = r.transform; break; }
        if (group == null)
        {
            var go = new GameObject(groupName);
            Undo.RegisterCreatedObjectUndo(go, "Art_Terrain_Auto");
            go.transform.SetParent(parent, false);
            group = go.transform;
        }
        for (int i = group.childCount - 1; i >= 0; i--) Undo.DestroyObjectImmediate(group.GetChild(i).gameObject);
        foreach (var p in pieces)
        {
            Sprite s = AssetDatabase.LoadAssetAtPath<Sprite>(p.path);
            if (s == null) { Debug.LogWarning("[TerrainInk] 그림을 못 읽었어요: " + p.path); continue; }
            var go = new GameObject(Path.GetFileNameWithoutExtension(p.path));
            Undo.RegisterCreatedObjectUndo(go, "terrain piece");
            go.transform.SetParent(group, false);
            go.transform.position = p.pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            sr.sortingLayerName = sortingLayer;
            sr.sortingOrder = sortingOrder;
        }
        if (oldGroup != null) { Undo.RecordObject(oldGroup, "old off"); oldGroup.SetActive(false); }
        var tr = ground.GetComponent<TilemapRenderer>();
        if (tr != null) { Undo.RecordObject(tr, "tile renderer off"); tr.enabled = false; }
        return pieces.Count;
    }

    private static bool AnySolidNear(int cx, int cy)
    {
        for (int i = Mathf.Max(0, cx - 1); i < Mathf.Min(gw, cx + Chunk + 1); i++)
        for (int j = Mathf.Max(0, cy - 1); j < Mathf.Min(gh, cy + Chunk + 1); j++)
            if (solid[i, j]) return true;
        return false;
    }

    private static bool AnyKeep(int cx, int cy)
    {
        for (int i = cx; i < Mathf.Min(gw, cx + Chunk); i++)
        for (int j = cy; j < Mathf.Min(gh, cy + Chunk); j++)
            if (keep[i, j]) return true;
        return false;
    }

    private static void BuildSdf()
    {
        sdf = new float[gw, gh];
        for (int i = 0; i < gw; i++)
        for (int j = 0; j < gh; j++)
        {
            bool s = solid[i, j];
            int best = int.MaxValue;
            for (int r = 1; r <= MaxDist && best > r * r; r++)
                for (int dx = -r; dx <= r; dx++)
                for (int dy = -r; dy <= r; dy++)
                {
                    if (Mathf.Abs(dx) != r && Mathf.Abs(dy) != r) continue;
                    int x = Mathf.Clamp(i + dx, 0, gw - 1), y = Mathf.Clamp(j + dy, 0, gh - 1);
                    if (solid[x, y] == s) continue;
                    int d2 = dx * dx + dy * dy;
                    if (d2 < best) best = d2;
                }
            float d = best == int.MaxValue ? MaxDist : Mathf.Sqrt(best) - 0.5f;
            sdf[i, j] = s ? d : -d;
        }
    }

    private static void BuildUp()
    {
        up = new int[gw, gh];
        for (int i = 0; i < gw; i++)
        for (int j = gh - 1; j >= 0; j--)
            up[i, j] = j + 1 < gh && solid[i, j + 1] ? up[i, j + 1] + 1 : 0;
    }

    private static void BuildStyles(Area[] areas, Style fallback)
    {
        sty = new Style[gw, gh];
        for (int i = 0; i < gw; i++)
        for (int j = 0; j < gh; j++)
        {
            float jx = (Mathf.PerlinNoise((gx0 + i) * 0.13f, (gy0 + j) * 0.13f + 40f) - 0.5f) * 5f;
            float jy = (Mathf.PerlinNoise((gx0 + i) * 0.13f + 70f, (gy0 + j) * 0.13f) - 0.5f) * 5f;
            var c = new Vector2Int(Mathf.RoundToInt(gx0 + i + jx), Mathf.RoundToInt(gy0 + j + jy));
            Style s = fallback; int pri = int.MinValue;
            if (areas != null)
                foreach (Area a in areas)
                    if (a.priority > pri && a.cells.Contains(c)) { s = a.style; pri = a.priority; }
            sty[i, j] = s;
        }
    }

    private static float Sample(float u, float v)
    {
        float fx = u - 0.5f, fy = v - 0.5f;
        int ix = Mathf.FloorToInt(fx), iy = Mathf.FloorToInt(fy);
        float tx = fx - ix, ty = fy - iy;
        return Mathf.Lerp(Mathf.Lerp(S(ix, iy), S(ix + 1, iy), tx), Mathf.Lerp(S(ix, iy + 1), S(ix + 1, iy + 1), tx), ty);
    }
    private static float S(int i, int j) => sdf[Mathf.Clamp(i, 0, gw - 1), Mathf.Clamp(j, 0, gh - 1)];
    private static bool Solid(int i, int j) => i >= 0 && j >= 0 && i < gw && j < gh && solid[i, j];

    private static float Hash(int n)
    {
        n = (n << 13) ^ n;
        return ((n * (n * n * 15731 + 789221) + 1376312589) & 0x7fffffff) / 2147483647f;
    }

    private static void Paint(int cx, int cy, Color32[] px, int size, Color32[] oldPx)
    {
        var clear = new Color32(0, 0, 0, 0);
        for (int py = 0; py < size; py++)
        for (int pxl = 0; pxl < size; pxl++)
        {
            float u = cx + (pxl + 0.5f) / Px, v = cy + (py + 0.5f) / Px;
            int ci = Mathf.Clamp(Mathf.FloorToInt(u), 0, gw - 1), cj = Mathf.Clamp(Mathf.FloorToInt(v), 0, gh - 1);
            int k = py * size + pxl;
            if (keep[ci, cj]) { px[k] = oldPx != null ? oldPx[k] : clear; continue; }
            px[k] = Shade(u, v, ci, cj, clear);
        }
    }

    private static Color32 Shade(float u, float v, int ci, int cj, Color32 clear)
    {
        float raw = Sample(u, v);
        if (raw < -0.9f) return clear;
        Style p = sty[ci, cj];
        float wu = gx0 + u, wv = gy0 + v;

        // 울퉁불퉁: 큰 혹 + 중간 혹 + 붓 떨림
        float n = (Mathf.PerlinNoise(wu * 0.45f + 31f, wv * 0.45f + 7f) - 0.5f) * 0.42f
                + (Mathf.PerlinNoise(wu * 1.3f + 3f, wv * 1.3f + 91f) - 0.5f) * 0.22f
                + (Mathf.PerlinNoise(wu * 4.5f + 17f, wv * 4.5f + 5f) - 0.5f) * 0.05f;
        n *= p.bump;
        float d = raw + n;
        if (raw > 4.2f) return p.deep;

        if (d < 0f) return Blade(p, d, ci, cj, wu, clear);

        // 굵은 먹선 (두께가 붓처럼 조금씩 바뀜)
        float ow = p.outline * (0.75f + 0.6f * Mathf.PerlinNoise(wu * 0.9f + 200f, wv * 0.9f));
        if (d < ow) return p.ink;

        // 윗면 이끼/눈 띠
        if (p.cap_ != Cap.None && Solid(ci, cj))
        {
            float topDist = up[ci, cj] + (cj + 1 - v) + n;
            float capT = p.capThick * (0.7f + 0.6f * Mathf.PerlinNoise(wu * 1.6f, 5f));
            if (topDist < ow + capT)
            {
                if (topDist > ow + capT - 0.06f) return p.ink;              // 이끼 아래 먹선
                if (topDist > ow + capT - 0.13f) return p.capDark;
                if (Mathf.PerlinNoise(wu * 3.1f, wv * 3.1f + 9f) > 0.66f) return p.capHi;
                return p.cap;
            }
            // 이끼 늘어짐 (드문드문 아래로 흘러내린 자국)
            float drip = Mathf.PerlinNoise(wu * 2.4f + 60f, 1f);
            if (drip > 0.62f && topDist < ow + capT + (drip - 0.62f) * 2.2f)
                return topDist > ow + capT + (drip - 0.62f) * 2.2f - 0.06f ? p.ink : p.capDark;
        }

        // 먹선 안쪽 밝은 테 (천장 쪽은 어둡게)
        if (d < ow + 0.12f)
        {
            float gy = Sample(u, v + 0.25f) - Sample(u, v - 0.25f);
            return gy > 0.15f ? p.b3 : p.rim;
        }

        float depth = d + (Mathf.PerlinNoise(wu * 0.8f + 11f, wv * 0.8f) - 0.5f) * 0.9f;

        // 안쪽 먹 갈라짐 (손으로 그은 금)
        if (depth < 3.2f)
        {
            float cr = Mathf.Abs(Mathf.PerlinNoise(wu * 0.7f + 300f, wv * 0.9f + 40f) - 0.5f);
            if (cr < 0.012f) return p.ink;
        }
        // 돌덩이 무늬
        float stone = Mathf.PerlinNoise(wu * 1.6f + 120f, wv * 1.6f + 80f);
        Color32 c = depth < 0.9f ? p.b1 : depth < 1.8f ? p.b2 : depth < 2.8f ? p.b3 : p.deep;
        if (depth < 2.8f)
        {
            if (stone > 0.7f) return stone > 0.73f ? Color32.Lerp(c, p.rim, 0.3f) : p.ink;   // 돌 + 먹 테두리
            if (Mathf.PerlinNoise(wu * 4.1f, wv * 4.1f + 50f) > 0.74f) c = Color32.Lerp(c, p.rim, 0.18f);
        }
        return c;
    }

    // 윗면 위 풀잎 (먹 테두리)
    private static Color32 Blade(Style p, float d, int ci, int cj, float wu, Color32 clear)
    {
        if (p.blade <= 0f || p.cap_ != Cap.Moss) return clear;
        bool surface = (Solid(ci, cj) && !Solid(ci, cj + 1)) || (!Solid(ci, cj) && Solid(ci, cj - 1));
        if (!surface) return clear;
        float bu = wu * 6f;
        int bi = Mathf.FloorToInt(bu);
        float local = bu - bi;
        float h = p.blade * (0.25f + 0.75f * Hash(bi));
        if (Hash(bi + 7919) < 0.25f) return clear;   // 빈 자리
        float prof = 1f - Mathf.Abs(local - 0.5f) * 2f;
        float top = h * Mathf.Pow(prof, 0.7f);
        float above = -d;
        if (above >= top) return clear;
        return top - above < 0.05f || prof < 0.22f ? p.ink : p.grass;
    }

    // ───────── 맵9 ─────────

    /// <summary>맵9 (WT_New_09). 물가 청록+이끼. 장면 맨 위에 Art_Terrain_Auto 묶음.</summary>
    public static int BakeMap09()
    {
        Scene scene = SceneManager.GetActiveScene();
        Tilemap ground = null;
        foreach (GameObject go in scene.GetRootGameObjects())
            foreach (Tilemap tm in go.GetComponentsInChildren<Tilemap>(true))
                if (tm.name == "Tilemap_Ground") ground = tm;
        if (ground == null) { Debug.LogError("[TerrainInk] 맵9 Tilemap_Ground를 못 찾았어요."); return 0; }
        var tr = ground.GetComponent<TilemapRenderer>();
        return BakeAndPlace(ground, null, Water, "Map09_Ink", null, null, null, null,
            tr != null ? tr.sortingLayerName : "Ground", tr != null ? tr.sortingOrder : 0);
    }

    // 물가 발판: 얇아서 덜 울퉁불퉁하게, 먹선·이끼도 조금 얇게
    public static readonly Style WaterPlank = new Style
    {
        ink = Water.ink, rim = Water.rim, b1 = Water.b1, b2 = Water.b2, b3 = Water.b3, deep = Water.deep,
        cap = Water.cap, capDark = Water.capDark, capHi = Water.capHi, grass = Water.grass,
        outline = 0.14f, capThick = 0.2f, blade = 0.16f, bump = 0.35f
    };

    /// <summary>맵9 공중 발판 (TIleMap_Platform). 장면 맨 위 Art_Platform_Auto 묶음.</summary>
    public static int BakeMap09Platforms()
    {
        Scene scene = SceneManager.GetActiveScene();
        Tilemap plat = null;
        foreach (GameObject go in scene.GetRootGameObjects())
            foreach (Tilemap tm in go.GetComponentsInChildren<Tilemap>(true))
                if (tm.name.ToLowerInvariant().Contains("platform")) plat = tm;
        if (plat == null) { Debug.LogError("[TerrainInk] 맵9 발판 타일맵을 못 찾았어요."); return 0; }
        var tr = plat.GetComponent<TilemapRenderer>();
        return BakeAndPlace(plat, null, WaterPlank, "Map09_Platform_Ink", null, null, null, null,
            tr != null ? tr.sortingLayerName : "Ground", tr != null ? tr.sortingOrder : 1, "Art_Platform_Auto");
    }

    // ───────── 맵1 ─────────

    /// <summary>맵1 (Test_F01_Story). 그을음 갱도·당산나무 줄기는 예전 그림 그대로.</summary>
    public static int BakeMap01()
    {
        Scene scene = SceneManager.GetActiveScene();
        Tilemap ground = null; GameObject dresser = null;
        foreach (GameObject go in scene.GetRootGameObjects())
        {
            if (go.name == "[월드 꾸미기]") dresser = go;
            foreach (Tilemap tm in go.GetComponentsInChildren<Tilemap>(true))
                if (tm.name == "Tilemap_Ground") ground = tm;
        }
        if (ground == null || dresser == null) { Debug.LogError("[TerrainInk] 맵1 땅·[월드 꾸미기]를 못 찾았어요."); return 0; }
        Transform oldGroup = dresser.transform.Find("땅 그림 (구움)");

        var areas = new[]
        {
            new Area(-160, -48, -24, 36, 1, Cave),
            new Area(100, 47, 176, 100, 2, Cold),
        };
        // 예전 굽기와 같은 흔들림으로 갱도(Mine)·줄기(Bark) 칸을 골라 예전 그림을 쓴다
        var mine = new RectInt(110, -48, 66, 78);
        var bark = new RectInt(92, 25, 6, 30);
        System.Func<int, int, bool> keepCell = (x, y) =>
        {
            if (bark.Contains(new Vector2Int(x, y))) return true;
            float jx = (Mathf.PerlinNoise(x * 0.13f, y * 0.13f + 40f) - 0.5f) * 5f;
            float jy = (Mathf.PerlinNoise(x * 0.13f + 70f, y * 0.13f) - 0.5f) * 5f;
            return mine.Contains(new Vector2Int(Mathf.RoundToInt(x + jx), Mathf.RoundToInt(y + jy)));
        };
        string layer = "Ground"; int order = 0;
        if (oldGroup != null && oldGroup.childCount > 0)
        {
            var sr0 = oldGroup.GetChild(0).GetComponent<SpriteRenderer>();
            if (sr0 != null) { layer = sr0.sortingLayerName; order = sr0.sortingOrder; }
        }
        return BakeAndPlace(ground, areas, Forest, "Map01_Ink", keepCell, TerrainSkinBaker.OutDir, dresser.transform,
            oldGroup != null ? oldGroup.gameObject : null, layer, order);
    }
}
