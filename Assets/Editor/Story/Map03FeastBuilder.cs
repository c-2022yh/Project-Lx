using System.Collections.Generic;
using System.Linq;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// 맵3(WT_03) 잔치 고을 · 대궐 앞을 기획(잠입 구조 개편안)대로 깐다. 왼쪽에서 오른쪽으로 간다.
///   잔치 마을 입구(WT_02 입구) → 광장(벽화 · 제단 1) → 대궐 바깥 담(담 넘기) → 지붕 길(등불 줄 발판)
///   → 행랑채(민서가 깐 구간: 나무 발판으로 내려와 문 열고 하인 피해 복도 → 여우 그림자 등불로 여우 정체 드러내기 → 계단) → 행랑 끝 아레나(도깨비 정예) → WT_04 출구
///
/// 민서가 직접 깐 구간(Protected, x 251~340 · y -214~-180)은 타일을 건드리지 않는다. 예외는 두 곳뿐:
///   - 지붕에서 들어오는 왼쪽 벽 입구 (x 251~252, y -187~-182)
///   - 세로 구멍(x 334~338)을 계단으로 바꿈: 복도 끝 천장 일부를 트고 2칸 높이 계단 6단 (복도 -199 → 아레나 바닥 -187)
/// 주의: 다시 돌리면 [맵3 잔치]를 지우고 새로 만들어서, 씬에서 손으로 옮긴 오브젝트 위치가 처음 값으로 돌아간다. 2026-12-12 이후 WT_03은 씬에서 직접 고친다.
///       (씬에서만 바뀐 것: 광장을 맵 아래 y -60의 따로 떨어진 방으로 옮기고 StoryWarpPortal로 골목 ↔ 광장 ↔ 담 밑을 이음. 이 빌더는 옛 광장 자리 그대로다)
/// 좌표는 모두 월드 칸 (땅 타일맵은 (1,1) 밀려 있어서 WorldToCell로 바꾼다). 다시 돌려도 같은 결과가 나온다.
/// </summary>
public static class Map03FeastBuilder
{
    const string ScenePath = "Assets/Scenes/Test/WorldTest/WT_03.unity";
    const string RootName = "[맵3 잔치]";
    const string Obj = "Assets/Sprites/Story/Objects/";

    static readonly RectInt Protected = new RectInt(251, -214, 90, 35);   // x 251~340, y -214~-180

    // 바닥 높이 (윗면)
    const int FloorTop = -212;   // 입구 · 광장 · 민서 구간 아래층과 같은 높이
    const int RoofTop = -187;    // 지붕 길 · 민서 구간 왼쪽 위 들어가는 곳 · 아레나 바닥

    static Tilemap ground, plat, grass;
    static TileBase groundTile, platTile;

    [MenuItem("Tools/여울잔/맵3 잔치 고을 깔기 (WT_03)")]
    public static void BuildMenu()
    {
        var s = SceneManager.GetActiveScene();
        if (s.path != ScenePath) { Debug.LogError("[맵3] WT_03을 먼저 열어 주세요."); return; }
        Debug.Log(Build(s));
    }

    public static string Build(Scene scene)
    {
        var log = new List<string>();
        Transform grid = scene.GetRootGameObjects().First(g => g.name == "Grid").transform;
        ground = grid.Find("Tilemap_Ground").GetComponent<Tilemap>();
        plat = grid.Find("TIleMap_Platform").GetComponent<Tilemap>();
        grass = grid.Find("Tilemap_Grass")?.GetComponent<Tilemap>();
        groundTile = ground.GetTile(ground.WorldToCell(new Vector3(300.5f, -213.5f)));   // 민서 구간 바닥과 같은 타일
        platTile = plat.GetTile(plat.WorldToCell(new Vector3(334.5f, -189.5f))) ?? FirstTile(plat);
        Undo.RegisterCompleteObjectUndo(new Object[] { ground, plat }, "맵3 깔기");
        if (grass != null) Undo.RegisterCompleteObjectUndo(grass, "맵3 깔기");

        Terrain(log);
        var kit = new StoryMapKit { scene = scene, ground = ground, platform = plat };
        kit.RefreshColliders();

        Transform root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == RootName)?.transform;
        if (root != null) Object.DestroyImmediate(root.gameObject);
        root = new GameObject(RootName).transform;
        SceneManager.MoveGameObjectToScene(root.gameObject, scene);

        Links(scene, log);
        Rooms(scene);
        Camera(scene);
        Objects(root, log);

        EditorSceneManager.MarkSceneDirty(scene);
        return "[맵3] " + string.Join(" / ", log);
    }

    // ───────────────────────── 지형 ─────────────────────────

    static void Terrain(List<string> log)
    {
        // 0. 민서 구간 밖을 비운다 (예전 오른쪽→왼쪽 배치)
        int cleared = 0;
        for (int y = -240; y <= -150; y++)
            for (int x = 60; x <= 500; x++)
                if (!InProtected(x, y)) { cleared += Clear(x, y); }
        log.Add($"민서 구간 밖 타일 비움 {cleared}칸");

        // 1. 바닥 암반 + 왼쪽 끝 벽
        G(80, 250, -222, FloorTop - 1);
        G(80, 85, FloorTop, -160);

        // 2. 잔치 마을 입구 (x 86~118): 짧고 높낮이 있게. 집 앞 단 두 개 사이에 움푹한 골목
        G(98, 104, FloorTop, -210);                // 집 앞 단 1, 윗면 -209
        G(109, 118, FloorTop, -209);               // 집 앞 단 2, 윗면 -208

        // 3. 광장 (x 119~160): 돌 마당(윗면 -206). 아래는 지하 골목(-212~-208)으로 담 밑과 이어진다
        G(119, 160, -207, -207);
        // 광장 = 닫힌 방: 양쪽 문벽 + 처마 (위는 처마·등불 줄로 덮고, 근경 배경 BG_Plaza_Near가 x 119~161 · y -206~-192를 채운다)
        G(117, 118, -201, -191); G(161, 162, -197, -191); G(119, 121, -192, -191); G(158, 160, -192, -191);
        //    지하 골목 왼쪽 끝 숨은 방 (x 119~123): 칠 수 있는 벽(물체)이 막는다. 벽 위 틈은 땅으로 메움
        G(124, 125, -209, -208);
        //    담 밑에 떨어졌을 때 광장으로 돌아오는 발판
        P(161, 163, -210);

        // 4. 대궐 바깥 담 (x 178~190, 윗면 -185): 담과 광장 사이 좁은 틈을 지그재그로 오르고, 마지막은 대시 오브
        G(178, 190, FloorTop, -186);
        P(163, 166, -205);                         // 1단 (서는 높이 -204)
        P(169, 171, -202);                         // 2단 (-201) 좁음
        P(164, 165, -199);                         // 3단 (-198) 다시 왼쪽
        P(169, 171, -196);                         // 4단 (-195)
        P(174, 176, -193);                         // 5단 (-192) 담 바로 앞. 여기서 오브로 담 위까지 (담 윗면까지 7칸: 점프로는 안 닿음)

        // 5. 지붕 길: 담 위 → [등불 줄 1] → 지붕 A → [미끄러지는 등불 줄 2] → 지붕 B (용마루 → 처마) → 민서 구간
        G(191, 201, FloorTop, -201);               // 틈 1 바닥(-200, 가시덤불). 떨어지면 지그재그로 다시 오른다
        P(192, 194, -197); P(197, 199, -193); P(192, 194, -189);
        G(202, 211, FloorTop, -186);               // 지붕 A, 윗면 -185
        G(212, 231, FloorTop, -201);               // 틈 2 바닥(-200, 가시덤불)
        P(213, 215, -197); P(218, 220, -193); P(213, 215, -189);
        G(232, 250, FloorTop, -188);               // 지붕 B, 윗면 -187
        G(232, 236, -187, -186);                   //   용마루 (윗면 -185): 줄 2가 매달리는 쪽
        E(232, 238, -200, -197);                   //   틈 2 오른쪽 벽 속 그을음 굴 (나중에 불로 태워 열기)
        P(219, 226, -176);                         // 줄 2 위 숨은 다락 (오브로만 닿음, 서는 높이 -175)

        // 6. 민서 구간 왼쪽 벽 위쪽을 터서 지붕 C에서 들어간다 (예외 1)
        for (int y = -187; y <= -182; y++) for (int x = 251; x <= 252; x++) SetG(x, y, null, true);

        // 7. 세로 구멍을 계단으로 (예외 2): 발판 지우고, 복도 끝 천장·옛 기둥 아래를 트고, 위쪽 빈 공간과는 벽으로 막는다
        for (int y = -199; y <= -188; y++) for (int x = 334; x <= 338; x++) SetP(x, y, null, true);
        for (int y = -191; y <= -185; y++) for (int x = 330; x <= 333; x++) SetG(x, y, null, true);
        for (int y = -189; y <= -184; y++) SetG(329, y, groundTile, true);
        SetG(330, -184, groundTile, true);
        int[,] steps = { { 328, 329, -198 }, { 330, 331, -196 }, { 332, 333, -194 }, { 334, 335, -192 }, { 336, 337, -190 }, { 338, 338, -188 } };
        for (int i = 0; i < steps.GetLength(0); i++)
            for (int x = steps[i, 0]; x <= steps[i, 1]; x++)
                for (int y = -199; y <= steps[i, 2]; y++) SetG(x, y, groundTile, true);

        // 8. 행랑 끝 아레나 (x 334~392, 바닥 윗면 -187, 천장 아랫면 -167)
        G(331, 333, -180, -165);                    // 왼쪽 벽 (아래는 민서 구간 벽 x 331~333과 이어짐)
        G(331, 418, -166, -163);                    // 천장
        G(341, 418, -222, RoofTop - 1);             // 바닥 (x 339~340은 민서 구간에 이미 있음)
        G(393, 396, -186 + 5, -167);                // 오른쪽 벽: 아래 6칸(-187~-182)은 출구
        P(344, 349, -182); P(376, 381, -182);       // 싸울 때 쓰는 발판
        //    출구 복도 (x 397~412) → WT_04
        G(393, 418, -180, -167);                    // 출구 복도 천장 (아랫면 -181)
        G(413, 418, RoofTop, -181);                 // 오른쪽 끝 벽
        log.Add("지형: 입구 · 광장 · 담 · 지붕 길 · 아레나 · 출구");
    }

    static bool InProtected(int x, int y) => Protected.Contains(new Vector2Int(x, y));

    static int Clear(int x, int y)
    {
        int n = 0;
        var gc = ground.WorldToCell(new Vector3(x + .5f, y + .5f));
        var pc = plat.WorldToCell(new Vector3(x + .5f, y + .5f));
        if (ground.HasTile(gc)) { ground.SetTile(gc, null); n++; }
        if (plat.HasTile(pc)) { plat.SetTile(pc, null); n++; }
        if (grass != null) { var sc = grass.WorldToCell(new Vector3(x + .5f, y + .5f)); if (grass.HasTile(sc)) grass.SetTile(sc, null); }
        return n;
    }

    static void SetG(int x, int y, TileBase t, bool allowProtected = false)
    {
        if (!allowProtected && InProtected(x, y)) return;
        ground.SetTile(ground.WorldToCell(new Vector3(x + .5f, y + .5f)), t);
    }

    static void SetP(int x, int y, TileBase t, bool allowProtected = false)
    {
        if (!allowProtected && InProtected(x, y)) return;
        plat.SetTile(plat.WorldToCell(new Vector3(x + .5f, y + .5f)), t);
    }

    static void G(int x0, int x1, int y0, int y1) { for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) SetG(x, y, groundTile); }
    static void E(int x0, int x1, int y0, int y1) { for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { SetG(x, y, null); SetP(x, y, null); } }
    static void P(int x0, int x1, int y) { for (int x = x0; x <= x1; x++) SetP(x, y, platTile); }

    static TileBase FirstTile(Tilemap tm)
    {
        foreach (var p in tm.cellBounds.allPositionsWithin) { var t = tm.GetTile(p); if (t != null) return t; }
        return null;
    }

    // ───────────────────────── 포탈 · 방 자리 · 카메라 ─────────────────────────

    static void Links(Scene scene, List<string> log)
    {
        Transform links = scene.GetRootGameObjects().First(g => g.name == "[WT 연결]").transform;
        void Move(string n, Vector2 p) { var t = links.Find(n); if (t != null) { Undo.RecordObject(t, "맵3"); t.position = p; } else log.Add("없음: " + n); }
        Move("Portal_To_WT_02", new Vector2(86.5f, -209.5f));    // 왼쪽 끝 (WT_02에서 옴). 판정 폭 1칸: 시작점에 닿지 않게
        Move("WT_From_WT_02", new Vector2(91.5f, -210.3f));
        Move("Portal_To_WT_04", new Vector2(410.5f, -184.5f));   // 오른쪽 끝 (WT_04로 감)
        Move("WT_From_WT_04", new Vector2(404.5f, -185.3f));
    }

    static void Rooms(Scene scene)
    {
        Transform rooms = scene.GetRootGameObjects().First(g => g.name == "[WT 방 자리]").transform;
        void Move(string n, Vector2 p) { var t = rooms.Find(n); if (t != null) { Undo.RecordObject(t, "맵3"); t.position = p; } }
        // 방 가운데 (방 크기는 WorldTestData: 입구 40×25, 광장 40×35, 담 20×65, 지붕 60×20, 행랑채 50×25, 아레나 40×35)
        Move("Room_잔치 마을 입구", new Vector2(102f, -203f)); Move("GimmickSpot_잔치 마을 입구", new Vector2(102f, -203f));
        Move("Room_광장", new Vector2(140f, -198f)); Move("GimmickSpot_Altar1", new Vector2(142f, -204f));
        Move("Room_대궐 바깥 담", new Vector2(176f, -196f)); Move("GimmickSpot_대궐 바깥 담", new Vector2(176f, -196f));
        Move("Room_지붕 길", new Vector2(221f, -182f)); Move("GimmickSpot_지붕 길", new Vector2(221f, -182f));
        Move("Room_행랑채", new Vector2(316f, -201f)); Move("GimmickSpot_FoxLantern", new Vector2(327f, -199f));
        Move("Room_행랑 끝 · 도깨비 정예 (아레나)", new Vector2(363f, -177f)); Move("GimmickSpot_행랑 끝 · 도깨비 정예 (아레나)", new Vector2(363f, -177f));
        Move("WT_StartPoint", new Vector2(95.5f, -210.3f));
    }

    static void Camera(Scene scene)
    {
        var conf = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<BoxCollider2D>(true)).FirstOrDefault(c => c.name == "CameraConfiner");
        if (conf == null) return;
        Undo.RecordObject(conf, "맵3");
        Rect r = Rect.MinMaxRect(82f, -222f, 416f, -158f);
        conf.offset = r.center - (Vector2)conf.transform.position;
        conf.size = r.size;
        foreach (var c in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<CinemachineConfiner2D>(true)))
            c.InvalidateBoundingShapeCache();
    }

    // ───────────────────────── 오브젝트 ─────────────────────────

    static void Objects(Transform root, List<string> log)
    {
        Transform deco = Group(root, "꾸밈"), gim = Group(root, "기믹"), mobs = Group(root, "몬스터");

        // 입구: 지역 이름 카드 + 집 앞 단 사이에 건 등불 줄 (꾸밈)
        var title = new GameObject("지역 이름 · 잔치 고을", typeof(BoxCollider2D), typeof(AreaTitleZone));
        title.transform.SetParent(gim, false);
        title.transform.position = new Vector3(100f, -205f);
        Trigger(title, new Vector2(8f, 12f));
        var atz = title.GetComponent<AreaTitleZone>(); atz.id = "wt03.feast"; atz.title = "잔치 고을"; atz.subtitle = "붉은 등불이 꺼지지 않는 남쪽 고을";
        Rope(deco, "등불 줄 · 입구 골목", 103.6f, 109.4f, -209f, 3.6f, Obj + "Obj_Feast_LanternString_A.png", 3);
        Sprite(deco, "기둥 등불 · 입구", Obj + "Obj_Feast_Lantern_A.png", new Vector2(116f, -208f), 3.2f, "Default", 2);

        // 광장: 선전 벽화(관찰) + 제단 1 + 광장 위 등불 줄 (꾸밈)
        var mural = Sprite(gim, "광장 선전 벽화 (관찰)", Obj + "Obj_Feast_PropagandaMural_A.png", new Vector2(128f, -206f), 4.2f, "Default", 3);
        Clue(mural, "wt03.mural", "광장 선전 벽화", "붉은 옷의 여우 아씨에게 고을 사람들이 절하는 그림",
             "\"아씨께서 그을음을 거두어 주시니, 잔치는 끝나지 않으리.\"", "어디선가 본 그림이다. (임시 글: 민서가 바꿀 것)", new Vector2(6f, 5f));
        var shrine = Prefab(gim, "Assets/Prefabs/Field_Object/Shrine.prefab", new Vector2(142f, -206f + 2.4f));
        if (shrine != null) shrine.name = "제단 1 (세이브 · 정화)";
        Rope(deco, "등불 줄 · 광장", 133f, 157f, -206f, 4.4f, Obj + "Obj_Feast_LanternString_A.png", 1);

        // 광장 지하 골목 숨은 방: 칠 수 있는 벽 → 보상 자리 (임시: 유물 상자)
        var crack = Prefab(gim, "Assets/Prefabs/Field_Object/BreakableWalls/BreakableBrick 2x3.prefab", new Vector2(125f, -210.5f));
        if (crack != null) crack.name = "금 간 벽 (치면 부서짐) → 숨은 방";
        var chest = Prefab(gim, "Assets/Prefabs/Field_Object/Chest/RelicChest_Body.prefab", new Vector2(121f, FloorTop));
        if (chest != null) chest.name = "숨은 방 보상 (임시: 유물 상자 · 민서가 정할 것)";

        // 담: 마지막 오브 (5단에서 뛰어 닿으면 위로 튕겨 담 위로)
        Orb(gim, "대시 오브 · 담 넘기", new Vector2(176.5f, -187.5f));

        // 지붕 길: 등불 줄 1 (고정 등불 3개를 건너뛴다)
        var rope1 = Rope(gim, "등불 줄 1 (담 → 지붕 A)", 189.6f, 202.4f, -185f, 3.8f, Obj + "Obj_Feast_RopeSpan_A.png", 4);
        foreach (float x in new[] { 192.8f, 196.0f, 199.2f }) HangLantern(rope1, "매달린 등불", x, -185f + 3.8f, false, 0f);
        Thorn(gim, "가시덤불 · 틈 1", new Vector2(196f, -200f));

        // 지붕 길: 등불 줄 2 (가운데 등불이 줄을 따라 미끄러진다) + 위로 숨은 다락 (오브)
        var rope2 = Rope(gim, "등불 줄 2 (지붕 A → 지붕 B)", 211.6f, 232.4f, -185f, 3.8f, Obj + "Obj_Feast_RopeSpan_A.png", 4);
        // 줄 위를 걸어서 건넌다 (등불은 장식). 숨은 다락은 줄 2 가운데서 위로 뛰어 대시 오브를 타고 간다.
        WalkableRope(rope1); WalkableRope(rope2);
        foreach (float x in new[] { 214.0f, 222.0f, 230.2f }) HangLantern(rope2, "매달린 등불", x, -185f + 3.8f, false, 0f);
        Thorn(gim, "가시덤불 · 틈 2", new Vector2(223f, -200f));
        Orb(gim, "대시 오브 · 숨은 다락", new Vector2(222.5f, -177f));
        var loft = Sprite(deco, "숨은 다락 (등불 창고)", Obj + "Obj_Palace_HiddenPlank_A.png", new Vector2(222.5f, -175.6f), 0.6f, "Ground", 2);
        loft.transform.localScale = new Vector3(loft.transform.localScale.x * 3.6f, loft.transform.localScale.y, 1f);
        var lchest = Prefab(gim, "Assets/Prefabs/Field_Object/Chest/RelicChest_Orb.prefab", new Vector2(224f, -175f));
        if (lchest != null) lchest.name = "숨은 다락 보상 (임시: 유물 상자 · 민서가 정할 것)";

        // 틈 2 오른쪽 벽 속 그을음 굴: 불로 태워야 열림 (다시 돌아올 길) → 혼례 그림 (관찰)
        var soot = Prefab(gim, "Assets/Prefabs/Field_Object/BreakableWalls/FireBreakableBrick.prefab", new Vector2(233f, -198f));
        if (soot != null) { soot.name = "그을음 막힌 길 (불로 태우기)"; soot.transform.localScale = new Vector3(0.3f, 1.2f, 1f); }
        var scroll = Sprite(gim, "언데드 신랑 혼례 그림 (관찰)", Obj + "Obj_Feast_WeddingScroll_A.png", new Vector2(236.5f, -200f), 3.2f, "Default", 3);
        Clue(scroll, "wt03.wedding", "혼례 그림", "창백한 신랑과 붉은 신부의 혼례",
             "", "신랑의 얼굴만 유난히 희다. (임시 글: 민서가 바꿀 것)", new Vector2(4f, 4f));
        Sprite(deco, "처마 등불 · 지붕 B", Obj + "Obj_Feast_Lantern_A.png", new Vector2(246f, -187f), 3.2f, "Default", 2);

        // 행랑채(민서 구간): 문 + 여우 그림자 등불 + 숨은 판자 + 변장 여우
        Door(gim, new Vector2(299.5f, FloorTop));
        Lantern(gim, mobs, log);

        // 아레나: 도깨비 정예(늑대로 대신) + 출구 문 + 카메라 고정
        var elite = Prefab(mobs, "Assets/Prefabs/Enemies/Enemy_Wolf.prefab", new Vector2(372f, -183f));
        if (elite != null) elite.name = "도깨비 정예 (임시: Enemy_Wolf)";
        Gate(gim, elite);
        var camLock = new GameObject("아레나 카메라 고정", typeof(ArenaCameraLock));
        camLock.transform.SetParent(gim, false);
        var acl = camLock.GetComponent<ArenaCameraLock>();
        acl.area = Rect.MinMaxRect(334f, -187f, 393f, -167f); acl.center = new Vector2(363.5f, -177f); acl.orthoSize = 11f; acl.followPlayerX = true;
        // 광장도 한 장면처럼: 들어오면 광장 범위에 카메라 고정, 오른쪽 문으로 나가면 풀림
        var plazaLock = new GameObject("광장 카메라 고정 (닫힌 방)", typeof(ArenaCameraLock));
        plazaLock.transform.SetParent(camLock.transform.parent, false);
        var pcl = plazaLock.GetComponent<ArenaCameraLock>();
        pcl.area = Rect.MinMaxRect(119f, -207f, 161f, -190f); pcl.center = new Vector2(140f, -199f); pcl.orthoSize = 7.5f; pcl.followPlayerX = true;

        // 몬스터 (지금 있는 몬스터로 자리만): 지형과 같이 둔다
        Mob(mobs, "Enemy_Eodukssini", "풍물패 · 골목 (임시)", new Vector2(106.5f, -210.7f));       // 움푹한 골목 안
        Mob(mobs, "Enemy_Leaf03", "풍물패 · 광장 (임시)", new Vector2(152f, -204.4f));
        Mob(mobs, "Enemy_Eodukssini", "지하 골목 (임시)", new Vector2(140f, -210.7f));
        Mob(mobs, "Enemy_Wisp", "담 틈 도깨비불 (임시)", new Vector2(168f, -195f));                // 지그재그 오를 때 방해
        Mob(mobs, "Enemy_Pinecone", "지붕 A 파수 (임시)", new Vector2(208f, -182.4f));            // 줄 1 건너는 쪽으로 쏜다
        Mob(mobs, "Enemy_Wisp", "줄 2 도깨비불 (임시)", new Vector2(226f, -179f));
        Mob(mobs, "Enemy_Leaf02", "지붕 B 순라꾼 (임시)", new Vector2(243f, -185.4f));
        Mob(mobs, "Enemy_Eodukssini", "아래층 (임시)", new Vector2(276f, -210.7f));
        Mob(mobs, "Enemy_Leaf01", "하인 1 (피해 가기)", new Vector2(303f, -197.4f));
        Mob(mobs, "Enemy_Leaf01", "하인 2 (피해 가기)", new Vector2(313f, -197.4f));
        log.Add("오브젝트: 지역 카드 · 벽화 · 제단 1 · 숨은 방 · 담 오브 · 등불 줄 2 (미끄럼 등불) · 숨은 다락 · 가시 · 그을음 굴 · 혼례 그림 · 문 · 여우 등불 · 숨은 판자 4 · 아레나 문 · 몬스터 " + mobs.childCount);
    }

    static Transform Group(Transform root, string n) { var t = new GameObject(n).transform; t.SetParent(root, false); return t; }

    static GameObject Sprite(Transform parent, string name, string path, Vector2 pos, float height, string layer, int order)
    {
        var go = new GameObject(name, typeof(SpriteRenderer), typeof(FitToCells));
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var sr = go.GetComponent<SpriteRenderer>();
        sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        sr.sortingLayerName = layer; sr.sortingOrder = order;
        var fit = go.GetComponent<FitToCells>(); fit.height = height;
        if (sr.sprite != null) { float k = height / sr.sprite.bounds.size.y; go.transform.localScale = new Vector3(k, k, 1f); }
        return go;
    }

    // 단서: 그림 물체에 트리거 + ClueSpot + 안내 패널
    static void Clue(GameObject go, string id, string title, string summary, string quote, string body, Vector2 area)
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
    }

    static void Trigger(GameObject go, Vector2 size)
    {
        var b = go.GetComponent<BoxCollider2D>();
        b.isTrigger = true; b.size = new Vector2(size.x / Mathf.Abs(go.transform.lossyScale.x), size.y / Mathf.Abs(go.transform.lossyScale.y));
    }

    static GameObject Prefab(Transform parent, string path, Vector2 pos)
    {
        var p = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (p == null) { Debug.LogWarning("[맵3] 프리팹 없음: " + path); return null; }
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

    // 한쪽 통과 발판 (아래에서 뛰어오를 수 있음)
    static GameObject OneWay(Transform parent, string name, Vector2 center, float width, string spritePath = null)
    {
        var go = new GameObject(name, typeof(BoxCollider2D), typeof(PlatformEffector2D));
        go.layer = LayerMask.NameToLayer("Ground");
        go.transform.SetParent(parent, false);
        go.transform.position = center;
        var b = go.GetComponent<BoxCollider2D>(); b.size = new Vector2(width, 0.3f); b.offset = new Vector2(0f, -0.15f); b.usedByEffector = true;
        var e = go.GetComponent<PlatformEffector2D>(); e.useOneWay = true; e.surfaceArc = 150f;
        if (spritePath != null)
        {
            var s = new GameObject("그림", typeof(SpriteRenderer));
            s.transform.SetParent(go.transform, false);
            var sr = s.GetComponent<SpriteRenderer>();
            sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
            sr.sortingLayerName = "Ground"; sr.sortingOrder = 2;
            if (sr.sprite != null) { float k = width / sr.sprite.bounds.size.x; s.transform.localScale = new Vector3(k, k, 1f); s.transform.localPosition = new Vector3(0f, -0.4f, 0f); }
        }
        return go;
    }

    // 줄 그림 한 장: 양 끝 기둥이 xa · xb (구조물 가장자리)에 서고, 줄이 바닥(surfaceY)에서 ropeHeight 위에 온다.
    // 그림마다 기둥 사이 비율 · 줄 높이 비율이 달라서 표로 둔다. FitToCells는 안 붙인다(가로세로 따로 늘임).
    static Transform Rope(Transform parent, string name, float xa, float xb, float surfaceY, float ropeHeight, string path, int order)
    {
        var root = new GameObject(name).transform;
        root.SetParent(parent, false);
        root.position = new Vector3((xa + xb) * 0.5f, surfaceY);
        var g = new GameObject("줄 그림", typeof(SpriteRenderer));
        g.transform.SetParent(root, false);
        var sr = g.GetComponent<SpriteRenderer>();
        sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        sr.sortingLayerName = "Default"; sr.sortingOrder = order;
        if (sr.sprite != null)
        {
            bool plain = path.Contains("RopeSpan");
            float postSpan = plain ? 0.92f : 0.955f;   // 그림 너비 중 기둥 사이 비율
            float ropeFrac = plain ? 0.783f : 0.85f;   // 그림 높이 중 줄(기둥 끝) 높이 비율
            Vector2 size = sr.sprite.bounds.size;
            float sx = (xb - xa) / (size.x * postSpan), sy = ropeHeight / (size.y * ropeFrac);
            g.transform.localScale = new Vector3(sx, sy, 1f);
            g.transform.localPosition = new Vector3(0f, -size.y * sy * 0.024f, 0f);   // 기둥 아래 빈 줄만큼 내려 바닥에 세움
        }
        return root;
    }

    // 줄에 매단 등불 하나 = 한쪽 통과 발판. 그림 윗끝이 줄에 걸리고, 등불 지붕이 발판 윗면 (줄보다 0.62 아래).
    static GameObject HangLantern(Transform rope, string name, float x, float ropeY, bool slide, float slideDistance)
    {
        const float H = 2.2f;   // 등불 그림 전체 높이 (고리 포함)
        var go = new GameObject(name);   // 장식만 (밟는 건 줄)
        go.transform.SetParent(rope, false);
        go.transform.position = new Vector2(x, ropeY - 0.62f);
        var art = new GameObject("등불 그림", typeof(SpriteRenderer));
        art.transform.SetParent(go.transform, false);
        var sr = art.GetComponent<SpriteRenderer>();
        sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Obj + "Obj_Feast_LanternRope_Lantern_A.png");
        sr.sortingLayerName = "Default"; sr.sortingOrder = 5;
        Transform swing = art.transform;
        if (sr.sprite != null)
        {
            float k = H / sr.sprite.bounds.size.y;
            art.transform.localScale = new Vector3(k, k, 1f);
            // 그림 받침이 아래 가운데라서, 흔들림 축(줄에 걸린 고리)을 위에 두려고 빈 부모를 하나 더 둔다
            var pivot = new GameObject("고리").transform;
            pivot.SetParent(go.transform, false);
            pivot.localPosition = new Vector3(0f, 0.62f, 0f);
            art.transform.SetParent(pivot, false);
            art.transform.localPosition = new Vector3(0f, -H, 0f);
            swing = pivot;
        }
        var light = new GameObject("빛", typeof(Light2D));
        light.transform.SetParent(go.transform, false);
        light.transform.localPosition = new Vector3(0f, -0.6f, 0f);
        var l = light.GetComponent<Light2D>();
        l.lightType = Light2D.LightType.Point; l.color = new Color(1f, 0.55f, 0.45f); l.intensity = 0.8f; l.pointLightOuterRadius = 3.5f; l.pointLightInnerRadius = 0.3f;
        if (slide)
        {
            var rb = go.AddComponent<Rigidbody2D>(); rb.bodyType = RigidbodyType2D.Kinematic;
            var sl = go.AddComponent<RopeLanternSlider>();
            sl.distance = slideDistance; sl.travelTime = 2.6f; sl.waitTime = 0.9f; sl.swingVisual = swing;
        }
        return go;
    }

    // 줄 그림(Obj_Feast_RopeSpan_A) 위 줄 윗면(그림 위에서 140px)을 따라 한쪽 통과 발판. 그림 크기에 따라 같이 늘어난다.
    static void WalkableRope(Transform rope)
    {
        var art = rope.Find("줄 그림").gameObject;
        art.layer = LayerMask.NameToLayer("Ground");
        var e = art.AddComponent<EdgeCollider2D>();
        e.points = new[] { new Vector2(-8.66f, 5.62f), new Vector2(0f, 5.62f), new Vector2(8.64f, 5.62f) };
        e.usedByEffector = true;
        var pe = art.AddComponent<PlatformEffector2D>(); pe.useOneWay = true; pe.surfaceArc = 150f;
    }

    static GameObject Orb(Transform parent, string name, Vector2 pos)
    {
        var o = Prefab(parent, "Assets/Prefabs/Story/DashOrb.prefab", pos);
        if (o != null) o.name = name;
        return o;
    }

    static GameObject Thorn(Transform parent, string name, Vector2 bottom)
    {
        var t = Prefab(parent, "Assets/Prefabs/Field_Object/ThornBush.prefab", bottom + new Vector2(0f, 0.7f));
        if (t != null) t.name = name;
        return t;
    }

    static void Door(Transform parent, Vector2 bottom)
    {
        var door = new GameObject("행랑채 문 (↑ 열기)", typeof(BoxCollider2D), typeof(StoryDoor), typeof(KeyPrompt));
        door.layer = LayerMask.NameToLayer("FieldObject");
        door.transform.SetParent(parent, false);
        door.transform.position = bottom + new Vector2(0f, 3f);
        Trigger(door, new Vector2(5f, 6f));
        var panel = Sprite(door.transform, "문짝", Obj + "Obj_Palace_ServantDoor_A.png", bottom, 6f, "Default", 6);
        var solid = new GameObject("막는 벽", typeof(BoxCollider2D));
        solid.layer = LayerMask.NameToLayer("Ground");
        solid.transform.SetParent(door.transform, false);
        solid.transform.position = bottom + new Vector2(0f, 3f);
        solid.GetComponent<BoxCollider2D>().size = new Vector2(1f, 6f);
        var d = door.GetComponent<StoryDoor>();
        d.id = "wt03.servant"; d.panel = panel.transform; d.solid = solid.GetComponent<BoxCollider2D>();
        d.openOffset = new Vector3(1.4f, 0f, 0f); d.openAlpha = 0.25f;
        var kp = door.GetComponent<KeyPrompt>(); kp.label = "문 열기"; kp.offset = new Vector3(0f, 3.6f, 0f);
    }

    static void Lantern(Transform parent, Transform mobs, List<string> log)
    {
        var lan = new GameObject("여우 그림자 등불 (↑ 켜기)", typeof(BoxCollider2D), typeof(FoxShadowLantern), typeof(KeyPrompt));
        lan.layer = LayerMask.NameToLayer("FieldObject");
        lan.transform.SetParent(parent, false);
        lan.transform.position = new Vector3(326f, -197f);
        Trigger(lan, new Vector2(4f, 4f));
        var lamp = Sprite(lan.transform, "등불", Obj + "Obj_Palace_FoxLantern_A.png", new Vector2(326f, -199f), 3f, "Default", 6);
        var lightGo = new GameObject("빛", typeof(Light2D));
        lightGo.transform.SetParent(lan.transform, false);
        lightGo.transform.position = new Vector3(326f, -196.6f);
        var l = lightGo.GetComponent<Light2D>();
        l.lightType = Light2D.LightType.Point; l.color = new Color(1f, 0.62f, 0.35f); l.intensity = 0f; l.pointLightOuterRadius = 9f; l.pointLightInnerRadius = 1f;

        var f = lan.GetComponent<FoxShadowLantern>();
        f.id = "wt03.foxlantern"; f.lamp = lamp.GetComponent<SpriteRenderer>(); f.glow = l;
        lan.GetComponent<KeyPrompt>().label = "등불 켜기";

        // 사람 모습 하인 그림은 민서 요청으로 뺐다 (불이 켜지면 여우 그림자 + 정체를 드러낸 여우만 나타남)
        var shadow = Sprite(parent, "여우 그림자", Obj + "Obj_Palace_FoxShadow_A.png", new Vector2(320f, -199f), 4.2f, "BackGround", 60);
        f.reveal.Add(shadow);
        var fox = Mob(mobs, "Enemy_Leaf02", "정체 드러난 여우 (임시)", new Vector2(319f, -197.4f));
        if (fox != null) f.reveal.Add(fox);
        foreach (var g in f.reveal) g.SetActive(false);
    }

    static void Gate(Transform parent, GameObject elite)
    {
        var gate = new GameObject("아레나 출구 문 (정예를 잡으면 열림)", typeof(BoxCollider2D), typeof(ArenaGate));
        gate.transform.SetParent(parent, false);
        gate.transform.position = new Vector3(366f, -177f);
        var tb = gate.GetComponent<BoxCollider2D>(); tb.isTrigger = true; tb.size = new Vector2(40f, 18f);   // 아레나 안쪽 (세로 구멍 위는 빼서 올라오자마자 닫히지 않게)
        var pillar = Sprite(gate.transform, "문 기둥", Obj + "Obj_Palace_GatePillar_A.png", new Vector2(394.5f, RoofTop), 6f, "Default", 6);
        var wall = new GameObject("막는 벽", typeof(BoxCollider2D));
        wall.layer = LayerMask.NameToLayer("Ground");
        wall.transform.SetParent(gate.transform, false);
        wall.transform.position = new Vector3(394.5f, RoofTop + 3f);
        wall.GetComponent<BoxCollider2D>().size = new Vector2(4f, 6f);
        var g = gate.GetComponent<ArenaGate>();
        g.pillar = pillar.transform; g.wall = wall.GetComponent<BoxCollider2D>(); g.hidePillarWhenOpen = true; g.liftHeight = 3f;
        g.boss = elite != null ? elite.GetComponent<EnemyHealth>() : null;
        g.openAfterSeconds = elite != null ? 0f : 10f;
    }
}
