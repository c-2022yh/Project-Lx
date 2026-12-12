using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// 스토리 테스트 맵(Test_F01_Story) 1막을 임시 그림으로 꾸민다.
///   1) 땅: 타일맵 모양대로 그린 땅 그림을 구워 덮고 타일 그림은 끈다 (충돌은 그대로)
///   2) 발판: 나무 판자 그림
///   3) 배경: 구역(동굴·숲·추운 곳·갱도)마다 화면에 고정된 먼 층 + 가까운 층, 구역 바뀌면 서서히 바뀜 (패럴랙스 없음)
///   4) 큰 장식: 당산나무, 전망창 밖 고을 풍경
///   5) 단서: 다가가면 ↑ 표시, 누르면 '나'의 혼잣말 (clue.아이디 기록)
///   6) 소품·전경 실루엣·풀·종유석
/// 다시 돌리면 [월드 꾸미기] 묶음을 지우고 새로 만든다. 그림 파일만 바꿔 끼우면 그대로 반영된다.
/// 손으로 옮기거나 지운 물건(묶음 바로 아래 물건)은 다시 돌려도 손댄 그대로 남는다.
/// </summary>
public static class StoryWorldDresser
{
    private const string MenuPath = "Project Lx/Story/스토리 테스트 맵 꾸미기 (임시 그림)";
    private const string LogTag = "[StoryWorldDresser] ";
    private const string ScenePath = "Assets/Scenes/Test/Test_F01_Story.unity";
    private const string RootName = "[월드 꾸미기]";
    private const string MoodDir = "Assets/Settings/Mood";
    private const string UnlitMat = "Assets/Materials/Lighting/M_Mood_Alpha.mat";
    private const string AdditiveMat = "Assets/Materials/Lighting/M_Mood_Additive.mat";
    private const string NaBust = "Assets/Resources/Story/Portraits/Portrait_Na_Default.png";

    // 그리는 순서 (BackGround 층 안)
    private const int OrderBackdrop = 30, OrderFar = 35, OrderHaze = 44, OrderMid = 47, OrderLandmark = 50, OrderWall = 60;

    private static Tilemap ground, platform;
    private static Transform root;
    private static Material unlit, additive;
    private static int groundLayer, groundOrder;
    private static System.Random rng;

    [MenuItem(MenuPath)]
    private static void Menu()
    {
        if (EditorApplication.isPlaying) return;
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
        if (Dress()) EditorSceneManager.SaveScene(scene);
    }

    [MenuItem(MenuPath, true)]
    private static bool CanMenu() => !EditorApplication.isPlaying && AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null;

    /// <summary>지금 열린 스토리 테스트 씬을 꾸민다 (저장은 부른 쪽이).</summary>
    public static bool Dress()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!FindTilemaps(scene)) return false;

        StoryArtImportRule.ReimportAll();
        unlit = AssetDatabase.LoadAssetAtPath<Material>(UnlitMat);
        additive = AssetDatabase.LoadAssetAtPath<Material>(AdditiveMat);
        rng = new System.Random(1203);

        // 손으로 옮기거나 지운 물건은 기억해 두었다가 새로 놓은 뒤 그대로 되돌린다
        var edits = new HandEdits();
        foreach (GameObject go in scene.GetRootGameObjects())
            if (go.name == RootName) { ReadHandEdits(go.transform, null, edits); Object.DestroyImmediate(go); }
        root = new GameObject(RootName).transform;

        TilemapRenderer gr = ground.GetComponent<TilemapRenderer>();
        groundLayer = gr.sortingLayerID;
        groundOrder = gr.sortingOrder;

        BuildTerrain(gr);
        BuildPlanks();
        BuildBackdrops();
        BuildLandmarks();
        BuildClues();
        BuildProps();
        BuildScatter();
        BuildObjects();
        BuildForeground();
        BuildWater();
        TuneScene(scene);
        StampPieces(root.Cast<Transform>(), edits);

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log(LogTag + "꾸몄어요. 땅·발판 타일 그림은 끄고(충돌은 그대로) 구운 그림으로 덮었어요.");
        return true;
    }

    private static bool FindTilemaps(Scene scene)
    {
        ground = platform = null;
        foreach (GameObject go in scene.GetRootGameObjects())
        foreach (Tilemap tm in go.GetComponentsInChildren<Tilemap>(true))
        {
            string n = tm.name.ToLowerInvariant();
            if (n.Contains("ground")) ground = tm;
            else if (n.Contains("platform")) platform = tm;
        }
        if (ground == null) Debug.LogError(LogTag + "Tilemap_Ground를 못 찾았어요.");
        return ground != null;
    }

    // ───────────── 1) 땅 ─────────────

    private static void BuildTerrain(TilemapRenderer gr)
    {
        var regions = new[]
        {
            new TerrainSkinBaker.Region(-160, -48, -24, 36, 1, TerrainSkinBaker.Cave),
            new TerrainSkinBaker.Region(-24, -48, 176, 100, 0, TerrainSkinBaker.Forest),
            new TerrainSkinBaker.Region(110, -48, 176, 30, 2, TerrainSkinBaker.Mine),
            new TerrainSkinBaker.Region(100, 47, 176, 100, 2, TerrainSkinBaker.Cold),
            new TerrainSkinBaker.Region(92, 25, 98, 55, 10, TerrainSkinBaker.Bark),   // 당산나무 줄기
        };
        List<TerrainSkinBaker.Piece> pieces = TerrainSkinBaker.Bake(ground, regions, TerrainSkinBaker.Forest);

        Transform group = Group("땅 그림 (구움)");
        foreach (TerrainSkinBaker.Piece p in pieces)
        {
            Sprite s = AssetDatabase.LoadAssetAtPath<Sprite>(p.path);
            if (s == null) { Debug.LogWarning(LogTag + "땅 그림을 못 읽었어요: " + p.path); continue; }
            SpriteRenderer sr = Make(System.IO.Path.GetFileNameWithoutExtension(p.path), group, p.position, s);
            sr.sortingLayerID = groundLayer;
            sr.sortingOrder = groundOrder;
        }
        gr.enabled = false;
    }

    // ───────────── 2) 발판 ─────────────

    private static void BuildPlanks()
    {
        if (platform == null) return;
        Sprite plank = StoryArtImportRule.Load("Plank_Tile");
        TilemapRenderer pr = platform.GetComponent<TilemapRenderer>();
        if (plank == null || pr == null) return;

        Transform group = Group("발판 그림");
        platform.CompressBounds();
        BoundsInt b = platform.cellBounds;
        Vector3 cell = platform.layoutGrid != null ? platform.layoutGrid.cellSize : Vector3.one;
        for (int y = b.yMin; y < b.yMax; y++)
        {
            int start = int.MinValue;
            for (int x = b.xMin; x <= b.xMax; x++)
            {
                bool has = x < b.xMax && platform.HasTile(new Vector3Int(x, y, 0));
                if (has && start == int.MinValue) start = x;
                if (has || start == int.MinValue) continue;
                Vector3 a = platform.CellToWorld(new Vector3Int(start, y, 0));
                float w = (x - start) * cell.x;
                SpriteRenderer sr = Make("Plank", group, new Vector3(a.x + w * 0.5f, a.y + cell.y, 0f), plank);
                sr.drawMode = SpriteDrawMode.Tiled;
                sr.size = new Vector2(w, plank.bounds.size.y);
                sr.sortingLayerID = pr.sortingLayerID;
                sr.sortingOrder = pr.sortingOrder + 1;
                start = int.MinValue;
            }
        }
        pr.enabled = false;
    }

    // ───────────── 3) 배경 ─────────────

    private static void BuildBackdrops()
    {
        Transform group = Group("배경 (구역별)");
        // 미드저니 배경(흐리고 단순한 한 장)이 온 구역은 가까운 층을 안 쓴다.
        Backdrop(group, "동굴", new[] { "Cave" }, "BG_Cave_Far", null, -6f, Color.white, Color.white);
        Backdrop(group, "숲", new[] { "Forest" }, "BG_Forest_Far", null, 30f, Color.white, Color.white);
        // 쉼터는 분위기 구역(Rest)과 같이 바뀐다. 아래쪽 안개가 밝아서 살짝 낮춘다.
        Backdrop(group, "쉼터", new[] { "Rest" }, "BG_Rest_Far", null, 58f, new Color(0.82f, 0.82f, 0.88f), Color.white);
        Backdrop(group, "신목 (당산나무 윗가지)", new[] { "Cold" }, "BG_Sinmok_Far", null, 72f, Color.white, Color.white);
        Backdrop(group, "갱도", new[] { "Mine" }, "BG_Mine_Far", null, -10f, Color.white, Color.white);

        // 구역 안의 작은 장소: 들어가면 그 장소 배경이 구역 배경 위로 서서히 덮인다
        AreaBackdrop(group, "석굴 사당", "BG_Shrine_Far", -84, -8, -26, 30, Color.white);
        AreaBackdrop(group, "서천꽃밭", "BG_Seocheon_Far", 104, 62, 128, 84, Color.white);
    }

    private static void Backdrop(Transform parent, string name, string[] moods, string far, string mid, float anchorCellY, Color farTint, Color midTint)
    {
        Transform g = new GameObject(name).transform;
        g.SetParent(parent, false);
        ZoneFade fade = g.gameObject.AddComponent<ZoneFade>();
        var presets = new List<MoodPreset>();
        foreach (string m in moods)
        {
            MoodPreset p = AssetDatabase.LoadAssetAtPath<MoodPreset>(MoodDir + "/Mood_" + m + ".asset");
            if (p != null) presets.Add(p);
        }
        fade.presets = presets.ToArray();

        float anchor = W(0f, anchorCellY).y;
        // 패럴랙스 없음: 배경은 화면에 고정 (움직이면 정신없어서). 깊이는 안개·조명으로만 준다.
        Layer(g, "먼 층", far, anchor, 1f, 1f, OrderFar, farTint);
        if (!string.IsNullOrEmpty(mid)) Layer(g, "가까운 층", mid, anchor - 2f, 1f, 1f, OrderMid, midTint);
    }

    // 칸 사각형 (x0,y0)~(x1,y1) 안에 카메라가 있을 때만 보이는 배경. 그림이 아직 없으면 건너뛴다.
    private static void AreaBackdrop(Transform parent, string name, string sprite, float x0, float y0, float x1, float y1, Color tint)
    {
        if (StoryArtImportRule.Load(sprite) == null) return;
        Transform g = new GameObject(name).transform;
        g.SetParent(parent, false);
        ZoneFade fade = g.gameObject.AddComponent<ZoneFade>();
        fade.useArea = true;
        Vector3 a = W(x0, y0), b = W(x1, y1);
        fade.area = Rect.MinMaxRect(a.x, a.y, b.x, b.y);
        fade.feather = 6f;
        Layer(g, "먼 층", sprite, (a.y + b.y) * 0.5f, 1f, 1f, OrderFar + 1, tint);
    }

    private static void Layer(Transform parent, string name, string sprite, float anchorY, float fx, float fy, int order, Color tint)
    {
        Sprite s = StoryArtImportRule.Load(sprite);
        if (s == null) return;
        SpriteRenderer sr = Make(name, parent, new Vector3(0f, anchorY, 0f), s);
        sr.drawMode = SpriteDrawMode.Tiled;
        sr.size = s.bounds.size;
        sr.sortingLayerName = "BackGround";
        sr.sortingOrder = order;
        sr.color = tint;
        if (unlit != null) sr.sharedMaterial = unlit;
        ParallaxBackdrop p = sr.gameObject.AddComponent<ParallaxBackdrop>();
        p.followX = fx;
        p.followY = fy;
        p.anchorY = anchorY;
    }

    // ───────────── 4) 큰 장식 ─────────────

    private static void BuildLandmarks()
    {
        Transform group = Group("큰 장식");
        SpriteRenderer tree = Prop(group, "당산나무", "Landmark_Dangsan", W(95f, 25f), "BackGround", OrderLandmark);
        if (tree != null && unlit != null) tree.sharedMaterial = unlit;

        SpriteRenderer view = Prop(group, "전망창 밖 고을", "Window_View", W(-70f, 20f), "BackGround", OrderLandmark - 1);
        if (view != null && unlit != null) view.sharedMaterial = unlit;
    }

    // ───────────── 5) 단서 ─────────────

    private const string ClueGroupName = "단서 (관찰)";
    private const string WispPrefab = "Assets/Prefabs/Lighting/Lights/Light_Wisp.prefab";

    private static void BuildClues()
    {
        Transform group = Group(ClueGroupName);
        Sprite bust = AssetDatabase.LoadAssetAtPath<Sprite>(NaBust);

        GameObject lotus = Clue(group, bust, "lotus_bud", "연꽃 봉오리", Floor(-147f, -31f), null, Vector3.zero, false,
            "뿌리굴 깊은 곳, 뿌리 끝에 핀 커다란 연꽃 봉오리.", "\"…아직 따뜻해.\"",
            "꽃잎 안쪽에 물기가 남아 있다. 나는 정말 여기서 태어난 걸까?");
        AddLotus(lotus, 3.4f);
        Clue(group, bust, "fox_mural", "여우 벽화", Floor(-151.5f, -31f), "Fox_Mural", new Vector3(0f, 5f, 0f), true,
            "동굴 벽에 여우 여인이 그려져 있다.", "\"꼬리가… 하나, 둘…\n  아홉.\"",
            "나는 꼬리가 하나뿐인데. 처음 보는 그림인데도 이상하게 낯설지 않다.");
        Clue(group, bust, "two_cups", "잔 두 개", Floor(-67f, -2f), "Cups_Table", Vector3.zero, false,
            "석굴 사당 안, 작은 상 위에 잔이 두 개 놓여 있다.", "\"한쪽 잔에만 마른 술 자국이…\"",
            "누군가 이곳에서 둘이 마주 앉아 있었던 모양이다.");
        Clue(group, bust, "window", "전망창", Floor(-70f, 13f), null, new Vector3(0f, 6f, 0f), false,
            "바위 틈 너머로 절벽 마을이 내려다보인다.", "\"지붕마다 검은 그을음이…\"",
            "고을 한가운데 커다란 나무가 서 있다. 저기로 가야 할 것 같다.");
        Clue(group, bust, "geumjul", "금줄", Floor(66f, 25f), "Geumjul", Vector3.zero, false,
            "새끼줄에 하얀 종이가 매달려 있다.", "\"잡것은 넘지 못한다.\"",
            "어디선가 들은 말이 떠오른다. 이 줄 너머는 지켜지는 곳인가 보다.");
        Clue(group, bust, "stele", "비석", Floor(183f, 42f), "Stele", Vector3.zero, false,
            "오래된 비석에 글자가 새겨져 있다.", "\"여울이 멈춘 해.\"",
            "글자가 많이 닳았다. 아주 오래전 일인 것 같다.");
        Clue(group, bust, "village_map", "고을 지도", Floor(187.5f, 42f), "Village_Map", Vector3.zero, false,
            "벽에 붙은 낡은 고을 지도.", "\"당산나무에서 번진 검은 얼룩\"",
            "그을음이… 여기서부터 시작된 걸까?");
    }

    private static GameObject Clue(Transform parent, Sprite bust, string id, string name, Vector3 pos, string art, Vector3 artOffset, bool onWall,
        string summary, string quote, string body)
    {
        GameObject go = new GameObject("단서 · " + name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;

        // 그림 가운데 (빛·사진·안내 자리)
        Vector3 center = artOffset + Vector3.up * 1.2f;
        float artTop = artOffset.y + 2.4f;
        if (!string.IsNullOrEmpty(art))
        {
            SpriteRenderer sr = Prop(go.transform, "그림", art, pos + artOffset, onWall ? "BackGround" : null, onWall ? OrderWall : groundOrder - 1);
            if (sr != null)
            {
                center = artOffset + Vector3.up * sr.bounds.size.y * 0.5f;
                artTop = artOffset.y + sr.bounds.size.y;
            }
        }

        BoxCollider2D box = go.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        box.size = new Vector2(2.8f, 3.2f);
        box.offset = new Vector2(0f, 1.6f);

        ClueSpot clue = go.AddComponent<ClueSpot>();
        clue.id = id;
        clue.bust = bust;
        clue.title = name;
        clue.summary = summary;
        clue.quote = quote;
        clue.body = body;
        clue.photoOffset = center;

        KeyPrompt prompt = go.AddComponent<KeyPrompt>();
        prompt.key = "↑";
        prompt.label = "관찰";
        prompt.offset = new Vector3(0f, Mathf.Min(artTop, onWall ? 9.5f : 3.4f) + 0.4f, 0f);

        AddAura(go, pos + center, onWall ? 3.6f : 2.6f);
        return go;
    }

    // 깨어나는 연꽃: 닫힘 → 핌 두 장 (그림이 없으면 예전 임시 봉오리)
    private static void AddLotus(GameObject clueObject, float height)
    {
        Sprite closed = StoryArtImportRule.LoadObject("Obj_Cave_Lotus_Closed");
        Sprite open = StoryArtImportRule.LoadObject("Obj_Cave_Lotus_Open");
        Vector3 pos = clueObject.transform.position;
        if (closed == null || open == null)
        {
            Prop(clueObject.transform, "그림", "Lotus_Bud", pos, null, groundOrder - 1);
            return;
        }

        SpriteRenderer flower = Make("연꽃", clueObject.transform, pos + Vector3.down * 0.25f, open);
        float scale = height / Mathf.Max(0.01f, open.bounds.size.y);
        flower.transform.localScale = Vector3.one * scale;
        flower.sortingLayerID = groundLayer;
        flower.sortingOrder = groundOrder - 1;

        // 핀 꽃 가운데 (그림 높이의 62% 지점)
        Vector3 heart = pos + Vector3.up * (height * 0.62f - 0.25f);
        SpriteRenderer glow = Make("꽃 속 빛", clueObject.transform, heart, AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Lighting/Mood_SoftDot.png"));
        if (glow.sprite != null)
        {
            glow.sharedMaterial = additive;
            glow.color = new Color(1f, 0.76f, 0.42f, 0.7f);   // 따뜻한 빛
            glow.transform.localScale = Vector3.one * 1.5f;
            glow.sortingLayerName = "Effects";
            glow.sortingOrder = 4;
        }

        LotusCradle cradle = clueObject.AddComponent<LotusCradle>();
        cradle.flower = flower;
        cradle.closedSprite = closed;
        cradle.openSprite = open;
        cradle.glow = glow.sprite != null ? glow : null;

        // 사진·안내 패널 자리도 큰 꽃에 맞춘다
        ClueSpot clue = clueObject.GetComponent<ClueSpot>();
        if (clue != null) clue.photoOffset = heart - pos;
        KeyPrompt prompt = clueObject.GetComponent<KeyPrompt>();
        if (prompt != null) prompt.offset = new Vector3(0f, height + 0.4f, 0f);
        ClueAura aura = clueObject.GetComponent<ClueAura>();
        if (aura != null)
        {
            if (aura.glowLight != null) aura.glowLight.transform.position = heart;
            if (aura.sparkles != null) aura.sparkles.transform.position = heart;
        }
    }

    // 단서 힌트: 큰 빛 대신 작은 빛가루 몇 개가 반짝이며 떠오른다 (관찰하면 빛이 터진다)
    private static void AddAura(GameObject clueObject, Vector3 center, float radius)
    {
        ClueAura aura = clueObject.AddComponent<ClueAura>();
        var sparkGo = new GameObject("빛가루");
        sparkGo.transform.SetParent(clueObject.transform, false);
        sparkGo.transform.position = center;
        ParticleSystem ps = sparkGo.AddComponent<ParticleSystem>();
        var settings = new MoodParticleSettings
        {
            additive = true,
            color = new Color(1f, 0.93f, 0.75f, 0.95f),
            rate = 3.5f,
            lifetime = 2.2f,
            size = new Vector2(0.03f, 0.07f),
            velocity = new Vector2(0f, 0.22f),
            wobble = 0.12f,
        };
        MoodParticles.Configure(ps, settings, additive, "Effects", 6, new Vector2(radius * 0.6f, radius * 0.5f));
        aura.sparkles = ps;
    }

    // ───────────── 단서만 다시 놓기 ─────────────

    [MenuItem("Project Lx/Story/스토리 테스트 맵 단서만 다시 놓기")]
    private static void ReplaceCluesMenu()
    {
        if (EditorApplication.isPlaying) return;
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
        if (!FindTilemaps(scene)) return;
        StoryArtImportRule.ReimportAll();
        unlit = AssetDatabase.LoadAssetAtPath<Material>(UnlitMat);
        additive = AssetDatabase.LoadAssetAtPath<Material>(AdditiveMat);
        rng = new System.Random(1203);
        TilemapRenderer gr = ground.GetComponent<TilemapRenderer>();
        groundLayer = gr.sortingLayerID;
        groundOrder = gr.sortingOrder;

        root = null;
        foreach (GameObject go in scene.GetRootGameObjects())
            if (go.name == RootName) root = go.transform;
        if (root == null) root = new GameObject(RootName).transform;
        var edits = new HandEdits();
        foreach (string old in new[] { ClueGroupName, "단서 (살피기)" })
        {
            Transform t = root.Find(old);
            if (t == null) continue;
            ReadHandEdits(root, t, edits);
            Object.DestroyImmediate(t.gameObject);
        }

        BuildClues();
        StampPieces(new[] { root.Find(ClueGroupName) }, edits);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log(LogTag + "단서를 새로 놓았어요 (힌트 빛 · 빛가루 · 관찰 패널 · 수록 정보).");
    }

    // ───────────── 6) 소품 ─────────────

    private static void BuildProps()
    {
        Transform group = Group("소품");
        Prop(group, "보주 제단", "Altar_Stone", Floor(-136f, -31f), null, groundOrder - 1);

        // 동굴 아래 그을음 웅덩이 (떨어지면 느려지는 곳)
        for (float x = -125f; x <= -59f; x += 2.3f)
        {
            SpriteRenderer s = Prop(group, "그을음", "Soot_Puddle", W(x, -37.35f), null, groundOrder + 1);
            if (s != null) s.flipX = rng.Next(2) == 0;
        }
        Prop(group, "그을음 (숲)", "Soot_Puddle", Floor(40f, 14f) + Vector3.down * 0.3f, null, groundOrder + 1);
        Prop(group, "그을음 (숲) 2", "Soot_Puddle", Floor(42.2f, 14f) + Vector3.down * 0.3f, null, groundOrder + 1);

        // 무너지는 다리
        Sprite bridge = StoryArtImportRule.Load("Bridge_Plank");
        if (bridge != null)
        {
            SpriteRenderer sr = Make("무너지는 다리", group, W(-47f, -1f), bridge);
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.size = new Vector2(6f, bridge.bounds.size.y);
            sr.sortingLayerID = groundLayer;
            sr.sortingOrder = groundOrder + 1;
        }

        // 종유석 (기믹 자리)
        Stalactite(group, W(-111f, -17f), 0.9f, groundOrder + 1);
        for (int i = 0; i < 5; i++) Stalactite(group, W(-43.5f + i * 3f, -9f), 0.7f + 0.1f * (i % 2), groundOrder + 1);

        // 쉼터 석등
        Prop(group, "석등 1", "Lantern_Stone", Floor(174.5f, 42f), null, groundOrder - 1);
        Prop(group, "석등 2", "Lantern_Stone", Floor(191.5f, 42f), null, groundOrder - 1);

        // 서천꽃밭 가장자리 (아직 못 가는 곳: 그림만)
        float[] xs = { 113.6f, 115f, 116.3f, 117.5f, 118.6f };
        for (int i = 0; i < xs.Length; i++)
        {
            SpriteRenderer f = Prop(group, "서천꽃 " + (i + 1), "Lotus_Open", Floor(xs[i], 69f), null, groundOrder - 1);
            if (f == null) continue;
            f.transform.localScale = Vector3.one * (0.55f + 0.12f * ((i * 7) % 4));
            f.color = new Color(1f, 0.92f, 1f);
        }
    }

    // ───────────── 미드저니 오브젝트 (Assets/Sprites/Story/Objects) ─────────────
    // 그림이 없으면 건너뛴다. 크기는 칸 단위 높이. 같은 그림을 색·좌우만 바꿔 여러 구역에 돌려 쓴다.

    // 동굴용 그림(Obj_Cave_*)은 미리 청록빛으로 바꿔 둔 것, 숲용(Obj_Forest_*)은 원래 색.
    private static readonly Color MidTint = new Color(0.92f, 0.95f, 0.95f);
    private static readonly Color BackTint = new Color(0.72f, 0.78f, 0.8f);     // 뒤 층: 조금 더 어둡게

    private static void BuildObjects()
    {
        Transform group = Group("오브젝트 (그림)");

        // 뿌리굴: 이끼 바위 · 기둥 구간 뒤로 지나가는 큰 뿌리 아치
        Obj(group, "Obj_Cave_MossRock_A", Floor(-141f, -31f), 1.6f, false, MidTint, false);
        Obj(group, "Obj_Cave_MossRock_A", Floor(-124f, -28f), 1.1f, false, MidTint, true);
        Obj(group, "Obj_Cave_MossRock_A", Floor(-95f, -37f), 1.3f, false, MidTint, false);
        Obj(group, "Obj_Cave_RootArch_A", Floor(-130f, -31f) + Vector3.down * 0.6f, 7f, true, BackTint, false);
        Obj(group, "Obj_Cave_RootArch_A", Floor(-40f, 26f) + Vector3.down * 0.4f, 5f, true, BackTint, true);

        // 신목 고을 숲: 원래 색 그대로
        Obj(group, "Obj_Forest_MossRock_A", Floor(24f, 17f, 10), 1.4f, false, Color.white, false);
        Obj(group, "Obj_Forest_MossRock_A", Floor(56f, 20f, 10), 1.8f, false, Color.white, true);
        Obj(group, "Obj_Forest_RootArch_A", Floor(84f, 25f, 10) + Vector3.down * 0.5f, 6f, true, new Color(0.8f, 0.82f, 0.8f), false);

        // 석굴 사당 (제단 방): 감실 바위 · 돌 등잔 (등잔 위에 따뜻한 불빛)
        Obj(group, "Obj_Shrine_Niche_A", Floor(-80.5f, -2f), 3.2f, false, Color.white, false);
        Obj(group, "Obj_Shrine_Niche_A", Floor(-52f, -2f) + Vector3.down * 0.3f, 4.5f, true, BackTint, true);
        Lamp(group, Floor(-76.6f, -2f), 1.6f);   // 제단(x -74) 양옆
        Lamp(group, Floor(-71.4f, -2f), 1.6f);

        // 신목 고을: 축대 돌담
        Obj(group, "Obj_Village_StoneWall_A", Floor(12f, 17f, 10), 2.4f, false, Color.white, false);
        Obj(group, "Obj_Village_StoneWall_A", Floor(46f, 17f, 10), 2.0f, false, Color.white, true);
        Obj(group, "Obj_Village_StoneWall_A", Floor(72f, 25f, 10), 2.6f, false, Color.white, false);

        // 그을음 갱도: 뒤 벽을 따라 버팀목을 줄지어 (번갈아 뒤집어 반복이 덜 보이게)
        int i = 0;
        for (float x = 116f; x < 172f; x += 9f, i++)
            Obj(group, "Obj_Mine_Beam_A", Floor(x, -38f, 14) + Vector3.down * 0.3f, 6f, true, new Color(0.62f, 0.56f, 0.6f), i % 2 == 1);
    }


    // bottom = 바닥 가운데, height = 칸 단위 높이, back = 땅 뒤 배경 층에 둘지
    // 프리팹(FG_Back_…)이 있으면 그걸 놓는다 (씬에서 끌어다 쓰는 것과 같은 물건). 없으면 그림만.
    private static void Obj(Transform parent, string name, Vector3 bottom, float height, bool back, Color tint, bool flip)
    {
        GameObject prefab = StoryObjectPrefabBuilder.BackPrefabFor(name);
        SpriteRenderer sr;
        if (prefab != null)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.position = bottom;
            go.transform.localScale = Vector3.one * (height / StoryObjectPrefabBuilder.HeightOf(name));
            sr = go.GetComponentInChildren<SpriteRenderer>();
            if (sr == null) return;
        }
        else
        {
            Sprite s = StoryArtImportRule.LoadObject(name);
            if (s == null) return;
            sr = Make(name, parent, bottom, s);
            sr.transform.localScale = Vector3.one * (height / Mathf.Max(0.01f, s.bounds.size.y));
            sr.sortingLayerID = groundLayer;
            sr.sortingOrder = groundOrder - 1;
        }
        sr.flipX = flip;
        sr.color = tint;
        if (back) { sr.sortingLayerName = "BackGround"; sr.sortingOrder = OrderWall - 5; }
    }

    // 돌 등잔 (프리팹이면 불빛이 이미 들어 있다)
    private static void Lamp(Transform parent, Vector3 bottom, float height)
    {
        bool hasPrefab = StoryObjectPrefabBuilder.BackPrefabFor("Obj_Shrine_StoneLamp_A") != null;
        Obj(parent, "Obj_Shrine_StoneLamp_A", bottom, height, false, Color.white, false);
        if (hasPrefab || StoryArtImportRule.LoadObject("Obj_Shrine_StoneLamp_A") == null) return;
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Lighting/Lights/Light_OilLamp.prefab");
        if (prefab == null) return;
        var light = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        light.name = "등잔 불빛";
        light.transform.position = bottom + Vector3.up * height * 0.95f;
    }

    private static void Stalactite(Transform parent, Vector3 top, float scale, int order)
    {
        SpriteRenderer s = Prop(parent, "종유석", "Stalactite", top, null, order);
        if (s != null) s.transform.localScale = Vector3.one * scale;
    }

    // 땅 윗면·천장을 따라 풀·종유석을 흩뿌린다
    private static void BuildScatter()
    {
        Transform group = Group("흩뿌린 풀·종유석");
        Sprite grass = StoryArtImportRule.Load("Grass_Tuft");
        Sprite drip = StoryArtImportRule.Load("Stalactite");
        Vector3 o = W(0f, 0f);
        ground.CompressBounds();
        BoundsInt b = ground.cellBounds;
        for (int x = b.xMin; x < b.xMax; x++)
        for (int y = b.yMin; y < b.yMax; y++)
        {
            if (!Has(x, y)) continue;
            bool cave = x < -24;
            bool cold = x >= 100 && y >= 47;
            bool mine = x >= 110 && y < 30;

            // 윗면 풀
            if (!cave && !cold && !mine && grass != null && !Has(x, y + 1) && !Has(x, y + 2) && rng.NextDouble() < 0.14)
            {
                bool front = rng.NextDouble() < 0.25;
                SpriteRenderer s = Make("풀", group, new Vector3(o.x + x + (float)rng.NextDouble(), o.y + y + 0.92f, 0f), grass);
                s.transform.localScale = Vector3.one * (0.8f + (float)rng.NextDouble() * 0.6f);
                s.flipX = rng.Next(2) == 0;
                if (front) { s.sortingLayerName = "GroundCover"; s.sortingOrder = 5; s.color = new Color(0.55f, 0.65f, 0.55f); }
                else { s.sortingLayerID = groundLayer; s.sortingOrder = groundOrder + 2; }
            }

            // 동굴 천장 종유석
            if ((cave || mine) && drip != null && !Has(x, y - 1) && !Has(x, y - 2) && !Has(x, y - 3) && rng.NextDouble() < 0.07)
            {
                SpriteRenderer s = Make("종유석", group, new Vector3(o.x + x + 0.5f, o.y + y + 0.35f, 0f), drip);
                s.transform.localScale = Vector3.one * (0.35f + (float)rng.NextDouble() * 0.5f);
                s.sortingLayerID = groundLayer;
                s.sortingOrder = groundOrder - 1;
                if (mine) s.color = new Color(1f, 0.8f, 0.7f);
            }
        }
    }

    // ───────────── 전경 실루엣 (화면 앞, 제자리에 고정) ─────────────

    private static void BuildForeground()
    {
        Transform group = Group("전경 실루엣");
        Fg(group, "FG_Roots", W(-140f, -16f), 1f);
        Fg(group, "FG_Roots", W(-98f, -13f), 1.2f);
        Fg(group, "FG_Roots", W(-66f, 9f), 0.9f);
        Fg(group, "FG_Roots", W(-40f, 34f), 1f);
        Fg(group, "FG_Stakes", Floor(168f, 42f) + Vector3.down * 1f, 1f);
    }

    private static void Fg(Transform parent, string sprite, Vector3 pos, float scale)
    {
        SpriteRenderer s = Prop(parent, sprite, sprite, pos, "GroundCover", 100);
        if (s == null) return;
        s.transform.localScale = Vector3.one * scale;
        s.flipX = rng.Next(2) == 0;
        if (unlit != null) s.sharedMaterial = unlit;
        s.color = new Color(0.05f, 0.06f, 0.07f, 0.95f);
    }

    // ───────────── 씬 정리 ─────────────

    private static void TuneScene(Scene scene)
    {
        foreach (GameObject go in scene.GetRootGameObjects())
            if (go.name.StartsWith("Background_Forest")) go.SetActive(false);   // 옛 산 배경 → 구역별 배경으로

        MoodDirector director = Object.FindAnyObjectByType<MoodDirector>();
        if (director != null)
        {
            director.hazeSortingOrder = OrderHaze;
            director.backdropSortingOrder = OrderBackdrop;
            EditorUtility.SetDirty(director);
            director.enabled = false;   // 임시 물체를 새 순서로 다시 만든다
            director.enabled = true;
        }

        // 그림이 들어간 자리의 색 상자는 숨긴다 (이름표·기즈모는 그대로)
        string[] dressed = { "연꽃 봉오리", "여우 벽화", "잔 두 개", "전망창", "비석", "고을 지도", "금줄", "서천꽃밭 가장자리",
                             "그을음 웅덩이", "그을음 웅덩이 (숲)", "무너지는 다리", "종유석", "종유석 줄" };
        var set = new HashSet<string>();
        foreach (string d in dressed) set.Add("[" + d + "]");
        foreach (StoryMarker m in Object.FindObjectsByType<StoryMarker>(FindObjectsInactive.Include))
        {
            if (!set.Contains(m.name)) continue;
            Transform fill = m.transform.Find("Fill");
            if (fill != null && fill.TryGetComponent(out SpriteRenderer sr)) sr.enabled = false;
        }
    }

    // 손으로 고친 자리를 모두 잊고, 처음 놓은 대로 다시 꾸민다
    [MenuItem("Project Lx/Story/스토리 테스트 맵: 손으로 고친 자리 잊고 다시 꾸미기")]
    private static void ForgetHandEditsMenu()
    {
        if (EditorApplication.isPlaying) return;
        if (!EditorUtility.DisplayDialog("다시 꾸미기", "손으로 옮기거나 지운 물건을 모두 처음 자리로 되돌릴까요?", "되돌리기", "그만두기")) return;
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
        foreach (GameObject go in scene.GetRootGameObjects())
            if (go.name == RootName) Object.DestroyImmediate(go);
        if (Dress()) EditorSceneManager.SaveScene(scene);
    }

    // ───────────── 물 ─────────────

    // 1막 테스트 맵에는 물을 두지 않는다 (물은 이무기 보스 맵 바닥용: WaterPoolBuilder.Place / Water_Pool 프리팹)
    private static void BuildWater() { }

    // ───────────── 손으로 고친 자리 기억하기 ─────────────
    // 메뉴가 놓은 물건(묶음 바로 아래)마다 DressedPiece로 "놓은 자리"를 적어 둔다.
    // 다시 꾸밀 때 그 자리와 달라진 물건 = 손으로 옮긴 것 → 새로 놓은 뒤 옮긴 자리로 되돌린다.
    // 목록에 있었는데 사라진 물건 = 손으로 지운 것 → 새로 놓은 뒤 다시 지운다.
    // (같은 묶음 안에서 같은 이름 물건의 순서로 알아보므로, 코드에서 물건을 끼워 넣으면 순서가 밀릴 수 있다)

    private class HandEdits
    {
        public readonly Dictionary<string, (Vector3 pos, Quaternion rot, Vector3 scale, bool active)> moved =
            new Dictionary<string, (Vector3, Quaternion, Vector3, bool)>();
        public readonly HashSet<string> deleted = new HashSet<string>();
    }

    // only가 있으면 그 묶음만 읽는다
    private static void ReadHandEdits(Transform oldRoot, Transform only, HandEdits edits)
    {
        var present = new HashSet<string>();
        Transform scope = only != null ? only : oldRoot;
        foreach (DressedPiece p in scope.GetComponentsInChildren<DressedPiece>(true))
        {
            if (string.IsNullOrEmpty(p.key)) continue;
            present.Add(p.key);
            Transform t = p.transform;
            if (p.Moved || !p.gameObject.activeSelf)
                edits.moved[p.key] = (t.localPosition, t.localRotation, t.localScale, p.gameObject.activeSelf);
        }
        DressedRoot list = oldRoot.GetComponent<DressedRoot>();
        if (list == null) return;
        string prefix = only != null ? only.name + "/" : null;
        foreach (string k in list.keys)
            if (!present.Contains(k) && (prefix == null || k.StartsWith(prefix))) edits.deleted.Add(k);
    }

    private static void StampPieces(IEnumerable<Transform> groups, HandEdits edits)
    {
        DressedRoot list = root.GetComponent<DressedRoot>();
        if (list == null) list = root.gameObject.AddComponent<DressedRoot>();
        var known = new HashSet<string>(list.keys);
        var counts = new Dictionary<string, int>();
        var remove = new List<GameObject>();
        int moved = 0;
        foreach (Transform group in groups)
        {
            if (group == null) continue;
            var children = new List<Transform>();
            foreach (Transform t in group) children.Add(t);
            foreach (Transform t in children)
            {
                string baseKey = group.name + "/" + t.name;
                counts.TryGetValue(baseKey, out int n);
                counts[baseKey] = n + 1;
                string key = baseKey + "#" + n;

                DressedPiece p = t.GetComponent<DressedPiece>();
                if (p == null) p = t.gameObject.AddComponent<DressedPiece>();
                p.key = key;
                p.placedPosition = t.localPosition;
                p.placedRotation = t.localRotation;
                p.placedScale = t.localScale;
                if (known.Add(key)) list.keys.Add(key);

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
        if (moved > 0 || remove.Count > 0)
            Debug.Log(LogTag + $"손으로 고친 물건을 지켰어요: 옮긴 것 {moved}개, 지운 것 {remove.Count}개.");
    }

    // ───────────── 도구 ─────────────

    private static Vector3 W(float x, float y)
    {
        Vector3 o = ground.CellToWorld(Vector3Int.zero);
        return new Vector3(o.x + x, o.y + y, 0f);
    }

    private static bool Has(int x, int y) => ground.HasTile(new Vector3Int(x, y, 0));

    /// <summary>(x, y) 근처에서 실제 바닥 윗면을 찾는다 (위아래 range칸). 못 찾으면 그대로.</summary>
    private static Vector3 Floor(float x, float y, int range = 6)
    {
        int cx = Mathf.FloorToInt(x), cy = Mathf.RoundToInt(y);
        for (int k = 0; k <= range; k++)
        foreach (int top in new[] { cy + k, cy - k })
            if (Has(cx, top - 1) && !Has(cx, top) && !Has(cx, top + 1))
                return W(x, top);
        return W(x, y);
    }

    private static Transform Group(string name)
    {
        Transform t = new GameObject(name).transform;
        t.SetParent(root, false);
        return t;
    }

    private static SpriteRenderer Make(string name, Transform parent, Vector3 pos, Sprite sprite)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        return sr;
    }

    // layer가 null이면 땅과 같은 층
    private static SpriteRenderer Prop(Transform parent, string name, string sprite, Vector3 pos, string layer, int order)
    {
        Sprite s = StoryArtImportRule.Load(sprite);
        if (s == null) { Debug.LogWarning(LogTag + "그림이 없어요: " + sprite); return null; }
        SpriteRenderer sr = Make(name, parent, pos, s);
        if (layer == null) sr.sortingLayerID = groundLayer; else sr.sortingLayerName = layer;
        sr.sortingOrder = order;
        return sr;
    }

    private static SpriteRenderer Child(Transform parent, string name, string sprite, string layer, int order, Material mat)
    {
        SpriteRenderer sr = Prop(parent, name, sprite, parent.position, layer, order);
        if (sr != null && mat != null) sr.sharedMaterial = mat;
        return sr;
    }
}
