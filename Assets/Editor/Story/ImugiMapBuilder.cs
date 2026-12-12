using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// 맵10 · 수문 물레터 → 이무기 아레나 테스트 맵. 메뉴 [Project Lx/Story/맵10 이무기 테스트 맵 만들기]
///
/// F_10을 Assets/Scenes/Test/Test_Map10_Imugi.unity 로 복사해 씬 뼈대(플레이어·카메라·UI)만 쓰고,
/// 지형은 지우고 더 크게(약 220×50칸) 새로 그린다. F_10 원본은 건드리지 않는다.
///
///   입구 ─ 수로(물 바닥 · 디딤돌 · 물레방아 발판 자리) ─ 수문(올라가서 넘기) ─ 보스 앞 제단 ─ 이무기 아레나(물 바닥 · 연잎 발판)
///
/// 바닥 물은 Water_Pool 프리팹(밟으면 물결 고리 · 물방울). 지형 그림은 젖은 검푸른 돌로 굽는다.
/// 기믹(수문 물 높이, 물레방아, 그을음 벽, 이무기)은 아직 표시(StoryMarker)만 해 둔다.
/// 좌표는 땅 타일맵 칸 좌표. 메뉴를 다시 누르면 처음부터 다시 만든다.
/// </summary>
public static class ImugiMapBuilder
{
    private const string MenuPath = "Project Lx/Story/맵10 이무기 테스트 맵 만들기";
    private const string LogTag = "[ImugiMapBuilder] ";
    private const string SourcePath = "Assets/Scenes/Game/F_10.unity";
    public const string ScenePath = "Assets/Scenes/Test/Test_Map10_Imugi.unity";

    private const string ShrinePath = "Assets/Prefabs/Field_Object/Shrine.prefab";
    private const string SootWallPath = "Assets/Prefabs/Field_Object/BreakableWalls/FireBreakableBrick.prefab";
    private const string LightDir = "Assets/Prefabs/Lighting/Lights/";
    private const string ShaftDir = "Assets/Prefabs/Lighting/Shafts/";
    private const string AtmosDir = "Assets/Prefabs/Lighting/Atmosphere/";
    private const string UnlitMat = "Assets/Materials/Lighting/M_Mood_Alpha.mat";

    // 구역 (칸)
    public const int EntryX0 = 2, EntryX1 = 30;          // 입구 (바닥 0)
    public const int CanalX0 = 30, CanalX1 = 94;         // 수로 (바닥 -6, 물)
    public const int GateX0 = 95, GateX1 = 124;          // 수문 (바닥 0, 높이 30)
    public const int RestX0 = 125, RestX1 = 140;         // 보스 앞 제단
    public const int ArenaX0 = 141, ArenaX1 = 214;       // 아레나 (바닥 -3, 물)

    private static StoryMapKit kit;

    [MenuItem(MenuPath)]
    private static void Menu()
    {
        if (EditorApplication.isPlaying) return;
        Build();
    }

    [MenuItem(MenuPath, true)]
    private static bool CanMenu() => !EditorApplication.isPlaying;

    public static bool Build()
    {
        kit = StoryMapKit.CopyAndOpen(SourcePath, ScenePath, "[맵10 · 수문 물레터 · 이무기]");
        if (kit == null) return false;

        // F_10의 물건(적·가시·포탈·상자·숲 배경)은 끄고 뼈대만 쓴다
        kit.Disable("Field_Object", "Background_Forest", "ThornBush", "RelicChest", "Enemies", "Enemy");
        kit.ClearTiles();

        BuildTerrainShape();
        PlaceStory();
        PlaceWater();
        BakeTerrain();
        PlaceBackdrop();
        PlaceMood();

        kit.SetPlayerSpawn(6f, 0.5f);
        kit.SetCameraBounds(-2f, -10f, 218f, 32f);
        kit.Save();
        Debug.Log(LogTag + "만들었어요: " + ScenePath + "  (Play 하면 입구에서 시작)");
        return true;
    }

    // ───────────── 지형 ─────────────

    private static void BuildTerrainShape()
    {
        kit.Fill(-8, 222, -16, 36);                 // 전부 바위로 채우고 지나갈 곳만 판다

        // 입구 + 위쪽 곁방 (그을음 벽 너머 보상 자리)
        kit.Erase(EntryX0, EntryX1, 0, 14);
        kit.Erase(22, 27, 15, 15);                  // 곁방으로 올라가는 구멍
        kit.Erase(12, 29, 16, 21);                  // 곁방
        kit.Erase(4, 10, 16, 20);                   // 그을음 벽 너머
        kit.Plat(16, 21, 5);
        kit.Plat(21, 26, 10);
        kit.Plat(23, 28, 15);

        // 수로: 6칸 아래 물 바닥, 디딤돌 셋, 위쪽 발판 길(물레방아 자리)
        kit.Erase(CanalX0, CanalX1, -6, 15);
        kit.Fill(42, 44, -6, -3);
        kit.Fill(56, 58, -6, -2);
        kit.Fill(70, 72, -6, -3);
        kit.Plat(48, 53, 4);
        kit.Plat(62, 67, 5);
        kit.Plat(76, 81, 4);
        kit.Fill(86, 94, -6, -4);                   // 나가는 계단
        kit.Fill(90, 94, -3, -1);

        // 수문: 가운데 수문 벽(높이 22)을 발판으로 올라가 넘는다
        kit.Erase(GateX0, GateX1, 0, 30);
        kit.Fill(108, 111, 0, 21);
        kit.Plat(98, 103, 4);
        kit.Plat(102, 107, 8);
        kit.Plat(97, 102, 12);
        kit.Plat(102, 107, 16);
        kit.Plat(98, 103, 20);
        kit.Plat(113, 118, 16);
        kit.Plat(117, 122, 10);
        kit.Plat(113, 118, 5);

        // 보스 앞 제단
        kit.Erase(RestX0, RestX1, 0, 12);

        // 아레나: 3칸 낮은 물 바닥, 연잎 발판 다섯
        kit.Erase(ArenaX0, ArenaX1, -3, 27);
        kit.Plat(150, 156, 3);
        kit.Plat(199, 205, 3);
        kit.Plat(163, 170, 8);
        kit.Plat(185, 192, 8);
        kit.Plat(174, 181, 13);
    }

    // ───────────── 이야기 · 기믹 자리 ─────────────

    private static void PlaceStory()
    {
        Transform g = kit.Group("기믹 · 연출 자리");

        // 제단 (입구 근처, 보스 앞)
        kit.Put(g, ShrinePath, "제단 1 (입구)", 10f, 0f);
        kit.Put(g, ShrinePath, "제단 2 (보스 앞)", 131f, 0f);

        // 그을음으로 막힌 길: 곁방 안쪽 벽 (태우면 열림)
        GameObject soot = kit.Put(g, SootWallPath, "그을음 벽 (곁방)", 11f, 16f);
        kit.Marker(g, "그을음 벽", StoryMarker.Kind.Story, 11f, 16f, 1.4f, 5f, "태워야 열림. 안쪽은 보상 자리 (유물·체력 조각 등)");
        if (soot == null) Debug.LogWarning(LogTag + "그을음 벽 프리팹이 없어서 표시만 했어요.");

        kit.Marker(g, "수로 물 높이 구간", StoryMarker.Kind.Zone, (CanalX0 + 86) * 0.5f, -6f, 86 - CanalX0, 21f,
            "수문을 열고 닫으면 이 구간 물 높이가 바뀜 (높으면 헤엄·발판 위로, 낮으면 바닥 길)");
        kit.Marker(g, "물레방아 발판 1", StoryMarker.Kind.Story, 50.5f, 1f, 5f, 5f, "돌아가는 물레방아 날개를 발판으로");
        kit.Marker(g, "물레방아 발판 2", StoryMarker.Kind.Story, 64.5f, 2f, 5f, 5f, "물 높이에 따라 도는 속도가 바뀜");
        kit.Marker(g, "물레방아 발판 3", StoryMarker.Kind.Story, 78.5f, 1f, 5f, 5f, "");
        kit.Marker(g, "수문", StoryMarker.Kind.Zone, 109.5f, 0f, 4f, 22f, "큰 수문 벽 (땅 타일). 윗면에 레버. 수문 그림이 오면 이 자리에");
        kit.Marker(g, "수문 레버", StoryMarker.Kind.Story, 109.5f, 22f, 1.2f, 2f, "당기면 수로 물 높이가 바뀜 (돌아오는 길이 열림)");
        kit.Marker(g, "큰 물레방아 (배경)", StoryMarker.Kind.Zone, 117f, 18f, 12f, 12f, "수문 옆에서 천천히 도는 큰 바퀴");
        kit.Marker(g, "보스 문", StoryMarker.Kind.Story, 141f, -3f, 1.2f, 6f, "들어오면 닫힘");
        kit.Marker(g, "이무기", StoryMarker.Kind.Zone, 178f, -3f, 8f, 12f,
            "물속에서 솟아오름. 여우구슬을 여의주 삼아 용이 되려는 뱀. 패턴은 전투 담당과 협의");
        kit.Marker(g, "거대한 연꽃 못 (배경)", StoryMarker.Kind.Zone, 178f, -3f, 70f, 30f, "고인 물이 연꽃 못이 됨. 뒤쪽에 거대한 연꽃");
    }

    // ───────────── 물 ─────────────

    private static void PlaceWater()
    {
        Transform g = kit.Group("물");
        WaterPoolBuilder.Build();   // 물 프리팹을 최신으로 (비침 등 새 부품 반영)
        // 땅 자체가 물: 수면 = 바닥 윗면 (캐릭터는 수면 위에 서고, 그 아래 몇 칸이 물로 보인다)
        WaterSurface canal = WaterPoolBuilder.Place(g, "수로 물", kit.W(CanalX0, -6f), 86 - CanalX0, 2.2f);
        if (canal != null) { canal.shore = 0.25f; canal.Rebuild(); }
        WaterSurface arena = WaterPoolBuilder.Place(g, "아레나 물 (연꽃 못)", kit.W(ArenaX0, -3f), ArenaX1 + 1 - ArenaX0, 3f);
        if (arena != null) { arena.shore = 0.25f; arena.Rebuild(); }
    }

    // ───────────── 지형 그림 ─────────────

    private static void BakeTerrain()
    {
        var regions = new[] { new TerrainSkinBaker.Region(-20, -30, 240, 60, 0, TerrainSkinBaker.Sluice) };
        List<TerrainSkinBaker.Piece> pieces = TerrainSkinBaker.Bake(kit.ground, regions, TerrainSkinBaker.Sluice, "Map10_Imugi");
        StoryArtImportRule.ReimportAll();

        TilemapRenderer gr = kit.ground.GetComponent<TilemapRenderer>();
        Transform g = kit.Group("땅 그림 (구움)");
        foreach (TerrainSkinBaker.Piece p in pieces)
        {
            Sprite s = AssetDatabase.LoadAssetAtPath<Sprite>(p.path);
            if (s == null) continue;
            var go = new GameObject(System.IO.Path.GetFileNameWithoutExtension(p.path));
            go.transform.SetParent(g, false);
            go.transform.position = p.position;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            sr.sortingLayerID = gr.sortingLayerID;
            sr.sortingOrder = gr.sortingOrder;
        }
        gr.enabled = false;   // 충돌은 그대로, 타일 그림만 끈다
    }

    // ───────────── 배경 ─────────────

    private static void PlaceBackdrop()
    {
        Transform g = kit.Group("배경");
        Material unlit = AssetDatabase.LoadAssetAtPath<Material>(UnlitMat);

        // 이무기 맵 배경 그림이 오기 전까지: 동굴 배경을 물빛으로 바꿔 쓴다 (BG_Waterway_Far가 오면 그걸 쓴다)
        Sprite far = StoryArtImportRule.Load("BG_Waterway_Far") ?? StoryArtImportRule.Load("BG_Cave_Far");
        if (far != null)
        {
            var go = new GameObject("먼 층 (수문 물레터)");
            go.transform.SetParent(g, false);
            go.transform.position = kit.W(0f, 8f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = far;
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.size = far.bounds.size;
            sr.sortingLayerName = "BackGround";
            sr.sortingOrder = 35;
            sr.color = far.name == "BG_Cave_Far" ? new Color(0.62f, 0.8f, 0.9f) : Color.white;
            if (unlit != null) sr.sharedMaterial = unlit;
            var p = go.AddComponent<ParallaxBackdrop>();
            p.followX = 1f;
            p.followY = 1f;
            p.anchorY = kit.W(0f, 8f).y;
        }

        // 아레나 안에서는 연꽃 못 배경이 서서히 덮인다 (BG_LotusPond_Far가 오면)
        Sprite pond = StoryArtImportRule.Load("BG_LotusPond_Far");
        if (pond != null)
        {
            var area = new GameObject("아레나 배경 (연꽃 못)");
            area.transform.SetParent(g, false);
            var fade = area.AddComponent<ZoneFade>();
            fade.useArea = true;
            Vector3 a = kit.W(ArenaX0 - 2, -6f), b = kit.W(ArenaX1 + 2, 30f);
            fade.area = Rect.MinMaxRect(a.x, a.y, b.x, b.y);
            fade.feather = 6f;
            var go = new GameObject("먼 층");
            go.transform.SetParent(area.transform, false);
            go.transform.position = new Vector3(0f, (a.y + b.y) * 0.5f, 0f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = pond;
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.size = pond.bounds.size;
            sr.sortingLayerName = "BackGround";
            sr.sortingOrder = 36;
            if (unlit != null) sr.sharedMaterial = unlit;
            var p = go.AddComponent<ParallaxBackdrop>();
            p.followX = 1f;
            p.followY = 1f;
            p.anchorY = (a.y + b.y) * 0.5f;
        }

        // 아레나 뒤 거대한 연꽃 (지금은 연꽃 원본을 크게). Obj_Imugi_GiantLotus가 오면 그걸 쓴다
        Sprite lotus = GiantLotusSprite();
        if (lotus != null)
        {
            float[] xs = { 152f, 166f, 190f, 205f, 178f };
            float[] hs = { 7f, 10f, 9f, 6.5f, 15f };
            for (int i = 0; i < xs.Length; i++)
            {
                var go = new GameObject("거대한 연꽃 " + (i + 1));
                go.transform.SetParent(g, false);
                go.transform.position = kit.W(xs[i], -3f + (i == 4 ? 2f : 0f));
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = lotus;
                sr.sortingLayerName = "BackGround";
                sr.sortingOrder = i == 4 ? 48 : 50;
                sr.flipX = i % 2 == 1;
                go.transform.localScale = Vector3.one * (hs[i] / Mathf.Max(0.01f, lotus.bounds.size.y));
                DressGiantLotus(sr, i == 4);
            }
        }
    }

    // ───────────── 거대한 연꽃 ─────────────

    private const string GiantLotusArt = "Obj_Imugi_GiantLotus";   // 미드저니 그림이 오면 이 이름으로
    private const string GiantLotusFallback = "Obj_Cave_Lotus_Open";  // 그 전까지는 연꽃 원본 그대로
    // 그림 안에서 꽃 가운데 자리: 아래 가운데 기준, 너비·높이 비율 (연꽃 원본 기준)
    private static readonly Vector2 LotusHeart = new Vector2(0.034f, 0.625f);

    // 임시 그림 묶음의 자리 표시 그림(긴 변 512px)은 건너뛰고 연꽃 원본을 쓴다. 미드저니 그림이 오면 그걸 쓴다.
    private static Sprite GiantLotusSprite()
    {
        Sprite s = StoryArtImportRule.LoadObject(GiantLotusArt);
        return s != null && !StoryArtImportRule.IsPlaceholder(s) ? s : StoryArtImportRule.LoadObject(GiantLotusFallback);
    }

    /// <summary>거대한 연꽃 한 송이를 예쁘게: 제 색(분홍) · 빛 안 받는 재질 · 천천히 흔들림. far = 뒤쪽 큰 꽃(안개 낀 색).</summary>
    public static void DressGiantLotus(SpriteRenderer sr, bool far)
    {
        Material unlit = AssetDatabase.LoadAssetAtPath<Material>(UnlitMat);
        if (unlit != null) sr.sharedMaterial = unlit;
        bool isBud = sr.sprite != null && sr.sprite.name == "Obj_Cave_Lotus_Closed";
        sr.color = isBud ? new Color(0.8f, 0.68f, 0.76f)            // 봉오리: 하얗게 빛나지 않게 낮추고 분홍빛
                 : far ? new Color(0.78f, 0.85f, 0.92f) : new Color(0.98f, 0.95f, 0.98f);
        var sway = sr.GetComponent<LotusSway>() ?? sr.gameObject.AddComponent<LotusSway>();
        sway.angle = far ? 0.8f : 1.5f;
        sway.speed = far ? 0.25f : 0.35f;
    }

    /// <summary>꽃 가운데(씨방)의 월드 자리.</summary>
    public static Vector3 LotusHeartOf(SpriteRenderer sr)
    {
        Bounds b = sr.bounds;
        float x = b.center.x + (sr.flipX ? -LotusHeart.x : LotusHeart.x) * b.size.x;
        return new Vector3(x, b.min.y + LotusHeart.y * b.size.y, 0f);
    }

    [MenuItem("Project Lx/Story/맵10 거대한 연꽃 다시 꾸미기")]
    private static void RedressMenu()
    {
        if (EditorApplication.isPlaying) return;
        RedressGiantLotuses();
    }

    /// <summary>
    /// 열려 있는 맵10 씬의 거대한 연꽃만 다시 꾸민다 (Obj_Imugi_GiantLotus가 있으면 그 그림, 없으면 연꽃 원본). 다른 건 건드리지 않는다.
    /// 손으로 옮긴 자리·크기(높이)는 그대로 두고, 연꽃 빛은 가장 가까운 꽃의 가운데로 옮긴다.
    /// </summary>
    public static bool RedressGiantLotuses()
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (scene.path != ScenePath) { Debug.LogWarning(LogTag + "맵10 씬을 먼저 열어 주세요: " + ScenePath); return false; }
        Sprite art = GiantLotusSprite();
        if (art == null) { Debug.LogWarning(LogTag + "연꽃 그림이 없어요: " + GiantLotusArt + " / " + GiantLotusFallback); return false; }

        var lotuses = new List<SpriteRenderer>();
        foreach (SpriteRenderer sr in Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include))
            if (sr.name.StartsWith("거대한 연꽃 ")) lotuses.Add(sr);
        float biggest = 0f;
        foreach (SpriteRenderer sr in lotuses) biggest = Mathf.Max(biggest, sr.bounds.size.y);

        // 핀 꽃과 봉오리를 번갈아 (왼쪽부터 2번째 · 4번째는 봉오리). 봉오리 그림은 가운데 빛이 없다
        lotuses.Sort((p, q) => p.transform.position.x.CompareTo(q.transform.position.x));
        Sprite bud = StoryArtImportRule.LoadObject("Obj_Cave_Lotus_Closed");
        for (int i = 0; i < lotuses.Count; i++)
        {
            SpriteRenderer sr = lotuses[i];
            Undo.RecordObject(sr, "거대한 연꽃");
            Undo.RecordObject(sr.transform, "거대한 연꽃");
            float h = sr.bounds.size.y;
            bool far = h >= biggest - 0.01f && lotuses.Count > 1;
            Sprite use = (i == 1 || i == 3) && bud != null ? bud : art;
            if (use == bud && sr.sprite != bud) h *= 0.8f;   // 봉오리는 조금 작게 (처음 바꿀 때만)
            if (use != bud && sr.sprite == bud) h /= 0.8f;
            sr.sprite = use;
            DressGiantLotus(sr, false);
            float k = h / Mathf.Max(0.01f, use.bounds.size.y);
            sr.transform.localScale = new Vector3(k, k, 1f);
            DressGiantLotus(sr, far);
            EditorUtility.SetDirty(sr);
        }

        foreach (UnityEngine.Rendering.Universal.Light2D l in Object.FindObjectsByType<UnityEngine.Rendering.Universal.Light2D>(FindObjectsInactive.Include))
        {
            if (!l.name.StartsWith("연꽃 빛")) continue;
            SpriteRenderer near = null;
            float best = float.MaxValue;
            foreach (SpriteRenderer sr in lotuses)
            {
                if (bud != null && sr.sprite == bud) continue;   // 봉오리에는 빛을 두지 않는다 (하얗게 번지지 않게)
                float dx = Mathf.Abs(sr.bounds.center.x - l.transform.position.x);
                if (dx < best) { best = dx; near = sr; }
            }
            if (near == null) continue;
            Undo.RecordObject(l.transform, "연꽃 빛");
            Undo.RecordObject(l, "연꽃 빛");
            l.transform.position = LotusHeartOf(near);
            l.color = new Color(1f, 0.86f, 0.72f);
        }

        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log(LogTag + "거대한 연꽃 " + lotuses.Count + "송이를 다시 꾸몄어요 (저장은 Ctrl+S)");
        return true;
    }

    // ───────────── 분위기 (조명 · 빛줄기 · 떠다니는 것) ─────────────

    private static void PlaceMood()
    {
        Transform g = kit.Group("분위기");
        GameObject dir = kit.Put(g, "Assets/Prefabs/Lighting/Core/MoodDirector.prefab", "MoodDirector", 0f, 0f);
        if (dir != null && dir.TryGetComponent(out MoodDirector md))
        {
            md.backdropSortingOrder = 30;   // 분위기 바탕색은 배경 그림(35)보다 뒤
            md.hazeSortingOrder = 44;       // 안개는 배경 그림과 연꽃(48~50) 사이
            md.enabled = false;             // 바뀐 순서로 임시 물체를 다시 만든다
            md.enabled = true;
        }
        Camera cam = Camera.main;
        if (cam != null) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.02f, 0.05f, 0.07f); }
        GameObject zone = kit.Put(g, "Assets/Prefabs/Lighting/Zones/Zone_Cave.prefab", "구역 · 수문 물레터", 105f, 10f);
        if (zone != null && zone.TryGetComponent(out MoodZone z)) z.size = new Vector2(240f, 60f);

        kit.Put(g, LightDir + "Light_ShrineFire.prefab", "제단 불빛 1", 10f, 1.5f);
        kit.Put(g, LightDir + "Light_ShrineFire.prefab", "제단 불빛 2", 131f, 1.5f);
        kit.Put(g, LightDir + "Light_FoxFire.prefab", "도깨비불 · 수로 1", 46f, 6f);
        kit.Put(g, LightDir + "Light_FoxFire.prefab", "도깨비불 · 수로 2", 72f, 7f);
        kit.Put(g, LightDir + "Light_Wisp.prefab", "수문 위 빛", 109.5f, 25f);
        kit.Put(g, LightDir + "Light_LotusBud.prefab", "연꽃 빛 1", 166f, 2f);
        kit.Put(g, LightDir + "Light_LotusBud.prefab", "연꽃 빛 2", 190f, 2f);
        kit.Put(g, LightDir + "Light_LotusBud.prefab", "연꽃 빛 (가운데)", 178f, 8f);

        foreach (float x in new[] { 156f, 178f, 200f })
        {
            GameObject s = kit.Put(g, ShaftDir + "Shaft_Moon.prefab", "달빛 줄기", x, 27f);
            if (s != null) { s.transform.rotation = Quaternion.Euler(0f, 0f, -12f); s.transform.localScale = new Vector3(4f, 9f, 1f); }
        }
        kit.Put(g, AtmosDir + "Particles_Spores.prefab", "떠다니는 빛가루 · 수로", 62f, 4f);
        kit.Put(g, AtmosDir + "Particles_Spores.prefab", "떠다니는 빛가루 · 아레나", 178f, 8f);
        kit.Put(g, AtmosDir + "Atmos_GlowHaze.prefab", "물안개 · 아레나", 178f, -1f);
    }
}
