using UnityEditor;
using UnityEngine;

/// <summary>
/// 잔잔한 물웅덩이 프리팹을 만든다 (재질 포함). 다른 씬에서도 끌어다 놓고 폭·깊이만 바꿔 쓴다.
///   메뉴: Project Lx/Story/물웅덩이 프리팹 만들기
///   만든 것: Assets/Prefabs/Story/Water_Pool.prefab, Assets/Materials/World/M_Water_Body.mat
/// 프리팹 위치 = 수면 왼쪽 끝. 바닥보다 0.4~0.6칸 위에 두면 발목이 잠기는 얕은 물이 된다.
/// </summary>
public static class WaterPoolBuilder
{
    public const string PrefabPath = "Assets/Prefabs/Story/Water_Pool.prefab";
    private const string MaterialPath = "Assets/Materials/World/M_Water_Body.mat";
    private const string AdditivePath = "Assets/Materials/Lighting/M_Mood_Additive.mat";
    private const string ReflectionPath = "Assets/Materials/World/M_Water_Reflection.mat";
    private const string MistPath = "Assets/Materials/World/M_Water_Mist.mat";

    [MenuItem("Project Lx/Story/물웅덩이 프리팹 만들기")]
    public static GameObject Build()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (mat == null)
        {
            Shader sh = Shader.Find("ProjectLx/Water Body");
            if (sh == null) { Debug.LogError("[WaterPoolBuilder] Water Body 셰이더를 못 찾았어요."); return null; }
            EnsureFolder("Assets/Materials/World");
            mat = new Material(sh) { name = "M_Water_Body" };
            AssetDatabase.CreateAsset(mat, MaterialPath);
        }

        EnsureFolder("Assets/Prefabs/Story");
        var go = new GameObject("Water_Pool");
        go.layer = 2;   // Ignore Raycast: 혹시라도 땅 판정에 걸리지 않게
        go.AddComponent<MeshFilter>();
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        go.AddComponent<WaterSurface>();
        var fx = go.AddComponent<WaterFx>();
        fx.additive = AssetDatabase.LoadAssetAtPath<Material>(AdditivePath);
        go.AddComponent<WaterWading>();
        go.AddComponent<WaterReflections>().reflectionMaterial = ReflectionMaterial();
        go.AddComponent<WaterMist>().material = MaterialFor(MistPath, "ProjectLx/Water Mist", "M_Water_Mist");

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
        Object.DestroyImmediate(go);
        Debug.Log("[WaterPoolBuilder] 물웅덩이 프리팹을 만들었어요: " + PrefabPath);
        return prefab;
    }

    // 물에 비친 그림 재질 (빌드에도 셰이더가 들어가도록 에셋으로 둔다)
    private static Material ReflectionMaterial()
    {
        Material m = AssetDatabase.LoadAssetAtPath<Material>(ReflectionPath);
        if (m != null) return m;
        Shader sh = Shader.Find("ProjectLx/Water Reflection");
        if (sh == null) { Debug.LogWarning("[WaterPoolBuilder] Water Reflection 셰이더를 못 찾았어요."); return null; }
        EnsureFolder("Assets/Materials/World");
        m = new Material(sh) { name = "M_Water_Reflection" };
        AssetDatabase.CreateAsset(m, ReflectionPath);
        return m;
    }

    private static Material MaterialFor(string path, string shader, string matName)
    {
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        Shader sh = Shader.Find(shader);
        if (sh == null) { Debug.LogWarning("[WaterPoolBuilder] 셰이더를 못 찾았어요: " + shader); return null; }
        EnsureFolder("Assets/Materials/World");
        m = new Material(sh) { name = matName };
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    /// <summary>프리팹을 놓는다. leftSurface = 수면 왼쪽 끝.</summary>
    public static WaterSurface Place(Transform parent, string name, Vector3 leftSurface, float width, float depth)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null) prefab = Build();
        if (prefab == null) return null;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.name = name;
        go.transform.position = leftSurface;
        var s = go.GetComponent<WaterSurface>();
        s.width = width;
        s.depth = depth;
        s.Rebuild();
        EditorUtility.SetDirty(s);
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
