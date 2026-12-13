using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// 이미 만든 WT 씬의 방 안 지형만 원본(F_xx) 지형 덩어리로 다시 채운다.
///  - 씬을 새로 만들지 않는다. WT 씬을 따로(Additive) 열어 방 안쪽 타일(땅·발판·풀)만 바꾸고 저장한 뒤 닫는다.
///  - 방 테두리 벽, 방끼리 문, 포탈·도착 지점·시작점 위치, 방 자리·기믹 자리, 카메라 범위는 그대로 둔다.
///  - 원본 씬은 따로 열어 타일만 읽고 저장하지 않고 닫는다.
///  - 방을 덩어리(가로 약 28 · 세로 약 24칸)로 나눠, 칸마다 방 종류와 옆·아래 덩어리와 이어지는 모양을 보고 원본 덩어리를 고른다.
///  - 맞는 덩어리가 없는 칸만 비워 둔다(바닥은 방 벽이 받친다). 세로 통로는 오를 수 있게 모자란 곳에 발판을 더한다.
/// 열린 씬이 저장 안 된 상태거나, 대상 씬·원본 씬이 이미 열려 있으면 아무것도 하지 않는다.
/// </summary>
public static partial class WorldTestBuilder
{
    private const int BlockW = 28, BlockH = 24;

    private class Placed { public HashSet<Vector3Int> g = new HashSet<Vector3Int>(), p = new HashSet<Vector3Int>(), r = new HashSet<Vector3Int>(); }

    public static void Repaste(WTScene def)
    {
        if (def.shortName == "WT_Final") { Debug.LogWarning(Tag + "WT_Final은 바탕 원본이 없어서 그대로 둬요."); return; }
        string target = WorldTestData.Folder + "/" + def.sceneName + ".unity";
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(target) == null) { Debug.LogError(Tag + "씬이 없어요: " + target); return; }
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene o = SceneManager.GetSceneAt(i);
            if (o.isDirty) { Debug.LogError(Tag + "열린 씬이 저장 안 된 상태라 중단: " + o.name); return; }
            if (o.path == target || o.path == def.source) { Debug.LogError(Tag + "이미 열려 있는 씬이라 중단: " + o.path); return; }
        }

        // 1) 원본 지형 읽기 (저장하지 않고 닫는다)
        Src src = null;
        Scene so = EditorSceneManager.OpenScene(def.source, OpenSceneMode.Additive);
        try { Kit sk = OpenKit(so); if (sk != null) src = Snapshot(sk); }
        finally { EditorSceneManager.CloseScene(so, true); }
        if (src == null) { Debug.LogError(Tag + "원본 지형을 못 읽었어요: " + def.source); return; }
        int srcG = 0, srcP = 0, srcR = 0;
        for (int x = 0; x < src.w; x++) for (int y = 0; y < src.h; y++) { if (src.g[x, y] != null) srcG++; if (src.pl[x, y] != null) srcP++; if (src.gr[x, y] != null) srcR++; }

        // 2) WT 씬 열어서 방 안만 바꾸기
        Scene scene = EditorSceneManager.OpenScene(target, OpenSceneMode.Additive);
        try
        {
            Kit k = OpenKit(scene);
            if (k == null) return;
            k.groundTile = MostCommon(k.ground);
            k.platformTile = MostCommon(k.platform) ?? PlatformFallback();
            if (k.groundTile == null) { Debug.LogError(Tag + "땅 타일을 못 찾았어요."); return; }

            var rects = def.rooms.Select(MakeRect).ToList();
            rects = rects.Select(r => WithDir(r, rects)).ToList();
            if (!RoomsMatch(k, scene, rects)) return;

            int beforeG = CountTiles(k.ground), beforeP = CountTiles(k.platform), beforeR = CountTiles(k.grass);
            var keep = KeepSpots(k, scene);
            var placed = new Placed();
            var used = new List<RectInt>();
            int blocks = 0, empty = 0, ledges = 0;
            foreach (R r in rects) MosaicRoom(k, src, r, used, placed, ref blocks, ref empty, ref ledges);

            Connect(k, rects);          // 문 다시 뚫기 (기존과 같은 자리)
            int thin = ThinDoors(k, rects);   // 겹침이 얇아 너무 낮던 문 넓히기
            DoorRamps(k, rects);        // 문 앞이 막히지 않게 완만하게 비우기
            var holes = StackedLadders(k, rects);   // 위아래 구멍에 오르는 발판
            var corners = CornerLinks(k, rects);    // 모서리만 닿은 방 잇기
            var extraSpots = holes.Concat(corners).ToList();
            foreach (var s in keep) ProtectSpot(k, s.x, s.row, s.h);
            int ladders = MakeReachable(k, rects, keep, extraSpots, out List<string> stuck);   // 시작점에서 문·포탈·도착 지점까지 못 가면 좁은 통로 + 발판 사다리
            int grassRemoved = CleanGrass(k, rects);                    // 땅이 지워져 떠 버린 풀 치우기

            Refresh(k);
            int afterG = CountTiles(k.ground), afterP = CountTiles(k.platform), afterR = CountTiles(k.grass);
            int keptG = placed.g.Count(p => k.ground.GetTile(p) != null);
            int keptP = k.platform == null ? 0 : placed.p.Count(p => k.platform.GetTile(p) != null);
            int keptR = k.grass == null ? 0 : placed.r.Count(p => k.grass.GetTile(p) != null);
            int fromSrc = keptG + keptP + keptR, total = afterG + afterP + afterR;

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log(Tag + def.sceneName + " 원본 지형 다시 붙이기 완료: 원본에서 가져온 타일 " + fromSrc + " / 새로 깐 타일 " + (total - fromSrc)
                + " | 땅 " + beforeG + "→" + afterG + ", 풀 " + beforeR + "→" + afterR + ", 발판 " + beforeP + "→" + afterP
                + " (원본 전체: 땅 " + srcG + ", 풀 " + srcR + ", 발판 " + srcP + ")"
                + " | 덩어리 " + blocks + "개 중 원본 없음 " + empty + "개, 오르기 발판 " + ledges + "줄, 길 내기(사다리) " + ladders + "곳, 떠 있던 풀 치움 " + grassRemoved + ", 낮은 문 넓힘 " + thin + "곳, 위아래 구멍 발판 " + holes.Count / 2 + "곳, 모서리 통로 " + corners.Count / 2 + "곳, 지킨 지점 " + keep.Count + "개"
                + (stuck.Count == 0 ? " | 시작점·도착 지점 어디서든 모든 문·포탈에 갈 수 있음" : " | 아직 못 가는 곳: " + string.Join(", ", stuck)));
        }
        finally { EditorSceneManager.CloseScene(scene, true); }
    }

    /// <summary>방 목록이 씬의 방 자리(Room_*)와 같은지 확인. 다르면 지금 데이터로 칸을 잡으면 어긋나므로 중단.</summary>
    private static bool RoomsMatch(Kit k, Scene scene, List<R> rects)
    {
        GameObject root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "[WT 방 자리]");
        if (root == null) { Debug.LogError(Tag + "[WT 방 자리]가 없어요. 중단."); return false; }
        foreach (R r in rects)
        {
            Transform t = root.transform.Find("Room_" + r.room.name);
            if (t == null) { Debug.LogError(Tag + "방 자리가 없어요: " + r.room.name + ". 중단."); return false; }
            if ((t.position - Center(k, r)).sqrMagnitude > 0.01f) { Debug.LogError(Tag + "방 자리가 방 목록과 달라요: " + r.room.name + ". 중단."); return false; }
        }
        return true;
    }

    /// <summary>포탈·도착 지점·시작점 자리 (땅 칸 x, 바닥 줄, 비울 높이).</summary>
    private static List<(string name, int x, int row, int h)> KeepSpots(Kit k, Scene scene)
    {
        var list = new List<(string, int, int, int)>();
        foreach (GameObject g in scene.GetRootGameObjects())
        {
            foreach (AutoScenePortal p in g.GetComponentsInChildren<AutoScenePortal>(true))
            {
                Vector3Int c = k.ground.WorldToCell(p.transform.position - new Vector3(0f, 2.5f - 0.05f, 0f));
                list.Add((p.name, c.x, c.y, 5));
            }
            foreach (SceneSpawnPoint sp in g.GetComponentsInChildren<SceneSpawnPoint>(true))
            {
                Vector3Int c = k.ground.WorldToCell(sp.transform.position - new Vector3(0f, SpawnLift - 0.05f, 0f));
                list.Add((sp.name, c.x, c.y, 4));
            }
            Transform start = g.name == "[WT 방 자리]" ? g.transform.Find("WT_StartPoint") : null;
            if (start != null)
            {
                Vector3Int c = k.ground.WorldToCell(start.position - new Vector3(0f, SpawnLift - 0.05f, 0f));
                list.Add(("WT_StartPoint", c.x, c.y, 4));
            }
        }
        return list;
    }

    private static void ProtectSpot(Kit k, int x, int row, int h)
    {
        EraseAll(k, x - 1, x + 1, row, row + h - 1);   // 서 있을 자리 비우기
        Fill(k, x - 1, x + 1, row - 2, row - 1);        // 발밑 바닥
    }

    /// <summary>길을 낼 때 땅·풀만 지운다. 발판은 한쪽 발판이라 길을 막지 않고, 다른 사다리 발판을 지우면 안 되므로 그대로 둔다.</summary>
    private static void EraseAll(Kit k, int x0, int x1, int y0, int y1)
    {
        SetRect(k, k.ground, x0, x1, y0, y1, null);
        SetRect(k, k.grass, x0, x1, y0, y1, null);
    }

    private static int CountTiles(Tilemap tm)
    {
        if (tm == null) return 0;
        tm.CompressBounds();
        int n = 0;
        foreach (Vector3Int p in tm.cellBounds.allPositionsWithin) if (tm.GetTile(p) != null) n++;
        return n;
    }

    // ───────────── 방 하나 채우기 ─────────────

    private static void MosaicRoom(Kit k, Src s, R r, List<RectInt> used, Placed placed, ref int blocks, ref int empty, ref int ledges)
    {
        int ix0 = r.x0 + Wall, ix1 = r.x1 - Wall - 1, iy0 = r.iy0, iy1 = r.yt - Wall - 1;
        int iw = ix1 - ix0 + 1, ih = iy1 - iy0 + 1;
        if (iw < 6 || ih < 6) return;

        // 방 안쪽 땅 + 방 전체의 발판·풀을 비운다 (테두리 벽은 그대로)
        SetRect(k, k.ground, ix0, ix1, iy0, iy1, null);
        SetRect(k, k.platform, r.x0, r.x1 - 1, r.yb, r.yt - 1, null);
        SetRect(k, k.grass, r.x0, r.x1 - 1, r.yb, r.yt - 1, null);

        int nx = Mathf.Max(1, Mathf.RoundToInt(iw / (float)BlockW)), ny = Mathf.Max(1, Mathf.RoundToInt(ih / (float)BlockH));
        while ((iw + nx - 1) / nx > s.w && nx < iw) nx++;      // 원본보다 큰 덩어리는 못 고르니 더 잘게 나눈다
        while ((ih + ny - 1) / ny > s.h && ny < ih) ny++;
        for (int by = 0; by < ny; by++)
        for (int bx = 0; bx < nx; bx++)
        {
            int x0 = ix0 + iw * bx / nx, x1 = ix0 + iw * (bx + 1) / nx - 1;
            int y0 = iy0 + ih * by / ny, y1 = iy0 + ih * (by + 1) / ny - 1;
            blocks++;
            if (!PasteBlock(k, s, r, x0, x1, y0, y1, by == 0, ix0, iy0, used, placed)) empty++;
        }
        if (r.room.terrain == WTTerrain.Shaft) ledges += EnsureClimb(k, ix0, ix1, iy0, iy1);
    }

    private static bool PasteBlock(Kit k, Src s, R r, int x0, int x1, int y0, int y1, bool bottom, int ix0, int iy0, List<RectInt> used, Placed placed)
    {
        int W = x1 - x0 + 1, H = y1 - y0 + 1;
        if (W < 6 || H < 6 || W > s.w || H > s.h) return false;
        WTTerrain t = r.room.terrain;
        bool stairs = t == WTTerrain.StairsUp || t == WTTerrain.StairsDown;
        float target;
        if (bottom) target = t == WTTerrain.Shaft ? 0.3f : t == WTTerrain.Floating ? 0.25f : stairs ? 0.4f : 0.35f;
        else target = t == WTTerrain.Shaft ? 0.2f : 0.12f;

        // 1) 땅 비율이 맞는 창을 추린다
        var cands = new List<(int x, int y, float d)>();
        for (int pass = 0; pass < 2 && cands.Count == 0; pass++)          // 원본이 작아 남은 덩어리가 없으면 이미 쓴 덩어리도 다시 쓴다
        for (int ox = 0; ox <= s.w - W; ox += 2)
        for (int oy = 0; oy <= s.h - H; oy += 2)
        {
            if (pass == 0 && Overlaps(used, s.x0 + ox, s.y0 + oy, W, H)) continue;
            int solid = s.ps[ox + W, oy + H] - s.ps[ox, oy + H] - s.ps[ox + W, oy] + s.ps[ox, oy];
            cands.Add((ox, oy, Mathf.Abs(solid / (float)(W * H) - target)));
        }
        if (cands.Count == 0) return false;
        cands.Sort((a, b) => a.d.CompareTo(b.d));

        // 2) 바닥 모양 · 풀 · 발판 · 옆/아래와 이어짐으로 다시 매긴다
        int want = t == WTTerrain.StairsUp ? r.dir : t == WTTerrain.StairsDown ? -r.dir : 0;
        bool needWalk = bottom && t != WTTerrain.Floating && t != WTTerrain.Shaft;
        bool hasLeft = x0 > ix0, hasBelow = y0 > iy0;
        float best = float.NegativeInfinity; int bx = 0, byy = 0; bool bflip = false;
        float[] walkNeed = needWalk ? new[] { 0.6f, 0.35f, 0f } : new[] { 0f };     // 걸을 바닥이 넉넉한 덩어리가 없으면 기준을 낮춘다
        foreach (float wn in walkNeed)
        {
        if (!float.IsNegativeInfinity(best)) break;
        for (int i = 0; i < Mathf.Min(120, cands.Count); i++)
        {
            var c = cands[i];
            Profile(s, c.x, c.y, W, H, out float walk, out float resid, out float slope, out float range);
            if (walk < wn) continue;
            bool flip = stairs && want != 0 && slope * want < 0f;      // 오르는 쪽이 반대면 좌우를 뒤집는다
            float score = -c.d * 20f;
            if (bottom)
            {
                if (stairs) score += Mathf.Min(range, 12f) * 0.5f - resid * 0.8f;
                else if (t != WTTerrain.Floating && t != WTTerrain.Shaft) score -= resid * 0.5f;
            }
            int plat = 0, grass = 0;
            for (int x = 0; x < W; x++) for (int y = 0; y < H; y++) { if (s.pl[c.x + x, c.y + y] != null) plat++; if (s.gr[c.x + x, c.y + y] != null) grass++; }
            score += Mathf.Min(grass, 40) * 0.05f;
            if (!bottom || t == WTTerrain.Floating || t == WTTerrain.Shaft) score += Mathf.Min(plat, 25) * 0.2f;
            if (hasLeft)
            {
                int mis = 0, sx = c.x + (flip ? W - 1 : 0);
                for (int cy = 0; cy < H; cy++) if (k.ground.HasTile(new Vector3Int(x0 - 1, y0 + cy, 0)) != (s.g[sx, c.y + cy] != null)) mis++;
                score -= mis * 0.4f;
            }
            if (hasBelow)
            {
                int mis = 0;
                for (int cx = 0; cx < W; cx++) if (k.ground.HasTile(new Vector3Int(x0 + cx, y0 - 1, 0)) != (s.g[c.x + (flip ? W - 1 - cx : cx), c.y] != null)) mis++;
                score -= mis * 0.1f;
            }
            if (score > best) { best = score; bx = c.x; byy = c.y; bflip = flip; }
        }
        }
        if (float.IsNegativeInfinity(best)) return false;
        used.Add(new RectInt(s.x0 + bx, s.y0 + byy, W, H));

        // 3) 붙이기 (땅·발판·풀. 가시는 가져오지 않는다)
        var gp = new List<Vector3Int>(); var gt = new List<TileBase>();
        var pp = new List<Vector3Int>(); var pt = new List<TileBase>();
        var rp = new List<Vector3Int>(); var rt = new List<TileBase>();
        for (int cx = 0; cx < W; cx++)
        for (int cy = 0; cy < H; cy++)
        {
            int sx = bx + (bflip ? W - 1 - cx : cx), sy = byy + cy;
            int ax = x0 + cx, ay = y0 + cy;
            if (s.g[sx, sy] != null) { var p = new Vector3Int(ax, ay, 0); gp.Add(p); gt.Add(s.g[sx, sy]); placed.g.Add(p); }
            if (k.platform != null && s.pl[sx, sy] != null) { var p = ToCell(k, k.platform, ax, ay); pp.Add(p); pt.Add(s.pl[sx, sy]); placed.p.Add(p); }
            if (k.grass != null && s.gr[sx, sy] != null) { var p = ToCell(k, k.grass, ax, ay); rp.Add(p); rt.Add(s.gr[sx, sy]); placed.r.Add(p); }
        }
        if (gp.Count > 0) k.ground.SetTiles(gp.ToArray(), gt.ToArray());
        if (pp.Count > 0) k.platform.SetTiles(pp.ToArray(), pt.ToArray());
        if (rp.Count > 0) k.grass.SetTiles(rp.ToArray(), rt.ToArray());
        return true;
    }

    /// <summary>세로 통로: 아래부터 올라가며 밟을 곳이 5칸 넘게 비면 좌우 번갈아 발판을 한 줄 더한다. 더한 줄 수를 돌려준다.</summary>
    private static int EnsureClimb(Kit k, int ix0, int ix1, int iy0, int iy1)
    {
        if (k.platform == null || k.platformTile == null) return 0;
        int iw = ix1 - ix0 + 1, ledgeW = Mathf.Max(4, iw / 2), last = iy0 - 1, added = 0;
        for (int y = iy0; y < iy1 - 3; y++)
        {
            if (Standable(k, ix0, ix1, y)) { last = y; continue; }
            if (y - last < 5) continue;
            bool left = added % 2 == 0;
            int xs = left ? ix0 : ix1 - ledgeW + 1;
            for (int x = xs; x < xs + ledgeW; x++)
                if (!k.ground.HasTile(new Vector3Int(x, y, 0))) k.platform.SetTile(ToCell(k, k.platform, x, y), k.platformTile);
            last = y; added++;
        }
        return added;
    }

    private static bool Standable(Kit k, int ix0, int ix1, int y)
    {
        for (int x = ix0; x <= ix1; x++)
        {
            bool solid = k.ground.HasTile(new Vector3Int(x, y, 0)) || (k.platform != null && k.platform.HasTile(ToCell(k, k.platform, x, y)));
            if (solid && !k.ground.HasTile(new Vector3Int(x, y + 1, 0)) && !k.ground.HasTile(new Vector3Int(x, y + 2, 0))) return true;
        }
        return false;
    }



    /// <summary>위아래로 겹친 방 사이 구멍을 오를 수 있게 한다: 아래 방 바닥에서 구멍까지 3칸 너비를 비우고 3칸마다 발판,
    /// 위 방 바닥 높이에는 구멍을 덮는 발판(아래 키로 내려갈 수 있는 한쪽 발판)을 깐다. 구멍 위·아래 자리를 돌려준다.</summary>
    private static List<(string name, Vector2Int at)> StackedLadders(Kit k, List<R> rects)
    {
        var spots = new List<(string, Vector2Int)>();
        for (int i = 0; i < rects.Count; i++)
        for (int j = i + 1; j < rects.Count; j++)
        {
            R a = rects[i], b = rects[j];
            int lo = Mathf.Max(a.yb, b.yb), hi = Mathf.Min(a.yt, b.yt);
            int xlo = Mathf.Max(a.x0, b.x0), xhi = Mathf.Min(a.x1, b.x1);
            int gx = -(xhi - xlo), gy = -(hi - lo);
            if (gx > Cell || gy > Cell) continue;
            bool sideBySide = gx >= 0 && hi - lo >= 1;
            bool stacked = gy >= 0 && xhi - xlo >= 1;
            if (sideBySide || !stacked) continue;
            R U = a.yb > b.yb ? a : b, D = a.yb > b.yb ? b : a;
            int cx = (xlo + xhi) / 2, top = U.yb + Wall;                 // 위 방 바닥 높이(발 자리)
            int floor = D.iy0 - 1;
            for (int y = D.yt - Wall - 1; y >= D.iy0; y--)
                if (k.ground.HasTile(new Vector3Int(cx, y, 0)) || (k.platform != null && k.platform.HasTile(ToCell(k, k.platform, cx, y)))) { floor = y; break; }
            EraseAll(k, cx - 1, cx + 1, floor + 1, top + 2);
            for (int py = floor + 3; py < top - 1; py += 3) Plat(k, cx - 1, cx + 1, py);
            Plat(k, cx - 2, cx + 2, top - 1);
            spots.Add(("구멍 위 " + U.room.name, new Vector2Int(cx, top)));
            spots.Add(("구멍 아래 " + D.room.name, new Vector2Int(cx, floor + 1)));
        }
        return spots;
    }


    /// <summary>모서리만 닿은 두 방을 잇는다: 아래 방 안쪽(모서리 쪽 끝)에 3칸 너비 세로 통로 + 3칸마다 발판을 놓아
    /// 위 방 바닥 높이까지 올리고, 거기서 위 방 안으로 꺾어 들어가는 가로 통로(바닥은 발판)를 낸다. 모서리 위·아래 자리를 돌려준다.</summary>
    private static List<(string name, Vector2Int at)> CornerLinks(Kit k, List<R> rects)
    {
        var spots = new List<(string, Vector2Int)>();
        for (int i = 0; i < rects.Count; i++)
        for (int j = i + 1; j < rects.Count; j++)
        {
            R a = rects[i], b = rects[j];
            int lo = Mathf.Max(a.yb, b.yb), hi = Mathf.Min(a.yt, b.yt);
            int xlo = Mathf.Max(a.x0, b.x0), xhi = Mathf.Min(a.x1, b.x1);
            int gx = -(xhi - xlo), gy = -(hi - lo);
            if (gx > Cell || gy > Cell) continue;
            bool sideBySide = gx >= 0 && hi - lo >= 1;
            bool stacked = gy >= 0 && xhi - xlo >= 1;
            bool corner = gx >= 0 && gy >= 0;
            if (sideBySide || stacked || !corner) continue;
            R U = a.yb > b.yb ? a : b, D = a.yb > b.yb ? b : a;
            bool dLeft = D.x1 <= U.x0;                                       // 아래 방이 왼쪽에 있으면 오른쪽 위로 오른다
            int sx0 = dLeft ? D.x1 - Wall - 3 : D.x0 + Wall, sx1 = sx0 + 2;   // 아래 방 안, 모서리 쪽 끝 3칸
            int top = U.iy0;                                                 // 위 방 바닥 높이(발 자리)
            // 처음 만들 때 모서리에 뚫은 구멍이 방 밖 빈 곳까지 열려 있어 맵 밖으로 떨어질 수 있으므로, 모서리 둘레의 방 밖 칸을 먼저 메운다
            int cpx = a.x0 < b.x0 ? a.x1 : b.x1, cpy = a.yb < b.yb ? a.yt : b.yt;
            int fx0 = Mathf.Min(sx0, cpx) - 6, fx1 = Mathf.Max(sx1, cpx) + 6, fy0 = Mathf.Min(D.yt, cpy) - 6, fy1 = Mathf.Max(U.iy0 + 4, cpy + 6);
            for (int x = fx0; x <= fx1; x++)
            for (int y = fy0; y <= fy1; y++)
                if (!rects.Any(r => x >= r.x0 && x < r.x1 && y >= r.yb && y < r.yt)) Fill(k, x, x, y, y);
            int cx = sx0 + 1, floor = D.iy0 - 1;
            for (int y = D.yt - Wall - 1; y >= D.iy0; y--)
                if (k.ground.HasTile(new Vector3Int(cx, y, 0)) || (k.platform != null && k.platform.HasTile(ToCell(k, k.platform, cx, y)))) { floor = y; break; }
            EraseAll(k, sx0, sx1, floor + 1, top + 2);                       // 세로 통로 (아래 방 천장 벽까지 뚫는다)
            for (int py = floor + 3; py < top - 1; py += 3) Plat(k, sx0, sx1, py);
            int entry = dLeft ? U.x0 + Wall + 3 : U.x1 - Wall - 4;            // 위 방 안으로 들어가는 자리
            int hx0 = Mathf.Min(sx0, entry), hx1 = Mathf.Max(sx1, entry);
            EraseAll(k, hx0, hx1, top, top + 2);                             // 가로 통로 (위 방 옆 벽을 뚫는다)
            for (int x = hx0; x <= hx1; x++)
                if (!k.ground.HasTile(new Vector3Int(x, top - 1, 0))) Plat(k, x, x, top - 1);
            spots.Add(("모서리 위 " + U.room.name, new Vector2Int(entry, top)));
            spots.Add(("모서리 아래 " + D.room.name, new Vector2Int(cx, floor + 1)));
        }
        return spots;
    }

    /// <summary>옆으로 이어진 두 방이 세로로 겹친 구간(lo~hi)에서 문 높이. 겹침이 얇아 벽을 빼면 문이 너무 낮을 때는 벽까지 터서 겹친 구간 전체를 문으로 쓴다.</summary>
    private static void DoorRows(int lo, int hi, out int d0, out int d1)
    {
        if (hi - lo >= Wall * 2 + 3) { d0 = lo + Wall; d1 = Mathf.Min(hi - Wall - 1, lo + Wall + 5); }
        else { d0 = lo; d1 = hi - 1; }
    }

    /// <summary>겹침이 얇은 문은 Connect가 1~2칸 높이로만 뚫으므로, 겹친 구간 전체를 문으로 다시 비운다.</summary>
    private static int ThinDoors(Kit k, List<R> rects)
    {
        int n = 0;
        for (int i = 0; i < rects.Count; i++)
        for (int j = i + 1; j < rects.Count; j++)
        {
            R a = rects[i], b = rects[j];
            int lo = Mathf.Max(a.yb, b.yb), hi = Mathf.Min(a.yt, b.yt);
            int xlo = Mathf.Max(a.x0, b.x0), xhi = Mathf.Min(a.x1, b.x1);
            int gx = -(xhi - xlo), gy = -(hi - lo);
            if (gx > Cell || gy > Cell || !(gx >= 0 && hi - lo >= 1) || hi - lo >= Wall * 2 + 3) continue;
            R L = a.x0 < b.x0 ? a : b, Rr = a.x0 < b.x0 ? b : a;
            EraseAll(k, L.x1 - Wall - 6, Rr.x0 + Wall + 5, lo, hi - 1);
            n++;
        }
        return n;
    }

    /// <summary>옆으로 이어진 문 앞: 문에서 6칸까지는 문 높이 그대로, 그 뒤로는 2칸마다 1칸씩만 오르게 비워 길이 막히지 않게 한다.
    /// 위아래 구멍은 위·아래 방 쪽으로 6칸씩 더 비운다. (모서리만 닿은 곳은 손으로 다듬는다.)</summary>
    private static void DoorRamps(Kit k, List<R> rects)
    {
        for (int i = 0; i < rects.Count; i++)
        for (int j = i + 1; j < rects.Count; j++)
        {
            R a = rects[i], b = rects[j];
            int lo = Mathf.Max(a.yb, b.yb), hi = Mathf.Min(a.yt, b.yt);
            int xlo = Mathf.Max(a.x0, b.x0), xhi = Mathf.Min(a.x1, b.x1);
            int gx = -(xhi - xlo), gy = -(hi - lo);
            if (gx > Cell || gy > Cell) continue;
            bool sideBySide = gx >= 0 && hi - lo >= 1;
            bool stacked = gy >= 0 && xhi - xlo >= 1;
            if (sideBySide)
            {
                R L = a.x0 < b.x0 ? a : b, Rr = a.x0 < b.x0 ? b : a;
                DoorRows(lo, hi, out int d0, out int d1);
                for (int dist = 0; dist <= 16; dist++)
                {
                    int lift = Mathf.Max(0, dist - 6) / 2;
                    int lx = L.x1 - Wall - 1 - dist, rx = Rr.x0 + Wall + dist;
                    if (lx >= L.x0 + Wall) EraseAll(k, lx, lx, d0 + lift, Mathf.Min(d0 + lift + 5, L.yt - Wall - 1));
                    if (rx <= Rr.x1 - Wall - 1) EraseAll(k, rx, rx, d0 + lift, Mathf.Min(d0 + lift + 5, Rr.yt - Wall - 1));
                }
            }
            else if (stacked)
            {
                R U = a.yb > b.yb ? a : b, D = a.yb > b.yb ? b : a;
                int cx = (xlo + xhi) / 2;
                EraseAll(k, cx - 2, cx + 2, U.yb + Wall, Mathf.Min(U.yb + Wall + 6, U.yt - Wall - 1));
                EraseAll(k, cx - 2, cx + 2, Mathf.Max(D.yt - Wall - 7, D.iy0), D.yt - Wall - 1);
            }
        }
    }

    // ───────────── 길 확인 · 사다리 ─────────────
    // 플레이어: 몸 1칸 × 3칸, 점프로 발이 3칸까지 오르고(실제 약 4칸, 여유 1칸) 좌우 5칸까지 건넌다. 떨어지는 건 얼마든지.

    private const int JumpUp = 3, JumpSide = 5;

    private class Grid
    {
        public int x0, y0, w, h; public bool[,] s, p;
        public bool Solid(int x, int y) { int i = x - x0, j = y - y0; return i < 0 || j < 0 || i >= w || j >= h || s[i, j]; }
        public bool Plat(int x, int y) { int i = x - x0, j = y - y0; return i >= 0 && j >= 0 && i < w && j < h && p[i, j]; }
        public bool Stand(int x, int y) => !Solid(x, y) && !Solid(x, y + 1) && !Solid(x, y + 2) && (Solid(x, y - 1) || Plat(x, y - 1));
    }

    private static Grid MakeGrid(Kit k, List<R> rects)
    {
        int x0 = rects.Min(r => r.x0) - 1, x1 = rects.Max(r => r.x1) + 1, y0 = rects.Min(r => r.yb) - 1, y1 = rects.Max(r => r.yt) + 4;
        var g = new Grid { x0 = x0, y0 = y0, w = x1 - x0, h = y1 - y0 };
        g.s = new bool[g.w, g.h]; g.p = new bool[g.w, g.h];
        for (int i = 0; i < g.w; i++)
        for (int j = 0; j < g.h; j++)
        {
            g.s[i, j] = k.ground.HasTile(new Vector3Int(x0 + i, y0 + j, 0));
            g.p[i, j] = k.platform != null && k.platform.HasTile(ToCell(k, k.platform, x0 + i, y0 + j));
        }
        return g;
    }

    private static bool Clear(Grid g, int x, int y, int nx, int ny)
    {
        int hy = Mathf.Max(y, ny);
        for (int cy = y; cy <= hy + 2; cy++) if (g.Solid(x, cy)) return false;
        for (int cy = ny; cy <= hy + 2; cy++) if (g.Solid(nx, cy)) return false;
        for (int cx = Mathf.Min(x, nx); cx <= Mathf.Max(x, nx); cx++)
            for (int cy = hy; cy <= hy + 2; cy++) if (g.Solid(cx, cy)) return false;
        return true;
    }

    private static HashSet<Vector2Int> Reach(Grid g, Vector2Int start)
    {
        var seen = new HashSet<Vector2Int>();
        if (!g.Stand(start.x, start.y)) return seen;
        var q = new Queue<Vector2Int>(); seen.Add(start); q.Enqueue(start);
        while (q.Count > 0)
        {
            Vector2Int c = q.Dequeue();
            for (int dx = -JumpSide; dx <= JumpSide; dx++)
            for (int dy = JumpUp; dy >= -40; dy--)
            {
                var n = new Vector2Int(c.x + dx, c.y + dy);
                if (seen.Contains(n) || !g.Stand(n.x, n.y) || !Clear(g, c.x, c.y, n.x, n.y)) continue;
                seen.Add(n); q.Enqueue(n);
            }
        }
        return seen;
    }

    /// <summary>시작점에서 갈 곳: 포탈·도착 지점(지킨 자리)과 옆으로 이어진 문(벽 칸).</summary>
    private static List<(string name, Vector2Int at)> Targets(List<R> rects, List<(string name, int x, int row, int h)> keep)
    {
        var list = keep.Where(s => s.name != "WT_StartPoint").Select(s => (s.name, new Vector2Int(s.x, s.row))).ToList();
        for (int i = 0; i < rects.Count; i++)
        for (int j = i + 1; j < rects.Count; j++)
        {
            R a = rects[i], b = rects[j];
            int lo = Mathf.Max(a.yb, b.yb), hi = Mathf.Min(a.yt, b.yt);
            int xlo = Mathf.Max(a.x0, b.x0), xhi = Mathf.Min(a.x1, b.x1);
            int gx = -(xhi - xlo), gy = -(hi - lo);
            if (gx > Cell || gy > Cell || !(gx >= 0 && hi - lo >= 1)) continue;
            R L = a.x0 < b.x0 ? a : b, Rr = a.x0 < b.x0 ? b : a;
            DoorRows(lo, hi, out int d0, out int d1);
            list.Add(("문 " + L.room.name + "→" + Rr.room.name, new Vector2Int(L.x1 - 1, d0)));
            list.Add(("문 " + Rr.room.name + "←" + L.room.name, new Vector2Int(Rr.x0, d0)));
        }
        return list;
    }

    /// <summary>시작점과 각 도착 지점(WT_From_*)에서 출발해 모든 문·포탈·도착 지점·시작점에 갈 수 있게 한다. 못 가면 사다리를 놓고 다시 확인.</summary>
    private static int MakeReachable(Kit k, List<R> rects, List<(string name, int x, int row, int h)> keep, List<(string name, Vector2Int at)> extra, out List<string> stuck)
    {
        stuck = new List<string>();
        var startSpot = keep.FirstOrDefault(s => s.name == "WT_StartPoint");
        if (startSpot.name == null) { stuck.Add("(시작점 없음)"); return 0; }
        var all = Targets(rects, keep);
        all.AddRange(extra);
        all.Add(("WT_StartPoint", new Vector2Int(startSpot.x, startSpot.row)));
        var sources = keep.Where(q => q.name == "WT_StartPoint" || q.name.StartsWith("WT_From_")).Select(q => (q.name, at: new Vector2Int(q.x, q.row))).ToList();
        int ladders = 0;
        var tries = new Dictionary<(Vector2Int, Vector2Int), int>();     // 출발점·목표 쌍마다 길 내기는 3번까지만
        for (int iter = 0; iter < 48; iter++)
        {
            Grid g = MakeGrid(k, rects);
            bool made = false;
            foreach (var src in sources)
            {
                var seen = Reach(g, src.at);
                if (seen.Count == 0) continue;                           // 출발 자리에 설 수 없으면 건너뛴다 (아래에서 '못 감'으로 보고)
                foreach (var m in all.Where(t => t.name != src.name && !seen.Contains(t.at)))
                {
                    tries.TryGetValue((src.at, m.at), out int n);
                    if (n >= 3) continue;
                    tries[(src.at, m.at)] = n + 1;
                    if (Ladder(k, g, rects, seen, m.at)) { made = true; break; }   // 길을 낼 수 있는 곳부터
                }
                if (made) break;
            }
            if (!made) break;
            ladders++;
        }
        Grid fg = MakeGrid(k, rects);
        foreach (var src in sources)
        {
            var seen = Reach(fg, src.at);
            if (seen.Any(c => !rects.Any(r => c.x >= r.x0 && c.x < r.x1 && c.y >= r.yb && c.y < r.yt) && c.y <= rects.Min(r => r.yb)))
                stuck.Add(src.name + "→맵 밖으로 떨어질 수 있음");
            foreach (var m in all.Where(t => t.name != src.name && !seen.Contains(t.at))) stuck.Add(src.name + "→" + m.name);
        }
        return ladders;
    }

    /// <summary>목표 T가 있는 방 안에서, 갈 수 있는 자리 중 가까운 곳 R을 골라 R~T 높이 사이를 3칸 너비로 비우고
    /// (R이 아래면 3칸마다 발판), T 높이에서 T까지 발판 다리를 놓는다. 옆으로 건너기·내려가기도 이걸로 잇는다.</summary>
    private static bool Ladder(Kit k, Grid g, List<R> rects, HashSet<Vector2Int> seen, Vector2Int T)
    {
        R room = rects.FirstOrDefault(r => T.x >= r.x0 && T.x < r.x1 && T.y >= r.yb && T.y < r.yt);
        if (room.room == null) return false;
        int ix0 = room.x0 + Wall, ix1 = room.x1 - Wall - 1, iy1 = room.yt - Wall - 1;
        Vector2Int best = default; float bc = float.MaxValue;
        foreach (Vector2Int c in seen)
        {
            if (c.x < ix0 + 1 || c.x > ix1 - 1 || c.y < room.yb || c.y >= room.yt) continue;
            float cost = Mathf.Abs(c.x - T.x) + 0.3f * Mathf.Abs(T.y - c.y) + (c.y > T.y ? 2f : 0f);   // 아래에서 오르는 쪽을 조금 더 좋아한다
            if (cost < bc) { bc = cost; best = c; }
        }
        if (bc == float.MaxValue) return false;
        int lx = best.x;
        int ylo = Mathf.Min(best.y, T.y), yhi = Mathf.Min(Mathf.Max(best.y, T.y) + 2, iy1);
        EraseAll(k, lx - 1, lx + 1, ylo, yhi);                                        // R과 T 높이 사이 세로 통로
        if (best.y < T.y)
            for (int py = best.y + 2; py < T.y - 1; py += 3) Plat(k, lx - 1, lx + 1, py);   // 아래에서 오를 땐 3칸마다 발판
        int bx0 = Mathf.Min(lx, T.x), bx1 = Mathf.Max(lx, T.x);
        EraseAll(k, Mathf.Max(bx0, room.x0), Mathf.Min(bx1, room.x1 - 1), T.y, Mathf.Min(T.y + 2, iy1));
        for (int x = bx0; x <= bx1; x++)
            if (!k.ground.HasTile(new Vector3Int(x, T.y - 1, 0))) Plat(k, x, x, T.y - 1);   // T 높이 다리
        return true;
    }

    // ───────────── 풀 정리 ─────────────

    private static int CleanGrass(Kit k, List<R> rects)
    {
        if (k.grass == null) return 0;
        int n = 0;
        foreach (R r in rects)
        for (int x = r.x0; x < r.x1; x++)
        for (int y = r.yb; y < r.yt; y++)
        {
            Vector3Int c = ToCell(k, k.grass, x, y);
            if (k.grass.GetTile(c) == null) continue;
            if (k.ground.HasTile(new Vector3Int(x, y, 0)) || k.ground.HasTile(new Vector3Int(x, y + 1, 0)) || k.ground.HasTile(new Vector3Int(x, y - 1, 0))) continue;   // 원본도 위·같은 칸·아래가 섞여 있어서, 셋 다 땅이 없을 때만 치운다
            k.grass.SetTile(c, null); n++;
        }
        return n;
    }
}

/// <summary>원본 지형 다시 붙이기 메뉴. 기존 "만들기" 메뉴와 따로 있다 (만들기는 씬을 처음부터 다시 만든다).</summary>
public static class WorldTestRepasteMenu
{
    private const string M = "Project Lx/World Test/원본 지형 다시 붙이기/";
    [MenuItem(M + "WT_02")] public static void R02() => WorldTestBuilder.Repaste(WorldTestData.WT02());
    [MenuItem(M + "WT_03")] public static void R03() => WorldTestBuilder.Repaste(WorldTestData.WT03());
    [MenuItem(M + "WT_04")] public static void R04() => WorldTestBuilder.Repaste(WorldTestData.WT04());
    [MenuItem(M + "WT_05")] public static void R05() => WorldTestBuilder.Repaste(WorldTestData.WT05());
    [MenuItem(M + "WT_06")] public static void R06() => WorldTestBuilder.Repaste(WorldTestData.WT06());
    [MenuItem(M + "WT_07")] public static void R07() => WorldTestBuilder.Repaste(WorldTestData.WT07());
    [MenuItem(M + "WT_08")] public static void R08() => WorldTestBuilder.Repaste(WorldTestData.WT08());
    [MenuItem(M + "WT_09")] public static void R09() => WorldTestBuilder.Repaste(WorldTestData.WT09());
}
