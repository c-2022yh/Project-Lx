using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 미드저니로 뽑아 배경을 딴 그림(Assets/Sprites/Story/Objects/Obj_구역_물건_A.png)을
/// 기존 근경 프리팹(덩굴·수풀·동굴 바위)과 같은 모양의 프리팹으로 만든다.
///   Assets/Prefabs/Foreground/Story/FG_Back_구역_물건_A  : 땅 뒤 (Ground -5)
///   Assets/Prefabs/Foreground/Story/FG_Front_구역_물건_A : 캐릭터 앞 (GroundCover 10)
/// 구조도 같다: 빈 루트 + "Art"(SpriteRenderer, M_VfxSprite). 루트가 바닥 가운데라 땅 위에 바로 세우면 된다.
/// 크기는 물건마다 정한 기본 높이(칸)로 맞춘다. 씬에 끌어다 놓고 루트 크기만 바꿔 쓰면 된다.
/// 그림을 새로 넣으면 메뉴를 다시 누른다 (이미 있는 프리팹은 그림·크기만 갱신).
///
/// 밟고 설 수 있는 그림(큰 연잎)은 따로 "연잎 발판 프리팹 만들기" 메뉴로 만든다:
///   Assets/Prefabs/Foreground/Story/FG_Platform_구역_물건
///   그림 + 한쪽 발판("발판 (윗면)": Ground 레이어 BoxCollider2D + PlatformEffector2D)이 같이 들어 있다.
/// </summary>
public static class StoryObjectPrefabBuilder
{
    private const string MenuPath = "Project Lx/Story/그림 오브젝트 프리팹 만들기";
    private const string OutDir = "Assets/Prefabs/Foreground/Story";
    private const string Material = "Assets/Resources/Presentation/M_VfxSprite.mat";
    private const string LampLight = "Assets/Prefabs/Lighting/Lights/Light_OilLamp.prefab";
    private const string PlatformMenuPath = "Project Lx/Story/연잎 발판 프리팹 만들기";

    // 밟고 설 수 있는 그림: (이름에 들어간 낱말, 기본 높이(칸), 발판 윗면 높이 비율, 발판 폭 비율(그림 너비 대비), 발판 두께(칸))
    private static readonly (string key, float height, float topFrac, float widthFrac, float thick)[] Platforms =
    {
        ("GiantLeaf", 7.5f, 0.9f, 0.75f, 0.3f),   // 줄기 위 잎: 그림 위에서 10% 아래가 잎 윗면
    };

    // 이름에 들어간 낱말 → 기본 높이(칸). 없는 건 2칸.
    private static readonly (string key, float height)[] Heights =
    {
        ("MossRock", 1.6f), ("RootArch", 6f), ("Niche", 3.2f), ("StoneLamp", 1.6f),
        ("StoneWall", 2.4f), ("Beam", 6f), ("Bush", 1.5f), ("Roots", 4f), ("Jars", 1.5f),
        ("Sotdae", 5f), ("Cart", 2f), ("Icicles", 3f), ("IceBranch", 2f),
    };

    [MenuItem(MenuPath)]
    public static void Build()
    {
        StoryArtImportRule.ReimportAll();
        if (!AssetDatabase.IsValidFolder(OutDir))
        {
            if (!AssetDatabase.IsValidFolder("Assets/Prefabs/Foreground")) AssetDatabase.CreateFolder("Assets/Prefabs", "Foreground");
            AssetDatabase.CreateFolder("Assets/Prefabs/Foreground", "Story");
        }

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(Material);
        int made = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Sprite", new[] { StoryArtImportRule.ObjectFolder.TrimEnd('/') }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string name = Path.GetFileNameWithoutExtension(path);
            if (!name.StartsWith("Obj_") || name.Contains("Lotus")) continue;   // 연꽃은 깨어나는 연출 전용
            if (IsPlatformArt(name)) continue;                                   // 밟는 그림은 발판이 든 프리팹을 따로 만든다
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) continue;

            string rest = name.Substring("Obj_".Length);
            float height = HeightOf(rest);
            MakePrefab("FG_Back_" + rest, sprite, height, "Ground", -5, mat, rest.Contains("StoneLamp"));
            MakePrefab("FG_Front_" + rest, sprite, height, "GroundCover", 10, mat, false);
            made++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[StoryObjectPrefabBuilder] 그림 {made}개로 프리팹 {made * 2}개를 만들었어요: {OutDir}");
    }

    [MenuItem(PlatformMenuPath)]
    public static void BuildPlatforms()
    {
        StoryArtImportRule.ReimportAll();
        EnsureOutDir();
        int made = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Sprite", new[] { StoryArtImportRule.ObjectFolder.TrimEnd('/') }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string name = Path.GetFileNameWithoutExtension(path);
            if (!name.StartsWith("Obj_")) continue;
            foreach ((string key, float height, float topFrac, float widthFrac, float thick) in Platforms)
            {
                if (!name.Contains(key)) continue;
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite == null) break;
                MakePlatformPrefab("FG_Platform_" + name.Substring("Obj_".Length), sprite, height, topFrac, widthFrac, thick);
                made++;
                break;
            }
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[StoryObjectPrefabBuilder] 발판 프리팹 {made}개를 만들었어요: {OutDir}");
    }

    private static bool IsPlatformArt(string name)
    {
        foreach ((string key, float _, float _, float _, float _) in Platforms)
            if (name.Contains(key)) return true;
        return false;
    }

    private static void EnsureOutDir()
    {
        if (AssetDatabase.IsValidFolder(OutDir)) return;
        if (!AssetDatabase.IsValidFolder("Assets/Prefabs/Foreground")) AssetDatabase.CreateFolder("Assets/Prefabs", "Foreground");
        AssetDatabase.CreateFolder("Assets/Prefabs/Foreground", "Story");
    }

    // 루트 = 그림 바닥 가운데. 그림은 땅 뒤(Ground -5)에 그리고, 윗면에 얇은 한쪽 발판(아래에서 뛰어오르면 통과)을 붙인다.
    // 그림 기준점이 어디든 맞도록 바닥 가운데를 직접 계산해 놓는다.
    private static void MakePlatformPrefab(string prefabName, Sprite sprite, float height, float topFrac, float widthFrac, float thick)
    {
        var root = new GameObject(prefabName);
        var art = new GameObject("Art");
        art.transform.SetParent(root.transform, false);
        SpriteRenderer sr = art.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingLayerName = "Ground";
        sr.sortingOrder = -5;
        float k = height / Mathf.Max(0.01f, sprite.bounds.size.y);
        art.transform.localScale = Vector3.one * k;
        art.transform.localPosition = new Vector3(-sprite.bounds.center.x * k, -sprite.bounds.min.y * k, 0f);
        float width = sprite.bounds.size.x * k;

        var top = new GameObject("발판 (윗면)");
        top.transform.SetParent(root.transform, false);
        top.transform.localPosition = new Vector3(0f, height * topFrac, 0f);
        top.layer = LayerMask.NameToLayer("Ground");   // 캐릭터 바닥 판정은 Ground 레이어만 본다
        var box = top.AddComponent<BoxCollider2D>();
        box.size = new Vector2(width * widthFrac, thick);
        box.offset = new Vector2(0f, -thick * 0.5f);   // 자리 = 발판 윗면
        box.usedByEffector = true;
        var eff = top.AddComponent<PlatformEffector2D>();
        eff.useOneWay = true;
        eff.surfaceArc = 160f;

        PrefabUtility.SaveAsPrefabAsset(root, $"{OutDir}/{prefabName}.prefab");
        Object.DestroyImmediate(root);
    }

    public static float HeightOf(string name)
    {
        foreach ((string key, float h) in Heights)
            if (name.Contains(key)) return h;
        return 2f;
    }

    /// <summary>"Obj_Cave_MossRock_A" → 땅 뒤 프리팹 (없으면 null)</summary>
    public static GameObject BackPrefabFor(string objName) =>
        AssetDatabase.LoadAssetAtPath<GameObject>($"{OutDir}/FG_Back_{objName.Substring("Obj_".Length)}.prefab");

    private static void MakePrefab(string prefabName, Sprite sprite, float height, string layer, int order, Material mat, bool lamp)
    {
        var root = new GameObject(prefabName);
        var art = new GameObject("Art");
        art.transform.SetParent(root.transform, false);
        SpriteRenderer sr = art.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        if (mat != null) sr.sharedMaterial = mat;
        sr.sortingLayerName = layer;
        sr.sortingOrder = order;
        // 그림 기준점이 아래 가운데라 루트 = 바닥 가운데
        art.transform.localScale = Vector3.one * (height / Mathf.Max(0.01f, sprite.bounds.size.y));

        if (lamp)
        {
            var lightPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(LampLight);
            if (lightPrefab != null)
            {
                var light = (GameObject)PrefabUtility.InstantiatePrefab(lightPrefab, root.transform);
                light.name = "Light";
                light.transform.localPosition = new Vector3(0f, height * 0.95f, 0f);
                // 작은 등잔이라 빛 번짐·세기를 줄인다
                foreach (SpriteRenderer g in light.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    Color c = g.color;
                    c.a *= 0.35f;
                    g.color = c;
                    g.transform.localScale *= 0.6f;
                }
                var l2d = light.GetComponent<UnityEngine.Rendering.Universal.Light2D>();
                if (l2d != null) l2d.intensity *= 0.7f;
            }
        }

        PrefabUtility.SaveAsPrefabAsset(root, $"{OutDir}/{prefabName}.prefab");
        Object.DestroyImmediate(root);
    }
}
