using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// 맵4(WT_04) 각시여우 대궐 안 · 안채를 깐다. WT_03 행랑 끝 아레나 다음. 왼쪽에서 오른쪽으로 간다.
///   1. 중문 (x -3~33): 짧은 복도 · 하인 2 · 제단 1 · 신부 행렬 도입 장면(BrideProcessionIntro) + 대사
///   2. 대청 마루 (x 34~112): 하인 · 여우 전투 → 기둥 사이 구덩이를 오브 → 대시 → 오브로 건넘
///   3. 부엌 · 굴뚝 (x 112~138): 아래에서 위로 오브 사다리 (가장 어려운 곳). 떨어지면 아궁이 앞 부엌 바닥
///   4. 안방 지붕 (x 135~268): 대시 · 오브로 멈추지 않고 잇는 추격. 틈에 떨어지면 그 지붕 처음으로 돌아감
///   5. 마당 앞 (x 269~291): 제단 2 · 혼서지(관찰) → StoryClueLock으로 마당 문이 열림
///   6. 마당 (x 296~346): 빈 보스 방 (바닥 · 카메라 범위 · 입구 문 · 배경 하객/악단 자리). 보스는 다른 팀원 몫
///
/// 플레이어 기준 수치 (민서 제공): 점프 높이 4.2칸 · 거리 9칸 · 대시 7칸 · 2단 점프 없음 · 몸 0.7×2.7
///   튕김 구슬(Story_BounceOrb): 위로 4.8칸 · 앞으로 10칸 · 대시/공중 점프 회복. 구슬 좌표 = 구슬 가운데(튕길 때 플레이어 중심이 여기로).
/// 좌표는 모두 월드 칸. 땅 타일맵은 (1,1) 밀려 있어서 WorldToCell로 바꾼다. "윗면 t" = 서는 높이 t (타일은 t-1까지).
/// 땅 충돌체는 처음부터 Merge + Polygons, 그림자 모양은 합친 충돌체에서 가져온다 (WT_03 렉 원인 재발 방지).
/// 다시 돌리면 타일과 [맵4 안채]를 새로 만든다 (씬에서 손으로 옮긴 위치는 처음 값으로 돌아감).
/// 임시 그림은 없을 때만 만든다 (같은 이름의 진짜 그림이 들어오면 그대로 씀).
/// </summary>
public static class Map04InnerHouseBuilder
{
    public const string ScenePath = "Assets/Scenes/Test/WorldTest/WT_04.unity";
    const string RootName = "[맵4 안채]";
    const string Obj = "Assets/Sprites/Story/Objects/";
    const string Temp = "Assets/Sprites/Story/Temp/";
    const string BounceOrbPrefab = "Assets/Prefabs/Story/Placeable/Story_BounceOrb.prefab";

    // 구간 경계 (카메라 · 배경 구역에도 씀)
    public static readonly Rect MapRect = Rect.MinMaxRect(-8f, -14f, 360f, 48f);
    public static readonly Rect YardArena = Rect.MinMaxRect(296f, 14f, 347f, 34f);

    static Tilemap ground, plat, grass, spike;
    static TileBase groundTile, platTile;

    /// <summary>임시 그림 목록: 이름, 폴더, 가로, 세로, 종류 (0 배경, 1 물건, 2 사람, 3 단서)</summary>
    public static readonly (string name, string folder, int w, int h, int kind, string what)[] Placeholders =
    {
        ("BG_InnerGate_Far",          Temp, 1456, 816, 0, "중문 복도 먼 배경 (16:9)"),
        ("BG_Daecheong_Far",          Temp, 1456, 816, 0, "대청 마루 먼 배경 (16:9)"),
        ("BG_Kitchen_Far",            Temp, 1456, 816, 0, "부엌 · 굴뚝 먼 배경 (16:9)"),
        ("BG_InnerRoof_Far",          Temp, 1456, 816, 0, "안방 지붕 위 밤하늘 먼 배경 (16:9)"),
        ("BG_Wedding_Far",            Temp, 1456, 816, 0, "혼례 마당 먼 배경 (16:9)"),
        ("Obj_Inner_MiddleGate_A",    Obj,  800, 640, 1, "중문 문틀 (5:4, 높이 8칸)"),
        ("Obj_Inner_Pillar_A",        Obj,  128, 1280, 1, "대청 기둥 (1:10, 높이 28칸 = 구덩이 바닥~천장)"),
        ("Obj_Inner_MaruRail_A",      Obj,  960, 240, 1, "마루 난간 (4:1, 높이 1.4칸)"),
        ("Obj_Inner_Furnace_A",       Obj,  640, 480, 1, "부엌 아궁이 (4:3, 높이 3칸)"),
        ("Obj_Inner_RoofRidge_A",     Obj, 1280, 320, 1, "안방 지붕 용마루 장식 (4:1, 높이 2칸)"),
        ("Obj_Inner_WeddingLetter_A", Obj,  480, 640, 3, "혼서지 (관찰 단서, 3:4, 높이 2.4칸)"),
        ("Obj_Inner_YardGate_A",      Obj,  480, 800, 1, "마당 문 (3:5, 높이 6칸)"),
        ("Obj_Wedding_BridePalanquin_A", Obj, 800, 640, 2, "신부 가마 (5:4, 높이 3.4칸)"),
        ("Obj_Wedding_Bearer_A",      Obj,  320, 800, 2, "가마꾼 · 행렬 하인 (2:5, 높이 2.6칸)"),
        ("Obj_Wedding_Band_Buk_A",    Obj,  480, 640, 2, "악단 · 북 (3:4, 높이 2.6칸)"),
        ("Obj_Wedding_Band_Janggu_A", Obj,  480, 640, 2, "악단 · 장구 (3:4, 높이 2.6칸)"),
        ("Obj_Wedding_Band_Piri_A",   Obj,  480, 640, 2, "악단 · 피리 (3:4, 높이 2.6칸)"),
        ("Obj_Wedding_Band_Haegeum_A", Obj, 480, 640, 2, "악단 · 해금 (3:4, 높이 2.6칸)"),
        ("Obj_Wedding_Guest_A",       Obj,  320, 800, 2, "하객 A (2:5, 높이 2.7칸)"),
        ("Obj_Wedding_Guest_B",       Obj,  320, 800, 2, "하객 B (2:5, 높이 2.7칸)"),
        ("Obj_Wedding_Guest_C",       Obj,  320, 800, 2, "하객 C (2:5, 높이 2.7칸)"),
        ("Obj_Wedding_Guest_D",       Obj,  320, 800, 2, "하객 D (2:5, 높이 2.7칸)"),
        ("Obj_Wedding_Table_A",       Obj,  800, 480, 1, "초례상 (5:3, 높이 1.8칸)"),
        ("Obj_Wedding_Canopy_A",      Obj, 1600, 640, 1, "마당 차일 (5:2, 높이 7칸)"),
    };

    [MenuItem("Tools/여울잔/맵4 안채 깔기 (WT_04)")]
    public static void BuildMenu()
    {
        var s = SceneManager.GetActiveScene();
        if (s.path != ScenePath) { Debug.LogError("[맵4] WT_04를 먼저 열어 주세요."); return; }
        Debug.Log(Build(s));
    }

    public static string Build(Scene scene)
    {
        var log = new List<string>();
        int made = EnsurePlaceholders();
        log.Add($"임시 그림 새로 만듦 {made}장");

        Transform grid = scene.GetRootGameObjects().First(g => g.name == "Grid").transform;
        ground = grid.Find("Tilemap_Ground").GetComponent<Tilemap>();
        plat = grid.Find("TIleMap_Platform").GetComponent<Tilemap>();
        grass = grid.Find("Tilemap_Grass")?.GetComponent<Tilemap>();
        spike = grid.Find("Tilemap_Spike")?.GetComponent<Tilemap>();
        groundTile = MostUsed(ground) ?? groundTile;
        platTile = MostUsed(plat) ?? platTile;
        if (groundTile == null) return "[맵4] 땅 타일을 못 찾았어요 (이미 비어 있음). 백업 씬에서 타일을 가져와 주세요.";
        Undo.RegisterCompleteObjectUndo(new Object[] { ground, plat }, "맵4 깔기");

        ground.ClearAllTiles(); plat.ClearAllTiles();
        if (grass != null) grass.ClearAllTiles();
        if (spike != null) spike.ClearAllTiles();
        GroundSettings(log);
        Terrain(log);
        var kit = new StoryMapKit { scene = scene, ground = ground, platform = plat };
        kit.RefreshColliders();

        // 옛 F_04 배경 · 옛 컨셉 배치는 지우지 않고 꺼 둔다
        foreach (var g in scene.GetRootGameObjects())
            if (g.name == "Background_Forest" || g.name == "Concept") g.SetActive(false);

        Transform root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == RootName)?.transform;
        if (root != null) Object.DestroyImmediate(root.gameObject);
        root = new GameObject(RootName).transform;
        SceneManager.MoveGameObjectToScene(root.gameObject, scene);

        Links(scene, log);
        Rooms(scene);
        CameraBounds(scene);
        Backgrounds(root);
        Objects(root, log);

        EditorSceneManager.MarkSceneDirty(scene);
        return "[맵4] " + string.Join(" / ", log);
    }

    // ───────────────────────── 땅 설정 ─────────────────────────

    static void GroundSettings(List<string> log)
    {
        var tc = ground.GetComponent<TilemapCollider2D>();
        var cc = ground.GetComponent<CompositeCollider2D>();
        var tr = ground.GetComponent<TilemapRenderer>();
        if (tc != null) { Undo.RecordObject(tc, "맵4"); tc.compositeOperation = Collider2D.CompositeOperation.Merge; }
        if (cc != null) { Undo.RecordObject(cc, "맵4"); cc.geometryType = CompositeCollider2D.GeometryType.Polygons; cc.generationType = CompositeCollider2D.GenerationType.Synchronous; }
        if (tr != null) { Undo.RecordObject(tr, "맵4"); tr.mode = TilemapRenderer.Mode.Chunk; }   // 새 맵이라 그리는 순서가 겹치는 물체가 없다
        var sc = ground.GetComponent<ShadowCaster2D>();
        if (sc != null && cc != null)
        {
            var so = new SerializedObject(sc);
            var p = so.FindProperty("m_ShadowShape2DComponent");
            if (p != null) { p.objectReferenceValue = cc; so.ApplyModifiedProperties(); }
        }
        log.Add("땅: Merge · Polygons · Chunk · 그림자 = 합친 충돌체");
    }

    // ───────────────────────── 지형 ─────────────────────────

    static void Terrain(List<string> log)
    {
        // 1. 중문 (x -3~33, 바닥 윗면 0, 천장 아랫면 8)
        G(-8, -4, -14, 22);                         // 왼쪽 끝 벽
        G(-3, 33, -14, -1);                         // 바닥
        G(-8, 33, 8, 22);                           // 복도 천장 (위는 막아 둔다)

        // 2. 대청 마루 (윗면 2, 천장 아랫면 18)
        G(34, 59, -14, 1);                          // 마루 1 (전투)
        G(34, 112, 18, 22);                         // 대청 천장
        G(60, 91, -14, -11);                        // 기둥 사이 구덩이 바닥 (윗면 -10)
        P(60, 62, -6); P(63, 66, -2);               // 구덩이에서 마루 1로 돌아오는 발판
        G(92, 112, -14, 1);                         // 마루 2 (착지)

        // 3. 부엌 · 굴뚝 (부엌 바닥 윗면 2, 굴뚝 안쪽 x 122~134, 굴뚝 천장 아랫면 44)
        G(112, 134, -14, 1);                        // 부엌 바닥
        G(112, 121, 12, 48);                        // 부엌 천장 + 굴뚝 왼쪽 벽
        G(118, 134, 44, 48);                        // 굴뚝 천장
        G(135, 138, -14, 32);                       // 굴뚝 오른쪽 벽 = 지붕 A 아래 (윗면 33)
        P(122, 123, 22);                            // 굴뚝 중간 쉼 턱 (왼쪽 벽, 서는 높이 22)

        // 4. 안방 지붕 (틈 아래는 돌아가는 판정 칸)
        G(135, 151, -14, 32);                       // 지붕 A 윗면 33
        G(152, 163, -14, 10);                       // 틈 1 (12칸) 바닥
        G(164, 175, -14, 34);                       // 지붕 B 윗면 35
        G(176, 196, -14, 10);                       // 틈 2 (21칸) 바닥: 오브 → 오브
        G(197, 210, -14, 33);                       // 지붕 C 윗면 34
        G(211, 226, -14, 10);                       // 틈 3 (16칸) 바닥: 오브 → 대시
        G(227, 248, -14, 35);                       // 지붕 D 윗면 36
        G(249, 258, -14, 28);                       // 내려가는 처마 1 윗면 29
        G(259, 268, -14, 21);                       // 내려가는 처마 2 윗면 22

        // 5~6. 마당 앞 · 마당 · 출구 복도 (바닥 윗면 14)
        G(269, 360, -14, 13);
        G(292, 295, 20, 48);                        // 마당 왼쪽 담 (아래 14~19는 마당 문 자리)
        G(347, 350, 20, 48);                        // 마당 오른쪽 담 (아래 14~19는 출구)
        G(351, 360, 20, 48);                        // 출구 복도 천장
        G(357, 360, 14, 19);                        // 오른쪽 끝 벽
        log.Add("지형: 중문 · 대청 · 굴뚝 · 지붕 A~D · 마당 앞 · 마당 · 출구");
    }

    static void SetG(int x, int y, TileBase t) => ground.SetTile(ground.WorldToCell(new Vector3(x + .5f, y + .5f)), t);
    static void SetP(int x, int y, TileBase t) => plat.SetTile(plat.WorldToCell(new Vector3(x + .5f, y + .5f)), t);
    static void G(int x0, int x1, int y0, int y1) { for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) SetG(x, y, groundTile); }
    static void P(int x0, int x1, int top) { for (int x = x0; x <= x1; x++) SetP(x, top - 1, platTile); }

    static TileBase MostUsed(Tilemap tm)
    {
        tm.CompressBounds();
        var count = new Dictionary<TileBase, int>();
        foreach (var p in tm.cellBounds.allPositionsWithin)
        {
            var t = tm.GetTile(p);
            if (t == null) continue;
            count.TryGetValue(t, out int c); count[t] = c + 1;
        }
        return count.Count == 0 ? null : count.OrderByDescending(k => k.Value).First().Key;
    }

    // ───────────────────────── 포탈 · 방 자리 · 카메라 ─────────────────────────

    static void Links(Scene scene, List<string> log)
    {
        Transform links = scene.GetRootGameObjects().First(g => g.name == "[WT 연결]").transform;
        void Move(string n, Vector2 p) { var t = links.Find(n); if (t != null) { Undo.RecordObject(t, "맵4"); t.position = p; } else log.Add("없음: " + n); }
        Move("Portal_To_WT_03", new Vector2(-2.5f, 2.5f));     // 왼쪽 끝 (WT_03 행랑 끝에서 옴)
        Move("WT_From_WT_03", new Vector2(1.5f, 1.7f));
        Move("Portal_To_WT_05", new Vector2(355.5f, 16.5f));   // 마당 뒤 출구 복도 끝 (보스 뒤 막는 벽 너머)
        Move("WT_From_WT_05", new Vector2(352.5f, 15.7f));
    }

    static void Rooms(Scene scene)
    {
        Transform rooms = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "[WT 방 자리]")?.transform;
        if (rooms == null) return;
        void Move(string n, Vector2 p) { var t = rooms.Find(n); if (t != null) { Undo.RecordObject(t, "맵4"); t.position = p; } }
        Move("Room_다락", new Vector2(15f, 4f));                         // 중문 (옛 이름 그대로)
        Move("Room_안채", new Vector2(150f, 20f));                       // 대청 · 굴뚝 · 지붕
        Move("Room_혼례 마당 · 보스 각시여우 (아레나)", new Vector2(321.5f, 24f));
        Move("WT_StartPoint", new Vector2(3.5f, 1.7f));
    }

    static void CameraBounds(Scene scene)
    {
        var conf = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<BoxCollider2D>(true)).FirstOrDefault(c => c.name == "CameraConfiner");
        if (conf == null) return;
        Undo.RecordObject(conf, "맵4");
        conf.offset = MapRect.center - (Vector2)conf.transform.position;
        conf.size = MapRect.size;
        foreach (var c in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<CinemachineConfiner2D>(true)))
            c.InvalidateBoundingShapeCache();
    }

    // ───────────────────────── 배경 (구역마다 한 장, 카메라가 그 구역에 있을 때만) ─────────────────────────

    static void Backgrounds(Transform root)
    {
        Transform bg = Group(root, "배경 (구역별 먼 배경)");
        Zone(bg, "중문", "BG_InnerGate_Far", Rect.MinMaxRect(-8f, -14f, 34f, 48f), 10);
        Zone(bg, "대청 마루", "BG_Daecheong_Far", Rect.MinMaxRect(34f, -14f, 112f, 48f), 11);
        Zone(bg, "부엌 · 굴뚝", "BG_Kitchen_Far", Rect.MinMaxRect(112f, -14f, 140f, 48f), 12);
        Zone(bg, "안방 지붕", "BG_InnerRoof_Far", Rect.MinMaxRect(140f, -14f, 292f, 48f), 13);
        Zone(bg, "혼례 마당", "BG_Wedding_Far", Rect.MinMaxRect(292f, -14f, 360f, 48f), 14);
    }

    static void Zone(Transform parent, string label, string art, Rect area, int order)
    {
        var z = new GameObject("구역 배경 · " + label, typeof(ZoneFade));
        z.transform.SetParent(parent, false);
        var zf = z.GetComponent<ZoneFade>();
        zf.useArea = true; zf.area = area; zf.feather = 6f;
        var pic = new GameObject(art, typeof(SpriteRenderer));
        pic.transform.SetParent(z.transform, false);
        pic.transform.position = new Vector3(area.center.x, area.center.y, 0f);
        var sr = pic.GetComponent<SpriteRenderer>();
        sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Temp + art + ".png");
        sr.sortingLayerName = "BackGround"; sr.sortingOrder = order;
        var pb = pic.AddComponent<ParallaxBackdrop>();
        pb.single = true; pb.fitView = true;
    }

    // ───────────────────────── 오브젝트 ─────────────────────────

    static void Objects(Transform root, List<string> log)
    {
        Transform deco = Group(root, "꾸밈"), gim = Group(root, "기믹"), mobs = Group(root, "몬스터"), orbs = Group(root, "튕김 구슬"), yard = Group(root, "마당 (빈 보스 방)");

        // ── 1. 중문 ──
        Title(gim, "지역 이름 · 안채", new Vector2(4f, 4f), "wt04.inner", "안채", "혼례가 이미 시작되었다 (임시 글: 민서가 바꿀 것)");
        var shrine1 = Prefab(gim, "Assets/Prefabs/Field_Object/Shrine.prefab", new Vector2(7f, 0f + 2.4f));
        if (shrine1 != null) shrine1.name = "제단 1 (세이브 · 정화)";
        Sprite(deco, "중문 문틀", Obj + "Obj_Inner_MiddleGate_A.png", new Vector2(14f, 0f), 8f, "BackGround", 50);
        Procession(gim);
        Mob(mobs, "Enemy_Leaf01", "하인 · 중문 1 (느린 근접 · 길 막기, 임시)", new Vector2(24f, 1.6f));
        Mob(mobs, "Enemy_Leaf01", "하인 · 중문 2 (느린 근접 · 길 막기, 임시)", new Vector2(31f, 1.6f));

        // ── 2. 대청 마루 ──
        foreach (float x in new[] { 36f, 48f, 60f, 72f, 84f, 92f, 104f })
            Sprite(deco, "대청 기둥", Obj + "Obj_Inner_Pillar_A.png", new Vector2(x, -10f), 28f, "BackGround", 52);
        Sprite(deco, "마루 난간 · 1", Obj + "Obj_Inner_MaruRail_A.png", new Vector2(56f, 2f), 1.4f, "BackGround", 53);
        Sprite(deco, "마루 난간 · 2", Obj + "Obj_Inner_MaruRail_A.png", new Vector2(96f, 2f), 1.4f, "BackGround", 53);
        Mob(mobs, "Enemy_Leaf01", "하인 · 대청 (임시)", new Vector2(42f, 3.6f));
        Mob(mobs, "Enemy_Leaf02", "여우 · 대청 (WT_03과 같음)", new Vector2(52f, 3.6f));
        Orb(orbs, "튕김 구슬 · 대청 1 (마루 끝에서 뛰어 닿기)", new Vector2(63.5f, 7f));
        Orb(orbs, "튕김 구슬 · 대청 2 (구슬 1 → 대시 → 여기)", new Vector2(81.5f, 7f));
        Mob(mobs, "Enemy_Wisp", "여우불 · 대청 구덩이 위 (임시)", new Vector2(76f, 12f));
        Thorn(gim, "가시덤불 · 구덩이 1", new Vector2(74f, -10f));
        Thorn(gim, "가시덤불 · 구덩이 2", new Vector2(84f, -10f));
        Mob(mobs, "Enemy_Leaf01", "하인 · 마루 2 (임시)", new Vector2(102f, 3.6f));
        Lamp(deco, "대청 등불 빛", new Vector2(46f, 8f), new Color(1f, 0.6f, 0.45f), 0.7f, 6f);
        Lamp(deco, "대청 등불 빛", new Vector2(100f, 8f), new Color(1f, 0.6f, 0.45f), 0.7f, 6f);

        // ── 3. 부엌 · 굴뚝 (오브 사다리: 왼 x 125.5 / 오른 x 131.5, 한 칸에 4.3칸씩 오름) ──
        Sprite(deco, "아궁이 (떨어지면 여기)", Obj + "Obj_Inner_Furnace_A.png", new Vector2(116f, 2f), 3f, "BackGround", 54);
        Lamp(deco, "아궁이 불빛", new Vector2(116f, 3.2f), new Color(1f, 0.5f, 0.2f), 1.1f, 7f);
        float[] ladder = { 7.5f, 11.8f, 16.1f, 20.4f, 24.7f, 29.0f, 33.3f };
        for (int i = 0; i < ladder.Length; i++)
        {
            bool left = i % 2 == 0;
            string to = i == ladder.Length - 1 ? "→ 대시로 지붕 A" : left ? "→ 오른쪽 위" : "← 왼쪽 위";
            Orb(orbs, $"튕김 구슬 · 굴뚝 {i + 1} ({to})", new Vector2(left ? 125.5f : 131.5f, ladder[i]));
        }
        Mob(mobs, "Enemy_Wisp", "여우불 · 굴뚝 (임시)", new Vector2(133.5f, 26f));

        // ── 4. 안방 지붕 ──
        foreach (var (x, top) in new[] { (143f, 33f), (169.5f, 35f), (203.5f, 34f), (237.5f, 36f) })
            Sprite(deco, "지붕 용마루", Obj + "Obj_Inner_RoofRidge_A.png", new Vector2(x, top), 2f, "BackGround", 52);
        FallReturn(gim, "틈 1 · 떨어지면 지붕 A 처음으로", Rect.MinMaxRect(152f, 11f, 164f, 25f), new Vector2(137.5f, 34.7f));
        FallReturn(gim, "틈 2 · 떨어지면 지붕 B 처음으로", Rect.MinMaxRect(176f, 11f, 197f, 27f), new Vector2(165.5f, 36.7f));
        FallReturn(gim, "틈 3 · 떨어지면 지붕 C 처음으로", Rect.MinMaxRect(211f, 11f, 227f, 26f), new Vector2(198.5f, 35.7f));
        Orb(orbs, "튕김 구슬 · 지붕 틈 2-1 (지붕 B 끝에서 뛰어 닿기)", new Vector2(180.5f, 39.5f));
        Orb(orbs, "튕김 구슬 · 지붕 틈 2-2 (내려오며 닿기)", new Vector2(190.5f, 40.5f));
        Orb(orbs, "튕김 구슬 · 지붕 틈 3 (튕긴 뒤 대시)", new Vector2(214.5f, 38.5f));
        Mob(mobs, "Enemy_Wisp", "여우불 · 지붕 A (임시)", new Vector2(148f, 39f));
        Mob(mobs, "Enemy_Wisp", "여우불 · 지붕 틈 2 위 (임시)", new Vector2(186f, 47f));
        Mob(mobs, "Enemy_Leaf02", "여우 · 지붕 D (WT_03과 같음)", new Vector2(243f, 37.6f));

        // ── 5. 마당 앞: 제단 2 · 혼서지 · 마당 문 ──
        var shrine2 = Prefab(gim, "Assets/Prefabs/Field_Object/Shrine.prefab", new Vector2(273f, 14f + 2.4f));
        if (shrine2 != null) shrine2.name = "제단 2 (보스 앞 세이브 · 정화)";
        var letter = Sprite(gim, "혼서지 (관찰 · 보면 마당 문이 열림)", Obj + "Obj_Inner_WeddingLetter_A.png", new Vector2(283f, 14f), 2.4f, "Default", 3);
        var clue = Clue(letter, "wt04.weddingLetter", "혼서지", "신랑 집에서 신부 집으로 보낸 혼인 편지",
                        "", "(임시 글: 민서가 바꿀 것)", new Vector2(4f, 4f));
        YardGate(gim, clue);

        // ── 6. 마당 (빈 보스 방) ──
        Yard(yard);

        log.Add($"오브젝트: 튕김 구슬 {orbs.childCount}개 · 몬스터 {mobs.childCount} · 제단 2 · 혼서지 · 마당 문 · 행렬 · 악단/하객");
    }

    static void Procession(Transform gim)
    {
        var trig = new GameObject("신부 행렬 도입 (처음 한 번)", typeof(BoxCollider2D), typeof(BrideProcessionIntro));
        trig.transform.SetParent(gim, false);
        trig.transform.position = new Vector3(9f, 4f);
        Trigger(trig, new Vector2(2f, 8f));

        var group = new GameObject("신부 행렬").transform;
        group.SetParent(trig.transform, false);
        group.position = new Vector3(16f, 0f);
        Walker(group, "앞 하인", "Obj_Wedding_Bearer_A.png", 0f, 2.6f, 0.0f);
        Walker(group, "가마꾼 앞", "Obj_Wedding_Bearer_A.png", 2.2f, 2.6f, 0.5f);
        Walker(group, "신부 가마", "Obj_Wedding_BridePalanquin_A.png", 4.4f, 3.4f, 0.5f);
        Walker(group, "가마꾼 뒤", "Obj_Wedding_Bearer_A.png", 6.6f, 2.6f, 0.0f);
        Walker(group, "뒤 하인", "Obj_Wedding_Bearer_A.png", 8.8f, 2.6f, 0.5f);

        var intro = trig.GetComponent<BrideProcessionIntro>();
        intro.procession = group;
        intro.walkBeforeTalk = 5f; intro.walkAfterTalk = 14f; intro.walkSpeed = 2.4f;
        intro.lines = new[]
        {
            new DialogueData.Line { speaker = "보주", text = "이 결혼식의 신부가 우리가 찾는 이 고을의 주인이야." },
            new DialogueData.Line { speaker = "나", text = "...어디서 본 적 있는 것 같아." },
        };
    }

    static void Walker(Transform group, string name, string art, float x, float height, float offset)
    {
        var go = Sprite(group, name, Obj + art, (Vector2)group.position + new Vector2(x, 0f), height, "Default", 1);
        var s = go.AddComponent<BeatSway>();
        s.style = BeatSway.Style.Bob; s.bpm = 110f; s.beatsPerSwing = 1; s.beatOffset = offset; s.bobHeight = 0.1f; s.squash = 0f; s.swayDegrees = 0f;
    }

    static void YardGate(Transform gim, ClueSpot clue)
    {
        var gate = new GameObject("마당 문 (혼서지를 보면 열림)", typeof(StoryClueLock));
        gate.transform.SetParent(gim, false);
        gate.transform.position = new Vector3(293.5f, 14f);
        var closed = new GameObject("닫힌 문").transform;
        closed.SetParent(gate.transform, false);
        Sprite(closed, "문짝", Obj + "Obj_Inner_YardGate_A.png", new Vector2(293.5f, 14f), 6f, "Default", 6);
        var wall = new GameObject("막는 벽", typeof(BoxCollider2D));
        wall.layer = LayerMask.NameToLayer("Ground");
        wall.transform.SetParent(closed, false);
        wall.transform.position = new Vector3(293.5f, 17f);
        wall.GetComponent<BoxCollider2D>().size = new Vector2(4f, 6f);
        var lk = gate.GetComponent<StoryClueLock>();
        lk.clue = clue; lk.lockedVisual = closed.gameObject; lk.revealDistance = 12f;
    }

    static void Yard(Transform yard)
    {
        // 카메라: 마당 안에서는 마당 범위로 고정 (가로로만 따라감)
        var camLock = new GameObject("마당 카메라 고정", typeof(ArenaCameraLock));
        camLock.transform.SetParent(yard, false);
        var acl = camLock.GetComponent<ArenaCameraLock>();
        acl.area = YardArena; acl.center = new Vector2(321.5f, 22f); acl.orthoSize = 10f; acl.followPlayerX = true;

        Marker(yard, "보스 자리 · 각시여우 (다른 팀원이 넣을 것)", new Vector2(321.5f, 14f), new Vector2(4f, 5f), new Color(1f, 0.3f, 0.4f, 0.35f));
        Sprite(yard, "차일 (배경)", Obj + "Obj_Wedding_Canopy_A.png", new Vector2(321.5f, 14f), 7f, "BackGround", 40);
        Sprite(yard, "초례상 (배경)", Obj + "Obj_Wedding_Table_A.png", new Vector2(321.5f, 14f), 1.8f, "BackGround", 44);

        // 출구: 보스를 잡기 전까지 막아 둔다 (보스 담당이 보스방 클리어에 연결)
        var block = new GameObject("출구 막는 벽 (보스를 잡으면 끄기 · 보스 담당)", typeof(BoxCollider2D));
        block.layer = LayerMask.NameToLayer("Ground");
        block.transform.SetParent(yard, false);
        block.transform.position = new Vector3(348.5f, 17f);
        block.GetComponent<BoxCollider2D>().size = new Vector2(3f, 6f);

        // 악단 (왼쪽 뒤) · 하객 (오른쪽 뒤): 한 명씩 따로 된 그림 + 박자 흔들림
        var band = Group(yard, "악단 자리");
        string[] players = { "Obj_Wedding_Band_Buk_A", "Obj_Wedding_Band_Janggu_A", "Obj_Wedding_Band_Piri_A", "Obj_Wedding_Band_Haegeum_A" };
        for (int i = 0; i < players.Length; i++)
        {
            var go = Sprite(band, "악단 · " + players[i].Split('_')[3], Obj + players[i] + ".png", new Vector2(300f + i * 2.6f, 14f), 2.6f, "BackGround", 46);
            var s = go.AddComponent<BeatSway>();
            bool drum = i < 2;
            s.style = drum ? BeatSway.Style.Bob : BeatSway.Style.Sway;
            s.bpm = 92f; s.beatsPerSwing = drum ? 1 : 2; s.beatOffset = i * 0.08f; s.swayDegrees = 4f; s.bobHeight = 0.1f;
        }
        var guests = Group(yard, "하객 자리");
        string[] gs = { "A", "B", "C", "D", "A", "C" };
        for (int i = 0; i < gs.Length; i++)
        {
            var go = Sprite(guests, "하객 " + (i + 1), Obj + "Obj_Wedding_Guest_" + gs[i] + ".png", new Vector2(331f + i * 2.4f, 14f), 2.7f, "BackGround", 46);
            go.GetComponent<SpriteRenderer>().flipX = true;   // 마당 가운데를 본다
            var s = go.AddComponent<BeatSway>();
            s.style = i % 3 == 1 ? BeatSway.Style.Both : BeatSway.Style.Sway;
            s.bpm = 92f; s.beatsPerSwing = 2; s.beatOffset = 0.13f * i; s.swayDegrees = 2.5f; s.bobHeight = 0.05f;
        }
        foreach (float x in new[] { 302f, 321.5f, 341f })
            Lamp(yard, "마당 청사초롱 빛 (자리)", new Vector2(x, 21f), new Color(1f, 0.55f, 0.5f), 0.8f, 8f);
    }

    // ───────────────────────── 작은 도구 ─────────────────────────

    static Transform Group(Transform root, string n) { var t = new GameObject(n).transform; t.SetParent(root, false); return t; }

    static GameObject Sprite(Transform parent, string name, string path, Vector2 pos, float height, string layer, int order)
    {
        var go = new GameObject(name, typeof(SpriteRenderer), typeof(FitToCells));
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var sr = go.GetComponent<SpriteRenderer>();
        sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sr.sprite == null) Debug.LogWarning("[맵4] 그림 없음: " + path);
        sr.sortingLayerName = layer; sr.sortingOrder = order;
        go.GetComponent<FitToCells>().height = height;
        if (sr.sprite != null) { float k = height / sr.sprite.bounds.size.y; go.transform.localScale = new Vector3(k, k, 1f); }
        return go;
    }

    static ClueSpot Clue(GameObject go, string id, string title, string summary, string quote, string body, Vector2 area)
    {
        var holder = new GameObject("관찰 범위", typeof(BoxCollider2D), typeof(ClueSpot), typeof(KeyPrompt));
        holder.layer = LayerMask.NameToLayer("FieldObject");
        holder.transform.SetParent(go.transform.parent, false);
        holder.transform.position = go.transform.position + new Vector3(0f, area.y * 0.5f);
        holder.transform.SetParent(go.transform, true);
        Trigger(holder, area);
        var c = holder.GetComponent<ClueSpot>();
        c.id = id; c.title = title; c.summary = summary; c.quote = quote; c.body = body;
        c.photoOffset = Vector3.zero;
        holder.GetComponent<KeyPrompt>().offset = new Vector3(0f, area.y * 0.5f + 0.8f, 0f);
        return c;
    }

    static void Title(Transform parent, string name, Vector2 pos, string id, string title, string subtitle)
    {
        var go = new GameObject(name, typeof(BoxCollider2D), typeof(AreaTitleZone));
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        Trigger(go, new Vector2(4f, 8f));
        var a = go.GetComponent<AreaTitleZone>(); a.id = id; a.title = title; a.subtitle = subtitle;
    }

    static void Trigger(GameObject go, Vector2 size)
    {
        var b = go.GetComponent<BoxCollider2D>();
        b.isTrigger = true; b.size = new Vector2(size.x / Mathf.Abs(go.transform.lossyScale.x), size.y / Mathf.Abs(go.transform.lossyScale.y));
    }

    static GameObject Prefab(Transform parent, string path, Vector2 pos)
    {
        var p = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (p == null) { Debug.LogWarning("[맵4] 프리팹 없음: " + path); return null; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(p, parent.gameObject.scene);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        return go;
    }

    static GameObject Mob(Transform parent, string prefab, string role, Vector2 pos)
    {
        var go = Prefab(parent, "Assets/Prefabs/Enemies/" + prefab + ".prefab", pos);
        if (go != null) go.name = role + " · " + prefab;
        return go;
    }

    static GameObject Orb(Transform parent, string name, Vector2 center)
    {
        var o = Prefab(parent, BounceOrbPrefab, center);
        if (o == null) return null;
        o.name = name;
        // 이 씬에는 구슬이 많아서, 구슬 빛의 그림자만 끈다 (프리팹은 그대로, 이 씬 인스턴스만 덮어씀)
        foreach (var l in o.GetComponentsInChildren<Light2D>(true)) { l.shadowsEnabled = false; PrefabUtility.RecordPrefabInstancePropertyModifications(l); }
        return o;
    }

    static GameObject Thorn(Transform parent, string name, Vector2 bottom)
    {
        var t = Prefab(parent, "Assets/Prefabs/Field_Object/ThornBush.prefab", bottom + new Vector2(0f, 0.7f));
        if (t != null) t.name = name;
        return t;
    }

    static void FallReturn(Transform parent, string name, Rect area, Vector2 back)
    {
        var go = new GameObject(name, typeof(BoxCollider2D), typeof(DeepWaterReturn));
        go.transform.SetParent(parent, false);
        go.transform.position = area.center;
        Trigger(go, area.size);
        var point = new GameObject("돌아갈 자리").transform;
        point.SetParent(go.transform, false);
        point.position = back;
        go.GetComponent<DeepWaterReturn>().returnPoint = point;
    }

    static void Lamp(Transform parent, string name, Vector2 pos, Color color, float intensity, float radius)
    {
        var go = new GameObject(name, typeof(Light2D));
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var l = go.GetComponent<Light2D>();
        l.lightType = Light2D.LightType.Point; l.color = color; l.intensity = intensity;
        l.pointLightOuterRadius = radius; l.pointLightInnerRadius = 0.5f;
        l.shadowsEnabled = false;   // WT_03 렉 원인: 그림자 켠 점 조명이 많으면 무겁다
    }

    static void Marker(Transform parent, string name, Vector2 bottom, Vector2 size, Color color)
    {
        var go = new GameObject("[" + name + "]", typeof(StoryMarker));
        go.transform.SetParent(parent, false);
        go.transform.position = bottom;
        var m = go.GetComponent<StoryMarker>(); m.kind = StoryMarker.Kind.Npc; m.note = name; m.size = size;
        var fill = new GameObject("Fill", typeof(SpriteRenderer));
        fill.transform.SetParent(go.transform, false);
        fill.transform.localPosition = new Vector3(0f, size.y * 0.5f, 0f);
        var sr = fill.GetComponent<SpriteRenderer>();
        sr.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        sr.drawMode = SpriteDrawMode.Sliced; sr.size = size; sr.color = color;
        sr.sortingLayerName = "Ground"; sr.sortingOrder = 5;
    }

    // ───────────────────────── 임시 그림 ─────────────────────────

    /// <summary>없는 임시 그림만 만든다 (가로세로 4의 배수 → 압축됨). 만든 장 수를 돌려준다.</summary>
    public static int EnsurePlaceholders()
    {
        int made = 0;
        foreach (var p in Placeholders)
        {
            string path = p.folder + p.name + ".png";
            if (File.Exists(path)) continue;
            File.WriteAllBytes(path, Draw(p.w, p.h, p.kind, p.name.GetHashCode()));
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            made++;
        }
        return made;
    }

    static byte[] Draw(int w, int h, int kind, int seed)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var px = new Color32[w * h];
        float hue = Mathf.Abs(seed % 1000) / 1000f;
        Color baseC = kind switch
        {
            0 => Color.HSVToRGB(Mathf.Lerp(0.62f, 0.95f, hue), 0.35f, 0.32f),
            1 => Color.HSVToRGB(Mathf.Lerp(0.05f, 0.11f, hue), 0.45f, 0.55f),
            2 => Color.HSVToRGB(Mathf.Lerp(0.95f, 1.0f, hue), 0.55f, 0.7f),
            _ => Color.HSVToRGB(0.13f, 0.6f, 0.85f),
        };
        int border = Mathf.Max(4, Mathf.Min(w, h) / 40);
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float u = x / (float)(w - 1), v = y / (float)(h - 1);
            Color c = Color.clear;
            bool edge = x < border || y < border || x >= w - border || y >= h - border;
            if (kind == 0)
            {
                c = Color.Lerp(baseC * 0.6f, baseC * 1.3f, v); c.a = 1f;   // 배경은 꽉 찬 세로 그라데이션
                if (Mathf.Abs(u - v) < 0.003f || Mathf.Abs(u - (1f - v)) < 0.003f) c = Color.Lerp(c, Color.white, 0.25f);
            }
            else if (kind == 2)
            {
                // 사람: 머리(원) + 몸(사다리꼴) 실루엣 + 테두리 상자
                const float cx = 0.5f, headY = 0.84f, headR = 0.11f;
                float dx = (u - cx) * (w / (float)h), dy = v - headY;
                bool head = dx * dx + dy * dy < headR * headR;
                float half = Mathf.Lerp(0.42f, 0.22f, v / 0.72f);
                bool body = v < 0.72f && Mathf.Abs(u - cx) < half;
                if (head || body) c = baseC;
                if (edge) c = new Color(baseC.r * 0.5f, baseC.g * 0.5f, baseC.b * 0.5f, 0.9f);
                if (!head && !body && !edge) c = new Color(baseC.r, baseC.g, baseC.b, 0.12f);
            }
            else
            {
                c = new Color(baseC.r, baseC.g, baseC.b, 0.55f);
                if (Mathf.Abs(u - v) < 0.004f * Mathf.Max(1f, w / (float)h) || Mathf.Abs(u - (1f - v)) < 0.004f * Mathf.Max(1f, w / (float)h)) c = new Color(1f, 1f, 1f, 0.6f);
                if (edge) c = new Color(baseC.r * 0.45f, baseC.g * 0.45f, baseC.b * 0.45f, 0.95f);
            }
            px[y * w + x] = c;
        }
        tex.SetPixels32(px);
        tex.Apply();
        byte[] png = tex.EncodeToPNG();
        Object.DestroyImmediate(tex);
        return png;
    }
}
