using System.Collections.Generic;
using UnityEditor;

/// <summary>월드맵 테스트 씬 메뉴. 2차 작업은 WorldTestData에 방 목록만 더하고 여기에 메뉴를 하나 붙이면 된다.</summary>
public static class WorldTestMenu
{
    [MenuItem("Project Lx/World Test/WT_02 만들기")] public static void Wt02() => WorldTestBuilder.Build(WorldTestData.WT02());
    [MenuItem("Project Lx/World Test/WT_03 만들기")] public static void Wt03() => WorldTestBuilder.Build(WorldTestData.WT03());
    [MenuItem("Project Lx/World Test/WT_04 만들기")] public static void Wt04() => WorldTestBuilder.Build(WorldTestData.WT04());

    // 2차 (맵5~9 + 최종). WT_10은 새로 만들지 않고 Test_Map10_Imugi를 그대로 쓴다.
    [MenuItem("Project Lx/World Test/WT_05 만들기")] public static void Wt05() => WorldTestBuilder.Build(WorldTestData.WT05());
    [MenuItem("Project Lx/World Test/WT_06 만들기")] public static void Wt06() => WorldTestBuilder.Build(WorldTestData.WT06());
    [MenuItem("Project Lx/World Test/WT_07 만들기")] public static void Wt07() => WorldTestBuilder.Build(WorldTestData.WT07());
    [MenuItem("Project Lx/World Test/WT_08 만들기")] public static void Wt08() => WorldTestBuilder.Build(WorldTestData.WT08());
    [MenuItem("Project Lx/World Test/WT_09 만들기")] public static void Wt09() => WorldTestBuilder.Build(WorldTestData.WT09());
    [MenuItem("Project Lx/World Test/WT_Final 만들기")] public static void WtFinal() => WorldTestBuilder.Build(WorldTestData.WTFinal());

    [MenuItem("Project Lx/World Test/빌드 목록에 테스트 씬 넣기")]
    public static void AddToBuild()
    {
        string f = WorldTestData.Folder;
        WorldTestBuilder.EnsureInBuildSettings(WorldTestData.F01Scene, f + "/WT_02.unity", f + "/WT_03.unity", f + "/WT_04.unity",
            f + "/WT_05.unity", f + "/WT_06.unity", f + "/WT_07.unity", f + "/WT_08.unity", f + "/WT_09.unity", f + "/WT_Final.unity",
            WorldTestData.Map10Scene);
    }
}

/// <summary>기존 테스트 씬(Test_F01_Story)에는 이어지는 포탈과 도착 위치만 더한다 (다른 것은 건드리지 않는다).</summary>
public static class WorldTestExistingLinks
{
    [MenuItem("Project Lx/World Test/Test_F01_Story에 연결만 추가")]
    public static void AddToF01()
    {
        var links = new List<(string target, float x, float y, float width, string label)>
        {
            ("WT_02", 163.6f, -36f, 1.3f, "흡수의 방 오른쪽 끝 → WT_02"),
            ("WT_Final", 117f, 70f, 2f, "숨은 구역 → WT_Final"),
        };
        WorldTestBuilder.AddLinksToExisting(WorldTestData.F01Scene, "WT_01", links);
    }

    /// <summary>Test_Map10_Imugi(= WT_10)에는 시작 쪽에 WT_09로 돌아가는 포탈과 도착 지점만 더한다 (지형·오브젝트는 건드리지 않는다).</summary>
    [MenuItem("Project Lx/World Test/Test_Map10_Imugi에 연결만 추가")]
    public static void AddToMap10()
    {
        var links = new List<(string target, float x, float y, float width, string label)>
        {
            ("WT_09", 5f, 1.5f, -2f, "맵10 시작 쪽 → WT_09"),
        };
        WorldTestBuilder.AddLinksToExisting(WorldTestData.Map10Scene, "WT_10", links);
    }
}

/// <summary>
/// Test_Map10_Imugi(= WT_10)를 잠입 구조 개편안의 이무기 수련성(물기둥 수로 → 수문실 → 연못)에 맞춰 기믹 자리만 표시한다.
/// 씬 맨 위 [수련성 기믹 자리] 아래에 GimmickSpot_ 빈 오브젝트만 만든다. 지형·오브젝트·조명은 건드리지 않는다.
/// 다시 돌리면 [수련성 기믹 자리]만 지우고 새로 만든다. 그 씬이 열려 있고 저장 안 된 상태면 아무것도 하지 않는다.
/// 좌표는 ImugiMapBuilder 구역 기준: 수로 x 30~94 (바닥 -6, 물), 수문 x 95~124 (수문 벽 x 109.5, 높이 22).
/// </summary>
public static class WorldTestMap10Spots
{
    private const string RootName = "[수련성 기믹 자리]";

    private static readonly (string name, float x, float y)[] Spots =
    {
        ("GimmickSpot_WaterColumn_1", 43f, -6f),      // 물기둥 수로: 바닥 구멍에서 솟는 물기둥 (물레방아 발판 50.5 · 64.5 · 78.5 사이)
        ("GimmickSpot_WaterColumn_2", 57.5f, -6f),
        ("GimmickSpot_WaterColumn_3", 71.5f, -6f),
        ("GimmickSpot_WaterColumn_4", 86f, -6f),      // 수문실 쪽으로 올라서는 마지막 기둥
        ("GimmickSpot_Sluice", 109.5f, 0f),           // 수문 벽 밑 (열리면 물높이가 바뀌고 길이 드러남)
        ("GimmickSpot_Sluice_Lever", 109.5f, 22f),    // 수문 벽 윗면 레버 (기존 "수문 레버" 표시와 같은 자리)
    };

    [MenuItem("Project Lx/World Test/Test_Map10_Imugi에 수련성 기믹 자리 추가")]
    public static void Apply()
    {
        string path = WorldTestData.Map10Scene;
        UnityEngine.SceneManagement.Scene scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
        bool wasOpen = scene.IsValid() && scene.isLoaded;
        if (wasOpen && scene.isDirty) { UnityEngine.Debug.LogError("[WorldTest] Test_Map10_Imugi가 저장 안 된 상태라 중단했어요. 먼저 저장해 주세요."); return; }
        if (!wasOpen) scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Additive);
        try
        {
            foreach (UnityEngine.GameObject g in scene.GetRootGameObjects())
                if (g.name == RootName) UnityEngine.Object.DestroyImmediate(g);

            var root = new UnityEngine.GameObject(RootName);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
            foreach (var s in Spots)
            {
                var go = new UnityEngine.GameObject(s.name);
                go.transform.SetParent(root.transform, false);
                go.transform.position = new UnityEngine.Vector3(s.x, s.y, 0f);
            }
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            UnityEngine.Debug.Log("[WorldTest] Test_Map10_Imugi 수련성 기믹 자리 " + Spots.Length + "개 (물기둥 4, 수문 1, 레버 1)");
        }
        finally { if (!wasOpen) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true); }
    }
}
