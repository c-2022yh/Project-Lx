using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// 맵10 테스트 씬(Test_Map10_Imugi) 왼쪽에 블록아웃 R6(깊은 저수조 · 수문실)을 붙인다.
/// 메뉴 [Project Lx/Story/맵10 왼쪽에 R6 붙이기]
///   · 원래 맵10 부분은 아래 두 가지만 바꾼다 (민서 요청):
///       입구 왼쪽 벽을 통째로 없애 R6과 한 공간으로 (통로 4칸 + 그 위 벽 덩어리),
///       수로 바위 기둥 3개(x 42·56·70)를 지우고 그 자리에 뱀 머리.
///   · 도면: Assets/Editor/Story/Map10_West_R6.json (Docs/MapBlockout/이무기 도면과 같은 것). 좌표는 땅 타일 칸.
///   · 땅 그림은 같은 무늬로 다시 굽는다 (월드 칸 좌표로 무늬를 정해서 원래 부분 그림은 그대로, 새 조각만 늘어남).
///   · 다시 눌러도 같은 결과 (R6 묶음을 지우고 다시 만든다).
/// 주의: ImugiMapBuilder(맵10 처음부터 다시 만들기)를 누르면 R6도 사라진다 → 그 뒤 이 메뉴를 다시 누른다.
/// </summary>
public static class ImugiWestWingBuilder
{
    private const string Tag = "[ImugiWestWing] ";
    private const string PlanPath = "Assets/Editor/Story/Map10_West_R6.json";
    private const string ShrinePath = "Assets/Prefabs/Field_Object/Shrine.prefab";
    private const string GroupName = "[R6 · 수문실 (왼쪽 확장)]";
    private const string MapRootPrefix = "[맵10";
    private const int BandX0 = -72;          // R6 바깥 바위 띠 왼쪽 끝 (땅 그림 조각 격자가 그대로 맞게 32의 배수만큼 늘림)
    private const int OldLeft = -8;           // 원래 맵10 왼쪽 끝 칸
    private const int TunnelX1 = 1;           // 원래 입구 왼쪽 벽 끝 (입구 빈칸은 x 2부터)
    private const float SpawnLift = 1.7f;
    private static readonly int[] CanalPillarX = { 42, 56, 70 };   // 맵10 수로 바위 기둥 왼쪽 칸 (폭 3)
    private const int CanalFloor = -6;                              // 수로 물 바닥(수면) 칸
    private const string CanalGroupName = "[수로 뱀 머리 (기둥 자리)]";

    [System.Serializable] private class Mark { public string ch; public int x, y; public string label; }
    [System.Serializable] private class Room { public string key, name; public int w, h, ox, oy; public string[] rows; public Mark[] marks; }
    [System.Serializable] private class Plan { public Room[] rooms; }

    [MenuItem("Project Lx/Story/맵10 왼쪽에 R6 붙이기")]
    private static void Menu()
    {
        if (EditorApplication.isPlaying) return;
        Build();
    }

    public static bool Build()
    {
        var text = AssetDatabase.LoadAssetAtPath<TextAsset>(PlanPath);
        if (text == null) { Debug.LogError(Tag + "도면이 없어요: " + PlanPath); return false; }
        Room r = JsonUtility.FromJson<Plan>(text.text).rooms[0];

        string prevPath = SceneManager.GetActiveScene().path;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
        Scene scene = EditorSceneManager.OpenScene(ImugiMapBuilder.ScenePath, OpenSceneMode.Single);

        Tilemap ground = null, platform = null;
        foreach (GameObject go in scene.GetRootGameObjects())
        foreach (Tilemap tm in go.GetComponentsInChildren<Tilemap>(true))
        {
            string n = tm.name.ToLowerInvariant();
            if (n.Contains("ground")) ground = tm; else if (n.Contains("platform")) platform = tm;
        }
        Transform mapRoot = scene.GetRootGameObjects().FirstOrDefault(g => g.name.StartsWith(MapRootPrefix))?.transform;
        if (ground == null || platform == null || mapRoot == null) { Debug.LogError(Tag + "맵10 씬 구조를 못 찾았어요 (땅·발판 타일맵, [맵10 …] 묶음)."); return false; }
        TileBase groundTile = FirstTile(ground), platTile = FirstTile(platform);

        // ── 지형 ──
        ground.CompressBounds();
        int y0 = ground.cellBounds.yMin, y1 = ground.cellBounds.yMax - 1;
        SetRect(ground, ground, BandX0, OldLeft - 1, y0, y1, groundTile);          // 바깥 바위 띠
        for (int y = 0; y < r.h; y++)
        for (int x = 0; x < r.w; x++)
        {
            char c = r.rows[y][x];
            var cell = new Vector3Int(r.ox + x, r.oy + y, 0);
            bool rightDoor = c == 'D' && x >= r.w - 2;
            bool solid = c == '#' || c == 'T' || (c == 'D' && !rightDoor);   // 수문(T)은 닫힌 상태, 왼쪽 문은 씬 끝이라 막음
            ground.SetTile(cell, solid ? groundTile : null);
            platform.SetTile(platform.WorldToCell(ground.GetCellCenterWorld(cell)), c == '=' ? platTile : null);
        }
        int doorY = r.oy + 15;
        SetRect(ground, ground, OldLeft, TunnelX1, doorY, doorY + 3, null);          // 원래 입구로 가는 통로
        // 통로 위 벽 덩어리 (R6 오른쪽 벽 + 원래 입구 왼쪽 벽)를 없애 R6과 입구를 한 공간으로 (민서 요청)
        SetRect(ground, ground, OldLeft - 2, TunnelX1, doorY + 4, doorY + 14, null);
        // 수로 바위 기둥 3개 → 뱀 머리 자리 (민서 요청). 기둥 타일을 지우고 물 바닥에서 뱀 머리가 솟는다
        foreach (int px in CanalPillarX) SetRect(ground, ground, px, px + 2, CanalFloor, CanalFloor + 3, null);

        // ── 물건 ──
        Transform old = mapRoot.Find(GroupName);
        if (old != null) Object.DestroyImmediate(old.gameObject);
        Transform g = new GameObject(GroupName).transform;
        g.SetParent(mapRoot, false);

        System.Func<float, float, Vector3> W = (cx, cy) => ground.CellToWorld(Vector3Int.zero) + new Vector3(r.ox + cx, r.oy + cy, 0f);

        Put(g, ShrinePath, "제단 (R6 들어오자마자)", W(5.5f, 15f));
        foreach (Mark m in r.marks)
        {
            if (m.ch == "B") Put(g, ImugiHazardPrefabBuilder.BombPath, m.label, W(m.x + 0.5f, m.y + 0.5f));
            else if (m.ch == "N") Put(g, ImugiHazardPrefabBuilder.HeadPath, m.label, W(m.x + 0.5f, m.y));
            else if (m.ch == "M") Put(g, ImugiHazardPrefabBuilder.ChainPath, m.label, W(m.x + 0.5f, m.y));
        }
        Marker(g, "수문 레버", StoryMarker.Kind.Story, W(8.5f, 15f), 1.2f, 2f, "당기면 수문(G2)이 열려 저수조 물이 빠짐. 기믹은 아직 없음");
        Marker(g, "수문 (닫힘)", StoryMarker.Kind.Zone, W(22f, 2f), 2f, 13f, "지금은 땅 타일로 막아 둠. 물을 빼면 열리는 자리");
        Marker(g, "숨은 수로 끝 (지름길)", StoryMarker.Kind.Story, W(6.5f, 2f), 1.2f, 3f, "물 뺀 뒤 → 맵9(WT_09) R5 D3 지름길. 지금은 갈 수 없음");
        Marker(g, "맵9(WT_09)에서 들어오는 문", StoryMarker.Kind.Story, W(1f, 15f), 2f, 4f, "WT_09 R5 끝의 '맵10 입구 연출 자리'와 이어짐 (문이 열리며 들어옴)");
        Marker(g, "지름길 문 (닫힘)", StoryMarker.Kind.Story, W(1f, 2f), 2f, 4f, "WT_09 R5 D3로 나가는 한쪽 문 자리");
        Marker(g, "다리 틈 (대시)", StoryMarker.Kind.Zone, W(33.5f, 14f), 9f, 4f, "9칸 틈. 대시로 건넘. 아래는 깊은 물");

        // 수로 기둥 자리 뱀 머리 (원래 맵10 수로 · 묶음 따로)
        Transform oldCanal = mapRoot.Find(CanalGroupName);
        if (oldCanal != null) Object.DestroyImmediate(oldCanal.gameObject);
        Transform canal = new GameObject(CanalGroupName).transform;
        canal.SetParent(mapRoot, false);
        Vector3 o = ground.CellToWorld(Vector3Int.zero);
        for (int i = 0; i < CanalPillarX.Length; i++)
            Put(canal, ImugiHazardPrefabBuilder.HeadPath, "N 뱀 머리 (수로 기둥 " + (i + 1) + " 자리)", o + new Vector3(CanalPillarX[i] + 1.5f, CanalFloor, 0f));

        // 깊은 물: 보이는 물 + 빠지면 입구(제단 옆)로 되돌림
        WaterSurface water = WaterPoolBuilder.Place(g, "저수조 물 (깊음)", W(23f, 14f), 25f, 12f);
        if (water != null) { water.shore = 0.25f; water.Rebuild(); }
        var back = new GameObject("깊은 물 되돌림 자리").transform;
        back.SetParent(g, false);
        back.position = W(8.5f, 15f) + new Vector3(0f, SpawnLift, 0f);
        var deep = new GameObject("깊은 물 (빠지면 되돌아감)");
        deep.transform.SetParent(g, false);
        deep.transform.position = W(23f, 2f);
        var box = deep.AddComponent<BoxCollider2D>();
        box.isTrigger = true; box.size = new Vector2(25f, 11.8f); box.offset = new Vector2(12.5f, 5.9f);
        deep.AddComponent<DeepWaterReturn>().returnPoint = back;

        // WT_09에서 넘어오면 R6 왼쪽 문 안에서 시작
        Transform from = scene.GetRootGameObjects().FirstOrDefault(o => o.name == "[WT 연결]")?.transform.Find("WT_From_WT_09");
        if (from != null) from.position = W(4.5f, 15f) + new Vector3(0f, SpawnLift, 0f);
        else Debug.LogWarning(Tag + "WT_From_WT_09 도착 자리를 못 찾았어요.");

        // 카메라 범위: 왼쪽만 넓힌다 (위아래는 그대로)
        Transform bounds = mapRoot.Find("TestCameraBounds");
        var poly = bounds != null ? bounds.GetComponent<PolygonCollider2D>() : null;
        if (poly != null)
        {
            Vector2[] pts = poly.GetPath(0);
            float left = W(1f, 0f).x - 1f;
            float minX = pts.Min(p => p.x);
            for (int i = 0; i < pts.Length; i++) if (Mathf.Approximately(pts[i].x, minX)) pts[i].x = left;
            poly.SetPath(0, pts);
            foreach (var c in Object.FindObjectsByType<Unity.Cinemachine.CinemachineConfiner2D>(FindObjectsInactive.Include)) c.InvalidateBoundingShapeCache();
        }

        // ── 땅 그림 다시 굽기 ──
        var regions = new[] { new TerrainSkinBaker.Region(-20, -30, 240, 60, 0, TerrainSkinBaker.Sluice) };
        List<TerrainSkinBaker.Piece> pieces = TerrainSkinBaker.Bake(ground, regions, TerrainSkinBaker.Sluice, "Map10_Imugi");
        Transform art = mapRoot.Find("땅 그림 (구움)");
        TilemapRenderer gr = ground.GetComponent<TilemapRenderer>();
        int added = 0;
        foreach (TerrainSkinBaker.Piece p in pieces)
        {
            AssetDatabase.ImportAsset(p.path, ImportAssetOptions.ForceUpdate);
            string n = System.IO.Path.GetFileNameWithoutExtension(p.path);
            if (art == null || art.Find(n) != null) continue;
            Sprite s = AssetDatabase.LoadAssetAtPath<Sprite>(p.path);
            if (s == null) continue;
            var go = new GameObject(n);
            go.transform.SetParent(art, false);
            go.transform.position = p.position;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s; sr.sortingLayerID = gr.sortingLayerID; sr.sortingOrder = gr.sortingOrder;
            added++;
        }

        Refresh(ground); Refresh(platform);
        EditorSceneManager.MarkSceneDirty(scene);
        bool ok = EditorSceneManager.SaveScene(scene);
        Debug.Log(Tag + (ok ? "R6을 붙였어요" : "저장 실패") + $" (땅 그림 조각 {pieces.Count}개 다시 구움, 새 조각 {added}개)");
        if (!string.IsNullOrEmpty(prevPath) && prevPath != scene.path) EditorSceneManager.OpenScene(prevPath, OpenSceneMode.Single);
        return ok;
    }

    private static void Put(Transform parent, string path, string name, Vector3 pos)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null && path.Contains("Imugi_")) { ImugiHazardPrefabBuilder.BuildAll(); prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path); }
        if (prefab == null) { Debug.LogWarning(Tag + "프리팹이 없어요: " + path); return; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.name = name;
        go.transform.position = pos;
    }

    private static void Marker(Transform parent, string name, StoryMarker.Kind kind, Vector3 pos, float w, float h, string note)
    {
        var go = new GameObject("[" + name + "]");
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        StoryMarker m = go.AddComponent<StoryMarker>();
        m.kind = kind; m.note = note; m.size = new Vector2(w, h);
        if (kind == StoryMarker.Kind.Zone) return;
        var fill = new GameObject("Fill");
        fill.transform.SetParent(go.transform, false);
        fill.transform.localPosition = new Vector3(0f, h * 0.5f, 0f);
        var sr = fill.AddComponent<SpriteRenderer>();
        sr.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        sr.drawMode = SpriteDrawMode.Sliced; sr.size = new Vector2(w, h);
        Color c = StoryMarker.ColorOf(kind); sr.color = new Color(c.r, c.g, c.b, 0.45f);
        sr.sortingLayerName = "Ground"; sr.sortingOrder = 5;
    }

    private static TileBase FirstTile(Tilemap tm)
    {
        tm.CompressBounds();
        foreach (Vector3Int p in tm.cellBounds.allPositionsWithin) { TileBase t = tm.GetTile(p); if (t != null) return t; }
        return null;
    }

    private static void SetRect(Tilemap ground, Tilemap tm, int x0, int x1, int y0, int y1, TileBase tile)
    {
        var pos = new List<Vector3Int>();
        for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++) pos.Add(tm == ground ? new Vector3Int(x, y, 0) : tm.WorldToCell(ground.GetCellCenterWorld(new Vector3Int(x, y, 0))));
        tm.SetTiles(pos.ToArray(), Enumerable.Repeat(tile, pos.Count).ToArray());
    }

    private static void Refresh(Tilemap tm)
    {
        tm.CompressBounds();
        if (tm.TryGetComponent(out TilemapCollider2D tc)) tc.ProcessTilemapChanges();
        if (tm.TryGetComponent(out CompositeCollider2D cc)) cc.GenerateGeometry();
        Physics2D.SyncTransforms();
    }
}
