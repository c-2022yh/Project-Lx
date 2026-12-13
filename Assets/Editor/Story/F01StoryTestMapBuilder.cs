using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// F_01 기반 스토리 테스트 맵. 메뉴 [Project Lx/Story/F_01 스토리 테스트 맵 만들기]
///
/// F_01을 Assets/Scenes/Test/Test_F01_Story.unity 로 복사한 뒤 복사본만 고친다. F_01 원본은 건드리지 않는다.
///   - 왼쪽에 튜토리얼 동굴(깨어나는 방 → 긴 가로 점프 → 오르막 → 제단 방 → 무너지는 다리 → 출구)을 붙인다.
///   - F_01 시작을 절벽으로 높이고, 숲 바닥 · 당산나무 · 우듬지 · 아치 위 얼음길 · 쉼터 · 갱도 아레나를 고친다.
///   - 연출·떡밥·기믹 자리는 StoryMarker(색 상자 + 이름표)로 표시한다. 기믹 대부분은 아직 표시만 한다.
///   - 더블점프가 들어오기 전에도 지나갈 수 있게 "[임시] 더블점프 전 발판"을 따로 묶어 둔다. 나중에 이 묶음만 끄면 된다.
///
/// 좌표는 F_01 땅 타일맵(Tilemap_Ground) 칸 좌표다. 발판 타일맵은 위치가 1칸 달라서 자동으로 맞춰 옮긴다.
/// Plat(x0, x1, top)은 윗면 높이가 top인 한쪽 통과 발판 (칸 x0 ~ x1-1).
/// 다시 만들고 싶으면 메뉴를 다시 누르면 덮어쓴다.
/// </summary>
public static class F01StoryTestMapBuilder
{
    private const string MenuPath = "Project Lx/Story/F_01 스토리 테스트 맵 만들기";
    private const string LogTag = "[F01StoryTestMapBuilder] ";
    private const string SourcePath = "Assets/Scenes/Game/F_01.unity";
    private const string SceneFolder = "Assets/Scenes/Test";
    private const string ScenePath = SceneFolder + "/Test_F01_Story.unity";
    private const string ShrinePath = "Assets/Prefabs/Field_Object/Shrine.prefab";
    private const string MovingPlatformPath = "Assets/Prefabs/Field_Object/MovingPlatform.prefab";
    private const string GaramChasePath = "Assets/Prefabs/Story/GaramChase.prefab";

    private static Tilemap ground, platform;
    private static TileBase groundTile, platformTile;
    private static Transform root, helpers;

    // 튜토리얼 동굴의 빈 공간 (이 안은 비우고 나머지는 바위로 채운다)
    private static readonly Vector2[][] CaveAir =
    {
        new[] { V(-153, -31), V(-127, -31), V(-127, -18), V(-151, -17) },                                  // 깨어나는 방
        new[] { V(-128, -38), V(-56, -38), V(-54, -24), V(-58, -17), V(-90, -14), V(-128, -17) },           // 가로 점프 구간
        new[] { V(-60, -31), V(-36, -23), V(-28, -20), V(-27, -8), V(-36, -4), V(-50, -12), V(-58, -19) }, // 첫 오르막
        new[] { V(-46, -10), V(-60, -6), V(-82, -6), V(-82, 7), V(-60, 9), V(-44, 5) },                     // 제단 방
        new[] { V(-64, -3), V(-38, -6), V(-28, 10), V(-44, 17), V(-62, 9) },                                // 다리
        new[] { V(-48, 6), V(-30, 8), V(-27, 27), V(-44, 31), V(-58, 25), V(-57, 13) },                     // 위쪽 오르기
        new[] { V(-84, 13), V(-58, 11), V(-56, 27), V(-84, 29) },                                           // 전망창
        new[] { V(-44, 26), V(-26, 26), V(-24, 35), V(-40, 35) },                                           // 출구 터널
    };

    private static Vector2 V(float x, float y) => new Vector2(x, y);

    [MenuItem(MenuPath)]
    private static void Build()
    {
        if (EditorApplication.isPlaying) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        if (!AssetDatabase.IsValidFolder(SceneFolder)) AssetDatabase.CreateFolder("Assets/Scenes", "Test");
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null) AssetDatabase.DeleteAsset(ScenePath);
        if (!AssetDatabase.CopyAsset(SourcePath, ScenePath))
        {
            Debug.LogError(LogTag + "F_01을 복사하지 못했어요.");
            return;
        }

        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (!FindTilemaps(scene)) return;

        root = new GameObject("[스토리 테스트]").transform;
        helpers = new GameObject("[임시] 더블점프 전 발판").transform;
        helpers.SetParent(root, false);

        BuildCave();
        ModifyF01();
        PlaceStoryObjects();
        FitCameraBounds();
        MoodKitBuilder.Place();   // 분위기(라이팅) 묶음
        StoryWorldDresser.Dress(); // 임시 그림 (땅·배경·단서·소품)
        Act1BeatsBuilder.Place();  // 보주 만남 · 가람 첫 만남 연출

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log(LogTag + "만들었어요: " + ScenePath + "  (바로 Play 하면 동굴 봉오리에서 시작)");
    }

    [MenuItem(MenuPath, true)]
    private static bool CanBuild() => !EditorApplication.isPlaying;

    // ───────────── 타일맵 찾기 ─────────────

    private static bool FindTilemaps(Scene scene)
    {
        ground = null;
        platform = null;
        foreach (GameObject go in scene.GetRootGameObjects())
        foreach (Tilemap tm in go.GetComponentsInChildren<Tilemap>(true))
        {
            string n = tm.name.ToLowerInvariant();
            if (n.Contains("ground")) ground = tm;
            else if (n.Contains("platform")) platform = tm;
        }

        if (ground == null || platform == null)
        {
            Debug.LogError(LogTag + "F_01에서 Tilemap_Ground / TIleMap_Platform 을 찾지 못했어요.");
            return false;
        }

        groundTile = ground.GetTile(new Vector3Int(0, 15, 0)) ?? FirstTile(ground);
        platformTile = FirstTile(platform);
        if (groundTile == null || platformTile == null)
        {
            Debug.LogError(LogTag + "F_01에서 쓸 타일을 찾지 못했어요.");
            return false;
        }
        return true;
    }

    private static TileBase FirstTile(Tilemap tm)
    {
        tm.CompressBounds();
        foreach (Vector3Int p in tm.cellBounds.allPositionsWithin)
        {
            TileBase t = tm.GetTile(p);
            if (t != null) return t;
        }
        return null;
    }

    // ───────────── 1) 튜토리얼 동굴 ─────────────

    private static void BuildCave()
    {
        var pos = new List<Vector3Int>();
        var tiles = new List<TileBase>();
        for (int x = -156; x <= -31; x++)
        for (int y = -40; y <= 37; y++)
        {
            Vector2 c = new Vector2(x + 0.5f, y + 0.5f);
            bool empty = false;
            foreach (Vector2[] poly in CaveAir)
                if (InPoly(c, poly)) { empty = true; break; }
            pos.Add(new Vector3Int(x, y, 0));
            tiles.Add(empty ? null : groundTile);
        }
        ground.SetTiles(pos.ToArray(), tiles.ToArray());

        // 출구 터널이 F_01 왼쪽 벽을 뚫고 절벽 위로 이어진다
        Erase(ground, -34, -24, 31, 35);
        Erase(platform, -34, -24, 31, 35);
        Fill(ground, -31, -27, 8, 25);   // 동굴과 절벽 사이 빈 틈 메우기
        Fill(ground, -36, -33, 26, 27);  // 터널 계단 → 절벽 높이까지
        Fill(ground, -32, -29, 26, 29);
        Fill(ground, -28, -27, 26, 30);

        // 가로 점프 구간: 웅덩이 바닥 · 돌기둥 · 끝 바닥 · 낮은 천장 · 웅덩이에서 올라오는 계단
        Fill(ground, -128, -57, -38, -37);
        int[,] pillars = { { -124, -121, -30 }, { -117, -114, -28 }, { -110, -107, -27 }, { -103, -100, -28 }, { -82, -79, -30 }, { -75, -72, -31 }, { -68, -65, -29 } };
        for (int i = 0; i < pillars.GetLength(0); i++) Fill(ground, pillars[i, 0], pillars[i, 1] - 1, -37, pillars[i, 2] - 1);
        Fill(ground, -61, -57, -38, -31);
        Fill(ground, -92, -81, -22, -15);
        Fill(ground, -127, -126, -34, -34);
        Fill(ground, -127, -126, -37, -37);
        Plat(-106, -101, -24);   // 작은 보상 발판

        // 첫 오르막 → 구덩이 방 → 왼쪽 위 지그재그
        Plat(-56, -51, -26);
        Plat(-51, -46, -23);
        Fill(ground, -48, -29, -21, -20);
        Erase(ground, -40, -35, -21, -20);
        Plat(-36, -31, -16);
        Plat(-42, -37, -12);
        Plat(-48, -43, -9);
        Plat(-54, -49, -5);

        // 제단 방 바닥 + 다리
        Fill(ground, -82, -61, -7, -3);
        Plat(-60, -50, -2);
        Block("[기믹] 무너지는 다리", -50, -44, -3, -2, new Color(0.55f, 0.42f, 0.28f, 1f), false);

        // 위쪽 오르기
        Plat(-40, -34, 5);
        Plat(-44, -38, 15);
        Plat(-55, -48, 19);
        Plat(-46, -40, 23);
        PlaceMovingPlatform(-35.5f, 6f, 7f);
        Helper(-45, -41, 2);   // 다리에서 위 발판까지 7칸 (더블점프 전 임시)
    }

    // ───────────── 2) F_01 고치기 ─────────────

    private static void ModifyF01()
    {
        // 시작 절벽 (윗면 31)
        Fill(ground, -26, 3, 17, 30);
        // 숲 바닥: 뿌리 턱 2개 + 얕은 구덩이
        Fill(ground, 14, 14, 17, 17);
        Fill(ground, 30, 31, 17, 18);
        Erase(ground, 38, 42, 14, 16);

        // 당산나무: 기둥 + 가지 + 움직이는 뿌리
        Fill(ground, 92, 97, 25, 53);
        Plat(74, 80, 30);
        Plat(82, 90, 36);
        Plat(82, 90, 48);
        PlaceMovingPlatform(77f, 38f, 6f);
        Helper(70, 74, 28);    // 바닥 25 → 가지 30 (5칸)
        Helper(86, 90, 51);    // 가지 48 → 기둥 꼭대기 54 (6칸)

        // 우듬지 → 갱도 위를 건너는 얼음길 (가운데 8칸 틈) → 오른쪽 바위 위 쉼터 (윗면 42)
        Plat(92, 130, 55);
        Plat(130, 144, 55);
        Plat(152, 166, 54);
        Plat(166, 171, 50);
        Plat(171, 175, 46);
        Plat(112, 120, 69);   // 숨은 구역

        // 갱도 바닥 아레나 양옆 발판
        Plat(143, 148, -35);
        Plat(162, 167, -35);
    }

    // ───────────── 3) 연출·떡밥·기믹 자리 ─────────────

    private static void PlaceStoryObjects()
    {
        MovePlayerSpawn(W(-146f, -29.5f));

        // 제단: 동굴에 새로, F_01 기존 제단은 쉼터로 옮김
        Instantiate(ShrinePath, W(-74f, 0.25f));   // 제단 피벗은 바닥보다 2.25 위
        GameObject oldShrine = GameObject.Find("Shrine");
        if (oldShrine != null) oldShrine.transform.position = W(178f, 44.25f);

        // 가람 추격: 절벽 위에서 시작, 쉼터 앞에서 끝. 얼음길 틈으로 떨어져도 끝난다.
        GameObject chase = Instantiate(GaramChasePath, W(-4f, 31f));
        if (chase != null)
        {
            chase.transform.SetParent(root, true);
            Transform end = chase.transform.Find("EndPoint");
            if (end != null) end.position = W(173f, 42f);
            Transform respawn = chase.transform.Find("RespawnPoint");
            if (respawn != null) respawn.position = W(-1f, 32.5f);
        }
        GameObject zone = new GameObject("가람 추격 끝 (갱도로 떨어짐)");
        zone.transform.SetParent(root, false);
        zone.transform.position = W(156f, 40f);
        BoxCollider2D zc = zone.AddComponent<BoxCollider2D>();
        zc.isTrigger = true;
        zc.size = new Vector2(30f, 6f);
        zone.AddComponent<GaramChaseEndZone>();

        // 동굴
        Marker("연꽃 봉오리", StoryMarker.Kind.Story, -147, -31, 2.2f, 2.2f, "깨어나는 자리");
        Marker("보주", StoryMarker.Kind.Story, -136, -31, 1, 1, "보주 만남 연출 → 깃털구름 유물 (더블점프)");
        Marker("여우 벽화", StoryMarker.Kind.Clue, -151.5f, -26, 2, 4, "꼬리 아홉 (반전 2 떡밥)");
        Marker("작은 보상", StoryMarker.Kind.Clue, -103.5f, -24, 1, 1, "선택 보상");
        Marker("그을음 웅덩이", StoryMarker.Kind.Zone, -92, -37, 68, 1.5f, "떨어지면 느려짐 · 왼쪽 계단으로");
        Marker("움직이는 뿌리 (가로)", StoryMarker.Kind.Story, -91, -29, 6, 0.6f, "가로로 오감 (기믹 예정)");
        Marker("무너지는 기둥", StoryMarker.Kind.Story, -73.5f, -31, 3, 1, "오래 서 있으면 무너짐 (기믹 예정)");
        Marker("종유석", StoryMarker.Kind.Story, -111, -19, 1, 2, "떨어짐 (기믹 예정)");
        Marker("종유석 줄", StoryMarker.Kind.Story, -37.5f, -11, 13, 2, "떨어짐 (기믹 예정)");
        Marker("움직이는 뿌리 (구덩이)", StoryMarker.Kind.Story, -38, -18, 6, 0.6f, "가로로 오감 (기믹 예정)");
        Marker("잔 두 개", StoryMarker.Kind.Clue, -67, -2, 1, 0.6f, "반전 1·3 떡밥");
        Marker("무너지는 다리", StoryMarker.Kind.Story, -47, -2, 6, 1, "더블점프 연습 (유물은 보주 제단에서 받음)");
        Marker("전망창", StoryMarker.Kind.Zone, -71, 12, 26, 16, "배경에 그을음 덮인 고을 · 당산나무 그림");
        Marker("출구 터널", StoryMarker.Kind.Story, -34, 26, 1, 6, "빛이 드는 출구");

        // F_01
        Marker("가람 첫 만남", StoryMarker.Kind.Npc, -8, 31, 1.2f, 2.4f, "첫 만남 연출 → 바로 추격 ('그 보주를 내놓아라')");
        Marker("갈림길 위 길", StoryMarker.Kind.Story, 20, 25, 1, 1, "작은 발판 사이 더블점프 (빠름)");
        Marker("그을음 웅덩이 (숲)", StoryMarker.Kind.Story, 40, 14, 5, 1, "정화하면 길이 열림 (기믹 예정)");
        Marker("금줄", StoryMarker.Kind.Clue, 66, 25, 0.4f, 6, "가람이 못 넘고 돌아감 (반전 1 떡밥)");
        Marker("뿌리 가시", StoryMarker.Kind.Story, 86, 36, 4, 0.6f, "솟았다 꺼짐 (기믹 예정)");
        Marker("뿌리 가시 2", StoryMarker.Kind.Story, 86, 48, 4, 0.6f, "솟았다 꺼짐 (기믹 예정)");
        Marker("그을음 열매", StoryMarker.Kind.Story, 90.5f, 40, 1, 1, "공중에서 베면 더블점프 회복 (협의)");
        Marker("차오르는 그을음", StoryMarker.Kind.Zone, 85, 25, 30, 5, "나무 오르는 동안 아래서 차오름 (선택)");
        Marker("추운 구간", StoryMarker.Kind.Zone, 135, 54, 70, 10, "가람만 입김 X (반전 1 떡밥) · 무너지는 얼음 가지 · 고드름");
        Marker("서천꽃밭 가장자리", StoryMarker.Kind.Clue, 116, 69, 5, 2, "숨은 구역 (더블점프로도 못 감)");
        Marker("비석", StoryMarker.Kind.Clue, 183f, 42, 1.2f, 2.2f, "여울이 멈춘 해 (반전 1 떡밥)");
        Marker("고을 지도", StoryMarker.Kind.Clue, 187f, 42, 2, 1.4f, "그을음이 처음 번진 곳 (반전 1 떡밥)");
        Marker("지름길 문", StoryMarker.Kind.Story, 138.5f, 25, 0.6f, 5, "갱도 쪽에서만 열림 (기믹 예정)");
        Marker("장승 한 쌍", StoryMarker.Kind.Npc, 180, 25, 6, 2.6f, "선택 전투 (전투 담당 협의)");
        Marker("창귀", StoryMarker.Kind.Npc, 146, -8, 1.2f, 2.4f, "'서린아…' 부름 → 숨은 벽 뒤 보상 + 매복");
        Marker("가람전 아레나", StoryMarker.Kind.Npc, 155, -40, 1.2f, 2.4f, "부서지는 기둥 2개 · 양옆 발판");
    }

    // ───────────── 만드는 도구 ─────────────

    private static Vector3 W(float x, float y)
    {
        Vector3 o = ground.CellToWorld(Vector3Int.zero);
        return new Vector3(o.x + x, o.y + y, 0f);
    }

    private static void Fill(Tilemap tm, int x0, int x1, int y0, int y1) => SetRect(tm, x0, x1, y0, y1, tm == ground ? groundTile : platformTile);
    private static void Erase(Tilemap tm, int x0, int x1, int y0, int y1) => SetRect(tm, x0, x1, y0, y1, null);

    private static void SetRect(Tilemap tm, int x0, int x1, int y0, int y1, TileBase tile)
    {
        var pos = new List<Vector3Int>();
        for (int x = Mathf.Min(x0, x1); x <= Mathf.Max(x0, x1); x++)
        for (int y = Mathf.Min(y0, y1); y <= Mathf.Max(y0, y1); y++)
            pos.Add(ToCell(tm, x, y));
        var tiles = new TileBase[pos.Count];
        for (int i = 0; i < tiles.Length; i++) tiles[i] = tile;
        tm.SetTiles(pos.ToArray(), tiles);
    }

    // 땅 타일맵 칸 좌표 → 그 타일맵의 칸 (발판 타일맵은 위치가 달라서 바꿔 준다)
    private static Vector3Int ToCell(Tilemap tm, int x, int y)
    {
        if (tm == ground) return new Vector3Int(x, y, 0);
        Vector3 center = ground.GetCellCenterWorld(new Vector3Int(x, y, 0));
        return tm.WorldToCell(center);
    }

    // 윗면이 top인 한쪽 통과 발판 (칸 x0 ~ x1-1)
    private static void Plat(int x0, int x1, int top) => SetRect(platform, x0, x1 - 1, top - 1, top - 1, platformTile);

    private static bool InPoly(Vector2 p, Vector2[] poly)
    {
        bool inside = false;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
        {
            if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                inside = !inside;
        }
        return inside;
    }

    private static GameObject Instantiate(string path, Vector3 position)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null)
        {
            Debug.LogWarning(LogTag + "프리팹이 없어요: " + path);
            return null;
        }
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.transform.position = position;
        return go;
    }

    private static void PlaceMovingPlatform(float x, float bottom, float distance)
    {
        GameObject go = Instantiate(MovingPlatformPath, W(x, bottom));
        if (go == null) return;
        go.transform.SetParent(root, true);
        MovingPlatform mp = go.GetComponent<MovingPlatform>();
        if (mp == null) return;
        SerializedObject so = new SerializedObject(mp);
        SerializedProperty d = so.FindProperty("distance");
        if (d != null) d.floatValue = distance;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // 더블점프 전 임시 발판 (한쪽 통과). "[임시] 더블점프 전 발판" 묶음을 끄면 모두 사라진다.
    private static void Helper(int x0, int x1, int top)
    {
        GameObject go = Block("임시 발판", x0, x1, top - 0.5f, top, new Color(0.45f, 0.8f, 0.75f, 0.8f), true);
        go.transform.SetParent(helpers, true);
    }

    private static GameObject Block(string name, float x0, float x1, float bottom, float top, Color color, bool oneWay)
    {
        Vector2 size = new Vector2(x1 - x0, top - bottom);
        GameObject go = new GameObject(name);
        go.transform.SetParent(root, false);
        go.transform.position = W((x0 + x1) * 0.5f, (top + bottom) * 0.5f);
        int layer = LayerMask.NameToLayer("Ground");
        if (layer >= 0) go.layer = layer;

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        sr.drawMode = SpriteDrawMode.Sliced;
        sr.size = size;
        sr.color = color;
        sr.sortingLayerName = "Ground";

        BoxCollider2D col = go.AddComponent<BoxCollider2D>();
        col.size = size;
        if (oneWay)
        {
            col.usedByEffector = true;
            PlatformEffector2D eff = go.AddComponent<PlatformEffector2D>();
            eff.useOneWay = true;
            eff.surfaceArc = 160f;
        }
        return go;
    }

    private static void Marker(string name, StoryMarker.Kind kind, float x, float y, float w, float h, string note)
    {
        GameObject go = new GameObject("[" + name + "]");
        go.transform.SetParent(root, false);
        go.transform.position = W(x, y);
        StoryMarker m = go.AddComponent<StoryMarker>();
        m.kind = kind;
        m.note = note;
        m.size = new Vector2(w, h);

        GameObject fill = new GameObject("Fill");
        fill.transform.SetParent(go.transform, false);
        fill.transform.localPosition = new Vector3(0f, h * 0.5f, 0f);
        SpriteRenderer sr = fill.AddComponent<SpriteRenderer>();
        sr.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        sr.drawMode = SpriteDrawMode.Sliced;
        sr.size = new Vector2(w, h);
        Color c = StoryMarker.ColorOf(kind);
        sr.color = kind == StoryMarker.Kind.Zone ? c : new Color(c.r, c.g, c.b, 0.45f);
        sr.sortingLayerName = "Ground";
        sr.sortingOrder = kind == StoryMarker.Kind.Zone ? -5 : 5;
    }

    // 이 씬 전용 시작 위치 (SpawnPoint 프리팹은 건드리지 않는다)
    private static void MovePlayerSpawn(Vector3 position)
    {
        SceneSpawnManager spawner = Object.FindAnyObjectByType<SceneSpawnManager>();
        if (spawner == null)
        {
            Debug.LogWarning(LogTag + "SceneSpawnManager가 없어요.");
            return;
        }
        Transform point = new GameObject("TestSpawnPoint").transform;
        point.SetParent(root, false);
        point.position = position;
        SerializedObject so = new SerializedObject(spawner);
        SerializedProperty prop = so.FindProperty("defaultSpawnPoint");
        if (prop == null) return;
        prop.objectReferenceValue = point;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // 동굴(왼쪽)과 당산나무 위쪽까지 카메라가 갈 수 있게 경계를 넓힌다
    private static void FitCameraBounds()
    {
        GameObject bounds = new GameObject("TestCameraBounds");
        bounds.transform.SetParent(root, false);
        PolygonCollider2D poly = bounds.AddComponent<PolygonCollider2D>();
        poly.isTrigger = true;
        Vector3 a = W(-158f, -46f), b = W(216f, 80f);
        poly.SetPath(0, new[] { new Vector2(a.x, a.y), new Vector2(b.x, a.y), new Vector2(b.x, b.y), new Vector2(a.x, b.y) });

        foreach (CinemachineConfiner2D confiner in Object.FindObjectsByType<CinemachineConfiner2D>(FindObjectsInactive.Include))
        {
            SerializedObject so = new SerializedObject(confiner);
            SerializedProperty shape = so.FindProperty("BoundingShape2D");
            if (shape == null) continue;
            shape.objectReferenceValue = poly;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
