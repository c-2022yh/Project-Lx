using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// 건물 맵(맵3 잔치 · 맵4 안채 · 맵5 창고성 앞 · 맵6 곳간) 땅을 "나무 마루 + 나무 기둥" 그림으로 덮는다.
///   - TerrainInkBaker(맵9)와 같은 방식: 타일맵 칸 모양을 읽어 32칸 조각 그림을 굽고,
///     장면 맨 위 Art_Terrain_Auto(땅) / Art_Platform_Auto(발판) 묶음에 놓은 뒤 타일맵 그림(TilemapRenderer)만 끈다.
///   - 타일·충돌(Tilemap Collider)은 건드리지 않는다.
///   - 다시 구우면 묶음 안의 조각만 새로 바꾼다. 묶음 밖 물체(손으로 놓은 것)는 손대지 않는다.
/// 그림: 윗면 = 마루 널판(이음매·나뭇결·못), 그 밑 = 귀틀(가로 들보), 옆면·일정 간격 = 둥근 나무 기둥, 사이 = 어두운 판벽.
/// </summary>
public static class TerrainWoodBaker
{
    public const string GroundGroup = "Art_Terrain_Auto";
    public const string PlatformGroup = "Art_Platform_Auto";
    private const int Px = TerrainSkinBaker.PxPerCell;   // 1칸 = 32px
    private const int Chunk = 32;

    public class Palette
    {
        public Color32 ink, floorHi, floor, floorDark, beam, beamDark, pillarHi, pillar, pillarDark, wallHi, wall, wallDark, deep;
        public float outline = 0.13f;     // 먹선 두께 (칸)
        public float floorT = 0.62f;      // 마루 널판 두께 (칸)
        public float beamT = 0.5f;        // 귀틀 두께 (칸)
        public float pillarW = 1.1f;      // 기둥 굵기 (칸)
        public float spacing = 7f;        // 기둥 간격 (칸)
        public float plankH = 0.55f;      // 판벽 널 높이 (칸)
        public float darkFrom = 2.5f;     // 윗면에서 이만큼 내려가면 어두워지기 시작
        public float darkTo = 9f;         // 여기서 가장 어둡다
    }

    private static Color32 C(int r, int g, int b) => new Color32((byte)r, (byte)g, (byte)b, 255);

    // 맵3 잔치 고을: 따뜻한 붉은 갈색
    public static readonly Palette Feast = new Palette
    {
        ink = C(20, 11, 8), floorHi = C(170, 112, 66), floor = C(128, 80, 48), floorDark = C(88, 52, 32),
        beam = C(84, 46, 30), beamDark = C(60, 32, 22),
        pillarHi = C(150, 82, 52), pillar = C(112, 58, 38), pillarDark = C(70, 36, 26),
        wallHi = C(84, 56, 38), wall = C(64, 42, 30), wallDark = C(46, 30, 22), deep = C(24, 15, 12)
    };
    // 맵4 안채: 조금 차분한 짙은 갈색
    public static readonly Palette InnerHouse = new Palette
    {
        ink = C(17, 11, 8), floorHi = C(156, 108, 68), floor = C(116, 78, 50), floorDark = C(80, 52, 34),
        beam = C(76, 46, 32), beamDark = C(54, 32, 22),
        pillarHi = C(134, 84, 54), pillar = C(100, 62, 40), pillarDark = C(64, 38, 26),
        wallHi = C(76, 54, 38), wall = C(58, 40, 29), wallDark = C(42, 29, 21), deep = C(22, 15, 12)
    };
    // 맵6 곳간: 오래된 누런 회갈색, 기둥 간격 좁게
    public static readonly Palette Granary = new Palette
    {
        ink = C(18, 13, 9), floorHi = C(160, 124, 78), floor = C(118, 90, 56), floorDark = C(82, 62, 40),
        beam = C(80, 58, 38), beamDark = C(56, 40, 27),
        pillarHi = C(138, 104, 66), pillar = C(102, 76, 48), pillarDark = C(66, 48, 32),
        wallHi = C(80, 62, 42), wall = C(62, 47, 33), wallDark = C(45, 34, 24), deep = C(23, 17, 13),
        spacing = 6f
    };

    // ───────── 칸 정보 ─────────

    private static bool[,] solid;
    private static int[,] upN, dnN, lN, rN;
    private static int gx0, gy0, gw, gh;
    private static Palette pal;

    private static void ReadGrid(Tilemap tm)
    {
        tm.CompressBounds();
        BoundsInt b = tm.cellBounds;
        const int pad = 2;
        gx0 = b.xMin - pad; gy0 = b.yMin - pad; gw = b.size.x + pad * 2; gh = b.size.y + pad * 2;
        solid = new bool[gw, gh];
        for (int i = 0; i < gw; i++)
        for (int j = 0; j < gh; j++)
            solid[i, j] = tm.HasTile(new Vector3Int(gx0 + i, gy0 + j, 0));
        upN = new int[gw, gh]; dnN = new int[gw, gh]; lN = new int[gw, gh]; rN = new int[gw, gh];
        for (int i = 0; i < gw; i++)
        {
            for (int j = gh - 1; j >= 0; j--) upN[i, j] = j + 1 < gh && solid[i, j + 1] ? upN[i, j + 1] + 1 : 0;
            for (int j = 0; j < gh; j++) dnN[i, j] = j > 0 && solid[i, j - 1] ? dnN[i, j - 1] + 1 : 0;
        }
        for (int j = 0; j < gh; j++)
        {
            for (int i = 0; i < gw; i++) lN[i, j] = i > 0 && solid[i - 1, j] ? lN[i - 1, j] + 1 : 0;
            for (int i = gw - 1; i >= 0; i--) rN[i, j] = i + 1 < gw && solid[i + 1, j] ? rN[i + 1, j] + 1 : 0;
        }
    }

    private static bool Solid(int i, int j) => i >= 0 && j >= 0 && i < gw && j < gh && solid[i, j];

    private static float Hash(int n)
    {
        n = (n << 13) ^ n;
        return ((n * (n * n * 15731 + 789221) + 1376312589) & 0x7fffffff) / 2147483647f;
    }
    private static float Frac(float x) => x - Mathf.Floor(x);
    private static Color32 Mix(Color32 a, Color32 b, float t) => Color32.Lerp(a, b, Mathf.Clamp01(t));

    // ───────── 그리기 ─────────

    private static Color32 Shade(int ci, int cj, float fx, float fy)
    {
        var clear = new Color32(0, 0, 0, 0);
        if (!solid[ci, cj]) return clear;
        Palette p = pal;
        float wu = gx0 + ci + fx, wv = gy0 + cj + fy;

        float wob = (Mathf.PerlinNoise(wu * 1.7f + 13f, wv * 1.7f) - 0.5f) * 0.07f;   // 붓 떨림
        float ow = p.outline + wob;
        float topD = upN[ci, cj] + (1f - fy), botD = dnN[ci, cj] + fy;
        float lD = lN[ci, cj] + fx, rD = rN[ci, cj] + (1f - fx);

        // 바깥 먹선 + 안쪽 모서리
        if (Mathf.Min(Mathf.Min(topD, botD), Mathf.Min(lD, rD)) < ow) return p.ink;
        if (!Solid(ci - 1, cj + 1) && fx < ow && 1f - fy < ow) return p.ink;
        if (!Solid(ci + 1, cj + 1) && 1f - fx < ow && 1f - fy < ow) return p.ink;
        if (!Solid(ci - 1, cj - 1) && fx < ow && fy < ow) return p.ink;
        if (!Solid(ci + 1, cj - 1) && 1f - fx < ow && fy < ow) return p.ink;

        int thick = upN[ci, cj] + dnN[ci, cj] + 1;
        if (thick <= 2) return Plank(p, wu, wv, topD, botD, thick, ow);   // 얇은 발판 = 널 한 장

        // 윗면 마루 널판
        if (topD < p.floorT)
        {
            if (topD > p.floorT - 0.07f) return p.ink;
            return Plank(p, wu, wv, topD, p.floorT - topD, 99, ow);
        }
        // 마루 밑 귀틀 (가로 들보)
        if (topD < p.floorT + p.beamT)
        {
            if (topD > p.floorT + p.beamT - 0.06f) return p.ink;
            return Darken(Beam(p, wu, wv, topD - p.floorT), 0f);
        }
        // 아래가 뚫린 곳 (천장) 들보
        if (botD < p.beamT && dnN[ci, cj] == 0)
        {
            if (botD > p.beamT - 0.06f) return p.ink;
            return Darken(Beam(p, wu, wv, p.beamT - botD), DarkK(topD) * 0.6f);
        }

        float dk = DarkK(topD);

        // 옆면 기둥
        if (lD < p.pillarW) return Darken(Pillar(p, wu, wv, lD / p.pillarW, ow, lD, p.pillarW - lD), dk * 0.7f);
        if (rD < p.pillarW) return Darken(Pillar(p, wu, wv, 1f - rD / p.pillarW, ow, p.pillarW - rD, rD), dk * 0.7f);

        // 안쪽 기둥 (간격마다, 양 끝 기둥과 너무 붙으면 뺀다)
        float center = Mathf.Round(wu / p.spacing) * p.spacing;
        float dx = wu - center;
        if (Mathf.Abs(dx) < p.pillarW * 0.5f && lD - dx > p.pillarW * 2.2f && rD + dx > p.pillarW * 2.2f)
        {
            float a = dx / p.pillarW + 0.5f;
            return Darken(Pillar(p, wu, wv, a, 0.07f, a * p.pillarW, (1f - a) * p.pillarW), dk * 0.7f);
        }

        // 기둥 사이 판벽
        return Darken(Wall(p, wu, wv), dk);
    }

    private static float DarkK(float topD)
    {
        if (topD <= pal.darkFrom) return 0f;
        return Mathf.SmoothStep(0f, 1f, (topD - pal.darkFrom) / (pal.darkTo - pal.darkFrom));
    }
    private static Color32 Darken(Color32 c, float k) => k <= 0f ? c : Mix(c, pal.deep, k);

    /// <summary>마루·발판 널: 가로 나뭇결 + 이음매 + 못. fromTop/fromBottom = 널 윗면·아랫면까지 거리.</summary>
    private static Color32 Plank(Palette p, float wu, float wv, float fromTop, float fromBottom, int thick, float ow)
    {
        // 이음매: 줄마다 어긋난 길이 3~5칸 널
        int row = Mathf.FloorToInt(wv);
        float segLen = 3.2f + Hash(row * 31 + 7) * 1.8f;
        float sx = wu + Hash(row * 17 + 3) * segLen + (Mathf.PerlinNoise(wv * 3f, wu * 0.2f) - 0.5f) * 0.06f;
        int seg = Mathf.FloorToInt(sx / segLen);
        float local = Frac(sx / segLen) * segLen;
        if (local < 0.07f) return p.ink;
        Color32 c = Mix(p.floor, p.floorDark, Hash(seg * 13 + row * 101) * 0.45f);
        // 윗면 밝은 띠, 아랫면 그늘
        if (fromTop < ow + 0.08f) c = p.floorHi;
        else if (fromBottom < 0.16f) c = Mix(c, p.floorDark, 0.75f);
        // 못 (이음매 양옆 가운데)
        float mid = thick < 99 ? fromTop - (fromTop + fromBottom) * 0.5f : fromTop - (fromTop + fromBottom) * 0.45f;
        if ((Mathf.Abs(local - 0.28f) < 0.07f || Mathf.Abs(local - (segLen - 0.21f)) < 0.07f) && Mathf.Abs(mid) < 0.07f) return p.ink;
        // 가로 나뭇결
        float g = Mathf.PerlinNoise(wu * 0.45f + seg * 5.3f, wv * 7f);
        if (Mathf.Abs(g - 0.5f) < 0.025f) return Mix(c, p.ink, 0.55f);
        if (Mathf.Abs(g - 0.32f) < 0.02f) return Mix(c, p.floorDark, 0.6f);
        // 옹이
        float knot = Mathf.PerlinNoise(wu * 1.9f + 40f, wv * 4f + seg);
        if (knot > 0.8f) return knot > 0.83f ? Mix(c, p.ink, 0.6f) : Mix(c, p.floorDark, 0.7f);
        return c;
    }

    private static Color32 Beam(Palette p, float wu, float wv, float fromTop)
    {
        Color32 c = fromTop < 0.1f ? p.beamDark : p.beam;    // 마루 밑 그늘
        float g = Mathf.PerlinNoise(wu * 0.35f + 7f, wv * 8f);
        if (Mathf.Abs(g - 0.5f) < 0.03f) return Mix(c, p.ink, 0.5f);
        if (Mathf.PerlinNoise(wu * 2.2f, wv * 6f + 30f) > 0.74f) return Mix(c, p.beamDark, 0.6f);
        return c;
    }

    /// <summary>둥근 기둥. a = 왼쪽(0)→오른쪽(1) 위치. 왼쪽이 밝고 오른쪽이 어둡다 + 세로 나뭇결 + 안쪽 먹선.</summary>
    private static Color32 Pillar(Palette p, float wu, float wv, float a, float ow, float fromLeft, float fromRight)
    {
        if (fromLeft < 0.07f || fromRight < 0.07f) return p.ink;
        Color32 c = a < 0.28f ? Mix(p.pillarHi, p.pillar, a / 0.28f)
                  : a < 0.7f ? p.pillar
                  : Mix(p.pillar, p.pillarDark, (a - 0.7f) / 0.3f);
        float g = Mathf.PerlinNoise(wu * 7f, wv * 0.4f + 11f);
        if (Mathf.Abs(g - 0.5f) < 0.03f) return Mix(c, p.ink, 0.5f);
        if (Mathf.Abs(g - 0.3f) < 0.02f) return Mix(c, p.pillarDark, 0.6f);
        // 기둥을 묶은 띠 (드문드문)
        float band = Frac((wv + Hash(Mathf.RoundToInt(wu * 0.3f)) * 3f) / 4.5f) * 4.5f;
        if (band < 0.06f || (band > 0.24f && band < 0.3f)) return p.ink;
        if (band < 0.3f) return Mix(c, p.pillarDark, 0.5f);
        return c;
    }

    private static Color32 Wall(Palette p, float wu, float wv)
    {
        float rowF = wv / p.plankH;
        int row = Mathf.FloorToInt(rowF);
        float ly = Frac(rowF) * p.plankH;
        if (ly < 0.06f) return p.wallDark;
        Color32 c = Mix(p.wall, p.wallDark, Hash(row * 7 + 1) * 0.5f);
        if (ly > p.plankH - 0.08f) c = Mix(c, p.wallHi, 0.6f);
        float g = Mathf.PerlinNoise(wu * 0.5f + row * 3.1f, wv * 6f);
        if (Mathf.Abs(g - 0.5f) < 0.025f) return Mix(c, p.wallDark, 0.8f);
        // 널 이음매 (줄마다 어긋나게)
        float sx = wu + Hash(row * 19) * 5f;
        if (Frac(sx / 5f) * 5f < 0.06f) return p.wallDark;
        return c;
    }

    private static void Paint(int cx, int cy, Color32[] px, int size)
    {
        for (int py = 0; py < size; py++)
        for (int pxl = 0; pxl < size; pxl++)
        {
            float u = cx + (pxl + 0.5f) / Px, v = cy + (py + 0.5f) / Px;
            int ci = Mathf.FloorToInt(u), cj = Mathf.FloorToInt(v);
            int k = py * size + pxl;
            if (ci < 0 || cj < 0 || ci >= gw || cj >= gh) { px[k] = new Color32(0, 0, 0, 0); continue; }
            px[k] = Shade(ci, cj, u - ci, v - cj);
        }
    }

    private static bool AnySolid(int cx, int cy)
    {
        for (int i = cx; i < Mathf.Min(gw, cx + Chunk); i++)
        for (int j = cy; j < Mathf.Min(gh, cy + Chunk); j++)
            if (solid[i, j]) return true;
        return false;
    }

    // ───────── 굽고 놓기 ─────────

    /// <summary>
    /// tm 칸 모양으로 나무 그림을 굽고, tm이 있는 장면 맨 위 groupName 묶음에 놓는다 (있으면 안의 조각만 새로).
    /// 그 뒤 tm의 TilemapRenderer만 끈다 (충돌은 그대로).
    /// </summary>
    public static int BakeAndPlace(Tilemap tm, Palette palette, bool thin, string subFolder, string groupName)
    {
        pal = palette;
        ReadGrid(tm);
        string outDir = TerrainSkinBaker.OutDir + "/" + subFolder;
        if (!Directory.Exists(outDir)) Directory.CreateDirectory(outDir);
        // 예전에 구운 조각 정리 (이 폴더는 이 도구만 쓴다)
        foreach (string f in Directory.GetFiles(outDir, "Wood_*.png")) AssetDatabase.DeleteAsset(f.Replace('\\', '/'));

        int size = Chunk * Px;
        var px = new Color32[size * size];
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var pieces = new List<(string path, Vector3 pos)>();
        try
        {
            int total = Mathf.CeilToInt(gw / (float)Chunk) * Mathf.CeilToInt(gh / (float)Chunk), done = 0;
            for (int cy = 0; cy < gh; cy += Chunk)
            for (int cx = 0; cx < gw; cx += Chunk)
            {
                done++;
                EditorUtility.DisplayProgressBar("나무 땅 그림 굽는 중", $"{subFolder} {done}/{total}", done / (float)total);
                if (!AnySolid(cx, cy)) continue;
                Paint(cx, cy, px, size);
                tex.SetPixels32(px); tex.Apply(false);
                string path = outDir + "/" + $"Wood_{gx0 + cx}_{gy0 + cy}.png".Replace("_-", "_m");
                File.WriteAllBytes(path, tex.EncodeToPNG());
                pieces.Add((path, tm.CellToWorld(new Vector3Int(gx0 + cx, gy0 + cy, 0))));
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            Object.DestroyImmediate(tex);
        }
        AssetDatabase.Refresh();

        Scene scene = tm.gameObject.scene;
        var tr = tm.GetComponent<TilemapRenderer>();
        string layer = tr != null ? tr.sortingLayerName : "Ground";
        int order = tr != null ? tr.sortingOrder : 0;

        // 새 물체가 다른 열린 씬(활성 씬)에 잠깐이라도 생기지 않게, 놓는 동안만 이 씬을 활성 씬으로 둔다
        Scene prevActive = SceneManager.GetActiveScene();
        if (prevActive != scene) SceneManager.SetActiveScene(scene);
        try
        {
        Transform group = null;
        foreach (GameObject r in scene.GetRootGameObjects())
            if (r.name == groupName) { group = r.transform; break; }
        if (group == null)
        {
            var go = new GameObject(groupName);
            Undo.RegisterCreatedObjectUndo(go, groupName);
            group = go.transform;
        }
        for (int i = group.childCount - 1; i >= 0; i--) Undo.DestroyObjectImmediate(group.GetChild(i).gameObject);
        foreach (var p in pieces)
        {
            Sprite s = AssetDatabase.LoadAssetAtPath<Sprite>(p.path);
            if (s == null) { Debug.LogWarning("[TerrainWood] 그림을 못 읽었어요: " + p.path); continue; }
            var go = new GameObject(Path.GetFileNameWithoutExtension(p.path));
            Undo.RegisterCreatedObjectUndo(go, "wood piece");
            go.transform.SetParent(group, false);
            go.transform.position = p.pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            sr.sortingLayerName = layer;
            sr.sortingOrder = order;
        }
        }
        finally
        {
            if (prevActive.IsValid() && prevActive.isLoaded && prevActive != scene) SceneManager.SetActiveScene(prevActive);
        }
        if (tr != null) { Undo.RecordObject(tr, "tile renderer off"); tr.enabled = false; }
        EditorSceneManager.MarkSceneDirty(scene);
        return pieces.Count;
    }

    /// <summary>미리 보기: 칸 범위 하나를 그려 파일로 쓴다 (장면·에셋은 안 바뀜). scale = 1칸당 픽셀.</summary>
    public static void Preview(Tilemap tm, Palette palette, bool thin, RectInt cells, string file, int scale = 16)
    {
        pal = palette;
        ReadGrid(tm);
        int w = cells.width * scale, h = cells.height * scale;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var px = new Color32[w * h];
        var bg = new Color32(150, 170, 190, 255);
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float u = cells.x - gx0 + (x + 0.5f) / scale, v = cells.y - gy0 + (y + 0.5f) / scale;
            int ci = Mathf.FloorToInt(u), cj = Mathf.FloorToInt(v);
            Color32 c = ci < 0 || cj < 0 || ci >= gw || cj >= gh ? new Color32(0, 0, 0, 0) : Shade(ci, cj, u - ci, v - cj);
            px[y * w + x] = c.a == 0 ? bg : c;
        }
        tex.SetPixels32(px); tex.Apply(false);
        File.WriteAllBytes(file, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }

    // ───────── 맵별 ─────────

    private static Tilemap Find(Scene scene, System.Func<string, bool> match)
    {
        foreach (GameObject go in scene.GetRootGameObjects())
            foreach (Tilemap tm in go.GetComponentsInChildren<Tilemap>(true))
                if (match(tm.name)) return tm;
        return null;
    }
    public static Tilemap FindGround(Scene s) => Find(s, n => n == "Tilemap_Ground");
    public static Tilemap FindPlatform(Scene s) => Find(s, n => n.ToLowerInvariant().Contains("platform"));

    /// <summary>지금 활성 씬이 WT_03 / WT_04 / WT_05 / WT_06이면 그 맵 색으로 굽는다. 저장은 직접 한다.</summary>
    [MenuItem("Project Lx/Story/나무 땅 그림 굽기 (활성 씬: WT_03 · WT_04 · WT_05 · WT_06)")]
    public static void BakeActiveMenu()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[TerrainWood] 플레이 중에는 굽지 않아요."); return; }
        Scene s = SceneManager.GetActiveScene();
        Palette p; string folder;
        switch (s.name)
        {
            case "WT_03": p = Feast; folder = "Map03"; break;
            case "WT_04": p = InnerHouse; folder = "Map04"; break;
            case "WT_05": p = Granary; folder = "Map05"; break;
            case "WT_06": p = Granary; folder = "Map06"; break;
            default: Debug.LogWarning("[TerrainWood] WT_03 · WT_04 · WT_05 · WT_06에서만 써요. 지금 씬: " + s.name); return;
        }
        int n = BakeScene(s, p, folder);
        Debug.Log($"[TerrainWood] {s.name} 나무 그림 {n}조각을 놓았어요. 확인 후 씬을 저장하세요.");
    }

    /// <summary>한 장면의 땅 + 발판을 나무로 덮는다. 굽힌 조각 수를 돌려준다.</summary>
    public static int BakeScene(Scene scene, Palette palette, string folder)
    {
        int n = 0;
        Tilemap ground = FindGround(scene), plat = FindPlatform(scene);
        if (ground != null) n += BakeAndPlace(ground, palette, false, folder + "_Wood", GroundGroup);
        else Debug.LogError("[TerrainWood] " + scene.name + " Tilemap_Ground를 못 찾았어요.");
        if (plat != null && plat.GetUsedTilesCount() > 0) n += BakeAndPlace(plat, palette, true, folder + "_Platform_Wood", PlatformGroup);
        return n;
    }
}
