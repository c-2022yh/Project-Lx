using System.Collections.Generic;
using System.Linq;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// 월드맵 시안 방 목록(WorldTestData)으로 테스트 씬을 만든다.
///  - 원본 씬을 새 씬으로 복사 → 땅·발판 지우고, 방 자리마다 지형을 깐다 (원본 타일 그림 그대로 사용)
///  - 방끼리 맞닿은 곳은 문을 뚫는다. 오브젝트·적·기믹은 넣지 않는다 (기믹 자리 GimmickSpot_만 놓는다)
///  - 씬 이동 포탈(AutoScenePortal)과 도착 위치(SpawnPoint)를 놓는다
/// 지금 열려 있는 씬은 건드리지 않고, 새 씬을 따로(Additive) 열어서 작업한 뒤 닫는다.
/// </summary>
public static partial class WorldTestBuilder
{
    private const string Tag = "[WorldTest] ";
    private const string PortalPrefab = "Assets/Prefabs/Field_Object/Portal/AutoScenePortal.prefab";
    private const string SpawnPrefab = "Assets/Prefabs/Field_Object/Portal/SpawnPoint.prefab";
    private const int Cell = 5;      // 월드맵 1칸 = 타일 5칸
    private const int Wall = 2;      // 벽 두께
    // 시작점·도착 지점은 플레이어 "중심" 좌표가 된다. 플레이어 충돌체 발이 중심보다 1.65 아래라서, 바닥 위 1.7에 두어야 땅에 안 박힌다.
    private const float SpawnLift = 1.7f;

    private class Kit
    {
        public Scene scene;
        public Tilemap ground, platform, grass, spike;
        public TileBase groundTile, platformTile;
    }

    private struct R { public int x0, x1, yb, yt; public WTRoom room; public int iy0; public int dir; }   // x1·yt는 포함하지 않음

    // ───────────── 씬 만들기 ─────────────

    public static void Build(WTScene def)
    {
        string target = WorldTestData.Folder + "/" + def.sceneName + ".unity";
        EnsureFolder(WorldTestData.Folder);
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(target) != null)
        {
            // 이미 있으면 파일 내용만 원본으로 덮어쓴다 (.meta GUID를 그대로 둬서 빌드 목록·참조가 안 바뀌게)
            System.IO.File.Copy(def.source, target, true);
            AssetDatabase.ImportAsset(target, ImportAssetOptions.ForceUpdate);
        }
        else if (!AssetDatabase.CopyAsset(def.source, target)) { Debug.LogError(Tag + "복사 실패: " + def.source); return; }

        Scene scene = EditorSceneManager.OpenScene(target, OpenSceneMode.Additive);
        try
        {
            Kit kit = OpenKit(scene);
            if (kit == null) return;
            kit.groundTile = MostCommon(kit.ground);
            kit.platformTile = MostCommon(kit.platform) ?? PlatformFallback();
            if (kit.groundTile == null) { Debug.LogError(Tag + "땅 타일을 못 찾았어요: " + def.source); return; }

            // 원본 지형 덩어리를 잘라 붙이는 씬은 지우기 전에 원본 타일을 찍어 둔다
            Src src = def.pasteOriginal ? Snapshot(kit) : null;
            var used = new List<RectInt>();
            int pasted = 0;
            cntG = cntP = cntR = 0;

            RemoveOldObjects(scene);
            kit.ground.ClearAllTiles();
            if (kit.platform != null) kit.platform.ClearAllTiles();
            if (kit.grass != null) kit.grass.ClearAllTiles();
            if (kit.spike != null) kit.spike.ClearAllTiles();

            // 방 자리 + 지형
            var rects = new List<R>();
            foreach (WTRoom room in def.rooms) rects.Add(MakeRect(room));
            rects = rects.Select(r => WithDir(r, rects)).ToList();
            foreach (R r in rects)
            {
                if (src != null && TryPaste(kit, src, r, used)) pasted++;
                else DrawRoom(kit, r);
            }
            Connect(kit, rects);

            // 방 표시 + 기믹 자리
            Transform group = NewGO(scene, "[WT 방 자리]", null);
            foreach (R r in rects)
            {
                Transform room = NewGO(scene, "Room_" + r.room.name, group);
                room.position = Center(kit, r);
                string[] names = string.IsNullOrEmpty(r.room.gimmick) ? new[] { r.room.name } : r.room.gimmick.Split('|');
                for (int gi = 0; gi < names.Length; gi++)
                {
                    Transform spot = NewGO(scene, "GimmickSpot_" + names[gi].Trim(), room);
                    spot.position = Center(kit, r) + new Vector3(gi * 4f, 0f, 0f);   // 기믹이 여럿이면 옆으로 4칸씩 띄운다
                }
            }

            // 시작 위치 + 포탈
            R start = rects.First(r => r.room.name == def.startRoom);
            SetDefaultSpawn(kit, NewGO(scene, "WT_StartPoint", group), start);
            Transform links = NewGO(scene, "[WT 연결]", null);
            foreach (WTPortal p in def.portals)
            {
                R r = rects.First(q => q.room.name == p.room);
                AddLink(kit, links, r, p.side, def.shortName, p.targetShort);
            }

            SetCameraBounds(kit, rects);
            Refresh(kit);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log(Tag + def.sceneName + " 완료 (방 " + rects.Count + "개, 원본 지형 붙임 " + pasted + "개, 새로 깐 방 " + (rects.Count - pasted) + "개, 원본 타일 " + (cntG + cntP + cntR) + "칸 (땅 " + cntG + ", 풀 " + cntR + ", 발판 " + cntP + "), 포탈 " + def.portals.Count + "개)");
        }
        finally { EditorSceneManager.CloseScene(scene, true); }
    }

    // ───────────── 기존 씬에 연결만 추가 ─────────────

    /// <summary>이미 있는 씬은 포탈과 도착 위치만 더한다. (x, y)는 월드 좌표 근처, 땅 위로 자동으로 맞춘다.</summary>
    public static void AddLinksToExisting(string scenePath, string shortName, List<(string target, float x, float y, float width, string label)> links)
    {
        Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
        try
        {
            Kit kit = OpenKit(scene);
            if (kit == null) return;
            Transform group = NewGO(scene, "[WT 연결]", null);
            foreach (var l in links)
            {
                Vector3Int c = kit.ground.WorldToCell(new Vector3(l.x, l.y, 0f));
                int row = FloorRow(kit, c.x, c.y + 6, c.y - 40);
                if (row == int.MinValue) { Debug.LogWarning(Tag + "땅을 못 찾았어요: " + l.label); row = c.y; }
                Vector3 floor = Cw(kit, c.x, row);
                PlacePortal(kit, group, "Portal_To_" + l.target, WorldTestData.SceneNameOf(l.target), "WT_From_" + shortName, floor + new Vector3(0.5f, 2.5f, 0f), new Vector3(Mathf.Abs(l.width), 5f, 1f));   // width 부호 = 도착 지점 방향 (+이면 왼쪽, -이면 오른쪽)
                PlaceSpawn(kit, group, "WT_From_" + l.target, floor + new Vector3(-3.5f * Mathf.Sign(l.width), SpawnLift, 0f));
                Debug.Log(Tag + shortName + " 포탈 추가: " + l.label + " → " + l.target + " @ " + floor);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
        finally { EditorSceneManager.CloseScene(scene, true); }
    }

    // ───────────── 방 그리기 ─────────────

    private static R MakeRect(WTRoom room)
    {
        var r = new R { room = room };
        r.x0 = room.x * Cell; r.x1 = (room.x + room.w) * Cell;
        r.yt = -room.y * Cell; r.yb = -(room.y + room.h) * Cell;
        r.iy0 = r.yb + (room.terrain == WTTerrain.Water ? 5 : Wall);
        return r;
    }

    /// <summary>계단 방은 이웃 방을 보고 오르는 쪽을 정한다 (위쪽 이웃 쪽으로 오른다. 없으면 왼쪽).</summary>
    private static R WithDir(R r, List<R> all)
    {
        r.dir = -1;
        if (r.room.terrain != WTTerrain.StairsUp && r.room.terrain != WTTerrain.StairsDown) return r;
        float cy = (r.yb + r.yt) * 0.5f; int best = 0;
        foreach (R o in all)
        {
            if (o.room == r.room || !Touch(r, o)) continue;
            float oy = (o.yb + o.yt) * 0.5f; int side = (o.x0 + o.x1) * 0.5f > (r.x0 + r.x1) * 0.5f ? 1 : -1;
            if (r.room.terrain == WTTerrain.StairsUp && oy > cy) best = side;           // 더 높은 이웃 쪽으로 오른다
            if (r.room.terrain == WTTerrain.StairsDown && oy < cy) best = -side;        // 더 낮은 이웃 쪽으로 내려간다
        }
        if (best != 0) r.dir = best;
        return r;
    }

    private static void DrawRoom(Kit k, R r)
    {
        Fill(k, r.x0, r.x1 - 1, r.yb, r.yt - 1);                                         // 통으로 채우고
        int ix0 = r.x0 + Wall, ix1 = r.x1 - Wall - 1, iy1 = r.yt - Wall - 1;              // 안쪽을 비운다
        Erase(k, ix0, ix1, r.iy0, iy1);
        int iw = ix1 - ix0 + 1, ih = iy1 - r.iy0 + 1;

        switch (r.room.terrain)
        {
            case WTTerrain.Water:
                Erase(k, ix0 + iw / 6, ix1 - iw / 6, r.iy0 - 3, r.iy0 - 1);               // 가운데가 물웅덩이처럼 움푹
                break;
            case WTTerrain.StairsUp:
            case WTTerrain.StairsDown:
                {
                    int maxH = Mathf.Max(2, Mathf.RoundToInt(ih * 0.6f));
                    for (int c = 0; c < iw; c++)
                    {
                        int h = Mathf.Min(maxH, c / 2 + 1);
                        int x = r.dir > 0 ? ix0 + c : ix1 - c;                           // dir>0: 오른쪽으로 오름
                        if (r.room.terrain == WTTerrain.StairsDown) x = r.dir > 0 ? ix1 - c : ix0 + c;   // 내리막: 오르는 쪽이 반대
                        Fill(k, x, x, r.iy0, r.iy0 + h - 1);
                    }
                    break;
                }
            case WTTerrain.Shaft:
                {
                    int ledgeW = Mathf.Max(4, Mathf.RoundToInt(iw * 0.6f));
                    int n = 0;
                    for (int row = r.iy0 + 5; row < iy1 - 3; row += 6, n++)
                    {
                        int xs = n % 2 == 0 ? ix0 : ix1 - ledgeW + 1;
                        Plat(k, xs, xs + ledgeW - 1, row);
                    }
                    break;
                }
            case WTTerrain.Floating:
                {
                    int count = Mathf.Max(2, r.room.w), pw = 5;
                    for (int i = 0; i < count; i++)
                    {
                        int cx = ix0 + Mathf.RoundToInt((i + 0.5f) * iw / count) - pw / 2;
                        Plat(k, Mathf.Max(ix0, cx), Mathf.Min(ix1, cx + pw - 1), r.iy0 + 4 + (i % 3) * 3);
                    }
                    break;
                }
            case WTTerrain.Roof:
                {
                    int x = ix0 + 4, i = 0;
                    while (x + 6 <= ix1)
                    {
                        int h = (i % 2 == 0) ? 3 : 5;
                        for (int c = 0; c < 6; c++) Fill(k, x + c, x + c, r.iy0, r.iy0 + h - 1 - (c == 0 || c == 5 ? 1 : 0));
                        x += 12; i++;
                    }
                    break;
                }
        }
    }

    // ───────────── 원본 지형 잘라 붙이기 ─────────────
    // 원본 씬 지형을 방 크기 창(window)으로 훑어서, 방 종류(평지·계단·세로 통로…)와 모양이 가장 비슷한 덩어리를 골라 붙인다.
    // 맞는 덩어리가 없거나 원본이 방보다 작으면 false → 호출한 쪽이 기존 방식(DrawRoom)으로 새로 깐다.

    private static int cntG, cntP, cntR;   // 이번 씬에서 원본에서 가져온 타일 수 (땅 · 발판 · 풀)

    private class Src
    {
        public int x0, y0, w, h;
        public TileBase[,] g, pl, gr;   // [x - x0, y - y0] (땅 타일맵 칸 좌표 기준)
        public int[,] ps;                // 땅 칸 수 누적합 (w+1, h+1)
        public bool Solid(int x, int y) => g[x, y] != null;
    }

    private static Src Snapshot(Kit k)
    {
        k.ground.CompressBounds();
        BoundsInt b = k.ground.cellBounds;
        if (b.size.x < 2 || b.size.y < 2) return null;
        var s = new Src { x0 = b.xMin, y0 = b.yMin, w = b.size.x, h = b.size.y };
        s.g = new TileBase[s.w, s.h]; s.pl = new TileBase[s.w, s.h]; s.gr = new TileBase[s.w, s.h];
        foreach (Vector3Int p in b.allPositionsWithin)
        {
            TileBase t = k.ground.GetTile(p);
            if (t != null) s.g[p.x - s.x0, p.y - s.y0] = t;
        }
        ReadInto(k, k.platform, s, s.pl);
        ReadInto(k, k.grass, s, s.gr);
        s.ps = new int[s.w + 1, s.h + 1];
        for (int x = 0; x < s.w; x++)
        for (int y = 0; y < s.h; y++)
            s.ps[x + 1, y + 1] = s.ps[x, y + 1] + s.ps[x + 1, y] - s.ps[x, y] + (s.g[x, y] != null ? 1 : 0);
        return s;
    }

    private static void ReadInto(Kit k, Tilemap tm, Src s, TileBase[,] dst)
    {
        if (tm == null) return;
        tm.CompressBounds();
        foreach (Vector3Int c in tm.cellBounds.allPositionsWithin)
        {
            TileBase t = tm.GetTile(c);
            if (t == null) continue;
            Vector3Int gc = k.ground.WorldToCell(tm.GetCellCenterWorld(c));      // 땅 칸 좌표로 바꿔 담는다
            int ix = gc.x - s.x0, iy = gc.y - s.y0;
            if (ix >= 0 && iy >= 0 && ix < s.w && iy < s.h) dst[ix, iy] = t;
        }
    }

    private static bool Overlaps(List<RectInt> used, int x, int y, int w, int h)
    {
        foreach (RectInt u in used)
        {
            int ix = Mathf.Min(u.xMax, x + w) - Mathf.Max(u.x, x), iy = Mathf.Min(u.yMax, y + h) - Mathf.Max(u.y, y);
            if (ix > 0 && iy > 0 && ix * iy > 0.25f * w * h) return true;      // 이미 쓴 덩어리와 25% 넘게 겹치면 건너뛴다
        }
        return false;
    }

    /// <summary>창 안 열마다 "서 있을 수 있는 바닥 높이"를 재서 걸을 수 있는 열 비율, 바닥 기울기, 들쭉날쭉한 정도, 높이 차를 낸다.</summary>
    private static void Profile(Src s, int ox, int oy, int W, int H, out float walk, out float resid, out float slope, out float range)
    {
        var xs = new List<float>(); var ys = new List<float>();
        for (int c = 0; c < W; c++)
        {
            for (int y = H - 4; y >= 0; y--)
            {
                int fx = ox + c, fy = oy + y;
                if (s.Solid(fx, fy) && !s.Solid(fx, fy + 1) && !s.Solid(fx, fy + 2) && !s.Solid(fx, fy + 3)) { xs.Add(c); ys.Add(y); break; }
            }
        }
        walk = xs.Count / (float)W; resid = 99f; slope = 0f; range = 0f;
        if (xs.Count < 3) return;
        float mx = xs.Average(), my = ys.Average(), sxx = 0f, sxy = 0f;
        for (int i = 0; i < xs.Count; i++) { sxx += (xs[i] - mx) * (xs[i] - mx); sxy += (xs[i] - mx) * (ys[i] - my); }
        slope = sxx > 0f ? sxy / sxx : 0f;
        float ss = 0f;
        for (int i = 0; i < xs.Count; i++) { float e = ys[i] - (my + slope * (xs[i] - mx)); ss += e * e; }
        resid = Mathf.Sqrt(ss / xs.Count);
        range = ys.Max() - ys.Min();
    }

    private static bool TryPaste(Kit k, Src s, R r, List<RectInt> used)
    {
        if (s == null) return false;
        int RW = r.x1 - r.x0, RH = r.yt - r.yb;
        int W = Mathf.Min(RW, s.w), H = Mathf.Min(RH, s.h);          // 원본이 방보다 작으면 들어가는 만큼만 붙인다
        bool partial = W < RW || H < RH;
        if (W < 12 || H < 12) return false;

        float target = 0.4f;
        switch (r.room.terrain)
        {
            case WTTerrain.Flat: target = 0.35f; break;
            case WTTerrain.Shaft: target = 0.5f; break;
            case WTTerrain.Floating: target = 0.3f; break;
        }

        // 1) 땅이 차지하는 비율이 방 종류와 비슷한 창을 먼저 추린다
        var cands = new List<(int x, int y, float d)>();
        for (int ox = 0; ox <= s.w - W; ox += 2)
        for (int oy = 0; oy <= s.h - H; oy += 2)
        {
            if (Overlaps(used, s.x0 + ox, s.y0 + oy, W, H)) continue;
            int solid = s.ps[ox + W, oy + H] - s.ps[ox, oy + H] - s.ps[ox + W, oy] + s.ps[ox, oy];
            cands.Add((ox, oy, Mathf.Abs(solid / (float)(W * H) - target)));
        }
        if (cands.Count == 0) return false;
        cands.Sort((a, b) => a.d.CompareTo(b.d));

        // 2) 상위 후보를 바닥 모양으로 다시 매긴다
        int want = r.room.terrain == WTTerrain.StairsUp ? r.dir : r.room.terrain == WTTerrain.StairsDown ? -r.dir : 0;   // +1이면 오른쪽으로 오른다
        bool needWalk = r.room.terrain != WTTerrain.Floating && r.room.terrain != WTTerrain.Shaft;
        float best = float.NegativeInfinity; int bx = 0, by = 0; bool bflip = false;
        for (int i = 0; i < Mathf.Min(60, cands.Count); i++)
        {
            var c = cands[i];
            Profile(s, c.x, c.y, W, H, out float walk, out float resid, out float slope, out float range);
            if (needWalk && walk < 0.75f) continue;
            float score = -c.d * 20f;
            bool flip = false;
            switch (r.room.terrain)
            {
                case WTTerrain.Flat:
                case WTTerrain.Water: score -= resid; break;
                case WTTerrain.StairsUp:
                case WTTerrain.StairsDown:
                    score += Mathf.Min(range, 12f) * 0.5f - resid * 0.8f;
                    flip = want != 0 && slope * want < 0f;                           // 오르는 쪽이 반대면 좌우를 뒤집어 붙인다
                    break;
                case WTTerrain.Floating:
                    {
                        int plat = 0;
                        for (int x = 0; x < W; x++) for (int y = 0; y < H; y++) if (s.pl[c.x + x, c.y + y] != null) plat++;
                        score += Mathf.Min(plat, 25) * 0.2f; break;
                    }
            }
            if (score > best) { best = score; bx = c.x; by = c.y; bflip = flip; }
        }
        if (float.IsNegativeInfinity(best)) return false;

        used.Add(new RectInt(s.x0 + bx, s.y0 + by, W, H));
        if (partial) DrawRoom(k, r);                                   // 모자란 부분은 새로 깔아 두고, 그 위에 원본 덩어리를 방 왼쪽 아래부터 붙인다

        // 3) 붙이기 (땅·발판·풀. 가시는 가져오지 않는다)
        var gp = new List<Vector3Int>(); var gt = new List<TileBase>();
        var pp = new List<Vector3Int>(); var pt = new List<TileBase>();
        var rp = new List<Vector3Int>(); var rt = new List<TileBase>();
        for (int cx = 0; cx < W; cx++)
        for (int cy = 0; cy < H; cy++)
        {
            int sx = bx + (bflip ? W - 1 - cx : cx), sy = by + cy;
            int ax = r.x0 + cx, ay = r.yb + cy;
            gp.Add(new Vector3Int(ax, ay, 0)); gt.Add(s.g[sx, sy]);
            if (s.g[sx, sy] != null) cntG++;
            if (k.platform != null && s.pl[sx, sy] != null) { pp.Add(ToCell(k, k.platform, ax, ay)); pt.Add(s.pl[sx, sy]); cntP++; }
            if (k.grass != null && s.gr[sx, sy] != null) { rp.Add(ToCell(k, k.grass, ax, ay)); rt.Add(s.gr[sx, sy]); cntR++; }
        }
        k.ground.SetTiles(gp.ToArray(), gt.ToArray());
        if (pp.Count > 0) k.platform.SetTiles(pp.ToArray(), pt.ToArray());
        if (rp.Count > 0) k.grass.SetTiles(rp.ToArray(), rt.ToArray());

        // 4) 방이 새지 않게 둘레 벽을 다시 두른다 (문은 Connect가 뚫는다)
        Fill(k, r.x0, r.x1 - 1, r.yb, r.yb + Wall - 1);
        Fill(k, r.x0, r.x1 - 1, r.yt - Wall, r.yt - 1);
        Fill(k, r.x0, r.x0 + Wall - 1, r.yb, r.yt - 1);
        Fill(k, r.x1 - Wall, r.x1 - 1, r.yb, r.yt - 1);
        return true;
    }

    // ───────────── 방 연결 ─────────────

    private static bool Touch(R a, R b)
    {
        int gx = Mathf.Max(a.x0 - b.x1, b.x0 - a.x1), gy = Mathf.Max(a.yb - b.yt, b.yb - a.yt);
        return gx <= Cell && gy <= Cell && !(gx > 0 && gy > 0);
    }

    private static void Connect(Kit k, List<R> rects)
    {
        for (int i = 0; i < rects.Count; i++)
        for (int j = i + 1; j < rects.Count; j++)
        {
            R a = rects[i], b = rects[j];
            int lo = Mathf.Max(a.yb, b.yb), hi = Mathf.Min(a.yt, b.yt);        // 세로로 겹친 구간
            int xlo = Mathf.Max(a.x0, b.x0), xhi = Mathf.Min(a.x1, b.x1);      // 가로로 겹친 구간
            int gx = -(xhi - xlo), gy = -(hi - lo);                            // 사이 간격 (0 = 딱 붙음, 음수 = 겹침)
            if (gx > Cell || gy > Cell) continue;
            bool sideBySide = gx >= 0 && hi - lo >= 1;
            bool stacked = gy >= 0 && xhi - xlo >= 1;
            bool corner = gx >= 0 && gy >= 0;
            if (!sideBySide && !stacked && !corner) continue;

            if (sideBySide)
            {
                R L = a.x0 < b.x0 ? a : b, Rr = a.x0 < b.x0 ? b : a;
                int d0 = lo + Wall, d1 = Mathf.Min(hi - Wall - 1, lo + Wall + 5);
                if (d1 < d0) { d0 = lo; d1 = Mathf.Min(hi - 1, lo + 5); }
                if (Rr.x0 > L.x1) Fill(k, L.x1, Rr.x0 - 1, d0 - Wall, d1 + Wall);     // 사이 복도 바닥·천장
                Erase(k, L.x1 - Wall - 6, Rr.x0 + Wall + 5, d0, d1);                  // 문 + 안쪽 6칸을 비워 길을 낸다
            }
            else if (stacked)
            {
                R U = a.yb > b.yb ? a : b, D = a.yb > b.yb ? b : a;
                int cx = (xlo + xhi) / 2;
                Erase(k, cx - 2, cx + 2, D.yt - Wall - 1, U.yb + Wall);               // 천장·바닥 사이 구멍
            }
            else
            {
                int px = a.x0 < b.x0 ? a.x1 : b.x1, py = a.yb < b.yb ? a.yt : b.yt;   // 모서리만 닿음: 둘레를 작게 뚫는다
                Erase(k, px - 4, px + 3, py - 4, py + 3);
            }
        }
    }

    // ───────────── 포탈 · 시작 위치 ─────────────

    private static void AddLink(Kit k, Transform parent, R r, char side, string fromShort, string toShort)
    {
        int ix0 = r.x0 + Wall, ix1 = r.x1 - Wall - 1, iy1 = r.yt - Wall - 1;
        int x = side == 'L' ? ix0 + 2 : ix1 - 2;
        int row = FloorRow(k, x, iy1 - 3, r.yb);   // 머리 위 3칸이 방 안에 남는 높이부터 찾는다 (천장 줄에 서지 않게)
        Vector3 floor = Cw(k, x, row == int.MinValue ? r.iy0 : row);
        float inward = side == 'L' ? 1f : -1f;
        PlacePortal(k, parent, "Portal_To_" + toShort, WorldTestData.SceneNameOf(toShort), "WT_From_" + fromShort, floor + new Vector3(0.5f, 2.5f, 0f), new Vector3(2f, 5f, 1f));
        PlaceSpawn(k, parent, "WT_From_" + toShort, floor + new Vector3(0.5f + inward * 4f, SpawnLift, 0f));
    }

    private static void SetDefaultSpawn(Kit k, Transform t, R r)
    {
        int x = (r.x0 + r.x1) / 2;
        int row = FloorRow(k, x, r.yt - Wall - 1 - 3, r.yb);   // 머리 위 3칸이 방 안에 남는 높이부터 찾는다 (천장 줄에 서지 않게)
        t.position = Cw(k, x, row == int.MinValue ? r.iy0 : row) + new Vector3(0.5f, SpawnLift, 0f);
        SceneSpawnManager spawner = k.scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<SceneSpawnManager>(true)).FirstOrDefault();
        if (spawner == null) { Debug.LogWarning(Tag + "SceneSpawnManager가 없어요."); return; }
        var so = new SerializedObject(spawner);
        SerializedProperty p = so.FindProperty("defaultSpawnPoint");
        if (p != null) { p.objectReferenceValue = t; so.ApplyModifiedPropertiesWithoutUndo(); }
    }

    private static void PlacePortal(Kit k, Transform parent, string name, string targetScene, string targetSpawn, Vector3 pos, Vector3 scale)
    {
        GameObject go = Instance(k.scene, PortalPrefab, parent);
        if (go == null) return;
        go.name = name; go.transform.position = pos; go.transform.localScale = scale;
        var comp = go.GetComponent<AutoScenePortal>();
        var so = new SerializedObject(comp);
        so.FindProperty("targetSceneName").stringValue = targetScene;
        so.FindProperty("targetSpawnId").stringValue = targetSpawn;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void PlaceSpawn(Kit k, Transform parent, string spawnId, Vector3 pos)
    {
        GameObject go = Instance(k.scene, SpawnPrefab, parent);
        if (go == null) return;
        go.name = spawnId; go.transform.position = pos;
        var so = new SerializedObject(go.GetComponent<SceneSpawnPoint>());
        so.FindProperty("spawnId").stringValue = spawnId;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static GameObject Instance(Scene scene, string path, Transform parent)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null) { Debug.LogError(Tag + "프리팹이 없어요: " + path); return null; }
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        if (parent != null) go.transform.SetParent(parent, true);
        return go;
    }

    // ───────────── 카메라 ─────────────

    private static void SetCameraBounds(Kit k, List<R> rects)
    {
        int x0 = rects.Min(r => r.x0) - 2, x1 = rects.Max(r => r.x1) + 2, y0 = rects.Min(r => r.yb) - 2, y1 = rects.Max(r => r.yt) + 2;
        Vector3 a = Cw(k, x0, y0), b = Cw(k, x1, y1);
        foreach (GameObject g in k.scene.GetRootGameObjects())
        foreach (CinemachineConfiner2D c in g.GetComponentsInChildren<CinemachineConfiner2D>(true))
        {
            Collider2D shape = c.BoundingShape2D;
            if (shape is PolygonCollider2D poly)
            {
                Transform t = poly.transform;
                Vector2 p0 = t.InverseTransformPoint(new Vector3(a.x, a.y, 0f)), p1 = t.InverseTransformPoint(new Vector3(b.x, b.y, 0f));
                poly.pathCount = 1;
                poly.SetPath(0, new[] { new Vector2(p0.x, p0.y), new Vector2(p1.x, p0.y), new Vector2(p1.x, p1.y), new Vector2(p0.x, p1.y) });
                EditorUtility.SetDirty(poly);
            }
            else if (shape is BoxCollider2D box)
            {
                Vector3 ctr = new Vector3((a.x + b.x) * 0.5f, (a.y + b.y) * 0.5f, 0f);
                box.offset = box.transform.InverseTransformPoint(ctr);
                box.size = new Vector2(b.x - a.x, b.y - a.y);
                EditorUtility.SetDirty(box);
            }
            else Debug.LogWarning(Tag + "카메라 범위 모양을 못 바꿨어요: " + (shape != null ? shape.GetType().Name : "없음"));
            c.InvalidateBoundingShapeCache();
        }
    }

    // ───────────── 타일 도구 ─────────────

    private static Kit OpenKit(Scene scene)
    {
        var k = new Kit { scene = scene };
        foreach (GameObject go in scene.GetRootGameObjects())
        foreach (Tilemap tm in go.GetComponentsInChildren<Tilemap>(true))
        {
            string n = tm.name.ToLowerInvariant();
            if (n.Contains("ground")) k.ground = tm;
            else if (n.Contains("platform")) k.platform = tm;
            else if (n.Contains("grass")) k.grass = tm;
            else if (n.Contains("spike")) k.spike = tm;
        }
        if (k.ground == null) { Debug.LogError(Tag + "Tilemap_Ground를 못 찾았어요."); return null; }
        return k;
    }

    private static TileBase MostCommon(Tilemap tm)
    {
        if (tm == null) return null;
        var count = new Dictionary<TileBase, int>();
        tm.CompressBounds();
        foreach (Vector3Int p in tm.cellBounds.allPositionsWithin)
        {
            TileBase t = tm.GetTile(p);
            if (t == null) continue;
            count[t] = count.TryGetValue(t, out int n) ? n + 1 : 1;
        }
        return count.Count == 0 ? null : count.OrderByDescending(c => c.Value).First().Key;
    }

    private static TileBase platformFallback;
    private static TileBase PlatformFallback()
    {
        if (platformFallback != null) return platformFallback;
        Scene s = EditorSceneManager.OpenScene("Assets/Scenes/Game/F_03.unity", OpenSceneMode.Additive);
        Kit k = OpenKit(s);
        platformFallback = k != null ? MostCommon(k.platform) : null;
        EditorSceneManager.CloseScene(s, true);
        return platformFallback;
    }

    private static Vector3Int ToCell(Kit k, Tilemap tm, int x, int y)
    {
        if (tm == k.ground) return new Vector3Int(x, y, 0);
        return tm.WorldToCell(k.ground.GetCellCenterWorld(new Vector3Int(x, y, 0)));
    }

    private static void SetRect(Kit k, Tilemap tm, int x0, int x1, int y0, int y1, TileBase tile)
    {
        if (tm == null || x1 < x0 || y1 < y0) return;
        var pos = new List<Vector3Int>();
        for (int x = x0; x <= x1; x++)
        for (int y = y0; y <= y1; y++) pos.Add(ToCell(k, tm, x, y));
        var tiles = new TileBase[pos.Count];
        for (int i = 0; i < tiles.Length; i++) tiles[i] = tile;
        tm.SetTiles(pos.ToArray(), tiles);
    }

    private static void Fill(Kit k, int x0, int x1, int y0, int y1) => SetRect(k, k.ground, x0, x1, y0, y1, k.groundTile);
    private static void Erase(Kit k, int x0, int x1, int y0, int y1) => SetRect(k, k.ground, x0, x1, y0, y1, null);
    private static void Plat(Kit k, int x0, int x1, int row) { if (k.platformTile != null) SetRect(k, k.platform, x0, x1, row, row, k.platformTile); }

    /// <summary>x 열에서 위(yFrom)부터 내려가며 처음 만나는 땅 바로 위 칸. 없으면 int.MinValue.</summary>
    private static int FloorRow(Kit k, int x, int yFrom, int yTo)
    {
        for (int y = yFrom; y >= yTo; y--)
            if (k.ground.HasTile(new Vector3Int(x, y, 0)) && !k.ground.HasTile(new Vector3Int(x, y + 1, 0))) return y + 1;
        return int.MinValue;
    }

    private static Vector3 Cw(Kit k, int x, int y)
    {
        Vector3 o = k.ground.CellToWorld(Vector3Int.zero);
        return new Vector3(o.x + x, o.y + y, 0f);
    }

    private static Vector3 Center(Kit k, R r) => Cw(k, (r.x0 + r.x1) / 2, (r.yb + r.yt) / 2);

    // ───────────── 씬 정리 ─────────────

    /// <summary>복사본의 옛 물건(적·포탈·가시·유물 상자·전경)을 치운다. 원본 씬은 그대로.</summary>
    private static void RemoveOldObjects(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == "Field_Object")
            {
                for (int i = root.transform.childCount - 1; i >= 0; i--) Remove(root.transform.GetChild(i).gameObject);
            }
            else if (root.name.StartsWith("RelicChest") || root.name.StartsWith("ForeGround")) Remove(root);
        }
    }

    private static void Remove(GameObject go)
    {
        try { Object.DestroyImmediate(go); }
        catch (System.Exception e) { go.SetActive(false); Debug.LogWarning(Tag + "지우지 못해 꺼 두었어요: " + go.name + " (" + e.Message + ")"); }
    }

    private static Transform NewGO(Scene scene, string name, Transform parent)
    {
        var go = new GameObject(name);
        SceneManager.MoveGameObjectToScene(go, scene);
        if (parent != null) go.transform.SetParent(parent, false);
        return go.transform;
    }

    private static void Refresh(Kit k)
    {
        foreach (Tilemap tm in new[] { k.ground, k.platform })
        {
            if (tm == null) continue;
            tm.CompressBounds();
            if (tm.TryGetComponent(out TilemapCollider2D tc)) tc.ProcessTilemapChanges();
            if (tm.TryGetComponent(out CompositeCollider2D cc)) cc.GenerateGeometry();
        }
        Physics2D.SyncTransforms();
    }

    private static void EnsureFolder(string folder)
    {
        string[] parts = folder.Split('/');
        string cur = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = cur + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]);
            cur = next;
        }
    }

    // ───────────── 빌드 설정 ─────────────

    /// <summary>포탈이 이름으로 씬을 부르므로 빌드 목록에 없으면 안 열린다. 없는 것만 뒤에 붙인다.</summary>
    public static void EnsureInBuildSettings(params string[] scenePaths)
    {
        var list = EditorBuildSettings.scenes.ToList();
        foreach (string p in scenePaths)
            if (!list.Any(s => s.path == p)) list.Add(new EditorBuildSettingsScene(p, true));
        EditorBuildSettings.scenes = list.ToArray();
    }
}
