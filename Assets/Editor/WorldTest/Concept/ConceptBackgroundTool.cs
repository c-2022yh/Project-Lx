using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 컨셉 배치 1단계: 배경 그림을 깐다. 씬 맨 위 Concept/Backgrounds 아래에만 넣는다.
/// - 먼 배경은 맵10과 같은 방식: 같은 그림을 쓰는 방들을 한 구역으로 묶어 시차 배경 한 장 + 구역 범위로 서서히 바뀜.
/// - 가까운 벽은 NearRooms 표에 적은 방의 빈 공간에 딱 맞춰 한 장.
/// - 방 위치는 씬의 [WT 방 자리]/Room_이름, 크기는 WorldTestData(읽기만 함)에서 가져온다.
/// - 예전 방식(방마다 크게 키운 한 장)으로 깐 배경은 다시 돌릴 때 지운다. 그림이 없는 구역은 건너뛰고 목록만 남긴다.
/// </summary>
public static class ConceptBackgroundTool
{
    public const string ArtFolder = "Assets/Sprites/Story/Temp";
    public const string RootName = "Concept";
    public static readonly string[] Groups = { "Backgrounds", "Gimmicks", "Labels", "Objects" };

    const float CellToWorld = 5f;   // 월드맵 1칸 = 타일 5칸

    // ── 먼 배경(_Far): 맵10(StoryPlaceholderDresser.SetParallax)과 같은 방식 ──
    // 같은 그림을 쓰는 방들을 한 구역으로 묶어 한 장만 깐다. 크기는 방이 아니라 화면 기준(화면 + 구역 폭 일부)이라 크게 부풀지 않고,
    // 카메라를 가로 0.86 · 세로 0.92 따라가 아주 천천히 흐른다. 구역이 바뀌면 ZoneFade로 feather만큼 서서히 겹쳐 바뀐다 (방 경계에서 안 끊김).
    const int FarOrder = 35;        // 맵10 배경과 같은 순서. 씬에 원래 있던 숲 배경(0~20)보다 앞
    const float Feather = 6f;
    const string UnlitMat = "Assets/Materials/Lighting/M_Mood_Alpha.mat";   // 맵10 배경과 같은 재질 (조명에 안 어두워짐)

    // ── 가까운 벽(_Near): 방 안쪽 빈 공간(땅과 천장 사이)에 딱 맞춘 한 장 ──
    // 그림 비율을 무시하고 빈 공간 + 사방 NearBleed칸에 맞춰 늘인다. 가장자리 NearBleed칸은 땅 타일에 가려진다.
    // 같은 이름 그림으로 덮어쓰면 GUID가 같아서 바로 바뀌고, 비율이 달라도 크기는 빈 공간에 맞는다.
    const int NearOrder = 40;       // BackGround 층에서 먼 배경(35)보다 앞. Ground·Player 층보다는 뒤
    const float NearBleed = 0.5f;
    const float NearFollow = 0.02f; // 땅보다 아주 조금 느리게 (거의 붙은 벽)
    const float NearMaxShift = 0.4f;// NearBleed보다 작게: 움직여도 가장자리가 안 드러남
    static readonly Color NearTint = new Color(0.52f, 0.47f, 0.5f);   // 땅보다 어둡고 흐리게 (그림을 바꿔도 같은 톤)

    /// <summary>
    /// 가까운 벽을 까는 방과 그 방 빈 공간 (월드 좌표 = 칸. 왼쪽 아래 x·y, 너비·높이).
    /// 칸 지도로 잰 값. 방 안의 작은 발판·덩어리는 벽 앞에 그려지므로 바깥 벽·바닥·천장 기준으로 잰다.
    /// </summary>
    public static readonly Dictionary<(string scene, string room), RectInt> NearRooms = new Dictionary<(string, string), RectInt>
    {
        // 행랑채 위쪽 가로 복도: 왼쪽 기둥벽(x 289~292) 오른쪽 ~ 오른쪽 벽(x 339) 왼쪽, 바닥 윗면 y -199 ~ 천장 아랫면 y -191 → 46 × 8칸
        // (그림은 사방 0.5칸 더해 47 × 9칸 = 2350 × 450px, 1칸 50px)
        [("WT_03", "행랑채")] = new RectInt(293, -199, 46, 8),
        // 광장(닫힌 방): 왼쪽 문벽(x 117~118) 오른쪽 ~ 오른쪽 문벽(x 161) 왼쪽, 바닥 윗면 y -206 ~ 처마 아랫면 y -192 → 42 × 14칸
        // (그림은 사방 0.5칸 더해 43 × 15칸 = 2150 × 750px, 1칸 50px)
        [("WT_03", "광장")] = new RectInt(119, -206, 42, 14),
    };

    /// <summary>가까운 벽 그림 이름을 먼 배경 이름(_Far → _Near)과 다르게 쓰는 방</summary>
    public static readonly Dictionary<(string scene, string room), string> NearArtByRoom = new Dictionary<(string, string), string>
    {
        [("WT_03", "광장")] = "BG_Plaza_Near",
    };

    /// <summary>
    /// 구역 범위를 손으로 정한 곳 (월드 좌표 Rect: x, y, 너비, 높이). 있으면 방 크기 계산 대신 이걸 쓴다.
    /// 지형을 맵 빌더로 새로 깐 씬은 방 자리 × WorldTestData 크기가 실제 지형과 안 맞아 하늘이 비어 보인다.
    /// </summary>
    public static readonly Dictionary<(string scene, string art), Rect> ZoneAreas = new Dictionary<(string, string), Rect>
    {
        // WT_03 (Map03FeastBuilder 지형 기준): 입구·광장 / 담·지붕 / 행랑채·아레나
        // 담 그림(BG_FeastWall_Far)이 오면 담 틈(x 161~191)만 따로 떼어 낸다. 지금은 지붕 배경이 담까지 덮는다.
        [("WT_03", "BG_Feast_Far")] = Rect.MinMaxRect(82, -222, 161, -158),
        [("WT_03", "BG_FeastWall_Far")] = Rect.MinMaxRect(161, -222, 191, -158),
        [("WT_03", "BG_FeastRoof_Far")] = Rect.MinMaxRect(161, -222, 251, -158),
        [("WT_03", "BG_PalaceServant_Far")] = Rect.MinMaxRect(251, -222, 416, -158),
    };

    public static string NearArtOf(string farArt) => farArt.EndsWith("_Far") ? farArt.Substring(0, farArt.Length - 4) + "_Near" : null;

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

    /// <summary>씬 하나에 배경을 깐다 (맵10 방식). 결과 한 줄을 돌려준다.</summary>
    public static string Apply(Scene scene, out List<string> missing)
    {
        missing = new List<string>();
        if (!Table.TryGetValue(scene.name, out var rows)) return scene.name + ": 대응표 없음";
        var data = RoomData(scene.name);
        var roomRoot = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "[WT 방 자리]");
        if (data == null || roomRoot == null) return scene.name + ": 방 자리/방 데이터를 못 찾음";

        var parent = EnsureGroup(scene, "Backgrounds");
        var notes = new List<string>();
        int removed = RemoveRoomBackdrops(parent);
        var cam = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Camera>(true)).FirstOrDefault();
        float ortho = cam != null && cam.orthographic ? cam.orthographicSize : 7f;
        var unlit = AssetDatabase.LoadAssetAtPath<Material>(UnlitMat);

        // 같은 그림을 쓰는 방끼리 한 구역으로 (표 순서대로)
        int zones = 0, nears = 0, order = 0;
        foreach (var art in rows.Select(r => r.art).Distinct())
        {
            var rooms = rows.Where(r => r.art == art).Select(r => r.room).ToList();
            Rect area = default; bool any = false;
            foreach (var room in rooms)
            {
                var roomT = roomRoot.transform.Find("Room_" + room);
                var wr = data.rooms.FirstOrDefault(r => r.name == room);
                if (roomT == null || wr == null) { notes.Add("방 없음: " + room); continue; }
                Vector2 size = new Vector2(wr.w, wr.h) * CellToWorld;
                var rr = new Rect((Vector2)roomT.position - size * 0.5f, size);
                area = any ? Rect.MinMaxRect(Mathf.Min(area.xMin, rr.xMin), Mathf.Min(area.yMin, rr.yMin), Mathf.Max(area.xMax, rr.xMax), Mathf.Max(area.yMax, rr.yMax)) : rr;
                any = true;

                if (NearRooms.TryGetValue((scene.name, room), out var cavity))
                    nears += PlaceNear(parent, room, NearArtByRoom.TryGetValue((scene.name, room), out var nearName) ? nearName : NearArtOf(art), cavity, notes) ? 1 : 0;
            }
            if (ZoneAreas.TryGetValue((scene.name, art), out var fixedArea)) { area = fixedArea; any = true; }
            if (!any) continue;

            var sprite = FindSprite(art);
            if (sprite == null) { missing.Add(string.Join("·", rooms) + " → " + art); continue; }
            PlaceZone(parent, art, string.Join(" · ", rooms), sprite, area, ortho, unlit, FarOrder + Mathf.Min(order++, 3));
            zones++;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        var line = $"{scene.name} 배경 완료(맵10 방식): 구역 {zones}개, 가까운 벽 {nears}장, 예전 방별 배경 지움 {removed}개, 그림 없어 건너뜀 {missing.Count}개";
        if (notes.Count > 0) line += " / " + string.Join(", ", notes);
        return line;
    }

    /// <summary>있으면 그대로, 없으면 붙인다. (유니티 에디터에선 없는 컴포넌트가 가짜 null이라 ?? 를 쓰면 안 붙는다)</summary>
    static T GetOrAdd<T>(Transform t) where T : Component
        => t.TryGetComponent<T>(out var c) ? c : t.gameObject.AddComponent<T>();

    /// <summary>예전 방식(방마다 한 장, 크게 키움)으로 깐 배경을 지운다.</summary>
    static int RemoveRoomBackdrops(Transform parent)
    {
        var old = new List<GameObject>();
        foreach (Transform t in parent)
            if (t.GetComponent<ConceptRoomBackdrop>() != null && t.GetComponent<ZoneFade>() == null &&
                (t.name.StartsWith("BG_") || t.name.StartsWith("BGNear_")))
                old.Add(t.gameObject);
        foreach (var g in old) Undo.DestroyObjectImmediate(g);
        return old.Count;
    }

    /// <summary>구역 배경 한 장: ZoneFade(범위) + 시차 배경. 다시 돌리면 다시 계산한다.</summary>
    static void PlaceZone(Transform parent, string art, string label, Sprite sprite, Rect area, float ortho, Material unlit, int sortingOrder)
    {
        EnsureFullRect(sprite);
        string name = "구역 배경 · " + art;
        var g = parent.Find(name);
        if (g == null)
        {
            g = new GameObject(name).transform;
            Undo.RegisterCreatedObjectUndo(g.gameObject, "구역 배경");
            g.SetParent(parent, false);
        }
        var fade = GetOrAdd<ZoneFade>(g);
        fade.useArea = true;
        fade.area = area;
        fade.feather = Feather;

        var layer = g.Find("먼 층");
        if (layer == null)
        {
            layer = new GameObject("먼 층").transform;
            layer.SetParent(g, false);
        }
        var sr = GetOrAdd<SpriteRenderer>(layer);
        sr.sprite = sprite;
        sr.drawMode = SpriteDrawMode.Tiled;
        sr.size = sprite.bounds.size;
        sr.sortingLayerName = "BackGround";
        sr.sortingOrder = sortingOrder;
        sr.color = Color.white;
        if (unlit != null) sr.sharedMaterial = unlit;
        var p = GetOrAdd<ParallaxBackdrop>(layer);

        // StoryPlaceholderDresser.SetParallax와 같은 계산 (구역 = area, 월드)
        float fx = StoryPlaceholderDresser.BgFollowX, fy = StoryPlaceholderDresser.BgFollowY;
        float viewH = ortho * 2f, viewW = viewH * 16f / 9f;
        Vector2 cover = new Vector2(area.width * (1f - fx) + viewW + 2f, area.height * (1f - fy) + viewH + 2f);
        Vector2 size = sprite.bounds.size;
        float k = Mathf.Max(cover.x / size.x, cover.y / size.y);
        float h = size.y * k;
        p.single = true;
        p.followX = fx;
        p.followY = fy;
        p.anchorX = area.center.x;
        p.cover = cover;
        p.range = area.size * 0.5f;
        p.anchorY = area.center.y + (h / 6f - 3f) / (1f - fy);   // 서 있을 때 그림 아래 1/3 줄이 발 높이쯤
        EditorUtility.SetDirty(p);
        EditorUtility.SetDirty(sr);
        EditorUtility.SetDirty(fade);
    }

    /// <summary>가까운 벽 한 장을 빈 공간(cavity, 월드)에 딱 맞춘다. 그림은 비율 무시하고 늘인다.</summary>
    static bool PlaceNear(Transform parent, string room, string nearArt, RectInt cavity, List<string> notes)
    {
        var sprite = nearArt == null ? null : FindSprite(nearArt);
        if (sprite == null) { notes.Add("가까운 벽 그림 없음: " + nearArt); return false; }

        var goName = "가까운 벽 · " + room;
        var t = parent.Find(goName);
        if (t == null)
        {
            t = new GameObject(goName).transform;
            Undo.RegisterCreatedObjectUndo(t.gameObject, "가까운 벽");
            t.SetParent(parent, false);
        }
        Rect r = new Rect(cavity.x - NearBleed, cavity.y - NearBleed, cavity.width + NearBleed * 2f, cavity.height + NearBleed * 2f);
        t.position = new Vector3(r.center.x, r.center.y, 0f);

        var sr = GetOrAdd<SpriteRenderer>(t);
        sr.sprite = sprite;
        sr.drawMode = SpriteDrawMode.Sliced;     // 크기를 size로 정하고 그림은 그 안에 늘인다 (테두리 0 = 통째로 늘림)
        sr.size = r.size;
        t.localScale = Vector3.one;
        sr.sortingLayerName = "BackGround";
        sr.sortingOrder = NearOrder;
        sr.color = NearTint;

        var bd = GetOrAdd<ConceptRoomBackdrop>(t);
        bd.artName = nearArt;
        bd.roomSize = r.size;
        bd.follow = NearFollow;
        bd.maxShift = NearMaxShift;
        EditorUtility.SetDirty(sr);
        EditorUtility.SetDirty(bd);
        return true;
    }
}
