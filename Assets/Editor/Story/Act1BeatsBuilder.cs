using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// 스토리 테스트 맵 1막 연출 두 개를 놓는다.
///   - 보주 만남 (동굴 제단, 보주 자리): 보주 + 깃털구름 유물(더블 점프)
///   - 가람 첫 만남 (동굴 출구 앞): 연출 끝나면 바로 추격 구간 시작
/// 다시 돌리면 [1막 연출] 묶음을 지우고 새로 만든다. 대사는 만든 뒤 인스펙터에서 고쳐도 된다.
/// </summary>
public static class Act1BeatsBuilder
{
    private const string MenuPath = "Project Lx/Story/1막 연출 놓기 (보주 만남 · 가람 첫 만남)";
    private const string LogTag = "[Act1BeatsBuilder] ";
    private const string ScenePath = "Assets/Scenes/Test/Test_F01_Story.unity";
    private const string RootName = "[1막 연출]";
    private const string RelicPath = "Assets/ScriptableObjects/Relic/Relic_Body/Relic_FeatherCloud.asset";
    private const string NaBust = "Assets/Resources/Story/Portraits/Portrait_Na_Default.png";
    private const string GaramBust = "Assets/Resources/Story/Portraits/Portrait_Garam_Temp.png";
    private const string GlowSprite = "Assets/Sprites/Lighting/Mood_SoftDot.png";
    private const string AdditiveMat = "Assets/Materials/Lighting/M_Mood_Additive.mat";

    private static Tilemap ground;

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
        if (Place()) EditorSceneManager.SaveScene(scene);
    }

    [MenuItem(MenuPath, true)]
    private static bool CanMenu() => !EditorApplication.isPlaying && AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null;

    /// <summary>지금 열린 스토리 테스트 씬에 놓는다 (저장은 부른 쪽이).</summary>
    public static bool Place()
    {
        Scene scene = SceneManager.GetActiveScene();
        ground = null;
        foreach (GameObject go in scene.GetRootGameObjects())
        {
            if (go.name == RootName) { Object.DestroyImmediate(go); continue; }
            foreach (Tilemap tm in go.GetComponentsInChildren<Tilemap>(true))
                if (tm.name.ToLowerInvariant().Contains("ground")) ground = tm;
        }
        if (ground == null)
        {
            Debug.LogError(LogTag + "Tilemap_Ground를 못 찾았어요.");
            return false;
        }

        StoryArtImportRule.ReimportAll();
        Transform root = new GameObject(RootName).transform;
        PlaceOrbMeeting(root);
        if (root.gameObject.scene.name != GaramChaseSection.RemovedStoryScene)
            PlaceGaramMeeting(root);
        PlaceJumpHint(root);
        PlaceAreaTitles(root);
        HideMarkerFill("[보주]");
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log(LogTag + "보주 만남 · 가람 첫 만남 연출을 놓았어요.");
        return true;
    }

    // ───────── 보주 만남 ─────────

    private static void PlaceOrbMeeting(Transform root)
    {
        Vector3 floor = Floor(-136f, -31f);
        GameObject go = new GameObject("보주 만남");
        go.transform.SetParent(root, false);
        go.transform.position = floor;

        BoxCollider2D box = go.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        box.size = new Vector2(3.2f, 3.2f);
        box.offset = new Vector2(0f, 1.6f);

        Sprite naBust = AssetDatabase.LoadAssetAtPath<Sprite>(NaBust);
        OrbMeeting m = go.AddComponent<OrbMeeting>();
        m.relic = AssetDatabase.LoadAssetAtPath<RelicData>(RelicPath);
        if (m.relic == null) Debug.LogWarning(LogTag + "깃털구름 유물을 못 찾았어요: " + RelicPath);
        m.meetLines = new[]
        {
            Line("보주", "앗, 깨어났다! 괜찮아? 다치진 않았어?"),
            Line("나", "…구슬이, 말을 해?", naBust),
            Line("보주", "구슬 아니고 보주야! 이제부터 내가 옆에 꼭 붙어 있을게."),
        };
        m.giftLines = new[] { Line("보주", "아, 이것도 챙겨! 이거 있으면 공중에서 한 번 더 뛸 수 있어.") };

        Vector3 orbPos = floor + new Vector3(0f, 2.1f, 0f);   // 제단(높이 1.3) 위
        // 게임에서 실제로 따라다니는 보주 그림을 쓴다 (없으면 임시 그림)
        Sprite orbSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/EnergyOrb/EnergyOrb.png");
        if (orbSprite == null) orbSprite = StoryArtImportRule.Load("Orb_Dim");
        m.orb = MakeSprite(go.transform, "보주 (흐림)", orbSprite, orbPos, "Effects", 4, null);
        if (m.orb != null)
        {
            float h = Mathf.Max(0.01f, orbSprite.bounds.size.y);
            m.orb.transform.localScale = Vector3.one * (0.7f / h);
            m.orb.color = new Color(0.85f, 0.85f, 0.95f, 0.8f);   // 아직 잠든 흐린 빛
        }
        m.glow = MakeSprite(go.transform, "보주 빛", AssetDatabase.LoadAssetAtPath<Sprite>(GlowSprite), orbPos, "Effects", 3,
            AssetDatabase.LoadAssetAtPath<Material>(AdditiveMat));
        if (m.glow != null)
        {
            m.glow.transform.localScale = Vector3.one * 2.4f;
            m.glow.color = new Color(0.75f, 0.78f, 1f, 0.55f);
        }

        KeyPrompt prompt = go.AddComponent<KeyPrompt>();
        prompt.key = "↑";
        prompt.label = "살피기";
        prompt.offset = new Vector3(0f, 3.4f, 0f);
    }

    // ───────── 가람 첫 만남 ─────────

    private static void PlaceGaramMeeting(Transform root)
    {
        GaramChaseSection chase = Object.FindAnyObjectByType<GaramChaseSection>(FindObjectsInactive.Include);
        if (chase == null) Debug.LogWarning(LogTag + "추격 구간(GaramChaseSection)이 씬에 없어요. 연출만 놓아요.");

        GameObject go = new GameObject("가람 첫 만남");
        go.transform.SetParent(root, false);
        go.transform.position = Floor(-14f, 31f);
        BoxCollider2D box = go.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        box.size = new Vector2(1.5f, 6f);
        box.offset = new Vector2(0f, 3f);

        Sprite garamBust = AssetDatabase.LoadAssetAtPath<Sprite>(GaramBust);
        GaramFirstMeeting m = go.AddComponent<GaramFirstMeeting>();
        m.chase = chase;
        m.garamLines = new[] { Line("검은 검사", "…그 보주를 내놓아라.", garamBust, DialogueData.BustSide.Right) };
        m.runLines = new[] { Line("보주", "저 사람 위험해! 일단 여기서 도망치자!") };
    }

    // ───────── 첫 점프 안내 ─────────

    // 기둥 건너기 구간. 필요한 순간에만 안내가 번쩍 펼쳐진다.
    //   첫 기둥 앞(깨어나는 방 끝): [C] 점프
    //   둘째 기둥 위: [C] + [C] 더블 점프 (보주 만남에서 깃털구름을 받았을 때만)
    private static void PlaceJumpHint(Transform root)
    {
        Hint(root, "안내 · 첫 점프", TutorialPreset.Jump, Floor(-130f, -31f), new Vector2(4f, 6f));
        Hint(root, "안내 · 더블 점프", TutorialPreset.DoubleJump, W(-116f, -36f), new Vector2(3f, 16f));
    }

    private static void Hint(Transform root, string name, TutorialPreset preset, Vector3 bottom, Vector2 size)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(root, false);
        go.transform.position = bottom;
        BoxCollider2D box = go.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        box.size = size;
        box.offset = new Vector2(0f, size.y * 0.5f);
        TutorialTrigger t = go.AddComponent<TutorialTrigger>();
        var so = new SerializedObject(t);
        so.FindProperty("preset").intValue = (int)preset;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ───────── 지역 이름 (맵 설정) ─────────
    // 1막 길은 모두 누군가 파 놓은 굴이다: 신목 뿌리가 판 뿌리굴 → 옛 사람들이 깎은 석굴 사당 → 절벽 마을 → 윗가지 / 갱도 → 어귀 사당

    private static void PlaceAreaTitles(Transform root)
    {
        Transform group = new GameObject("지역 이름").transform;
        group.SetParent(root, false);
        Area(group, "root_cave", "뿌리굴", "신목의 뿌리 아래", -146f, -31f, 8f, 8f);
        Area(group, "rock_shrine", "석굴 사당", "뿌리를 모시던 옛 자리", -66f, -6f, 4f, 14f);
        Area(group, "cliff_village", "신목 고을", "당산나무 아래 절벽 마을", 6f, 20f, 3f, 30f);
        Area(group, "upper_branches", "당산나무 윗가지", "그을음이 얼어붙은 곳", 104f, 47f, 3f, 20f);
        Area(group, "soot_mine", "그을음 갱도", "검은 덩이를 캐던 굴", 114f, -40f, 3f, 70f);
        Area(group, "village_gate", "고을 어귀 사당", "금줄 너머, 쉬어 가는 곳", 175f, 36f, 3f, 20f);
    }

    // (x, y) = 아래 가운데 (칸 좌표), w·h = 영역 크기
    private static void Area(Transform parent, string id, string title, string subtitle, float x, float y, float w, float h)
    {
        GameObject go = new GameObject("지역 · " + title);
        go.transform.SetParent(parent, false);
        go.transform.position = W(x, y);
        BoxCollider2D box = go.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        box.size = new Vector2(w, h);
        box.offset = new Vector2(0f, h * 0.5f);
        AreaTitleZone z = go.AddComponent<AreaTitleZone>();
        z.id = id;
        z.title = title;
        z.subtitle = subtitle;
    }

    // ───────── 도구 ─────────

    private static DialogueData.Line Line(string speaker, string text, Sprite bust = null, DialogueData.BustSide side = DialogueData.BustSide.Left)
        => new DialogueData.Line { speaker = speaker, text = text, bust = bust, side = side };

    private static SpriteRenderer MakeSprite(Transform parent, string name, Sprite sprite, Vector3 pos, string layer, int order, Material mat)
    {
        if (sprite == null) { Debug.LogWarning(LogTag + "그림이 없어요: " + name); return null; }
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingLayerName = layer;
        sr.sortingOrder = order;
        if (mat != null) sr.sharedMaterial = mat;
        return sr;
    }

    private static Vector3 W(float x, float y)
    {
        Vector3 o = ground.CellToWorld(Vector3Int.zero);
        return new Vector3(o.x + x, o.y + y, 0f);
    }

    private static bool Has(int x, int y) => ground.HasTile(new Vector3Int(x, y, 0));

    // (x, y) 근처의 실제 바닥 윗면
    private static Vector3 Floor(float x, float y, int range = 6)
    {
        int cx = Mathf.FloorToInt(x), cy = Mathf.RoundToInt(y);
        for (int k = 0; k <= range; k++)
        foreach (int top in new[] { cy + k, cy - k })
            if (Has(cx, top - 1) && !Has(cx, top) && !Has(cx, top + 1))
                return W(x, top);
        return W(x, y);
    }

    private static void HideMarkerFill(string markerName)
    {
        foreach (StoryMarker m in Object.FindObjectsByType<StoryMarker>(FindObjectsInactive.Include))
        {
            if (m.name != markerName) continue;
            Transform fill = m.transform.Find("Fill");
            if (fill != null && fill.TryGetComponent(out SpriteRenderer sr)) sr.enabled = false;
        }
    }
}
