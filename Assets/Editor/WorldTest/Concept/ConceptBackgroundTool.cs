using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 컨셉 배치 1단계: 방마다 배경 그림을 깐다. 씬 맨 위 Concept/Backgrounds 아래에만 넣는다.
/// - 방 위치는 씬의 [WT 방 자리]/Room_이름, 크기는 WorldTestData(읽기만 함)에서 가져온다.
/// - 다시 돌려도 이미 있는 배경은 그림만 바꾸고 자리·크기는 그대로 둔다 (손으로 옮긴 자리 유지).
/// - 그림이 없는 방은 지금은 건너뛰고 목록만 남긴다.
/// </summary>
public static class ConceptBackgroundTool
{
    public const string ArtFolder = "Assets/Sprites/Story/Temp";
    public const string RootName = "Concept";
    public static readonly string[] Groups = { "Backgrounds", "Gimmicks", "Labels", "Objects" };

    const float CellToWorld = 5f;   // 월드맵 1칸 = 타일 5칸
    const float Overlap = 2f;       // 방 경계에서 겹치는 폭
    const float Follow = 0.08f;
    const float MaxShift = 3f;
    const int BaseOrder = 5;        // BackGround 층에서 기존 숲 배경(0)보다 앞

    /// <summary>씬 짧은 이름 → (방 이름, 배경 그림 이름)</summary>
    public static readonly Dictionary<string, (string room, string art)[]> Table = new Dictionary<string, (string, string)[]>
    {
        // 잠입 구조 개편안 기준. 새 그림(BG_PalaceServant_Far 등)이 아직 없으면 그 방은 건너뛰고 목록만 남긴다.
        ["WT_02"] = new[] {
            ("땅굴 출구 · 가람 추격", "BG_GaramArena_Far"),
            ("가람전 (아레나)", "BG_GaramArena_Far"),
            ("줄기 속 오르기", "BG_TreeInside_Far"),
            ("뿌리 사당 · 보스 신목 (아레나)", "BG_Sinmok_Far"),
        },
        ["WT_03"] = new[] {
            ("잔치 마을 입구", "BG_Feast_Far"),
            ("광장", "BG_Feast_Far"),
            ("대궐 바깥 담", "BG_FeastWall_Far"),
            ("지붕 길", "BG_FeastRoof_Far"),
            ("행랑채", "BG_PalaceServant_Far"),
            ("행랑 끝 · 도깨비 정예 (아레나)", "BG_PalaceServant_Far"),
        },
        ["WT_04"] = new[] {
            ("다락", "BG_WeddingHouse_Far"),
            ("안채", "BG_WeddingHouse_Far"),
            ("혼례 마당 · 보스 각시여우 (아레나)", "BG_Wedding_Far"),
        },
        ["WT_05"] = new[] {
            ("등롱 거리", "BG_Storehouse_Far"),
            ("항아리 제단", "BG_Storehouse_Far"),
            ("보물 정문", "BG_ToadGate_Far"),
            ("상자에 숨기", "BG_ToadGate_Far"),
            ("하역장", "BG_ToadDock_Far"),
        },
        ["WT_06"] = new[] {
            ("저울 창고", "BG_StorehouseIn_Far"),
            ("동전 꿰미 곳간", "BG_StorehouseIn_Far"),
            ("동전산 · 보스 업두꺼비 (아레나)", "BG_CoinVault_Far"),
        },
        ["WT_07"] = new[] {
            ("나루 입구", "BG_Ferry_Far"),
            ("나룻배 건너기", "BG_DeadRiver_Far"),
            ("내무성 정문", "BG_NaemuGate_Far"),
            ("이승·저승 벽", "BG_NaemuGate_Far"),
            ("안개 마당", "BG_NaemuGate_Far"),
        },
        ["WT_08"] = new[] {
            ("명부 보관소", "BG_Archive_Far"),
            ("판결 대청 · 보스 저승차사 (아레나)", "BG_JudgeHall_Far"),
        },
        ["WT_09"] = new[] {
            ("물레방아 마을", "BG_MillValley_Far"),
            ("폭포 아래", "BG_FortressFall_Far"),
            ("나무 물길", "BG_Waterway_Far"),
            ("폭포 뒤 동굴", "BG_Waterway_Far"),
        },
        ["WT_Final"] = new[] {
            ("꺾인 꽃대 길", "BG_Flower_Far"),
            ("구름 위 꽃밭", "BG_Flower_Far"),
            ("빈 꽃자리", "BG_Flower_Far"),
            ("서린 아레나 (아레나)", "BG_FlowerArena_Far"),
            ("배웅", "BG_Farewell_Far"),
        },
    };

    [MenuItem("Tools/여울잔/Concept/배경 깔기 (열린 WT 씬)")]
    public static void ApplyOpenScenes()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var s = SceneManager.GetSceneAt(i);
            if (s.isLoaded && Table.ContainsKey(s.name)) Debug.Log(Apply(s, out _));
        }
    }

    public static Sprite FindSprite(string art)
    {
        foreach (var g in AssetDatabase.FindAssets(art + " t:Sprite", new[] { ArtFolder }))
        {
            var p = AssetDatabase.GUIDToAssetPath(g);
            if (System.IO.Path.GetFileNameWithoutExtension(p) != art) continue;
            return AssetDatabase.LoadAssetAtPath<Sprite>(p);
        }
        return null;
    }

    /// <summary>표에 있는데 그림이 없는 (씬, 방, 그림) 목록</summary>
    public static List<(string scene, string room, string art)> Missing()
    {
        var list = new List<(string, string, string)>();
        foreach (var kv in Table)
            foreach (var row in kv.Value)
                if (FindSprite(row.art) == null) list.Add((kv.Key, row.room, row.art));
        return list;
    }

    public static Transform EnsureGroup(Scene scene, string group)
    {
        var root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == RootName);
        if (root == null)
        {
            root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            Undo.RegisterCreatedObjectUndo(root, "Concept 만들기");
        }
        foreach (var name in Groups)
        {
            if (root.transform.Find(name) != null) continue;
            var child = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(child, "Concept 만들기");
            child.transform.SetParent(root.transform, false);
        }
        return root.transform.Find(group);
    }

    static WTScene RoomData(string shortName)
    {
        var m = typeof(WorldTestData).GetMethod(shortName.Replace("_", ""));
        return m?.Invoke(null, null) as WTScene;
    }

    static void EnsureFullRect(Sprite sprite)
    {
        var path = AssetDatabase.GetAssetPath(sprite);
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) return;
        var st = new TextureImporterSettings();
        imp.ReadTextureSettings(st);
        if (st.spriteMeshType == SpriteMeshType.FullRect) return;
        st.spriteMeshType = SpriteMeshType.FullRect;   // Tiled로 그리려면 필요
        imp.SetTextureSettings(st);
        imp.SaveAndReimport();
    }

    /// <summary>씬 하나에 배경을 깐다. 결과 한 줄을 돌려준다.</summary>
    public static string Apply(Scene scene, out List<string> missing)
    {
        missing = new List<string>();
        if (!Table.TryGetValue(scene.name, out var rows)) return scene.name + ": 대응표 없음";
        var data = RoomData(scene.name);
        var roomRoot = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "[WT 방 자리]");
        if (data == null || roomRoot == null) return scene.name + ": 방 자리/방 데이터를 못 찾음";

        var parent = EnsureGroup(scene, "Backgrounds");
        int placed = 0, kept = 0;
        var notes = new List<string>();

        for (int i = 0; i < rows.Length; i++)
        {
            var (room, art) = rows[i];
            var sprite = FindSprite(art);
            if (sprite == null) { missing.Add(room + " → " + art); continue; }

            var roomT = roomRoot.transform.Find("Room_" + room);
            var wr = data.rooms.FirstOrDefault(r => r.name == room);
            if (roomT == null || wr == null) { notes.Add("방 없음: " + room); continue; }

            EnsureFullRect(sprite);
            var goName = "BG_" + room;
            var existing = parent.Find(goName);
            if (existing != null)
            {
                var esr = existing.GetComponent<SpriteRenderer>();
                Undo.RecordObject(esr, "배경 그림 바꾸기");
                esr.sprite = sprite;                    // 그림만 바꾸고 자리·크기는 그대로
                kept++;
                continue;
            }

            var go = new GameObject(goName);
            Undo.RegisterCreatedObjectUndo(go, "배경 깔기");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(roomT.position.x, roomT.position.y, 0f);

            Vector2 cover = new Vector2(wr.w, wr.h) * CellToWorld + Vector2.one * (Overlap + MaxShift) * 2f;
            Vector2 spr = sprite.bounds.size;
            float need = Mathf.Max(cover.x / spr.x, cover.y / spr.y);
            float scale = Mathf.Clamp(Mathf.Ceil(need * 2f) / 2f, 1f, 3f);   // 0.5 단위 깔끔한 배율
            go.transform.localScale = new Vector3(scale, scale, 1f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.drawMode = SpriteDrawMode.Tiled;   // 방 범위로 잘라 그림 (넘치면 반복)
            sr.tileMode = SpriteTileMode.Continuous;
            sr.size = cover / scale;
            sr.sortingLayerName = "BackGround";
            sr.sortingOrder = BaseOrder + i;

            var bd = go.AddComponent<ConceptRoomBackdrop>();
            bd.artName = art;
            bd.roomSize = new Vector2(wr.w, wr.h) * CellToWorld;
            bd.follow = Follow;
            bd.maxShift = MaxShift;
            placed++;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        var line = $"{scene.name} 배경 완료: 새로 {placed}장, 그대로 둔 것 {kept}장, 그림 없어 건너뜀 {missing.Count}개";
        if (notes.Count > 0) line += " / " + string.Join(", ", notes);
        return line;
    }
}
