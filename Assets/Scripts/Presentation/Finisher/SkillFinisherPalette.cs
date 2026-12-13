using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 스킬 막타 연출의 색 설정. "어떤 유물이 스킬을 줬나 → 어떤 색" 짝을 여기에 둔다.
/// RelicData는 건드리지 않는다. 짝이 없으면 기본 색(파랑)을 쓴다.
/// 원·가는 선·불티가 이 색을 쓰고, 십자 섬광은 늘 하얀색, 연기는 늘 검은색이다.
/// </summary>
[CreateAssetMenu(fileName = "SkillFinisherPalette", menuName = "Story/Skill Finisher Palette")]
public class SkillFinisherPalette : ScriptableObject
{
    [Serializable]
    public struct Colors
    {
        [Tooltip("원·가는 선·불티의 바깥 색")] public Color main;
        [Tooltip("원·불티의 속(가장 밝은) 색")] public Color core;
        [Tooltip("비네트 색")] public Color dark;

        public Colors(Color main, Color core, Color dark)
        {
            this.main = main;
            this.core = core;
            this.dark = dark;
        }
    }

    [Serializable]
    public struct RelicColors
    {
        public RelicData relic;
        public Colors colors;
    }

    [Tooltip("스킬을 주는 유물이 없을 때 (파랑 #3D8BFF / 속 #E8F4FF)")]
    public Colors defaultColors = new Colors(Hex("3D8BFF"), Hex("E8F4FF"), Hex("08142E"));

    [Tooltip("유물 → 색. 위에서부터 장착된 첫 유물을 쓴다.")]
    public List<RelicColors> relicColors = new List<RelicColors>();

    [Tooltip("연출 그림을 그리는 셰이더 (ProjectLx/Finisher Sprite). 빌드에 포함되도록 여기서 잡아 둔다.")]
    public Shader shader;

    [Header("막타 그림 (흰색, 코드에서 팔레트 색으로 물들임. 비우면 코드로 그린 그림)")]
    [Tooltip("막타 충격파 고리 (Fx_Finisher_Ring)")]
    public Sprite killRing;
    [Tooltip("충격파 고리 안쪽의 옅은 어두운 원판 (Fx_Finisher_RingDisc)")]
    public Sprite killRingDisc;
    [Tooltip("막타 십자 섬광 (원본에서 뽑은 흰 섬광)")]
    public Sprite killFlash;

    /// <summary>장착한 유물 가운데 짝이 있는 첫 유물의 색. 없으면 기본 색.</summary>
    public Colors Resolve(IReadOnlyList<RelicData> equipped)
    {
        if (equipped != null)
        {
            foreach (RelicColors entry in relicColors)
            {
                if (entry.relic == null) continue;
                for (int i = 0; i < equipped.Count; i++)
                    if (equipped[i] == entry.relic) return entry.colors;
            }
        }
        return defaultColors;
    }

    public static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString("#" + hex, out Color c);
        return c;
    }
}
