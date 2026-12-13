using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// 스토리·연출 기능을 시험하는 테스트 씬을 한 번에 만든다. 메뉴 [Project Lx/Story/스토리 테스트 씬 만들기]
///
/// Assets/Scenes/Test/Test_Story.unity 에 1막 흐름이 그레이박스로 깔린다 (왼쪽 → 오른쪽):
///   아지트 동굴(봉오리·보주·첫 제단·떡밥) → 동굴 출구 → 가람 첫 만남 평지
///   → 신목 고을 추격(뿌리 턱·구덩이·오르막·숨은 구역) → 추운 구간 → 추격 끝 쉼터(제단·비석·지도)
///   → 가람전 아레나
/// 연출·떡밥·제단·NPC 자리는 StoryMarker(색 상자 + 이름표)로 표시한다.
///
/// 크기 기준 (플레이어 점프: 최대 높이 약 4.1, 평지 거리 약 8):
///   한 번에 오르는 턱 2.5 이하, 구덩이 폭 5 이하, 못 가는 숨은 구역은 5 이상 높게.
/// 카메라·UI·배경은 보스 테스트 씬과 같다 (GamePlay_Root, UI_Root, Background_Forest, Test_Alpha의 Main Camera).
/// 바닥은 회색 임시 상자다. 새 연출 기능은 이 씬에 프리팹으로 덧붙여 시험한다.
///
/// 이 씬을 열고 바로 Play 하면 된다. 다시 만들고 싶으면 메뉴를 다시 누르면 덮어쓴다.
/// </summary>
public static class StoryTestSceneBuilder
{
    private const string MenuPath = "Project Lx/Story/스토리 테스트 씬 만들기";
    private const string LogTag = "[StoryTestSceneBuilder] ";
    private const string SceneFolder = "Assets/Scenes/Test";
    private const string ScenePath = SceneFolder + "/Test_Story.unity";

    private const string AlphaScenePath = "Assets/Scenes/Test/Test_Alpha.unity";
    private const string GameplayRootPath = "Assets/Prefabs/Maps/GamePlay_Root.prefab";
    private const string UiRootPath = "Assets/Prefabs/UI/Core/UI_Root.prefab";
    private const string BackgroundPath = "Assets/Prefabs/Background/Background_Forest.prefab";
    private const string GaramChasePath = "Assets/Prefabs/Story/GaramChase.prefab";

    // 배치 (월드 좌표). 기본 바닥 윗면이 y = 0.
    private const float Left = -44f;
    private const float Right = 152f;
    private const float SpawnX = -36f;
    private const float ChaseStartX = 17f;
    private const float ChaseRespawnX = 19f;
    private const float ChaseEndX = 99f;
    private const float FloorBottom = -4f;
    private const float AlphaGlobalLightIntensity = 0.15f;

    private static readonly Color GroundColor = new Color(0.32f, 0.35f, 0.38f, 1f);
    private static readonly Color CaveColor = new Color(0.22f, 0.22f, 0.26f, 1f);
    private static readonly Color IceColor = new Color(0.55f, 0.66f, 0.75f, 1f);

    [MenuItem(MenuPath)]
    private static void Build()
    {
        if (EditorApplication.isPlaying) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SceneManager.SetActiveScene(scene);

        CopyMainCamera(scene);
        GameObject gameplayRoot = InstantiatePrefab(GameplayRootPath, Vector3.zero);
        InstantiatePrefab(UiRootPath, Vector3.zero);
        GameObject background = InstantiatePrefab(BackgroundPath, Vector3.zero);
        MatchAlphaLighting(gameplayRoot, background);

        BuildCourse();
        MovePlayerSpawn(new Vector3(SpawnX, 1.5f, 0f));
        FitCameraBounds();
        PlaceGaramChase();

        if (!AssetDatabase.IsValidFolder(SceneFolder)) AssetDatabase.CreateFolder("Assets/Scenes", "Test");
        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log(LogTag + "테스트 씬을 만들었어요: " + ScenePath + "  (바로 Play 하면 됩니다)");
    }

    [MenuItem(MenuPath, true)]
    private static bool CanBuild() => !EditorApplication.isPlaying;

    // ───────────── 1막 흐름 코스 ─────────────

    private static void BuildCourse()
    {
        // 1) 아지트 동굴: 천장이 낮고 어둡다. 점프를 배우는 낮은 턱 하나.
        Floor("Cave_Floor", Left, -4f, 0f, CaveColor);
        Block("Cave_Ceiling", Left, -4f, 6f, 12f, CaveColor);
        Block("Cave_Ledge", -12f, -8f, 0f, 1.5f, CaveColor);
        Marker("연꽃 봉오리", StoryMarker.Kind.Story, -36f, 0f, 2f, 2f, "깨어나는 자리 (삼신의 꽃)");
        Marker("보주", StoryMarker.Kind.Story, -30f, 0f, 1f, 1f, "보주를 얻는 자리");
        Marker("여우 그림", StoryMarker.Kind.Clue, -26f, 1.5f, 2f, 2f, "꼬리 아홉 (반전 2 떡밥)");
        Marker("잔 두 개", StoryMarker.Kind.Clue, -21f, 0f, 1f, 0.6f, "둘이 지낸 흔적 (반전 1·3 떡밥)");
        Marker("첫 제단", StoryMarker.Kind.Altar, -16f, 0f, 1.5f, 2f, "세이브·정화");
        Marker("동굴 출구", StoryMarker.Kind.Story, -5f, 0f, 1f, 5f, "");

        // 2) 가람 첫 만남 평지: 컷신이 들어갈 만큼 넓고 평평하게.
        Floor("Meeting_Flat", -4f, 30f, 0f, GroundColor);
        Marker("가람 첫 만남", StoryMarker.Kind.Npc, 11f, 0f, 1.2f, 2.4f, "컷신: 가람 당황 → 도망 → 독백");

        // 3) 신목 고을 추격: 뿌리 턱 → 얕은 구덩이 → 오르막 → 숨은 구역(못 감) → 내리막
        Block("Root_1", 22f, 23f, 0f, 1.2f, GroundColor);
        Block("Root_2", 27f, 28.5f, 0f, 1.8f, GroundColor);
        Floor("Pit", 30f, 35f, -2f, GroundColor);
        Floor("Chase_Ground", 35f, 48f, 0f, GroundColor);
        Block("Root_3", 41f, 42f, 0f, 1.5f, GroundColor);
        Floor("Slope_1", 48f, 54f, 2.5f, GroundColor);
        Floor("Slope_2", 54f, 66f, 5f, GroundColor);
        Block("Hidden_Ledge", 58f, 64f, 10f, 10.5f, GroundColor);
        Marker("숨은 구역", StoryMarker.Kind.Clue, 61f, 10.5f, 5f, 2f, "서천꽃밭 가장자리 · 꺾인 꽃대 (나중 능력으로, 최종보스 길)");
        Floor("Down", 66f, 72f, 2f, GroundColor);

        // 4) 추운 구간: 가람만 입김이 안 나온다 (반전 1 떡밥).
        Floor("Cold_Ground", 72f, 86f, 2f, IceColor);
        Block("Ice_Root", 79f, 80f, 2f, 3.5f, IceColor);
        Floor("Cold_Pit", 86f, 90f, -1f, IceColor);
        Floor("Cold_Ground_2", 90f, 96f, 2f, IceColor);
        Marker("추운 구간", StoryMarker.Kind.Zone, 84f, 2f, 24f, 8f, "가람만 입김이 안 나옴 (반전 1 떡밥)");

        // 5) 추격 끝 쉼터: 제단 + 떡밥 두 개 (쫓기지 않을 때 살펴보게).
        Floor("Rest_Ground", 96f, 118f, 0f, GroundColor);
        Marker("추격 끝", StoryMarker.Kind.Story, ChaseEndX, 0f, 0.4f, 6f, "");
        Marker("쉼터 제단", StoryMarker.Kind.Altar, 104f, 0f, 1.5f, 2f, "세이브·정화");
        Marker("비석", StoryMarker.Kind.Clue, 109f, 0f, 1.2f, 2.2f, "여울이 멈춘 해 (반전 1 떡밥)");
        Marker("고을 지도", StoryMarker.Kind.Clue, 114f, 0.8f, 2f, 1.4f, "그을음이 처음 번진 곳 = 여울 나루 (반전 1 떡밥)");

        // 6) 가람전 아레나 (맵2 끝에 해당). 반전 1.
        Floor("Arena_Floor", 118f, Right + 2f, 0f, GroundColor);
        Marker("아레나 입구", StoryMarker.Kind.Story, 120f, 0f, 0.4f, 6f, "");
        Marker("가람전", StoryMarker.Kind.Npc, 136f, 0f, 1.2f, 2.4f, "그을음을 태우는 걸 보고 칼을 멈춤 (반전 1)");

        Block("Wall_Left", Left - 2f, Left, FloorBottom, 18f, CaveColor);
        Block("Wall_Right", Right, Right + 2f, FloorBottom, 18f, GroundColor);
    }

    private static void Floor(string name, float x0, float x1, float top, Color color) => Block(name, x0, x1, FloorBottom, top, color);

    private static void Block(string name, float x0, float x1, float bottom, float top, Color color)
    {
        Vector2 size = new Vector2(x1 - x0, top - bottom);
        Vector3 center = new Vector3((x0 + x1) * 0.5f, (top + bottom) * 0.5f, 0f);

        GameObject go = new GameObject(name);
        go.transform.position = center;
        int ground = LayerMask.NameToLayer("Ground");
        if (ground >= 0) go.layer = ground;

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        sr.drawMode = SpriteDrawMode.Sliced;
        sr.size = size;
        sr.color = color;
        sr.sortingLayerName = "Ground";

        BoxCollider2D col = go.AddComponent<BoxCollider2D>();
        col.size = size;
    }

    // 발밑(x, y)부터 위로 그리는 표시. 충돌은 없다.
    private static void Marker(string name, StoryMarker.Kind kind, float x, float y, float w, float h, string note)
    {
        GameObject go = new GameObject("[" + name + "]");
        go.transform.position = new Vector3(x, y, 0f);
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

    private static void PlaceGaramChase()
    {
        GameObject chase = InstantiatePrefab(GaramChasePath, new Vector3(ChaseStartX, 0f, 0f));
        if (chase == null) return;

        Transform end = chase.transform.Find("EndPoint");
        if (end != null) end.position = new Vector3(ChaseEndX, 0f, 0f);
        Transform respawn = chase.transform.Find("RespawnPoint");
        if (respawn != null) respawn.position = new Vector3(ChaseRespawnX, 1.5f, 0f);
    }

    // ───────────── 보스 테스트 씬과 같은 바탕 ─────────────

    private static GameObject InstantiatePrefab(string path, Vector3 position)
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

    // Test_Alpha의 Main Camera(CinemachineBrain, 화면 효과 등)를 그대로 가져온다.
    private static void CopyMainCamera(Scene target)
    {
        Scene alpha = EditorSceneManager.OpenScene(AlphaScenePath, OpenSceneMode.Additive);
        GameObject source = null;
        foreach (GameObject root in alpha.GetRootGameObjects())
        {
            if (root.name != "Main Camera") continue;
            source = root;
            break;
        }

        if (source != null)
        {
            GameObject copy = Object.Instantiate(source);
            copy.name = "Main Camera";
            SceneManager.MoveGameObjectToScene(copy, target);
        }
        else
        {
            GameObject cam = new GameObject("Main Camera", typeof(Camera), typeof(CinemachineBrain));
            cam.tag = "MainCamera";
            Camera c = cam.GetComponent<Camera>();
            c.orthographic = true;
            c.orthographicSize = 5f;
            cam.transform.position = new Vector3(0f, 0f, -10f);
            SceneManager.MoveGameObjectToScene(cam, target);
        }

        EditorSceneManager.CloseScene(alpha, true);
        SceneManager.SetActiveScene(target);
    }

    // 배경 쪽 전역 조명은 끄고 GamePlay_Root 전역 조명만 남긴다 (전역 조명이 둘이면 경고가 난다).
    private static void MatchAlphaLighting(GameObject gameplayRoot, GameObject background)
    {
        if (background != null)
        {
            foreach (Light2D light in background.GetComponentsInChildren<Light2D>(true))
                if (light.lightType == Light2D.LightType.Global) light.gameObject.SetActive(false);
        }

        if (gameplayRoot != null)
        {
            foreach (Light2D light in gameplayRoot.GetComponentsInChildren<Light2D>(true))
                if (light.lightType == Light2D.LightType.Global) light.intensity = AlphaGlobalLightIntensity;
        }
    }

    // 이 씬 전용 시작 위치를 만들어 SceneSpawnManager에 연결한다 (SpawnPoint 프리팹은 건드리지 않는다).
    private static void MovePlayerSpawn(Vector3 position)
    {
        SceneSpawnManager spawner = Object.FindAnyObjectByType<SceneSpawnManager>();
        if (spawner == null)
        {
            Debug.LogWarning(LogTag + "SceneSpawnManager가 없어요. GamePlay_Root를 확인해 주세요.");
            return;
        }

        Transform point = new GameObject("TestSpawnPoint").transform;
        point.position = position;

        SerializedObject so = new SerializedObject(spawner);
        SerializedProperty prop = so.FindProperty("defaultSpawnPoint");
        if (prop == null) return;
        prop.objectReferenceValue = point;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // 카메라가 테스트 코스 밖으로 나가지 않게 경계를 새로 잡는다.
    private static void FitCameraBounds()
    {
        GameObject bounds = new GameObject("TestCameraBounds");
        PolygonCollider2D poly = bounds.AddComponent<PolygonCollider2D>();
        poly.isTrigger = true;
        float l = Left - 2f, r = Right + 2f, b = FloorBottom - 2f, t = 18f;
        poly.SetPath(0, new[] { new Vector2(l, b), new Vector2(r, b), new Vector2(r, t), new Vector2(l, t) });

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
