using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// 기존 맵을 복사해서 새 스토리 테스트 맵을 만들 때 쓰는 도구 묶음.
/// 맵마다 만드는 클래스(예: ImugiMapBuilder)가 하나씩 만들어 쓴다 (상속 없이 가져다 씀).
///
///   var kit = StoryMapKit.CopyAndOpen("Assets/Scenes/Game/F_10.unity", "Assets/Scenes/Test/Test_Map10_Imugi.unity", "[맵10 이무기]");
///   kit.ClearTiles(); kit.Fill(0, 10, -5, 0); kit.Plat(3, 7, 4); kit.Marker(...);
///
/// 좌표는 모두 땅 타일맵(Tilemap_Ground)의 칸 좌표. 원본 씬은 건드리지 않는다.
/// </summary>
public class StoryMapKit
{
    private const string LogTag = "[StoryMapKit] ";

    public Scene scene;
    public Tilemap ground, platform, grass;
    public TileBase groundTile, platformTile;
    public Transform root;

    // ───────────── 열기 ─────────────

    /// <summary>원본 씬을 복사해서 연다. 같은 이름이 있으면 덮어쓴다.</summary>
    public static StoryMapKit CopyAndOpen(string sourcePath, string targetPath, string rootName)
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return null;
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        string folder = System.IO.Path.GetDirectoryName(targetPath).Replace('\\', '/');
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(System.IO.Path.GetDirectoryName(folder).Replace('\\', '/'), System.IO.Path.GetFileName(folder));
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(targetPath) != null) AssetDatabase.DeleteAsset(targetPath);
        if (!AssetDatabase.CopyAsset(sourcePath, targetPath))
        {
            Debug.LogError(LogTag + "복사하지 못했어요: " + sourcePath);
            return null;
        }

        var kit = new StoryMapKit { scene = EditorSceneManager.OpenScene(targetPath, OpenSceneMode.Single) };
        if (!kit.FindTilemaps()) return null;
        kit.root = new GameObject(rootName).transform;
        return kit;
    }

    private bool FindTilemaps()
    {
        foreach (GameObject go in scene.GetRootGameObjects())
        foreach (Tilemap tm in go.GetComponentsInChildren<Tilemap>(true))
        {
            string n = tm.name.ToLowerInvariant();
            if (n.Contains("ground")) ground = tm;
            else if (n.Contains("platform")) platform = tm;
            else if (n.Contains("grass")) grass = tm;
        }
        if (ground == null) { Debug.LogError(LogTag + "Tilemap_Ground를 못 찾았어요."); return false; }
        groundTile = FirstTile(ground);
        platformTile = platform != null ? FirstTile(platform) : null;
        if (groundTile == null) { Debug.LogError(LogTag + "땅 타일을 못 찾았어요."); return false; }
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

    /// <summary>원본의 땅·풀·발판 타일을 모두 지운다 (새 지형을 그리기 전에).</summary>
    public void ClearTiles()
    {
        ground.ClearAllTiles();
        if (platform != null) platform.ClearAllTiles();
        if (grass != null) grass.ClearAllTiles();
    }

    /// <summary>이름이 맞는 최상위 물체를 끈다 (지우지 않고 꺼 둔다).</summary>
    public void Disable(params string[] namePrefixes)
    {
        foreach (GameObject go in scene.GetRootGameObjects())
        foreach (string p in namePrefixes)
            if (go.name.StartsWith(p)) { go.SetActive(false); break; }
    }

    // ───────────── 타일 ─────────────

    public Vector3 W(float x, float y)
    {
        Vector3 o = ground.CellToWorld(Vector3Int.zero);
        return new Vector3(o.x + x, o.y + y, 0f);
    }

    /// <summary>칸 x0~x1, y0~y1 (양끝 포함)을 땅으로 채운다.</summary>
    public void Fill(int x0, int x1, int y0, int y1) => SetRect(ground, x0, x1, y0, y1, groundTile);
    public void Erase(int x0, int x1, int y0, int y1) => SetRect(ground, x0, x1, y0, y1, null);

    /// <summary>윗면이 top인 한쪽 통과 발판 (칸 x0 ~ x1-1).</summary>
    public void Plat(int x0, int x1, int top)
    {
        if (platform == null || platformTile == null) { Debug.LogWarning(LogTag + "발판 타일맵이 없어요."); return; }
        SetRect(platform, x0, x1 - 1, top - 1, top - 1, platformTile);
    }

    private void SetRect(Tilemap tm, int x0, int x1, int y0, int y1, TileBase tile)
    {
        var pos = new List<Vector3Int>();
        for (int x = Mathf.Min(x0, x1); x <= Mathf.Max(x0, x1); x++)
        for (int y = Mathf.Min(y0, y1); y <= Mathf.Max(y0, y1); y++)
            pos.Add(ToCell(tm, x, y));
        var tiles = new TileBase[pos.Count];
        for (int i = 0; i < tiles.Length; i++) tiles[i] = tile;
        tm.SetTiles(pos.ToArray(), tiles);
    }

    private Vector3Int ToCell(Tilemap tm, int x, int y)
    {
        if (tm == ground) return new Vector3Int(x, y, 0);
        return tm.WorldToCell(ground.GetCellCenterWorld(new Vector3Int(x, y, 0)));
    }

    // ───────────── 물건 ─────────────

    public Transform Group(string name)
    {
        Transform t = new GameObject(name).transform;
        t.SetParent(root, false);
        return t;
    }

    public GameObject Put(Transform parent, string prefabPath, string name, float x, float y)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null) { Debug.LogWarning(LogTag + "프리팹이 없어요: " + prefabPath); return null; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.name = name;
        go.transform.position = W(x, y);
        return go;
    }

    /// <summary>연출·기믹 자리 표시 (색 상자 + 이름표). (x, y) = 아래 가운데.</summary>
    public void Marker(Transform parent, string name, StoryMarker.Kind kind, float x, float y, float w, float h, string note)
    {
        GameObject go = new GameObject("[" + name + "]");
        go.transform.SetParent(parent, false);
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
        // 구역 표시는 화면을 가리지 않게 색 상자를 끈다 (이름표·기즈모는 씬 창에 그대로 보인다)
        if (kind == StoryMarker.Kind.Zone) sr.enabled = false;
    }

    /// <summary>이 씬 전용 시작 위치 (스폰 프리팹은 건드리지 않는다).</summary>
    public void SetPlayerSpawn(float x, float y)
    {
        SceneSpawnManager spawner = Object.FindAnyObjectByType<SceneSpawnManager>();
        if (spawner == null) { Debug.LogWarning(LogTag + "SceneSpawnManager가 없어요."); return; }
        Transform point = new GameObject("TestSpawnPoint").transform;
        point.SetParent(root, false);
        point.position = W(x, y);
        var so = new SerializedObject(spawner);
        SerializedProperty prop = so.FindProperty("defaultSpawnPoint");
        if (prop == null) return;
        prop.objectReferenceValue = point;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>카메라가 갈 수 있는 범위 (칸).</summary>
    public void SetCameraBounds(float x0, float y0, float x1, float y1)
    {
        var bounds = new GameObject("TestCameraBounds");
        bounds.transform.SetParent(root, false);
        var poly = bounds.AddComponent<PolygonCollider2D>();
        poly.isTrigger = true;
        Vector3 a = W(x0, y0), b = W(x1, y1);
        poly.SetPath(0, new[] { new Vector2(a.x, a.y), new Vector2(b.x, a.y), new Vector2(b.x, b.y), new Vector2(a.x, b.y) });
        foreach (CinemachineConfiner2D confiner in Object.FindObjectsByType<CinemachineConfiner2D>(FindObjectsInactive.Include))
        {
            var so = new SerializedObject(confiner);
            SerializedProperty shape = so.FindProperty("BoundingShape2D");
            if (shape == null) continue;
            shape.objectReferenceValue = poly;
            so.ApplyModifiedPropertiesWithoutUndo();
            confiner.InvalidateBoundingShapeCache();
        }
    }

    /// <summary>
    /// 타일을 한꺼번에 바꾸면 충돌체가 바로 다시 안 만들어져서, 저장하면 땅을 뚫고 떨어진다.
    /// 저장 전에 땅·발판 충돌체를 강제로 다시 만든다.
    /// </summary>
    public void RefreshColliders()
    {
        foreach (Tilemap tm in new[] { ground, platform })
        {
            if (tm == null) continue;
            tm.CompressBounds();
            if (tm.TryGetComponent(out TilemapCollider2D tc)) tc.ProcessTilemapChanges();
            if (tm.TryGetComponent(out CompositeCollider2D cc)) cc.GenerateGeometry();
            Physics2D.SyncTransforms();
            if (tc != null) Debug.Log(LogTag + $"{tm.name} 충돌 모양 {tc.shapeCount}개" + (cc != null ? $", 합친 경로 {cc.pathCount}개" : ""));
        }
    }

    public void Save()
    {
        RefreshColliders();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }
}
