using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 대시 오브 만들기.
///   1) Project Lx/Story/대시 오브 · WT_09에 시험 배치
///        WT_09를 열고, 씬 뷰 가운데에 오브 3개(DashOrb_Test 아래)를 놓는다. 자리는 손으로 옮겨서 맞춘다.
///   2) Project Lx/Story/대시 오브 프리팹 만들기
///        Assets/Prefabs/Story/DashOrb.prefab 을 만들고, 지금 씬의 DashOrb_Test 아래 오브를 프리팹으로 바꾼다 (자리 유지).
/// 그림은 임시로 EnergyOrb 스프라이트를 쓴다. 나중에 Body의 스프라이트만 바꾸면 된다.
/// </summary>
public static class DashOrbBuilder
{
    public const string PrefabPath = "Assets/Prefabs/Story/DashOrb.prefab";
    private const string ScenePath = "Assets/Scenes/Test/WorldTest/WT_09.unity";
    private const string SpritePath = "Assets/Sprites/EnergyOrb/EnergyOrb.png";
    private const string TestRootName = "DashOrb_Test";

    [MenuItem("Project Lx/Story/대시 오브 · WT_09에 시험 배치")]
    public static void PlaceInWt09()
    {
        var active = EditorSceneManager.GetActiveScene();
        if (active.path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        Vector3 center = Vector3.zero;
        if (SceneView.lastActiveSceneView != null) center = SceneView.lastActiveSceneView.pivot;
        center.z = 0f;

        var root = GameObject.Find(TestRootName);
        if (root == null)
        {
            root = new GameObject(TestRootName);
            Undo.RegisterCreatedObjectUndo(root, "대시 오브 시험 배치");
        }
        else Undo.RecordObject(root.transform, "대시 오브 시험 배치");
        root.transform.position = center;

        // 오른쪽 위로 이어 타는 연습용 3개
        Vector2[] spots = { new Vector2(0f, 0f), new Vector2(6f, 3f), new Vector2(12f, 3f) };
        foreach (Vector2 p in spots)
        {
            GameObject orb = CreateOrbObject();
            Undo.RegisterCreatedObjectUndo(orb, "대시 오브 시험 배치");
            orb.transform.SetParent(root.transform, false);
            orb.transform.localPosition = p;
        }

        Selection.activeGameObject = root;
        EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log($"[DashOrbBuilder] WT_09에 대시 오브 3개를 놓았어요 ({center}). 자리를 옮기고 Ctrl+S로 저장하세요.");
    }

    [MenuItem("Project Lx/Story/대시 오브 프리팹 만들기")]
    public static GameObject BuildPrefab()
    {
        EnsureFolder("Assets/Prefabs/Story");

        // 씬에서 손본 값(속도·시간 등)이 있으면 첫 번째 시험 오브 값을 그대로 쓴다.
        var root = GameObject.Find(TestRootName);
        DashOrb tuned = root != null ? root.GetComponentsInChildren<DashOrb>(true)
            .FirstOrDefault(o => !PrefabUtility.IsPartOfPrefabInstance(o)) : null;

        GameObject go = CreateOrbObject();
        if (tuned != null) CopyTuning(tuned, go.GetComponent<DashOrb>());
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
        Object.DestroyImmediate(go);
        Debug.Log("[DashOrbBuilder] 대시 오브 프리팹을 만들었어요: " + PrefabPath);

        if (root != null) ReplaceWithPrefab(root.transform, prefab);
        return prefab;
    }

    private static void ReplaceWithPrefab(Transform root, GameObject prefab)
    {
        var olds = root.GetComponentsInChildren<DashOrb>(true)
            .Where(o => !PrefabUtility.IsPartOfPrefabInstance(o)).Select(o => o.gameObject).ToList();
        foreach (GameObject old in olds)
        {
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, old.scene);
            Undo.RegisterCreatedObjectUndo(inst, "대시 오브 프리팹으로 바꾸기");
            inst.transform.SetParent(old.transform.parent, false);
            inst.transform.localPosition = old.transform.localPosition;
            inst.transform.SetSiblingIndex(old.transform.GetSiblingIndex());
            Undo.DestroyObjectImmediate(old);
        }
        if (olds.Count > 0)
        {
            EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
            Debug.Log($"[DashOrbBuilder] 씬의 시험 오브 {olds.Count}개를 프리팹으로 바꿨어요. Ctrl+S로 저장하세요.");
        }
    }

    private static GameObject CreateOrbObject()
    {
        var go = new GameObject("DashOrb");
        go.layer = 2; // Ignore Raycast: 땅 판정에 걸리지 않게
        var col = go.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = 0.7f;

        var body = new GameObject("Body");
        body.transform.SetParent(go.transform, false);
        body.layer = 2;
        var sr = body.AddComponent<SpriteRenderer>();
        sr.sprite = LoadSprite();
        sr.sortingLayerName = "Effects";
        sr.sortingOrder = 5;
        if (sr.sprite != null)
        {
            float size = Mathf.Max(sr.sprite.bounds.size.x, sr.sprite.bounds.size.y);
            if (size > 0.01f) body.transform.localScale = Vector3.one * (1.2f / size);
        }

        var lightGo = new GameObject("Glow");
        lightGo.transform.SetParent(go.transform, false);
        var glow = lightGo.AddComponent<Light2D>();
        glow.lightType = Light2D.LightType.Point;
        glow.pointLightOuterRadius = 2.5f;
        glow.pointLightInnerRadius = 0.3f;
        glow.color = new Color(1f, 0.82f, 0.5f);
        glow.intensity = 1.2f;

        var orb = go.AddComponent<DashOrb>();
        orb.body = sr;
        orb.glow = glow;
        return go;
    }

    private static void CopyTuning(DashOrb from, DashOrb to)
    {
        // 그림·빛 참조는 새 오브 것을 쓰고, 숫자 값만 옮긴다.
        SpriteRenderer body = to.body;
        Light2D glow = to.glow;
        EditorUtility.CopySerialized(from, to);
        to.body = body;
        to.glow = glow;
    }

    private static Sprite LoadSprite()
    {
        var s = AssetDatabase.LoadAllAssetsAtPath(SpritePath).OfType<Sprite>().FirstOrDefault();
        if (s == null) Debug.LogWarning("[DashOrbBuilder] 임시 그림을 못 찾았어요: " + SpritePath);
        return s;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }
}
