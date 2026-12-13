using System.Collections.Generic;
using System.Linq;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// 블록아웃 도면(JSON)대로 회색 타일을 찍은 테스트 씬을 만든다.
///  - 원본 씬(F_09)을 새 씬으로 복사한다. 원본은 건드리지 않는다.
///  - 복사본의 땅·발판·풀·가시 타일과 필드 오브젝트를 비우고, 도면 문자대로 색 타일을 찍는다.
///    # 벽 → 땅(충돌), = 발판 → 발판(위로 뚫고 오름), 움직이는 발판 자리 → 기믹 색 발판(고정)
///    ~ w D H X T → 충돌 없는 색 칸 (물·문·숨은 벽·그을음 벽·수문 자리 표시만)
///  - S·G·R 자리에 색 표시 오브젝트를 놓고, 시작점은 맵9 첫 방 S에 둔다.
/// 도면 좌표: 방 왼쪽 아래 = (0,0), y 위쪽. 방 위치(ox, oy)를 더한 값이 땅 타일 칸 좌표.
/// </summary>
public static class BlockoutBuilder
{
    private const string Tag = "[Blockout] ";
    private const string TileFolder = "Assets/Tiles/Blockout";
    private const string SceneFolder = "Assets/Scenes/Test/WorldTest/Blockout";
    private const float SpawnLift = 1.7f;   // 플레이어 중심 = 발바닥 칸 위 1.7

    [MenuItem("Project Lx/World Test/Blockout/이무기 (BO_Imugi) 만들기")]
    public static void BuildImugi() =>
        Build("Assets/Editor/WorldTest/Blockout/BO_Imugi.json", "Assets/Scenes/Game/F_09.unity", SceneFolder + "/BO_Imugi.unity");

    [System.Serializable] private class Mark { public string ch; public int x, y; public string label; }
    [System.Serializable] private class Standin { public string flag; public int x0, x1, y; }
    [System.Serializable] private class Room { public string key, name; public int w, h, ox, oy; public string[] rows; public Mark[] marks; public Standin[] standin; }
    [System.Serializable] private class Plan { public Room[] rooms; }

    private static readonly Dictionary<char, Color> Colors = new Dictionary<char, Color>
    {
        { '#', new Color(0.42f, 0.44f, 0.47f) }, { '=', new Color(0.72f, 0.54f, 0.31f) }, { '*', new Color(1.00f, 0.60f, 0.24f) },
        { '~', new Color(0.62f, 0.83f, 0.93f, 0.7f) }, { 'w', new Color(0.18f, 0.44f, 0.69f, 0.8f) }, { 'D', new Color(0.20f, 0.66f, 0.32f, 0.5f) },
        { 'H', new Color(0.54f, 0.48f, 0.64f, 0.8f) }, { 'X', new Color(0.23f, 0.16f, 0.13f, 0.9f) }, { 'T', new Color(0.85f, 0.51f, 0.17f, 0.8f) },
    };
    private static readonly Dictionary<string, Color> MarkColors = new Dictionary<string, Color>
    {
        { "S", new Color(0.96f, 0.77f, 0f) }, { "G", new Color(0.91f, 0.34f, 0.16f) }, { "R", new Color(0.70f, 0.24f, 0.81f) },
        { "O", new Color(1.00f, 0.82f, 0.48f) }, { "E", new Color(1.00f, 0.31f, 0.63f) },
    };
    // 장애물 표시 → 프리팹 (물폭탄은 칸 가운데, 뱀 머리는 칸 바닥 = 솟는 자리)
    private static readonly Dictionary<string, string> HazardPrefabs = new Dictionary<string, string>
    {
        { "B", ImugiHazardPrefabBuilder.BombPath }, { "N", ImugiHazardPrefabBuilder.HeadPath }, { "M", ImugiHazardPrefabBuilder.ChainPath },
    };

    public static void Build(string planPath, string source, string target)
    {
        var text = AssetDatabase.LoadAssetAtPath<TextAsset>(planPath);
        if (text == null) { Debug.LogError(Tag + "도면이 없어요: " + planPath); return; }
        Plan plan = JsonUtility.FromJson<Plan>(text.text);

        Dictionary<char, TileBase> tiles = MakeTiles();
        EnsureFolder(SceneFolder);
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(target) != null)
        {
            System.IO.File.Copy(source, target, true);   // GUID 유지
            AssetDatabase.ImportAsset(target, ImportAssetOptions.ForceUpdate);
        }
        else if (!AssetDatabase.CopyAsset(source, target)) { Debug.LogError(Tag + "복사 실패: " + source); return; }

        Scene scene = EditorSceneManager.OpenScene(target, OpenSceneMode.Additive);
        try
        {
            Tilemap ground = null, platform = null;
            var clear = new List<Tilemap>();
            foreach (GameObject go in scene.GetRootGameObjects())
            foreach (Tilemap tm in go.GetComponentsInChildren<Tilemap>(true))
            {
                string n = tm.name.ToLowerInvariant();
                if (n.Contains("ground")) { ground = tm; clear.Add(tm); }
                else if (n.Contains("platform")) { platform = tm; clear.Add(tm); }
                else if (n.Contains("grass") || n.Contains("spike")) clear.Add(tm);
            }
            if (ground == null || platform == null) { Debug.LogError(Tag + "땅·발판 타일맵을 못 찾았어요."); return; }

            RemoveOldObjects(scene);
            foreach (Tilemap tm in clear) tm.ClearAllTiles();
            Tilemap deco = MakeDecoTilemap(ground);

            // 방 칸 → 어느 방 안인지 (바깥 막기용)
            var inside = new Dictionary<Vector2Int, bool>();
            foreach (Room r in plan.rooms)
                for (int y = 0; y < r.h; y++) for (int x = 0; x < r.w; x++) inside[new Vector2Int(r.ox + x, r.oy + y)] = true;

            int nG = 0, nP = 0, nD = 0, nPlug = 0;
            var gPos = new List<Vector3Int>(); var gTile = new List<TileBase>();
            var pPos = new List<Vector3Int>(); var pTile = new List<TileBase>();
            var dPos = new List<Vector3Int>(); var dTile = new List<TileBase>();
            foreach (Room r in plan.rooms)
            {
                for (int y = 0; y < r.h; y++)
                for (int x = 0; x < r.w; x++)
                {
                    char c = r.rows[y][x];
                    var cell = new Vector3Int(r.ox + x, r.oy + y, 0);
                    if (c == '#') { gPos.Add(cell); gTile.Add(tiles['#']); nG++; }
                    else if (c == '=') { pPos.Add(ToOther(ground, platform, cell)); pTile.Add(tiles['=']); nP++; }
                    else if (c != '.' && tiles.ContainsKey(c)) { dPos.Add(ToOther(ground, deco, cell)); dTile.Add(tiles[c]); nD++; }

                    // 방 가장자리의 열린 칸 바깥이 어느 방도 아니면 땅으로 막는다 (맵 밖으로 떨어지지 않게)
                    if (c == '#') continue;
                    foreach (var d in new[] { Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down })
                    {
                        var o = new Vector2Int(r.ox + x, r.oy + y) + d;
                        if (inside.ContainsKey(o)) continue;
                        gPos.Add(new Vector3Int(o.x, o.y, 0)); gTile.Add(tiles['#']); nPlug++;
                    }
                }
                foreach (Standin s in r.standin)
                    for (int x = s.x0; x <= s.x1; x++) { pPos.Add(ToOther(ground, platform, new Vector3Int(r.ox + x, r.oy + s.y, 0))); pTile.Add(tiles['*']); nP++; }
            }
            ground.SetTiles(gPos.ToArray(), gTile.ToArray());
            platform.SetTiles(pPos.ToArray(), pTile.ToArray());
            deco.SetTiles(dPos.ToArray(), dTile.ToArray());

            // 표시
            Transform marks = NewGO(scene, "[BO 표시]", null);
            Sprite white = AssetDatabase.LoadAssetAtPath<Sprite>(TileFolder + "/BO_White.png");
            Transform start = null;
            Transform hazards = NewGO(scene, "[BO 장애물]", null);
            int nHaz = 0;
            foreach (Room r in plan.rooms)
            {
                Transform room = NewGO(scene, r.key + " " + r.name, marks);
                room.position = Cell(ground, r.ox + r.w / 2, r.oy + r.h / 2);
                foreach (Mark m in r.marks)
                {
                    if (HazardPrefabs.TryGetValue(m.ch, out string hp))
                    {
                        if (PlaceHazard(scene, hazards, hp, r.key + " " + m.label, Cell(ground, r.ox + m.x, r.oy + m.y) + new Vector3(0.5f, m.ch == "B" ? 0.5f : 0f, 0f))) nHaz++;
                        continue;
                    }
                    Transform t = NewGO(scene, m.label, room);
                    t.position = Cell(ground, r.ox + m.x, r.oy + m.y) + new Vector3(0.5f, 0.5f, 0f);
                    var sr = t.gameObject.AddComponent<SpriteRenderer>();
                    sr.sprite = white; sr.color = MarkColors.TryGetValue(m.ch, out Color mc) ? mc : Color.magenta; sr.sortingOrder = 100;
                    if (m.ch == "S" && start == null) start = t;
                }
            }
            if (start == null) { Debug.LogError(Tag + "시작점(S)이 도면에 없어요."); return; }
            Transform spawn = NewGO(scene, "WT_StartPoint", marks);
            spawn.position = new Vector3(start.position.x, start.position.y - 0.5f + SpawnLift, 0f);
            SetDefaultSpawn(scene, spawn);

            SetCameraBounds(scene, ground, plan);
            Refresh(ground); Refresh(platform);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) { Debug.LogError(Tag + "저장 실패: " + target); return; }
            Debug.Log(Tag + target + " 완료 (방 " + plan.rooms.Length + "개, 땅 " + nG + "칸, 막음 " + nPlug + "칸, 발판 " + nP + "칸, 표시 칸 " + nD + "칸, 장애물 " + nHaz + "개)");
        }
        finally { EditorSceneManager.CloseScene(scene, true); }
    }

    private static bool PlaceHazard(Scene scene, Transform parent, string prefabPath, string name, Vector3 pos)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null) { ImugiHazardPrefabBuilder.BuildAll(); prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath); }
        if (prefab == null) { Debug.LogWarning(Tag + "장애물 프리팹이 없어요: " + prefabPath); return false; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.name = name;
        return true;
    }

    // ───────────── 타일 ─────────────

    private static Dictionary<char, TileBase> MakeTiles()
    {
        EnsureFolder(TileFolder);
        string png = TileFolder + "/BO_White.png";
        if (AssetDatabase.LoadAssetAtPath<Sprite>(png) == null)
        {
            var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
            var px = new Color32[256];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
            tex.SetPixels32(px); tex.Apply();
            System.IO.File.WriteAllBytes(png, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(png);
            var imp = (TextureImporter)AssetImporter.GetAtPath(png);
            imp.textureType = TextureImporterType.Sprite; imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = 16; imp.filterMode = FilterMode.Point; imp.mipmapEnabled = false;
            imp.SaveAndReimport();
        }
        Sprite white = AssetDatabase.LoadAssetAtPath<Sprite>(png);
        var map = new Dictionary<char, TileBase>();
        foreach (var kv in Colors)
        {
            string name = kv.Key == '#' ? "Wall" : kv.Key == '=' ? "Platform" : kv.Key == '*' ? "Gimmick" : kv.Key == '~' ? "Shallow" : kv.Key == 'w' ? "Deep"
                        : kv.Key == 'D' ? "Door" : kv.Key == 'H' ? "Hidden" : kv.Key == 'X' ? "Soot" : "Sluice";
            string path = TileFolder + "/BO_" + name + ".asset";
            var tile = AssetDatabase.LoadAssetAtPath<Tile>(path);
            if (tile == null) { tile = ScriptableObject.CreateInstance<Tile>(); AssetDatabase.CreateAsset(tile, path); }
            tile.sprite = white; tile.color = kv.Value;
            tile.colliderType = (kv.Key == '#' || kv.Key == '=' || kv.Key == '*') ? Tile.ColliderType.Grid : Tile.ColliderType.None;
            EditorUtility.SetDirty(tile);
            map[kv.Key] = tile;
        }
        AssetDatabase.SaveAssets();
        return map;
    }

    private static Tilemap MakeDecoTilemap(Tilemap ground)
    {
        var go = new GameObject("TileMap_BO_Mark");
        go.transform.SetParent(ground.transform.parent, false);
        go.transform.localPosition = ground.transform.localPosition;
        var tm = go.AddComponent<Tilemap>();
        var tr = go.AddComponent<TilemapRenderer>();
        if (ground.TryGetComponent(out TilemapRenderer gr)) { tr.sortingLayerID = gr.sortingLayerID; tr.sortingOrder = gr.sortingOrder + 1; }
        return tm;
    }

    private static Vector3Int ToOther(Tilemap ground, Tilemap other, Vector3Int groundCell) =>
        other.WorldToCell(ground.GetCellCenterWorld(groundCell));

    private static Vector3 Cell(Tilemap ground, int x, int y) => ground.CellToWorld(new Vector3Int(x, y, 0));

    // ───────────── 씬 ─────────────

    private static void RemoveOldObjects(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == "Field_Object")
                for (int i = root.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(root.transform.GetChild(i).gameObject);
            else if (root.name.StartsWith("RelicChest") || root.name.StartsWith("ForeGround") || root.name.StartsWith("[WT")) Object.DestroyImmediate(root);
        }
    }

    private static void SetDefaultSpawn(Scene scene, Transform t)
    {
        SceneSpawnManager spawner = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<SceneSpawnManager>(true)).FirstOrDefault();
        if (spawner == null) { Debug.LogWarning(Tag + "SceneSpawnManager가 없어요."); return; }
        var so = new SerializedObject(spawner);
        SerializedProperty p = so.FindProperty("defaultSpawnPoint");
        if (p != null) { p.objectReferenceValue = t; so.ApplyModifiedPropertiesWithoutUndo(); }
    }

    private static void SetCameraBounds(Scene scene, Tilemap ground, Plan plan)
    {
        int x0 = plan.rooms.Min(r => r.ox) - 1, x1 = plan.rooms.Max(r => r.ox + r.w) + 1;
        int y0 = plan.rooms.Min(r => r.oy) - 1, y1 = plan.rooms.Max(r => r.oy + r.h) + 1;
        Vector3 a = Cell(ground, x0, y0), b = Cell(ground, x1, y1);
        foreach (GameObject g in scene.GetRootGameObjects())
        foreach (CinemachineConfiner2D c in g.GetComponentsInChildren<CinemachineConfiner2D>(true))
        {
            Collider2D shape = c.BoundingShape2D;
            if (shape is PolygonCollider2D poly)
            {
                Vector2 p0 = poly.transform.InverseTransformPoint(a), p1 = poly.transform.InverseTransformPoint(b);
                poly.pathCount = 1;
                poly.SetPath(0, new[] { p0, new Vector2(p1.x, p0.y), p1, new Vector2(p0.x, p1.y) });
                EditorUtility.SetDirty(poly);
            }
            else if (shape is BoxCollider2D box)
            {
                box.offset = box.transform.InverseTransformPoint((a + b) * 0.5f);
                box.size = new Vector2(b.x - a.x, b.y - a.y);
                EditorUtility.SetDirty(box);
            }
            c.InvalidateBoundingShapeCache();
        }
    }

    private static void Refresh(Tilemap tm)
    {
        tm.CompressBounds();
        if (tm.TryGetComponent(out TilemapCollider2D tc)) tc.ProcessTilemapChanges();
        if (tm.TryGetComponent(out CompositeCollider2D cc)) cc.GenerateGeometry();
        Physics2D.SyncTransforms();
    }

    private static Transform NewGO(Scene scene, string name, Transform parent)
    {
        var go = new GameObject(name);
        SceneManager.MoveGameObjectToScene(go, scene);
        if (parent != null) go.transform.SetParent(parent, false);
        return go.transform;
    }

    private static void EnsureFolder(string folder)
    {
        string[] parts = folder.Split('/');
        string cur = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = cur + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]);
            cur = next;
        }
    }
}
