using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;

/// <summary>
/// 분위기(라이팅) 키트. 메뉴
///   [Project Lx/Lighting/분위기 프리팹 만들기]           재료와 프리팹만 만든다 (씬은 안 건드림)
///   [Project Lx/Lighting/스토리 테스트 맵에 분위기 넣기]  프리팹을 만들고 스토리 테스트 맵에 놓는다
///
/// 프리팹은 분류별 폴더로 나눈다. 같은 분류는 _Base 프리팹의 변형(Variant)이라,
/// _Base를 고치면 그 분류 전체가 같이 바뀐다. 이미 있는 파일은 다시 만들지 않는다 (손으로 고친 값 보존).
///   Assets/Prefabs/Lighting/
///     Core/        MoodDirector              씬에 하나. 구역에 맞춰 분위기를 섞는다
///     Zones/       Zone_Cave, Zone_Forest …  분위기 구역 상자 (프리셋이 들어 있음, 크기만 맞추면 됨)
///     Lights/      Light_Base + 변형          점 조명 + 빛 번짐 (연꽃, 보주, 여우불, 등잔 …)
///     Shafts/      Shaft_Base + 변형          빛줄기 (햇살, 달빛)
///     Atmosphere/  Particles_*, Atmos_*       한 자리에 두는 입자·기운 (포자, 눈, 불티, 그을음 웅덩이 …)
/// 그 밖의 재료: 그림 Assets/Sprites/Lighting, 재질 Assets/Materials/Lighting, 프리셋·화면 효과 Assets/Settings/Mood
/// 좌표는 F_01 땅 타일맵 칸 좌표 (F01StoryTestMapBuilder와 같은 기준).
/// </summary>
public static class MoodKitBuilder
{
    private const string PlaceMenu = "Project Lx/Lighting/스토리 테스트 맵에 분위기 넣기";
    private const string AssetsMenu = "Project Lx/Lighting/분위기 프리팹 만들기";
    private const string LogTag = "[MoodKitBuilder] ";
    private const string TargetScene = "Assets/Scenes/Test/Test_F01_Story.unity";
    private const string RootName = "[분위기]";

    private const string SpriteDir = "Assets/Sprites/Lighting";
    private const string MaterialDir = "Assets/Materials/Lighting";
    private const string SettingsDir = "Assets/Settings/Mood";
    private const string PrefabDir = "Assets/Prefabs/Lighting";
    private const string CoreDir = PrefabDir + "/Core";
    private const string ZoneDir = PrefabDir + "/Zones";
    private const string LightDir = PrefabDir + "/Lights";
    private const string ShaftDir = PrefabDir + "/Shafts";
    private const string AtmosDir = PrefabDir + "/Atmosphere";

    private static Sprite dot, hazeSprite, shaftSprite, solidSprite;
    private static Material additive, alpha;
    private static Tilemap ground;

    // ───────────── 메뉴 ─────────────

    [MenuItem(AssetsMenu)]
    private static void AssetsOnly()
    {
        EnsureAssets();
        AssetDatabase.SaveAssets();
        Debug.Log(LogTag + "프리팹을 만들었어요: " + PrefabDir);
        EditorUtility.FocusProjectWindow();
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(PrefabDir);
    }

    [MenuItem(PlaceMenu)]
    private static void BuildMenu()
    {
        if (EditorApplication.isPlaying) return;
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != TargetScene)
        {
            EditorUtility.DisplayDialog("분위기 넣기", "스토리 테스트 맵(Test_F01_Story)을 먼저 열어 주세요.", "확인");
            return;
        }
        Place();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    [MenuItem(PlaceMenu, true)]
    [MenuItem(AssetsMenu, true)]
    private static bool MenuValidate() => !EditorApplication.isPlaying;

    // ───────────── 씬에 놓기 ─────────────

    /// <summary>열린 씬에 분위기 묶음을 (다시) 놓는다. F01StoryTestMapBuilder도 맵을 만든 뒤 부른다.</summary>
    public static void Place()
    {
        EnsureAssets();

        ground = null;
        foreach (Tilemap tm in UnityEngine.Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Include))
            if (tm.name == "Tilemap_Ground") { ground = tm; break; }
        if (ground == null) { Debug.LogError(LogTag + "Tilemap_Ground를 못 찾았어요."); return; }

        GameObject old = GameObject.Find(RootName);
        if (old != null) UnityEngine.Object.DestroyImmediate(old);
        Transform root = new GameObject(RootName).transform;

        Put(root, CoreDir + "/MoodDirector.prefab", "MoodDirector", 0, 0, true);

        Transform zones = Group(root, "구역");
        Zone(zones, "Cave", "동굴 (서린 은신처)", -160, -48, -24, 36, 1);
        Zone(zones, "Forest", "숲 · 신목 고을", -24, -48, 176, 100, 0);
        Zone(zones, "Mine", "갱도", 110, -48, 176, 30, 2);
        Zone(zones, "Cold", "추운 구간 (얼음길)", 100, 47, 176, 100, 2);
        Zone(zones, "Rest", "쉼터", 172, 36, 216, 80, 3);

        Transform cave = Group(root, "장식 · 동굴");
        PutLight(cave, "Light_LotusBud", "연꽃 봉오리 빛", -147, -29.5f);
        PutLight(cave, "Light_Orb", "보주 빛", -136, -30f);
        PutLight(cave, "Light_MuralSoft", "벽화 빛", -151.5f, -25f);
        PutLight(cave, "Light_FoxFire", "여우불 1", -110, -20);
        PutLight(cave, "Light_FoxFire", "여우불 2", -90, -20);
        PutLight(cave, "Light_FoxFire", "여우불 3", -70, -22);
        PutLight(cave, "Light_FoxFire", "여우불 · 제단 방", -64, 4);
        PutLight(cave, "Light_FoxFire", "여우불 · 다리", -46, 12);
        PutLight(cave, "Light_FoxFire", "여우불 · 위쪽", -36, 22);
        PutLight(cave, "Light_Window", "전망창 바깥빛", -70, 22);
        PutLight(cave, "Light_CaveExit", "출구 빛", -26, 31);

        Transform forest = Group(root, "장식 · 숲");
        Shaft(forest, "Shaft_Sun", "아침 빛줄기 · 절벽", -8, 62, -20f, new Vector2(4f, 9f));
        Shaft(forest, "Shaft_Sun", "빛줄기 · 당산나무 1", 60, 80, -18f, new Vector2(4f, 10f));
        Shaft(forest, "Shaft_Sun", "빛줄기 · 당산나무 2", 74, 84, -18f, new Vector2(5f, 11f));
        Shaft(forest, "Shaft_Sun", "빛줄기 · 당산나무 3", 88, 82, -15f, new Vector2(4f, 10f));
        Shaft(forest, "Shaft_Sun", "빛줄기 · 우듬지", 104, 78, -12f, new Vector2(3.5f, 8f));
        Put(forest, AtmosDir + "/Atmos_SootPool.prefab", "그을음 웅덩이 기운", 40, 15);

        Transform cold = Group(root, "장식 · 추운 구간");
        PutLight(cold, "Light_IceSparkle", "얼음 반짝임 1", 140, 57);
        PutLight(cold, "Light_IceSparkle", "얼음 반짝임 2", 160, 56);

        Transform mine = Group(root, "장식 · 갱도");
        PutLight(mine, "Light_OilLamp", "갱도 등잔 1", 145, -34);
        PutLight(mine, "Light_OilLamp", "갱도 등잔 2", 165, -34);
        PutLight(mine, "Light_Wisp", "창귀 도깨비불", 146, -6);

        Transform rest = Group(root, "장식 · 쉼터");
        PutLight(rest, "Light_ShrineFire", "제단 불빛", 178, 45.5f);

        Camera cam = Camera.main;
        if (cam != null)
        {
            var data = cam.GetComponent<UniversalAdditionalCameraData>();
            if (data != null) { data.renderPostProcessing = true; EditorUtility.SetDirty(data); }
        }

        Debug.Log(LogTag + "분위기 묶음을 놓았어요. 프리셋 값은 " + SettingsDir + " 에서 바꾸면 바로 반영돼요.");
    }

    private static Vector3 W(float x, float y)
    {
        Vector3 o = ground.CellToWorld(Vector3Int.zero);
        return new Vector3(o.x + x, o.y + y, 0f);
    }

    private static Transform Group(Transform parent, string name)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }

    private static GameObject Put(Transform parent, string prefabPath, string name, float x, float y, bool keepOrigin = false)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null) { Debug.LogError(LogTag + "프리팹이 없어요: " + prefabPath); return null; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = name;
        go.transform.SetParent(parent, false);
        if (!keepOrigin) go.transform.position = W(x, y);
        return go;
    }

    private static void PutLight(Transform parent, string prefab, string name, float x, float y)
        => Put(parent, LightDir + "/" + prefab + ".prefab", name, x, y);

    private static void Shaft(Transform parent, string prefab, string name, float x, float y, float angle, Vector2 scale)
    {
        var go = Put(parent, ShaftDir + "/" + prefab + ".prefab", name, x, y);
        if (go == null) return;
        go.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        go.transform.localScale = new Vector3(scale.x, scale.y, 1f);
    }

    private static void Zone(Transform parent, string preset, string name, float x0, float y0, float x1, float y1, int priority)
    {
        var go = Put(parent, ZoneDir + "/Zone_" + preset + ".prefab", name, 0, 0, true);
        if (go == null) return;
        go.transform.position = (W(x0, y0) + W(x1, y1)) * 0.5f;
        var z = go.GetComponent<MoodZone>();
        z.size = new Vector2(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0));
        z.priority = priority;
    }

    // ───────────── 재료와 프리팹 ─────────────

    private static void EnsureAssets()
    {
        Folder(SpriteDir); Folder(MaterialDir); Folder(SettingsDir);
        Folder(CoreDir); Folder(ZoneDir); Folder(LightDir); Folder(ShaftDir); Folder(AtmosDir);

        dot = MakeSprite("Mood_SoftDot", 128, 128, 128, SpriteAlignment.Center, (u, v) =>
        {
            float r = Mathf.Clamp01(new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f);
            return Mathf.Pow(1f - r, 2.2f);
        });
        solidSprite = MakeSprite("Mood_Solid", 4, 4, 4, SpriteAlignment.Center, (u, v) => 1f);
        hazeSprite = MakeSprite("Mood_Haze", 16, 256, 16, SpriteAlignment.Center, (u, v) => Mathf.Lerp(1f, 0.35f, v));
        shaftSprite = MakeSprite("Mood_Shaft", 128, 512, 128, SpriteAlignment.TopCenter, (u, v) =>
        {
            float x = (u - 0.5f) * 2f;
            float across = Mathf.Exp(-x * x / 0.12f);
            float along = Mathf.SmoothStep(0f, 1f, v) * (1f - Mathf.SmoothStep(0.9f, 1f, v) * 0.6f);
            return across * along;
        });

        additive = MakeMaterial("M_Mood_Additive", "ProjectLx/Mood Additive Sprite");
        alpha = MakeMaterial("M_Mood_Alpha", "Universal Render Pipeline/2D/Sprite-Unlit-Default");

        MakePresets();
        MakeCore();
        MakeZones();
        MakeLights();
        MakeShafts();
        MakeAtmosphere();
    }

    private static void MakePresets()
    {
        MakePreset("Cave", p =>
        {
            p.ambientColor = new Color(0.55f, 0.75f, 0.85f); p.ambientIntensity = 0.6f;
            p.skyColor = new Color(0.03f, 0.06f, 0.08f); p.backdropOpacity = 1f;
            p.hazeColor = new Color(0.08f, 0.22f, 0.25f); p.hazeStrength = 0.35f;
            p.particles = Spores();
        }, MakeProfile("Cave", 1.0f, 0.8f, new Color(0.85f, 1f, 1f), 12f, -5f, Color.white, new Color(0.25f, 0.45f, 0.5f), new Color(1f, 0.72f, 0.62f), -20f, 0.35f));

        MakePreset("Forest", p =>
        {
            p.ambientColor = new Color(1f, 0.97f, 0.9f); p.ambientIntensity = 0.85f;
            p.skyColor = new Color(0.62f, 0.76f, 0.76f);
            p.hazeColor = new Color(0.78f, 0.88f, 0.82f); p.hazeStrength = 0.22f;
            p.particles = Pollen();
        }, MakeProfile("Forest", 1.05f, 0.4f, Color.white, 6f, 6f, Color.white, new Color(0.35f, 0.5f, 0.45f), new Color(1f, 0.9f, 0.7f), 0f, 0.2f));

        MakePreset("Cold", p =>
        {
            p.ambientColor = new Color(0.82f, 0.9f, 1f); p.ambientIntensity = 0.9f;
            p.skyColor = new Color(0.72f, 0.8f, 0.88f);
            p.hazeColor = new Color(0.84f, 0.9f, 0.97f); p.hazeStrength = 0.4f;
            p.particles = Snow();
        }, MakeProfile("Cold", 1.0f, 0.5f, new Color(0.9f, 0.95f, 1f), 4f, -15f, new Color(0.93f, 0.97f, 1f), new Color(0.4f, 0.5f, 0.7f), new Color(0.95f, 0.97f, 1f), 0f, 0.25f));

        MakePreset("Mine", p =>
        {
            p.ambientColor = new Color(0.8f, 0.66f, 0.56f); p.ambientIntensity = 0.35f;
            p.skyColor = new Color(0.05f, 0.04f, 0.035f); p.backdropOpacity = 1f;
            p.hazeColor = new Color(0.14f, 0.1f, 0.08f); p.hazeStrength = 0.35f;
            p.particles = Dust();
        }, MakeProfile("Mine", 1.0f, 0.6f, new Color(1f, 0.85f, 0.7f), 15f, -20f, Color.white, new Color(0.3f, 0.25f, 0.25f), new Color(1f, 0.75f, 0.5f), 0f, 0.45f));

        MakePreset("Rest", p =>
        {
            p.ambientColor = new Color(1f, 0.88f, 0.75f); p.ambientIntensity = 0.8f;
            p.skyColor = new Color(0.45f, 0.38f, 0.36f);
            p.hazeColor = new Color(1f, 0.82f, 0.62f); p.hazeStrength = 0.2f;
            p.particles = Embers();
        }, MakeProfile("Rest", 1.0f, 0.6f, new Color(1f, 0.9f, 0.75f), 6f, 0f, Color.white, new Color(0.45f, 0.35f, 0.4f), new Color(1f, 0.8f, 0.55f), 10f, 0.25f));
    }

    // 입자 종류 (프리셋 화면 입자와 Atmosphere 프리팹이 같이 쓴다)
    private static MoodParticleSettings Spores() => new MoodParticleSettings { color = new Color(0.7f, 1f, 0.95f, 0.55f), rate = 10f, lifetime = 7f, size = new Vector2(0.03f, 0.08f), velocity = new Vector2(0.05f, 0.18f), wobble = 0.35f };
    private static MoodParticleSettings Pollen() => new MoodParticleSettings { color = new Color(1f, 0.95f, 0.72f, 0.5f), rate = 12f, lifetime = 8f, size = new Vector2(0.025f, 0.065f), velocity = new Vector2(0.25f, -0.08f), wobble = 0.3f };
    private static MoodParticleSettings Snow() => new MoodParticleSettings { color = new Color(1f, 1f, 1f, 0.8f), rate = 55f, lifetime = 9f, size = new Vector2(0.03f, 0.07f), velocity = new Vector2(0.35f, -1.1f), wobble = 0.25f };
    private static MoodParticleSettings Dust() => new MoodParticleSettings { color = new Color(0.9f, 0.75f, 0.55f, 0.35f), rate = 8f, lifetime = 8f, size = new Vector2(0.02f, 0.05f), velocity = new Vector2(0.05f, -0.05f), wobble = 0.2f };
    private static MoodParticleSettings Embers() => new MoodParticleSettings { color = new Color(1f, 0.7f, 0.35f, 0.7f), rate = 7f, lifetime = 4f, size = new Vector2(0.025f, 0.055f), velocity = new Vector2(0f, 0.6f), wobble = 0.4f };
    private static MoodParticleSettings Soot() => new MoodParticleSettings { additive = false, color = new Color(0.05f, 0.05f, 0.06f, 0.85f), rate = 10f, lifetime = 3.5f, size = new Vector2(0.12f, 0.3f), velocity = new Vector2(0.1f, 0.7f), wobble = 0.5f };

    private static void MakeCore()
    {
        var director = MakePrefab(CoreDir + "/MoodDirector.prefab", go =>
        {
            var d = go.AddComponent<MoodDirector>();
            d.hazeSprite = hazeSprite;
            d.backdropSprite = solidSprite;
            d.hazeMaterial = alpha;
            d.additiveMaterial = additive;
            d.alphaMaterial = alpha;
        });

        // 예전에 만든 프리팹이면 새로 생긴 칸만 채워 준다
        var dir = director.GetComponent<MoodDirector>();
        if (dir != null && (dir.backdropSprite == null || dir.hazeSprite == null))
        {
            if (dir.backdropSprite == null) dir.backdropSprite = solidSprite;
            if (dir.hazeSprite == null) dir.hazeSprite = hazeSprite;
            EditorUtility.SetDirty(director);
        }
    }

    private static void MakeZones()
    {
        foreach (string name in new[] { "Cave", "Forest", "Cold", "Mine", "Rest" })
        {
            string preset = name;
            MakePrefab(ZoneDir + "/Zone_" + name + ".prefab", go =>
            {
                var z = go.AddComponent<MoodZone>();
                z.preset = AssetDatabase.LoadAssetAtPath<MoodPreset>(SettingsDir + "/Mood_" + preset + ".asset");
                z.size = new Vector2(40f, 30f);
            });
        }
    }

    private static void MakeLights()
    {
        var baseLight = MakePrefab(LightDir + "/Light_Base.prefab", go =>
        {
            var light = go.AddComponent<Light2D>();
            SetAllSortingLayers(light);
            light.lightType = Light2D.LightType.Point;
            light.shadowsEnabled = false;   // 그림자 드리우는 물체가 없어서 끔 (켜 두면 빛마다 그림자 계산)
            light.pointLightOuterRadius = 5f;
            light.pointLightInnerRadius = 0.75f;
            light.falloffIntensity = 0.6f;
            light.intensity = 1f;
            var glow = new GameObject("빛 번짐").AddComponent<SpriteRenderer>();
            glow.transform.SetParent(go.transform, false);
            glow.sprite = dot;
            glow.sharedMaterial = additive;
            glow.sortingLayerName = "Default";
            glow.sortingOrder = 20;
            glow.transform.localScale = Vector3.one * 2f;
            glow.color = new Color(1f, 1f, 1f, 0.4f);
        });

        Color foxfire = new Color(0.62f, 0.86f, 1f);
        LightVariant(baseLight, "Light_LotusBud", new Color(1f, 0.78f, 0.5f), 7f, 1.4f, 6f, 0.45f);   // 따뜻한 빛   // 연꽃 봉오리
        LightVariant(baseLight, "Light_Orb", new Color(1f, 0.84f, 0.45f), 3.5f, 1.2f, 2.4f, 0.45f);    // 보주
        LightVariant(baseLight, "Light_FoxFire", foxfire, 8f, 1.4f, 1.8f, 0.55f);                       // 여우불
        LightVariant(baseLight, "Light_MuralSoft", new Color(0.55f, 0.85f, 0.85f), 4f, 0.7f, 0f, 0f);  // 벽화·단서 은은한 빛
        LightVariant(baseLight, "Light_Window", new Color(0.65f, 0.88f, 0.8f), 9f, 0.8f, 0f, 0f);      // 창·틈으로 드는 바깥빛
        LightVariant(baseLight, "Light_CaveExit", new Color(1f, 0.95f, 0.85f), 13f, 1.6f, 8f, 0.35f);  // 동굴 출구
        LightVariant(baseLight, "Light_IceSparkle", new Color(0.75f, 0.9f, 1f), 6f, 0.6f, 2f, 0.25f);  // 얼음 반짝임
        LightVariant(baseLight, "Light_OilLamp", new Color(1f, 0.62f, 0.3f), 6f, 1.1f, 2.6f, 0.4f);    // 등잔·횃불
        LightVariant(baseLight, "Light_Wisp", new Color(0.5f, 0.75f, 1f), 5f, 0.8f, 2f, 0.4f);         // 도깨비불
        LightVariant(baseLight, "Light_ShrineFire", new Color(1f, 0.78f, 0.5f), 10f, 1.4f, 5f, 0.4f);  // 제단(쉼터) 불빛
    }

    private static void LightVariant(GameObject baseLight, string name, Color color, float radius, float intensity, float glowSize, float glowAlpha)
    {
        // 빛 번짐 그림은 작고 은은하게 (12.08: 배경에 떠 있는 하얀 덩어리처럼 보여서 줄임)
        glowSize *= 0.4f;
        glowAlpha *= 0.6f;
        MakeVariant(baseLight, LightDir + "/" + name + ".prefab", go =>
        {
            var light = go.GetComponent<Light2D>();
            light.color = color;
            light.intensity = intensity;
            light.pointLightOuterRadius = radius;
            light.pointLightInnerRadius = radius * 0.15f;
            var glow = go.GetComponentInChildren<SpriteRenderer>(true);
            if (glow != null)
            {
                glow.gameObject.SetActive(glowAlpha > 0f && glowSize > 0f);
                glow.transform.localScale = Vector3.one * Mathf.Max(0.01f, glowSize);
                glow.color = new Color(color.r, color.g, color.b, glowAlpha);
            }
        });
    }

    private static void MakeShafts()
    {
        var baseShaft = MakePrefab(ShaftDir + "/Shaft_Base.prefab", go =>
        {
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = shaftSprite;
            sr.sharedMaterial = additive;
            sr.sortingLayerName = "Default";
            sr.sortingOrder = 10;
            sr.color = new Color(1f, 0.95f, 0.8f, 0.22f);
            go.transform.localScale = new Vector3(4f, 10f, 1f);
        });

        ShaftVariant(baseShaft, "Shaft_Sun", new Color(1f, 0.95f, 0.8f, 0.22f), -18f);    // 햇살
        ShaftVariant(baseShaft, "Shaft_Moon", new Color(0.75f, 0.85f, 1f, 0.18f), -10f);  // 달빛·동굴 틈 빛
        ShaftVariant(baseShaft, "Shaft_Holy", new Color(1f, 0.85f, 0.95f, 0.25f), 0f);    // 서천꽃밭·연꽃 위 신비한 빛
    }

    private static void ShaftVariant(GameObject baseShaft, string name, Color color, float angle)
    {
        MakeVariant(baseShaft, ShaftDir + "/" + name + ".prefab", go =>
        {
            go.GetComponent<SpriteRenderer>().color = color;
            go.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        });
    }

    private static void MakeAtmosphere()
    {
        Emitter("Particles_Spores", Spores());   // 동굴 포자
        Emitter("Particles_Pollen", Pollen());   // 꽃가루
        Emitter("Particles_Snow", Snow());       // 눈
        Emitter("Particles_Dust", Dust());       // 갱도 먼지
        Emitter("Particles_Embers", Embers());   // 불티 (제단·횃불 위)

        MakePrefab(AtmosDir + "/Atmos_SootPool.prefab", go =>   // 그을음 웅덩이: 검은 기운 + 올라오는 그을음
        {
            var dark = new GameObject("어두운 기운").AddComponent<SpriteRenderer>();
            dark.transform.SetParent(go.transform, false);
            dark.transform.localScale = new Vector3(12f, 6f, 1f);
            dark.sprite = dot;
            dark.sharedMaterial = alpha;
            dark.color = new Color(0.02f, 0.02f, 0.03f, 0.75f);
            dark.sortingLayerName = "Effects_Back";
            dark.sortingOrder = 0;

            var ps = new GameObject("그을음 조각").AddComponent<ParticleSystem>();
            ps.transform.SetParent(go.transform, false);
            MoodParticles.Configure(ps, Soot(), alpha, "Effects_Back", 1, new Vector2(5f, 1f));
        });

        MakePrefab(AtmosDir + "/Atmos_GlowHaze.prefab", go =>   // 한 자리만 뿌옇게 빛나는 기운 (꽃밭, 신당 안)
        {
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = dot;
            sr.sharedMaterial = additive;
            sr.color = new Color(1f, 0.9f, 0.8f, 0.25f);
            sr.sortingLayerName = "Default";
            sr.sortingOrder = 15;
            go.transform.localScale = new Vector3(14f, 8f, 1f);
        });
    }

    private static void Emitter(string name, MoodParticleSettings settings)
    {
        MakePrefab(AtmosDir + "/" + name + ".prefab", go =>
        {
            var ps = go.AddComponent<ParticleSystem>();
            MoodParticles.Configure(ps, settings, settings.additive ? additive : alpha, "Default", 30, new Vector2(16f, 10f));
        });
    }

    // ───────────── 만드는 도구 ─────────────

    private static void Folder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        Folder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    private static Sprite MakeSprite(string name, int w, int h, float ppu, SpriteAlignment pivot, Func<float, float, float> alphaAt)
    {
        string path = SpriteDir + "/" + name + ".png";
        if (!File.Exists(path))
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float a = Mathf.Clamp01(alphaAt((x + 0.5f) / w, (y + 0.5f) / h));
                px[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
            tex.SetPixels32(px);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);

            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = ppu;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.filterMode = FilterMode.Bilinear;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            var settings = new TextureImporterSettings();
            imp.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)pivot;
            settings.spriteMeshType = SpriteMeshType.FullRect;
            imp.SetTextureSettings(settings);
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static Material MakeMaterial(string name, string shaderName)
    {
        string path = MaterialDir + "/" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        Shader shader = Shader.Find(shaderName);
        if (shader == null) { Debug.LogError(LogTag + "셰이더를 못 찾았어요: " + shaderName); return null; }
        mat = new Material(shader) { name = name };
        mat.SetTexture("_MainTex", dot != null ? dot.texture : null);
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    private static VolumeProfile MakeProfile(string name, float bloomThreshold, float bloomIntensity, Color bloomTint,
        float contrast, float saturation, Color filter, Color shadows, Color highlights, float balance, float vignette)
    {
        string path = SettingsDir + "/Profile_" + name + ".asset";
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (profile != null) return profile;

        profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, path);

        var bloom = profile.Add<Bloom>(false);
        bloom.threshold.Override(bloomThreshold);
        bloom.intensity.Override(bloomIntensity);
        bloom.scatter.Override(0.7f);
        bloom.tint.Override(bloomTint);

        var adjust = profile.Add<ColorAdjustments>(false);
        adjust.contrast.Override(contrast);
        adjust.saturation.Override(saturation);
        adjust.colorFilter.Override(filter);

        var split = profile.Add<SplitToning>(false);
        split.shadows.Override(shadows);
        split.highlights.Override(highlights);
        split.balance.Override(balance);

        var vig = profile.Add<Vignette>(false);
        vig.intensity.Override(vignette);
        vig.smoothness.Override(0.5f);
        vig.color.Override(Color.black);

        foreach (VolumeComponent c in profile.components)
        {
            c.name = c.GetType().Name;
            c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(c, profile);
        }
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
        return profile;
    }

    private static void MakePreset(string name, Action<MoodPreset> fill, VolumeProfile profile)
    {
        string path = SettingsDir + "/Mood_" + name + ".asset";
        if (AssetDatabase.LoadAssetAtPath<MoodPreset>(path) != null) return;
        var p = ScriptableObject.CreateInstance<MoodPreset>();
        fill(p);
        p.profile = profile;
        AssetDatabase.CreateAsset(p, path);
    }

    private static GameObject MakePrefab(string path, Action<GameObject> fill)
    {
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing != null) return existing;
        var go = new GameObject(Path.GetFileNameWithoutExtension(path));
        fill(go);
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
        UnityEngine.Object.DestroyImmediate(go);
        return prefab;
    }

    /// <summary>basePrefab의 변형(Variant) 프리팹. base를 고치면 같이 바뀌고, 여기서 바꾼 값만 따로 남는다.</summary>
    private static GameObject MakeVariant(GameObject basePrefab, string path, Action<GameObject> configure)
    {
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing != null) return existing;
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(basePrefab);
        inst.name = Path.GetFileNameWithoutExtension(path);
        configure(inst);
        var prefab = PrefabUtility.SaveAsPrefabAsset(inst, path);
        UnityEngine.Object.DestroyImmediate(inst);
        return prefab;
    }

    private static void SetAllSortingLayers(Light2D light)
    {
        var so = new SerializedObject(light);
        var prop = so.FindProperty("m_ApplyToSortingLayers");
        if (prop == null) return;
        SortingLayer[] layers = SortingLayer.layers;
        prop.arraySize = layers.Length;
        for (int i = 0; i < layers.Length; i++) prop.GetArrayElementAtIndex(i).intValue = layers[i].id;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
