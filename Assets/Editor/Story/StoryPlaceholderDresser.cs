using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// 임시 그림 묶음(Yeouljan_Placeholders)을 테스트 맵에 놓는다. 배치 표: Claude Doc "여울잔 1막 맵 설정 · 오브젝트 목록".
///   층: 맨 뒤 = 구역 배경(카메라를 천천히 따라옴, 10칸에 약 1.4칸) / 뒤 = 어둡게 · 시차 조금 / 중간 = 플레이 층 / 앞 = 검은 실루엣
///   구역 배경은 구역(분위기 구역 또는 사각형 범위)이 바뀌면 서서히 바뀐다. 배경 아래 약 1/3은 땅에 가려지는 자리.
/// 씬은 그림 파일을 직접 참조한다 → 미드저니 그림을 같은 이름으로 덮어쓰면 바로 바뀐다 (크기는 FitToCells가 칸 단위로 유지).
/// 게임플레이 판정 · 콜라이더 · 지형 타일은 건드리지 않는다.
/// 다시 돌리면 [임시 그림 배치] 묶음을 새로 만들되, 손으로 옮기거나 지운 물건은 그대로 둔다.
/// </summary>
public static class StoryPlaceholderDresser
{
    private const string RootName = "[임시 그림 배치]";
    private const string LogTag = "[임시 그림 배치] ";
    private const string F01Path = "Assets/Scenes/Test/Test_F01_Story.unity";
    private const string UnlitMat = "Assets/Materials/Lighting/M_Mood_Alpha.mat";
    private const string MoodDir = "Assets/Settings/Mood";
    private const string OilLamp = "Assets/Prefabs/Lighting/Lights/Light_OilLamp.prefab";

    public enum Layer { Back, Mid, Front }

    private static readonly Color BackTint = new Color(0.66f, 0.72f, 0.76f);
    private static readonly Color FrontTint = new Color(0.04f, 0.05f, 0.06f, 0.96f);
    // 시차는 먼 배경(BG_*_Far)과 먼 · 중간 폭포에만. 뒤 · 중간(플레이) 층 물건은 고정, 앞 장식만 아주 약하게
    private const float BackFollow = 0f, FrontFollow = -0.04f;
    public const float BgFollowX = 0.86f, BgFollowY = 0.92f;   // 카메라가 10칸 가면 배경은 화면에서 약 1.4칸 움직인다
    private const int OrderBg = 35, OrderArea = 36, OrderBack = 55;

    private static Tilemap ground;
    private static Transform root;
    private static Material unlit;
    private static int groundLayer, groundOrder;
    private static readonly List<string> missing = new List<string>();
    private static readonly List<string> notes = new List<string>();

    // ───────────── 메뉴 ─────────────

    [MenuItem("Project Lx/Story/임시 그림 배치/F01 튜토리얼 + 맵1")]
    private static void MenuF01() => RunF01();

    [MenuItem("Project Lx/Story/임시 그림 배치/맵10 이무기")]
    private static void MenuMap10() => RunMap10();

    public static bool RunF01() => Run(F01Path, DressF01);
    public static bool RunMap10() => Run(ImugiMapBuilder.ScenePath, DressMap10);

    /// <summary>마지막 실행에서 그림이 없어 건너뛴 이름과 메모 (보고용)</summary>
    public static string Report() =>
        "없는 그림: " + (missing.Count == 0 ? "없음" : string.Join(", ", missing)) + "\n" + string.Join("\n", notes);

    private static bool Run(string path, System.Action body)
    {
        if (EditorApplication.isPlaying) return false;
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != path)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
            scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        }
        if (!FindGround(scene)) return false;
        StoryArtImportRule.ReimportAll();
        unlit = AssetDatabase.LoadAssetAtPath<Material>(UnlitMat);
        missing.Clear();
        notes.Clear();

        var edits = new HandEdits();
        foreach (GameObject go in scene.GetRootGameObjects())
            if (go.name == RootName) { ReadHandEdits(go.transform, edits); Object.DestroyImmediate(go); }
        root = new GameObject(RootName).transform;

        body();

        StampPieces(edits);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log(LogTag + scene.name + " 배치를 마쳤어요.\n" + Report());
        return true;
    }

    // ───────────── F01: 튜토리얼 + 맵1 ─────────────

    private static void DressF01()
    {
        // 맨 뒤: 구역 배경 (예전 화면 고정 배경 묶음은 끈다)
        foreach (GameObject go in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (go.name != "[월드 꾸미기]") continue;
            Transform old = go.transform.Find("배경 (구역별)");
            if (old != null && old.gameObject.activeSelf)
            {
                old.gameObject.SetActive(false);
                notes.Add("[월드 꾸미기]/배경 (구역별)(화면 고정 배경)은 껐어요. 시차 배경은 [임시 그림 배치]/배경에 새로 만들었어요.");
            }
        }
        Transform bg = Group("배경 (구역별 · 시차)");
        MoodBg(bg, "동굴 (튜토리얼)", "BG_Cave_Far", null, "Cave", -160, -48, -24, 36, Color.white);
        AreaBg(bg, "석굴 사당", "BG_Shrine_Far", -84, -8, -26, 30, Color.white);
        MoodBg(bg, "절벽 마을 (신목 고을)", "BG_Forest_Far", null, "Forest", -24, -10, 112, 60, Color.white);
        MoodBg(bg, "쉼터 (고을 어귀 사당)", "BG_Rest_Far", null, "Rest", 160, 25, 200, 60, new Color(0.82f, 0.82f, 0.88f));
        MoodBg(bg, "신목 (당산나무 윗가지)", "BG_Sinmok_Far", null, "Cold", 100, 47, 176, 100, Color.white);
        MoodBg(bg, "신당 땅굴", "BG_ShindangTunnel_Far", "BG_Mine_Far", "Mine", 110, -48, 176, 30, Color.white);
        AreaBg(bg, "흡수의 방", "BG_AbsorbHall_Far", 146, -46, 178, -22, Color.white);
        AreaBg(bg, "신당 정문", "BG_ShindangGate_Far", 56, 20, 86, 40, Color.white);
        AreaBg(bg, "서천꽃밭 가장자리", "BG_Seocheon_Far", 104, 62, 128, 84, Color.white);

        // 튜토리얼 · 깨어나는 방 (연꽃 봉오리 · 보주 제단 · 여우 벽화 · 이끼 바위는 이미 있음)
        Transform z = Group("튜토리얼 · 깨어나는 방");
        Hang(z, "Obj_Cave_HangingRoots", -152f, -26f, 5f, Layer.Front, false);
        Hang(z, "Obj_Cave_HangingRoots", -139f, -26f, 5f, Layer.Front, true);
        Hang(z, "Obj_Cave_FoxCharms_A", -144f, -26f, 2.2f, Layer.Mid, false);
        Hang(z, "Obj_Cave_FoxCharms_A", -132f, -26f, 1.8f, Layer.Mid, true);
        Put(z, "Obj_Cave_GlowMushroom_A", Floor(-149.5f, -31f), 1.1f, Layer.Mid);
        Put(z, "Obj_Cave_GlowMushroom_A", Floor(-131f, -31f), 0.9f, Layer.Mid, true);

        // 튜토리얼 · 기둥 건너기 (그을음 웅덩이 · 종유석 · 뿌리 아치는 이미 있음)
        z = Group("튜토리얼 · 기둥 건너기");
        int caps = 0;
        foreach (Vector4 t in Tops(-127, -85, -35, -18))
        {
            if (t.z > 5f || caps >= 4) continue;
            // 기둥 윗면 그림 테두리를 덮도록 조금 내려서 땅 그림보다 앞에 그린다
            GameObject cap = Put(z, "Obj_Cave_MossCap", W(t.x, t.y) + Vector3.down * 0.75f, 1f, Layer.Mid, caps % 2 == 1, null, "바위 기둥 이끼 덮개");
            if (cap != null) cap.GetComponentInChildren<SpriteRenderer>().sortingOrder = groundOrder + 1;
            caps++;
        }
        if (caps < 4) notes.Add($"기둥 건너기: 기둥 윗면을 {caps}개만 찾아서 이끼 덮개를 {caps}개 놓았어요 (문서 4개).");
        Put(z, "Obj_Common_FernBush", Floor(-120f, -37f), 1.5f, Layer.Mid);
        Put(z, "Obj_Common_FernBush", Floor(-99f, -37f), 1.5f, Layer.Front, true);
        Put(z, "Obj_Common_FernBush", Floor(-90f, -37f), 1.3f, Layer.Mid);
        Put(z, "Obj_Cave_DripLedge_A", Floor(-106f, -37f), 1.5f, Layer.Mid);
        Put(z, "Obj_Cave_GlowMushroom_A", Floor(-114f, -37f), 1f, Layer.Mid);

        // 튜토리얼 · 첫 오르막
        z = Group("튜토리얼 · 첫 오르막");
        // 지금 지형의 오르막 = 기둥 건너기 끝에서 석굴 사당 쪽으로 오르는 비탈 (칸 x -55 ~ -35)
        Put(z, "Obj_Cave_RubbleSteps", Floor(-50f, -26f, 6), 2f, Layer.Mid);
        Put(z, "Obj_Cave_RubbleSteps", Floor(-41f, -24f, 6), 2f, Layer.Mid, true);

        // 튜토리얼 · 석굴 사당 (감실 2 · 돌 등잔 2 · 잔 두 개는 이미 있음 → 감실 2개를 더해 4개)
        z = Group("튜토리얼 · 석굴 사당");
        Sprite realNiche = StoryArtImportRule.LoadObject("Obj_Shrine_Niche_A");
        string niche = realNiche != null ? "Obj_Shrine_Niche_A" : "Obj_Shrine_Niche";
        Put(z, niche, Floor(-61f, -2f), 3f, Layer.Back, false, null, "감실 + 석상");
        Put(z, niche, W(-57f, -2f), 3f, Layer.Back, true, null, "감실 + 석상");   // 사당 오른쪽 벽 (아래는 다리 구덩이)
        Put(z, "Obj_Cave_SilkCushion_A", Floor(-69.5f, -2f), 1f, Layer.Mid);
        Put(z, "Obj_Cave_OfferingBowls_A", Floor(-73.5f, -2f), 0.8f, Layer.Mid);

        // 튜토리얼 · 전망창: 창밖 고을(Window_View, 이미 있음)을 바위 틈 테두리로 둘러싼다
        z = Group("튜토리얼 · 전망창");
        GameObject frame = Put(z, "Obj_Shrine_WindowFrame", W(-70f, 20f) + Vector3.down * 8f, 16f, Layer.Front, false, null, "바위 틈 창 테두리");
        if (frame != null) Object.DestroyImmediate(frame.GetComponentInChildren<ParallaxPoint>());   // 창밖 그림과 딱 맞게 시차 없음

        // 튜토리얼 · 출구 터널
        z = Group("튜토리얼 · 출구 터널");
        Hang(z, "Obj_Cave_RootCurtain", -33f, 27.5f, 4f, Layer.Front, false);   // 길 위 천장에서
        notes.Add("출구 터널 빛 기둥(3×8)은 그림이 아니라 게임 효과라서 놓지 않았어요 (이미 있는 출구 빛 그대로).");

        // 튜토리얼 · 가람 첫 만남 절벽
        z = Group("튜토리얼 · 가람 첫 만남 절벽");
        Put(z, "Obj_Cliff_CrackedEdge", Floor(2f, 31f, 8) + Vector3.down * 0.2f, 3f, Layer.Mid);   // 절벽 끝 바로 앞
        notes.Add("가람 첫 만남 절벽의 풀(Grass_Tuft)은 이미 흩뿌린 풀(Temp/Grass_Tuft)이 있어서 더 놓지 않았어요.");

        // 맵1 · 쉼터 (지금 지형에서는 맵 끝 '고을 어귀 사당'. 석등 · 비석 · 고을 지도는 이미 있음)
        z = Group("맵1 · 쉼터");
        Put(z, "Obj_Gate_Jangseung", Floor(179.2f, 25f, 8), 3f, Layer.Mid, false, null, "장승 (천하대장군)");
        Put(z, "Obj_Gate_Jangseung", Floor(181.8f, 25f, 8), 3f, Layer.Mid, true, null, "장승 (지하여장군)");
        notes.Add("쉼터: 문서는 맵1 처음이지만 지금 지형에서는 맵 끝 '고을 어귀 사당'(x 170~195)이라 거기에 놓았어요. 장승은 [장승 한 쌍] 표시(조금 아래 층) 자리예요.");

        // 맵1 · 절벽 마을 (축대 돌담 3개는 이미 있음)
        z = Group("맵1 · 절벽 마을");
        Put(z, "Obj_Village_Sotdae", Floor(9f, 20f, 10), 5f, Layer.Back);
        Put(z, "Obj_Village_Sotdae", Floor(12.5f, 20f, 10), 4.4f, Layer.Back, true);
        Put(z, "Obj_Village_RoofEdge", Floor(18f, 17f, 10) + Vector3.down * 0.9f, 2f, Layer.Back);   // 절벽 아래 집 지붕이 땅 너머로 보이게
        Put(z, "Obj_Village_RoofEdge", Floor(52f, 20f, 10) + Vector3.down * 0.9f, 2f, Layer.Back, true);   // 절벽 아래 집 지붕이 땅 너머로 보이게
        Put(z, "Obj_Village_RoofEdge", Floor(79f, 25f, 10) + Vector3.down * 0.9f, 2f, Layer.Back);   // 절벽 아래 집 지붕이 땅 너머로 보이게
        Put(z, "Obj_Village_Jars", Floor(28f, 17f, 10), 1.5f, Layer.Mid);
        Put(z, "Obj_Village_Jars", Floor(62f, 22f, 10), 1.5f, Layer.Mid, true);
        Put(z, "Obj_Village_SootBush", Floor(37.5f, 14f, 8), 2f, Layer.Mid);
        Put(z, "Obj_Village_SootBush", Floor(44.5f, 14f, 8), 2f, Layer.Mid, true);
        Put(z, "Obj_Village_SootBush", Floor(83f, 25f, 8), 2f, Layer.Mid);
        Put(z, "Obj_Forest_StoneCairn_A", Floor(22f, 17f, 10), 1.5f, Layer.Mid, false, null, "돌탑");
        Put(z, "Obj_Forest_StoneCairn_A", Floor(58f, 20f, 10), 1.5f, Layer.Mid, true, null, "돌탑");
        Put(z, "Obj_Forest_BrokenTiles_A", Floor(33f, 17f, 10), 1.5f, Layer.Mid, false, null, "무너진 기와 더미");
        Put(z, "Obj_Forest_BrokenTiles_A", Floor(75.5f, 25f, 10), 1.5f, Layer.Mid, true, null, "무너진 기와 더미");

        // 맵1 · 신당 입구 (금줄 바로 뒤)
        z = Group("맵1 · 신당 입구");
        Put(z, "Obj_Shindang_Gate_A", Floor(69.5f, 25f, 8), 4f, Layer.Mid, false, null, "신당 건물 입구 (금줄)");
        notes.Add("신당 입구: 지금 지형에는 신당 건물 자리가 따로 없어서 [금줄] 표시 바로 뒤에 놓았어요.");
        // 금줄로 묶인 닫힌 정문 문짝: 신당 건물 앞에 세운다 (건물 그림은 그대로)
        GameObject door = Put(z, "Obj_Shindang_GateDoor_A", Floor(69.5f, 25f, 8), 3.2f, Layer.Mid, false, null, "닫힌 신당 정문 (문짝)");
        if (door != null) door.transform.position += Vector3.back * 0.1f;   // 같은 층에서 건물보다 앞에 그린다

        // 맵1 · 신당 땅굴 (지금 지형의 '그을음 갱도'. 땅굴 버팀목 7개는 이미 있음)
        z = Group("맵1 · 신당 땅굴");
        // 지금 지형의 갱도는 세로로 긴 굴(칸 x 142~170, y -40~24)이라 벽을 따라 위아래로 나눠 놓는다
        Vector2[] talisman = { new Vector2(145f, -40f), new Vector2(166f, -40f), new Vector2(145.5f, -6f), new Vector2(165.5f, 10f) };
        for (int i = 0; i < talisman.Length; i++)
            Put(z, "Obj_Shindang_TalismanWall_A", W(talisman[i].x, talisman[i].y), 4f, Layer.Back, i % 2 == 1, null, "부적 붙은 흙벽");
        Vector2[] lamps = { new Vector2(149f, -37f), new Vector2(163.5f, -37f), new Vector2(149f, -3f), new Vector2(163.5f, 14f) };
        for (int i = 0; i < lamps.Length; i++)
        {
            GameObject lamp = Put(z, "Obj_Mine_WallLamp", W(lamps[i].x, lamps[i].y), 1f, Layer.Mid, i % 2 == 1, null, "벽걸이 등잔");
            if (lamp != null) RedLight(lamp.transform, Vector3.up * 0.6f);
        }
        Put(z, "Obj_Mine_CrackedWall", W(143f, -12f), 4f, Layer.Mid, false, null, "숨은 벽 (금 간 바위)");   // [창귀] 표시 옆 왼쪽 벽
        notes.Add("신당 땅굴: 지금 지형의 '그을음 갱도'(x 110~176)를 신당 땅굴로 썼어요. 숨은 벽은 [창귀] 표시 자리예요.");

        // 맵1 · 흡수의 방 (땅굴 끝 넓은 굴 = 지금 [가람전 아레나] 표시가 있는 굴)
        z = Group("맵1 · 흡수의 방");
        // 위가 높게 트인 굴이라 천장 대신 위에서 내려온 뿌리에 매달린 높이로 띄운다
        Put(z, "Obj_Shindang_RootCocoon_A", W(152f, -34.5f), 4f, Layer.Mid, false, null, "뿌리 고치");
        Put(z, "Obj_Shindang_RootCocoon_A", W(156.5f, -33.5f), 4.4f, Layer.Mid, true, null, "뿌리 고치");
        Put(z, "Obj_Shindang_RootCocoon_A", W(161f, -34.8f), 3.8f, Layer.Mid, false, null, "뿌리 고치");
        notes.Add("흡수의 방: 땅굴 끝 넓은 굴이 지금은 [가람전 아레나] 표시 자리라서 그 굴에 뿌리 고치와 배경을 놓았어요. 무릎 꿇은 신도(캐릭터 그림)는 그림이 없어 빼 두었어요.");

        // 맵1 · 숨은 구역 (서천꽃밭 가장자리. 빛나는 꽃 군락은 이미 있음)
        z = Group("맵1 · 숨은 구역");
        Put(z, "Obj_Flower_BrokenStalk_A", W(120.5f, 69f), 3f, Layer.Mid, false, null, "꺾인 꽃대");   // 땅 타일 없는 자리 (서천꽃과 같은 높이)
    }

    // ───────────── 맵10: 수문 물레터 · 이무기 아레나 ─────────────

    private static void DressMap10()
    {
        // 맨 뒤: 맵 만들기가 놓은 배경 두 장을 시차 배경으로 (아레나 배경은 물 비침이 참조하고 있어서 그 자리에서 바꾼다)
        foreach (SpriteRenderer sr in Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include))
        {
            if (sr.name == "먼 층 (수문 물레터)")
            {
                Sprite way = StoryArtImportRule.Load("BG_Waterway_Far");
                if (way != null) { Undo.RecordObject(sr, "배경"); sr.sprite = way; sr.color = Color.white; }
                else Missing("BG_Waterway_Far");
                SetParallax(sr, 2, -8, 126, 32);
            }
            else if (sr.name == "먼 층" && sr.transform.parent != null && sr.transform.parent.name == "아레나 배경 (연꽃 못)")
            {
                // 아레나는 바닥에 섰을 때 그림 아래쪽 연꽃 줄이 수면 바로 위에 오도록 맞춘 높이를 그대로 쓴다 (위아래 0.75)
                // 아레나 배경은 월드에 고정 (시차 없음). 카메라가 아레나 가운데에 멈추면 그림 전체가 한 화면에 보인다
                SetParallax(sr, 141, -6, 216, 30);
                ArenaLock(sr);
            }
        }

        const float Canal = -6f, Arena = -3f;   // 수면 (칸)

        // 잔잔한 물: 물속 빛 무늬 · 빛줄기 · 일렁임을 줄이고, 파장은 얇고 멀리 · 겹치면 천천히 투명하게
        foreach (WaterSurface w in Object.FindObjectsByType<WaterSurface>(FindObjectsInactive.Include))
        {
            Undo.RecordObject(w, "잔잔한 물");
            w.caustic = 0.08f; w.shaft = 0.03f; w.idleAmplitude = 0.004f;
            w.Rebuild();
            WaterReflections refl = w.GetComponent<WaterReflections>();
            if (refl != null)
            {
                Undo.RecordObject(refl, "잔잔한 비침");
                refl.wave = 0.0015f;
                refl.alwaysReflect = new SpriteRenderer[0];   // 아레나 배경은 화면에 고정 → 그림 속 비침을 그대로 쓴다 (겹쳐 비추지 않음)
            }
            WaterFx fx = w.GetComponent<WaterFx>();
            if (fx != null) { Undo.RecordObject(fx, "파장"); fx.ringWidth = new Vector2(0.06f, 0.025f); fx.spread = 1.7f; fx.overlapFade = 0.7f; fx.glintsPerUnit = 0.15f; }
        }
        // 아레나 가운데 큰 연꽃 아래의 밝은 빛 덩어리(물안개 효과)를 옅게
        foreach (SpriteRenderer sr in Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include))
            if (sr.name == "물안개 · 아레나") { Undo.RecordObject(sr, "물안개"); sr.color = new Color(0.75f, 0.95f, 0.95f, 0.07f); }

        // 입구
        Transform z = Group("맵10 · 입구");
        Put(z, "Obj_Waterway_Pine", Floor(4f, 0f), 7f, Layer.Back);
        Put(z, "Obj_Waterway_Pine", Floor(27f, 0f), 6f, Layer.Back, true);
        Put(z, "Obj_Waterway_Pine", Floor(19f, 0f), 8f, Layer.Front);
        Put(z, "Obj_Waterway_Reeds", Floor(24f, 0f), 1.2f, Layer.Mid);
        Put(z, "Obj_Waterway_Reeds", Floor(29f, 0f), 1f, Layer.Mid, true);
        Put(z, "Obj_Waterway_SootWall_A", Floor(11f, 16f, 10), 4f, Layer.Mid, false, null, "그을음 벽");

        // 수로: 원근 폭포 (먼 층 작고 흐리게 · 중간 · 가까운 층 크고 진하게) · 디딤돌 · 물가 풀
        z = Group("맵10 · 수로");
        // 원근 폭포 (코드로 그림): 천장 밑면에서 수면까지. 먼 층은 가늘고 흐리게, 가까운 층은 넓고 진하게
        Fall(z, 40f, Canal, 1.4f, 0.45f, 0.22f, Layer.Back, "폭포 (먼 층)");
        Fall(z, 73f, Canal, 1.4f, 0.45f, 0.22f, Layer.Back, "폭포 (먼 층)");
        Fall(z, 57f, Canal, 2.4f, 0.7f, 0.12f, Layer.Back, "폭포 (중간 층)");
        Fall(z, 88f, Canal, 2.4f, 0.7f, 0.12f, Layer.Back, "폭포 (중간 층)");
        Fall(z, 34f, Canal, 4f, 0.95f, 0f, Layer.Mid, "폭포 (가까운 층)");
        Put(z, "Obj_Waterway_CascadeRocks", W(31.5f, Canal) + Vector3.down * 0.2f, 1.5f, Layer.Mid, false, null, "디딤돌");
        Put(z, "Obj_Waterway_CascadeRocks", W(92f, Canal) + Vector3.down * 0.2f, 1.5f, Layer.Mid, true, null, "나가는 계단");
        Put(z, "Obj_Waterway_Reeds", W(45f, Canal), 1.2f, Layer.Mid);
        Put(z, "Obj_Waterway_Reeds", W(85.5f, Canal), 1.2f, Layer.Front, true);
        // 물레방아 발판 3곳: 표시 자리 = 바퀴 꼭대기 근처. 지름 8칸이라 바퀴 아래가 수면에 살짝 잠긴다
        float[,] wheels = { { 50.5f, 1f }, { 64.5f, 2f }, { 78.5f, 1f } };
        for (int i = 0; i < wheels.GetLength(0); i++)
            WaterWheel(z, W(wheels[i, 0], wheels[i, 1] - 3.5f), 8f, Layer.Mid, i % 2 == 0 ? -24f : -20f, null, "물레방아 발판 " + (i + 1));
        // 나무 물길: 입구 언덕에서 수로를 건너 첫 물레방아 꼭대기 왼쪽으로 물을 댄다 (다리는 물에 잠김)
        Vector3 axle1 = W(50.5f, 1f - 3.5f);
        Flume(z, axle1 + new Vector3(-2f, 4f * 0.87f + 0.4f, 0f), W(0f, Canal).y, "나무 물길 (홈통)");
        notes.Add("나무 물길: 물 끝(주둥이)을 첫 물레방아 꼭대기 왼쪽 위에 맞추고 다리 끝을 수면에 맞췄더니 길이가 약 35칸이 됐어요(입구 언덕부터 수로를 건넘). 떨어지는 물줄기 효과는 아직 없어요.");

        // 수문
        z = Group("맵10 · 수문");
        // 수문 = 지금 지형의 가운데 벽(칸 x 108~110, 높이 22칸, 넘어가야 하는 판정 벽).
        // 벽 그림이 검은 기둥처럼 보여서, 그 위를 넘쳐흐르는 물줄기로 덮고 수문을 그 앞에 그린다 (판정 · 타일은 그대로)
        {
            var go = new GameObject("수문 넘치는 물 (벽 가림)");
            go.transform.SetParent(z, false);
            go.transform.position = W(109f, 22f);
            var pic = new GameObject("그림");
            pic.transform.SetParent(go.transform, false);
            pic.AddComponent<MeshFilter>();
            pic.AddComponent<MeshRenderer>();
            Waterfall f = pic.AddComponent<Waterfall>();
            f.width = 3.4f; f.height = 22f; f.alpha = 1f; f.speed = 4f;
            f.bodyColor = new Color(0.5f, 0.86f, 0.86f, 0.82f);
            f.sortingLayer = SortingLayer.IDToName(groundLayer);
            f.sortingOrder = groundOrder + 1;
            f.ripples = false;
        }
        GameObject gate = Put(z, "Obj_Waterway_SluiceGate", W(109.5f, 0f), 8f, Layer.Mid, false, null, "수문");
        if (gate != null) gate.GetComponentInChildren<SpriteRenderer>().sortingOrder = groundOrder + 2;
        Put(z, "Obj_Waterway_Lever", Floor(109.5f, 22f, 4), 1.5f, Layer.Mid, false, null, "수문 레버");
        Put(z, "Obj_Waterway_Pavilion", W(101f, 22f), 4f, Layer.Back, false, null, "신선 정자");   // 수문 왼쪽 세로 굴 뒤, 멀리 절벽 위처럼
        Put(z, "Obj_Waterway_Pine", Floor(121f, 0f, 4), 6f, Layer.Back, true);

        // 큰 물레방아 (배경): 수문 뒤
        WaterWheel(z, W(117f, 18f), 12f, Layer.Back, -10f, BackTint, "큰 물레방아 (배경)");

        // 이무기 아레나 (거대한 연꽃은 맵 만들기가 놓은 것 그대로)
        z = Group("맵10 · 이무기 아레나");
        Put(z, "Obj_Imugi_SerpentPillar", W(145.5f, Arena), 8f, Layer.Back, false, null, "뱀 기둥 (왼쪽)");
        Put(z, "Obj_Imugi_SerpentPillar", W(210.5f, Arena), 8f, Layer.Back, true, null, "뱀 기둥 (오른쪽)");
        float[] leaves = { 150f, 171f, 186f, 203f };
        for (int i = 0; i < leaves.Length; i++)
            Put(z, "Obj_Waterway_GiantLeaf", W(leaves[i], Arena), 7f + (i % 2) * 1.5f, Layer.Back, i % 2 == 1, null, "큰 연잎");
        Fall(z, 158f, Arena, 1.6f, 0.45f, 0.22f, Layer.Back, "폭포 (먼 층)");
        Fall(z, 197f, Arena, 1.6f, 0.45f, 0.22f, Layer.Back, "폭포 (먼 층)");
        Fall(z, 183.5f, Arena, 3.2f, 0.8f, 0.1f, Layer.Back, "폭포 (중간 층)");
        float[] pads = { 160f, 175f, 192f };
        foreach (float x in pads) Put(z, "Obj_Waterway_LotusPad", W(x, Arena) + Vector3.down * 0.25f, 0.8f, Layer.Mid, false, null, "연잎 발판");
        // 물가 연꽃 줄: 작은 핀 꽃과 봉오리를 섞어 수면 위에 줄지어 (거대한 연꽃 앞, 물에 비친다)
        var rng = new System.Random(10);
        int k = 0;
        for (float x = 146f; x < 213f; x += 4.2f + (float)rng.NextDouble() * 2.2f, k++)
        {
            bool budK = k % 3 != 1;
            float h = budK ? 1.6f + (float)rng.NextDouble() * 1.2f : 2.4f + (float)rng.NextDouble() * 1.2f;
            GameObject f = Put(z, budK ? "Obj_Cave_Lotus_Closed" : "Obj_Cave_Lotus_Open", W(x, Arena) + Vector3.down * 0.15f, h, Layer.Mid, rng.Next(2) == 0, budK ? new Color(0.85f, 0.72f, 0.8f) : new Color(1f, 0.9f, 0.95f), budK ? "연꽃 봉오리" : "작은 연꽃");
            if (f != null) f.GetComponentInChildren<SpriteRenderer>().gameObject.AddComponent<LotusSway>().angle = 2f;
        }
        ImugiMapBuilder.RedressGiantLotuses();

        // 물 구역: 카메라를 1.2칸 내려 수면이 화면 위에서 약 70% 높이에 오게 (화면에 물이 더 보이게)
        Zone(z, "카메라 · 아레나 물", 139f, -8f, 216f, 30f, -1.2f);
        Zone(z, "카메라 · 수로 물", 30f, -10f, 95f, 14f, -1.2f);

        // 큰 연잎 = 한쪽 발판: 잎 윗면(그림 위 10% 아래)에 얇은 판정
        foreach (Transform t in z)
        {
            if (t.name != "큰 연잎") continue;
            SpriteRenderer leaf = t.GetComponentInChildren<SpriteRenderer>();
            Bounds b = leaf.bounds;
            var p = new GameObject("발판 (잎 윗면)");
            p.transform.SetParent(t, false);
            p.transform.position = new Vector3(b.center.x, b.max.y - b.size.y * 0.1f, 0f);
            p.layer = LayerMask.NameToLayer("Ground");
            var box = p.AddComponent<BoxCollider2D>();
            box.size = new Vector2(b.size.x * 0.75f, 0.3f);
            box.offset = new Vector2(0f, -0.15f);
            box.usedByEffector = true;
            var eff = p.AddComponent<PlatformEffector2D>();
            eff.useOneWay = true;
            eff.surfaceArc = 160f;
        }

        // 연꽃 못에 꽃잎이 천천히 내린다
        Petals(z, W(178f, 24f), 76f);

        Put(z, "Obj_Imugi_ShedSkin", W(199f, Arena) + Vector3.down * 0.1f, 1.6f, Layer.Mid, false, null, "이무기 허물 (관찰 포인트 후보)");
        Put(z, "Obj_Waterway_Reeds", W(213f, Arena), 1.4f, Layer.Front, true);
        notes.Add("이무기 탭에는 맵10 배치 표(개수·크기)가 없어서 크기와 개수는 제가 정했어요: 뱀 기둥 8칸×2, 큰 연잎 7~8.5칸×4, 연잎 발판 3칸 너비×3, 폭포 원근 3층.");
    }

    // 물레방아 = 바퀴(뒤, 돎) + 기둥과 축 덮개(앞, 고정). 두 그림 모두 축이 가운데라 같은 자리에 겹치면 축이 맞는다
    private static void WaterWheel(Transform zone, Vector3 axle, float diameter, Layer layer, float speed, Color? tint, string label)
    {
        float h = diameter * 320f / 316f;   // 그림 칸(320px) 안에 바퀴가 316px
        GameObject wheel = Put(zone, "Obj_Waterway_WaterWheel_Wheel", axle, h, layer, false, tint, label + " · 바퀴");
        Put(zone, "Obj_Waterway_WaterWheel_Post", axle, h, layer, false, tint, label + " · 기둥");
        if (wheel == null) return;
        SpriteRenderer sr = wheel.GetComponentInChildren<SpriteRenderer>();
        sr.sortingOrder -= 1;
        if (layer != Layer.Mid) { sr.gameObject.AddComponent<WheelSpin>().degreesPerSecond = speed; return; }

        // 플레이 층 물레방아: 날개 끝 5곳에 수평 발판 (바퀴 · 기둥 그림에는 충돌체 없음)
        WaterWheelPlatforms rig = wheel.AddComponent<WaterWheelPlatforms>();
        rig.wheel = sr.transform;
        rig.radius = diameter * 0.5f - 0.1f;
        rig.degreesPerSecond = speed;
        Sprite plank = StoryArtImportRule.Load("Plank_Tile");
        for (int i = 0; i < 5; i++)
        {
            var p = new GameObject("발판 " + (i + 1));
            p.transform.SetParent(wheel.transform, false);
            p.layer = LayerMask.NameToLayer("Ground");
            var psr = p.AddComponent<SpriteRenderer>();
            if (plank != null) { psr.sprite = plank; psr.drawMode = SpriteDrawMode.Tiled; psr.size = new Vector2(rig.plankSize.x, plank.bounds.size.y); }
            psr.sortingLayerID = groundLayer;
            psr.sortingOrder = groundOrder + 1;
            var rb = p.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            var box = p.AddComponent<BoxCollider2D>();
            box.size = rig.plankSize;
            box.offset = new Vector2(0f, -rig.plankSize.y * 0.5f);   // 자리 = 발판 윗면
            box.usedByEffector = true;
            var eff = p.AddComponent<PlatformEffector2D>();
            eff.useOneWay = true;
            eff.surfaceArc = 160f;
            rig.planks.Add(p.transform);
        }
    }

    // 나무 물길: 오른쪽 끝 주둥이(그림 높이의 62.5%, 가운데에서 너비의 45% 오른쪽)를 spout에, 다리 끝을 legBottomY에 맞춘다
    private static void Flume(Transform zone, Vector3 spout, float legBottomY, string label)
    {
        Sprite s = StoryArtImportRule.LoadObject("Obj_Waterway_Flume_A");
        if (s == null) { Missing("Obj_Waterway_Flume_A"); return; }
        float h = Mathf.Max(2f, (spout.y - legBottomY) / 0.625f);
        float w = h * s.bounds.size.x / s.bounds.size.y;
        Vector3 bottom = new Vector3(spout.x - 0.452f * w, legBottomY, 0f);
        Put(zone, "Obj_Waterway_Flume_A", bottom, h, Layer.Mid, false, null, label);
    }

    // 코드로 그리는 폭포: (x, 수면)에서 위로 천장 밑면을 찾아 그 사이를 채운다. 아레나처럼 높이 트인 곳은 최대 34칸
    private static void Fall(Transform zone, float x, float surfaceY, float width, float alpha, float follow, Layer layer, string label)
    {
        int cx = Mathf.FloorToInt(x), y0 = Mathf.CeilToInt(surfaceY);
        float top = surfaceY + 34f;
        int y1 = y0;
        while (y1 < y0 + 30 && Has(cx, y1)) y1++;   // 수면 자리에 기둥이 있으면 기둥 위부터 (폭포는 기둥 뒤로 떨어진다)
        for (int y = y1; y < y0 + 40; y++) if (Has(cx, y)) { top = y; break; }
        var go = new GameObject(label);
        go.transform.SetParent(zone, false);
        go.transform.position = W(x, top);
        var pic = new GameObject("그림");
        pic.transform.SetParent(go.transform, false);
        pic.AddComponent<MeshFilter>();
        pic.AddComponent<MeshRenderer>();
        Waterfall f = pic.AddComponent<Waterfall>();
        f.width = width;
        f.height = top - surfaceY;
        f.alpha = alpha;
        f.speed = Mathf.Lerp(3f, 6f, alpha);
        if (layer == Layer.Back) { f.sortingLayer = "BackGround"; f.sortingOrder = OrderBack + (alpha > 0.6f ? 1 : 0); }
        else { f.sortingLayer = SortingLayer.IDToName(groundLayer); f.sortingOrder = groundOrder - 1; }
        f.ripples = layer == Layer.Mid;
        if (follow > 0f) Follow(pic, follow);
    }

    // 꽃잎 내림: center 위에서 width칸 너비로 천천히 흩날리며 떨어진다
    private static void Petals(Transform zone, Vector3 center, float width)
    {
        const string MatPath = "Assets/Materials/World/M_LotusPetal.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Sprites/Default"));
            AssetDatabase.CreateAsset(mat, MatPath);
        }
        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(StoryArtImportRule.ObjectFolder + "FX_LotusPetal.png");
        if (tex == null) { Missing("FX_LotusPetal"); return; }
        mat.mainTexture = tex;
        EditorUtility.SetDirty(mat);

        var go = new GameObject("꽃잎 내림");
        go.transform.SetParent(zone, false);
        go.transform.position = center;
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true; main.prewarm = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(10f, 14f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.34f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.9f, 0.95f), new Color(1f, 0.95f, 0.97f, 0.85f));
        main.gravityModifier = 0.02f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 160;
        var em = ps.emission; em.rateOverTime = 7f;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(width, 1f, 0f);
        var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(0.15f, 0.45f); vel.y = new ParticleSystem.MinMaxCurve(-0.35f, -0.6f); vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        var noise = ps.noise; noise.enabled = true; noise.strength = 0.5f; noise.frequency = 0.25f; noise.scrollSpeed = 0.2f;
        var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-1.2f, 1.2f);
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(1f, 0.85f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.sortingLayerName = "GroundCover";
        r.sortingOrder = 6;
    }

    private static void Zone(Transform zone, string label, float x0, float y0, float x1, float y1, float offsetY)
    {
        var go = new GameObject(label);
        go.transform.SetParent(zone, false);
        CameraOffsetZone c = go.AddComponent<CameraOffsetZone>();
        Vector3 a = W(x0, y0), b = W(x1, y1);
        c.area = Rect.MinMaxRect(a.x, a.y, b.x, b.y);
        c.offsetY = offsetY;
    }

    private static void Waterfall(Transform zone, float x, float surfaceY, float height, float follow, Color tint, string label)
    {
        GameObject go = Put(zone, "Obj_Waterway_Waterfall", W(x, surfaceY), height, Layer.Back, false, tint, label);
        if (go == null) return;
        ParallaxPoint p = go.GetComponentInChildren<ParallaxPoint>();
        if (p != null) p.follow = follow;
    }

    // ───────────── 배경 ─────────────

    // 분위기 구역(MoodZone)이 바뀌면 서서히 바뀌는 배경. (x0,y0)~(x1,y1) = 그 구역이 펼쳐진 칸 범위 (시차 범위 계산용)
    private static void MoodBg(Transform parent, string name, string art, string fallback, string mood, float x0, float y0, float x1, float y1, Color tint)
    {
        Sprite s = StoryArtImportRule.Load(art);
        if (s == null && fallback != null) { s = StoryArtImportRule.Load(fallback); if (s != null) notes.Add(name + ": " + art + "이 없어 " + fallback + "을 썼어요."); }
        if (s == null) { Missing(art); return; }
        Transform g = new GameObject(name).transform;
        g.SetParent(parent, false);
        ZoneFade fade = g.gameObject.AddComponent<ZoneFade>();
        MoodPreset p = AssetDatabase.LoadAssetAtPath<MoodPreset>(MoodDir + "/Mood_" + mood + ".asset");
        fade.presets = p != null ? new[] { p } : new MoodPreset[0];
        if (p == null) notes.Add(name + ": 분위기 Mood_" + mood + "가 없어 늘 보이게 했어요.");
        BgLayer(g, s, OrderBg, tint, x0, y0, x1, y1);
    }

    // 칸 사각형 안에 카메라가 있을 때만 구역 배경 위로 서서히 덮이는 배경
    private static void AreaBg(Transform parent, string name, string art, float x0, float y0, float x1, float y1, Color tint)
    {
        Sprite s = StoryArtImportRule.Load(art);
        if (s == null) { Missing(art); return; }
        Transform g = new GameObject(name).transform;
        g.SetParent(parent, false);
        ZoneFade fade = g.gameObject.AddComponent<ZoneFade>();
        fade.useArea = true;
        Vector3 a = W(x0, y0), b = W(x1, y1);
        fade.area = Rect.MinMaxRect(a.x, a.y, b.x, b.y);
        fade.feather = 6f;
        BgLayer(g, s, OrderArea, tint, x0, y0, x1, y1);
    }

    private static void BgLayer(Transform g, Sprite s, int order, Color tint, float x0, float y0, float x1, float y1)
    {
        var go = new GameObject("먼 층");
        go.transform.SetParent(g, false);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s;
        sr.drawMode = SpriteDrawMode.Tiled;
        sr.size = s.bounds.size;
        sr.sortingLayerName = "BackGround";
        sr.sortingOrder = order;
        sr.color = tint;
        if (unlit != null) sr.sharedMaterial = unlit;
        go.AddComponent<ParallaxBackdrop>();
        SetParallax(sr, x0, y0, x1, y1);
    }

    /// <summary>
    /// 배경 한 장을 구역 (x0,y0)~(x1,y1)(칸)에 맞는 시차 배경으로. 카메라가 구역 어디에 있어도 화면을 다 덮게 크기를 정하고,
    /// 서 있을 때 그림 아래 약 1/3이 땅 높이 아래로 가게 높이를 맞춘다.
    /// fixedFollowY · bottomAt · cameraAt을 주면 (아레나처럼) 카메라가 cameraAt 높이일 때 그림 아래 끝이 bottomAt(칸)에 오게 한다.
    /// </summary>
    // 아레나: 들어가면 카메라가 가운데에 멈추고 전체가 한 화면에 보이게. 배경은 그 화면에 맞춰 월드에 고정
    private static void ArenaLock(SpriteRenderer bg)
    {
        Vector3 c = W(178.5f, 13f);
        GameObject go = GameObject.Find("아레나 카메라 고정");
        if (go == null) { go = new GameObject("아레나 카메라 고정"); Undo.RegisterCreatedObjectUndo(go, "아레나 카메라"); }
        ArenaCameraLock l = go.GetComponent<ArenaCameraLock>();
        if (l == null) l = go.AddComponent<ArenaCameraLock>();
        Vector3 a = W(141f, -8f), b = W(216f, 30f);
        l.area = new Rect(a.x, a.y, b.x - a.x, b.y - a.y);
        // 화면을 2배쯤만 키운다 (보통 7 → 14). 가로는 플레이어를 따라가고 양 끝에서 멈춘다
        l.orthoSize = 14f;
        l.followPlayerX = true;
        l.center = new Vector2(c.x, W(0f, 5f).y);
        float fitSize = (b.x - a.x) * 0.5f * 9f / 16f + 0.5f;   // 배경은 아레나 전체를 덮는 크기로 월드에 고정
        EditorUtility.SetDirty(l);

        ParallaxBackdrop p = bg.GetComponent<ParallaxBackdrop>();
        Undo.RecordObject(p, "아레나 배경 고정");
        p.followX = 0f; p.followY = 0f;
        p.anchorX = c.x; p.anchorY = c.y;
        p.range = Vector2.zero;
        p.cover = new Vector2(fitSize * 2f * 16f / 9f, fitSize * 2f) + new Vector2(1f, 1f);
        EditorUtility.SetDirty(p);
    }

    private static void SetParallax(SpriteRenderer sr, float x0, float y0, float x1, float y1, float fixedFollowY = -1f, float bottomAt = float.NaN, float cameraAt = float.NaN)
    {
        ParallaxBackdrop p = sr.GetComponent<ParallaxBackdrop>();
        if (p == null) p = sr.gameObject.AddComponent<ParallaxBackdrop>();
        Undo.RecordObject(p, "배경 시차");
        Camera cam = Camera.main;
        float viewH = (cam != null ? cam.orthographicSize : 7f) * 2f, viewW = viewH * 16f / 9f;
        float fy = fixedFollowY > 0f ? fixedFollowY : BgFollowY;
        Vector3 a = W(x0, y0), b = W(x1, y1);
        Vector2 cover = new Vector2((b.x - a.x) * (1f - BgFollowX) + viewW + 2f, (b.y - a.y) * (1f - fy) + viewH + 2f);
        Vector2 size = sr.sprite != null ? (Vector2)sr.sprite.bounds.size : new Vector2(16f, 9f);
        float k = Mathf.Max(cover.x / size.x, cover.y / size.y);
        float h = size.y * k;

        p.single = true;
        p.followX = BgFollowX;
        p.followY = fy;
        p.anchorX = (a.x + b.x) * 0.5f;
        p.cover = cover;
        p.range = new Vector2((b.x - a.x) * 0.5f, (b.y - a.y) * 0.5f);
        if (!float.IsNaN(bottomAt))
        {
            // 카메라 높이 cameraAt(월드)일 때 그림 가운데 = bottomAt 월드 + h/2
            float center = W(0f, bottomAt).y + h * 0.5f;
            p.anchorY = (center - cameraAt * fy) / (1f - fy);
        }
        else
        {
            // 서 있을 때 카메라는 발보다 약 3칸 위 → 그림 아래 1/3 줄(가운데 - h/6)이 발 높이쯤 오게
            float mid = (a.y + b.y) * 0.5f;
            float offset = h / 6f - 3f;
            p.anchorY = mid + offset / (1f - fy);
        }
        EditorUtility.SetDirty(p);
    }

    // ───────────── 오브젝트 ─────────────

    /// <summary>bottom = 바닥 가운데(월드), height = 칸 높이. 물건(위치 · 손으로 옮기는 단위) 아래에 '그림'(크기 · 시차)을 둔다.</summary>
    private static GameObject Put(Transform zone, string art, Vector3 bottom, float height, Layer layer, bool flip = false, Color? tint = null, string label = null)
    {
        Sprite s = StoryArtImportRule.LoadObject(art);
        if (s == null) { Missing(art); return null; }
        var go = new GameObject(label ?? art);
        go.transform.SetParent(zone, false);
        go.transform.position = bottom;

        var pic = new GameObject("그림");
        pic.transform.SetParent(go.transform, false);
        SpriteRenderer sr = pic.AddComponent<SpriteRenderer>();
        sr.sprite = s;
        sr.flipX = flip;
        pic.transform.localScale = Vector3.one * (height / Mathf.Max(0.01f, s.bounds.size.y));
        pic.AddComponent<FitToCells>().height = height;

        switch (layer)
        {
            case Layer.Back:
                sr.sortingLayerName = "BackGround";
                sr.sortingOrder = OrderBack;
                sr.color = tint ?? BackTint;
                Follow(pic, BackFollow);
                break;
            case Layer.Mid:
                sr.sortingLayerID = groundLayer;
                sr.sortingOrder = groundOrder - 1;
                sr.color = tint ?? Color.white;
                break;
            case Layer.Front:
                sr.sortingLayerName = "GroundCover";
                sr.sortingOrder = 100;
                if (unlit != null) sr.sharedMaterial = unlit;
                sr.color = tint ?? FrontTint;
                Follow(pic, FrontFollow);
                break;
        }
        return go;
    }

    // 천장에 매다는 물건: x 위쪽으로 천장 밑면을 찾아 그 아래로 늘어뜨린다
    private static GameObject Hang(Transform zone, string art, float x, float yHint, float height, Layer layer, bool flip)
    {
        Vector3 top = Ceiling(x, yHint);
        return Put(zone, art, top + Vector3.down * (height - 0.3f), height, layer, flip);
    }

    private static void Follow(GameObject pic, float follow)
    {
        if (Mathf.Approximately(follow, 0f)) return;
        ParallaxPoint p = pic.AddComponent<ParallaxPoint>();
        p.followParent = true;
        p.horizontalOnly = true;
        p.follow = follow;
    }

    private static void RedLight(Transform parent, Vector3 offset)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(OilLamp);
        if (prefab == null) return;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.name = "붉은 불빛";
        go.transform.localPosition = offset;
        Light2D l = go.GetComponentInChildren<Light2D>();
        if (l != null) { l.color = new Color(1f, 0.38f, 0.26f); l.intensity = 0.9f; }
    }

    private static void Missing(string art)
    {
        if (!missing.Contains(art)) missing.Add(art);
    }

    // ───────────── 지형 찾기 ─────────────

    private static bool FindGround(Scene scene)
    {
        ground = null;
        foreach (GameObject go in scene.GetRootGameObjects())
        foreach (Tilemap tm in go.GetComponentsInChildren<Tilemap>(true))
            if (tm.name.ToLowerInvariant().Contains("ground")) ground = tm;
        if (ground == null) { Debug.LogError(LogTag + "Tilemap_Ground를 못 찾았어요."); return false; }
        TilemapRenderer gr = ground.GetComponent<TilemapRenderer>();
        groundLayer = gr.sortingLayerID;
        groundOrder = gr.sortingOrder;
        return true;
    }

    private static Vector3 W(float x, float y)
    {
        Vector3 o = ground.CellToWorld(Vector3Int.zero);
        return new Vector3(o.x + x, o.y + y, 0f);
    }

    private static bool Has(int x, int y) => ground.HasTile(new Vector3Int(x, y, 0));

    /// <summary>(x, y) 근처에서 실제 바닥 윗면(칸)을 찾는다. 위아래 range칸. 못 찾으면 그대로.</summary>
    private static Vector3 Floor(float x, float y, int range = 6)
    {
        int cx = Mathf.FloorToInt(x), cy = Mathf.RoundToInt(y);
        for (int k = 0; k <= range; k++)
        foreach (int top in new[] { cy + k, cy - k })
            if (Has(cx, top - 1) && !Has(cx, top) && !Has(cx, top + 1))
                return W(x, top);
        notes.Add($"바닥을 못 찾아 그대로 놓음: 칸 ({x}, {y})");
        return W(x, y);
    }

    /// <summary>(x, yHint)에서 위로 올라가며 천장 밑면을 찾는다 (최대 24칸).</summary>
    private static Vector3 Ceiling(float x, float yHint)
    {
        int cx = Mathf.FloorToInt(x), cy = Mathf.RoundToInt(yHint);
        for (int y = cy; y < cy + 24; y++)
            if (Has(cx, y) && !Has(cx, y - 1)) return W(x, y);
        notes.Add($"천장을 못 찾아 그대로 놓음: 칸 ({x}, {yHint})");
        return W(x, yHint + 6f);
    }

    /// <summary>x0~x1 사이에서 윗면 높이가 yMin~yMax인 땅 윗면 조각들: (가운데 x, 윗면 y, 너비, 0).</summary>
    private static List<Vector4> Tops(int x0, int x1, int yMin, int yMax)
    {
        var tops = new int[x1 - x0 + 1];
        for (int x = x0; x <= x1; x++)
        {
            tops[x - x0] = int.MinValue;
            for (int y = yMax; y >= yMin; y--)
                if (Has(x, y - 1) && !Has(x, y) && !Has(x, y + 1)) { tops[x - x0] = y; break; }
        }
        var list = new List<Vector4>();
        int start = 0;
        for (int i = 1; i <= tops.Length; i++)
        {
            if (i < tops.Length && tops[i] == tops[start]) continue;
            if (tops[start] != int.MinValue)
            {
                float w = i - start;
                list.Add(new Vector4(x0 + start + w * 0.5f, tops[start], w, 0f));
            }
            start = i;
        }
        return list;
    }

    // ───────────── 묶음 · 손으로 고친 자리 기억 ─────────────

    private static Transform Group(string name)
    {
        Transform t = new GameObject(name).transform;
        t.SetParent(root, false);
        return t;
    }

    private class HandEdits
    {
        public readonly Dictionary<string, (Vector3 pos, Quaternion rot, Vector3 scale, bool active)> moved =
            new Dictionary<string, (Vector3, Quaternion, Vector3, bool)>();
        public readonly HashSet<string> deleted = new HashSet<string>();
    }

    private static void ReadHandEdits(Transform oldRoot, HandEdits edits)
    {
        var present = new HashSet<string>();
        foreach (DressedPiece p in oldRoot.GetComponentsInChildren<DressedPiece>(true))
        {
            if (string.IsNullOrEmpty(p.key)) continue;
            present.Add(p.key);
            Transform t = p.transform;
            if (p.Moved || !p.gameObject.activeSelf)
                edits.moved[p.key] = (t.localPosition, t.localRotation, t.localScale, p.gameObject.activeSelf);
        }
        DressedRoot list = oldRoot.GetComponent<DressedRoot>();
        if (list == null) return;
        foreach (string k in list.keys) if (!present.Contains(k)) edits.deleted.Add(k);
    }

    // 묶음 바로 아래 물건마다 "놓은 자리"를 적고, 손으로 고친 자리가 있으면 되돌린다 (배경 묶음은 제외)
    private static void StampPieces(HandEdits edits)
    {
        DressedRoot list = root.gameObject.AddComponent<DressedRoot>();
        var counts = new Dictionary<string, int>();
        var remove = new List<GameObject>();
        int moved = 0;
        foreach (Transform group in root)
        {
            var children = new List<Transform>();
            foreach (Transform t in group) children.Add(t);
            foreach (Transform t in children)
            {
                string baseKey = group.name + "/" + t.name;
                counts.TryGetValue(baseKey, out int n);
                counts[baseKey] = n + 1;
                string key = baseKey + "#" + n;
                DressedPiece p = t.gameObject.AddComponent<DressedPiece>();
                p.key = key;
                p.placedPosition = t.localPosition;
                p.placedRotation = t.localRotation;
                p.placedScale = t.localScale;
                list.keys.Add(key);
                if (edits.deleted.Contains(key)) { remove.Add(t.gameObject); continue; }
                if (!edits.moved.TryGetValue(key, out var e)) continue;
                t.localPosition = e.pos;
                t.localRotation = e.rot;
                t.localScale = e.scale;
                t.gameObject.SetActive(e.active);
                moved++;
            }
        }
        foreach (GameObject go in remove) Object.DestroyImmediate(go);
        if (moved > 0 || remove.Count > 0) notes.Add($"손으로 고친 물건을 지켰어요: 옮긴 것 {moved}개, 지운 것 {remove.Count}개.");
    }
}
