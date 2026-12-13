using UnityEditor;
using UnityEngine;

/// <summary>
/// 쇄도 막타 연출 메뉴. 연출 자체(SkillFinisherDirector)는 Player 프리팹에 붙어 있다.
///   Project Lx/Story/쇄도 막타/색 설정 만들기         : 색 설정 에셋을 만들거나 잔월 색을 채움
///   Project Lx/Story/쇄도 막타/플레이 중 잔월 테스트 켜기 : 플레이 중에만. 잔월 장착 + F8/F9 (씬에 저장되지 않음)
/// </summary>
public static class SkillFinisherSetupMenu
{
    private const string Root = "Project Lx/Story/쇄도 막타/";
    private const string PaletteFolder = "Assets/ScriptableObjects/Presentation/Finisher";
    public const string PalettePath = PaletteFolder + "/SkillFinisherPalette.asset";
    private const string ShaderPath = "Assets/Scripts/Presentation/Finisher/FinisherSprite.shader";
    private const string ResidualMoonPath = "Assets/ScriptableObjects/Relic/Relic_Sword/Relic_ResidualMoon.asset";
    private const string DashSkillPath = "Assets/ScriptableObjects/Skills/PiercingDash.asset";
    private const string TestObjectName = "[쇄도 막타 테스트]";

    [MenuItem(Root + "색 설정 만들기")]
    public static SkillFinisherPalette EnsurePalette()
    {
        var palette = AssetDatabase.LoadAssetAtPath<SkillFinisherPalette>(PalettePath);
        bool created = palette == null;
        if (created)
        {
            EnsureFolder(PaletteFolder);
            palette = ScriptableObject.CreateInstance<SkillFinisherPalette>();
            AssetDatabase.CreateAsset(palette, PalettePath);
        }

        palette.shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
        var moon = AssetDatabase.LoadAssetAtPath<RelicData>(ResidualMoonPath);
        if (moon != null && !palette.relicColors.Exists(e => e.relic == moon))
        {
            palette.relicColors.Add(new SkillFinisherPalette.RelicColors
            {
                relic = moon,
                colors = new SkillFinisherPalette.Colors(
                    SkillFinisherPalette.Hex("6A5CFF"),
                    SkillFinisherPalette.Hex("F2F0FF"),
                    SkillFinisherPalette.Hex("1B1440"))
            });
        }
        EditorUtility.SetDirty(palette);
        AssetDatabase.SaveAssets();
        if (created) Debug.Log($"[SkillFinisher] 색 설정을 만들었어요: {PalettePath}", palette);
        return palette;
    }

    [MenuItem(Root + "플레이 중 잔월 테스트 켜기")]
    public static void EnableTestLoadout()
    {
        if (GameObject.Find(TestObjectName) != null) { Debug.Log("[SkillFinisher] 이미 켜져 있어요. F8 장착/해제, F9 쿨타임 초기화."); return; }
        var go = new GameObject(TestObjectName);
        go.AddComponent<FinisherTestLoadout>().Configure(
            AssetDatabase.LoadAssetAtPath<RelicData>(ResidualMoonPath),
            AssetDatabase.LoadAssetAtPath<SkillData>(DashSkillPath));
        Debug.Log("[SkillFinisher] 잔월 테스트 켬. X 쇄도, F8 잔월 장착/해제(색 비교), F9 쿨타임 초기화. 플레이를 끝내면 사라져요.");
    }

    [MenuItem(Root + "플레이 중 잔월 테스트 켜기", true)]
    private static bool EnableTestLoadoutValidate() => EditorApplication.isPlaying;

    [MenuItem(Root + "플레이 중 막타 미리보기")]
    public static void PreviewKillMenu()
    {
        var d = Object.FindAnyObjectByType<SkillFinisherDirector>();
        if (d != null) d.PreviewKill();
        else Debug.LogWarning("[SkillFinisher] 플레이어에 막타 연출(SkillFinisherDirector)이 없어요.");
    }

    [MenuItem(Root + "플레이 중 막타 미리보기", true)]
    private static bool PreviewKillMenuValidate() => EditorApplication.isPlaying;

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }
}
