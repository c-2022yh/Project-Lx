using System.Collections.Generic;
using UnityEngine;

public enum RelicCategory
{
    Sword,  // 검 유물
    Orb,    // 보주 유물
    Body    // 신체 유물
}

[CreateAssetMenu(fileName = "RLC_NewRelic", menuName = "Relics/Relic Data")]

//유물 데이터 관리 SO
public class RelicData : ScriptableObject
{
    [Header("Identity")]
    [SerializeField] private string relicId;
    [SerializeField] public string relicName;
    [SerializeField] public Sprite icon;

    [TextArea(3, 6)]
    [SerializeField] public string description;

    [Header("Cost")]
    [SerializeField] public int cost = 1;

    [Header("Info")]
    [SerializeField] public RelicCategory category;

    [Header("In-Game Orb")]
    [Tooltip("보주 유물 장착 시 인게임 EnergyOrb에 표시할 스프라이트. 비워두면 기본 이미지를 사용합니다.")]
    [SerializeField] private Sprite orbSprite;

    [Header("Orb HUD")]
    [SerializeField] private OrbHUDStyle orbHUDStyle;

    [Header("Orb Awakening Colors")]
    [Tooltip("Orb relics only. Overrides the player's glow, aura and nearby-light colors; brightness stays on PlayerAwakeningVisual.")]
    [SerializeField] private bool overrideAwakeningColors;
    [SerializeField, ColorUsage(false, true)] private Color awakeningGlowColor = new Color(0.2f, 0.5f, 1f);
    [SerializeField, ColorUsage(false, true)] private Color awakeningAuraColor = new Color(0.15f, 0.45f, 1f);
    [SerializeField] private Color awakeningLightColor = new Color(0.3f, 0.55f, 1f);

    [Header("Class Basic Attack")]
    [SerializeField, Min(0f), Tooltip("Class relics only. Multiplies basic attack damage, including air attacks and follow-up hits. 1 = unchanged, 0.5 = half, 2 = double. Does not affect skills or relic procs.")]
    private float basicAttackDamageMultiplier = 1f;

    public float BasicAttackDamageMultiplier => Mathf.Max(0f, basicAttackDamageMultiplier);

    [Header("Effects")]
    [SerializeField] private List<RelicEffect> effects = new();

    public bool HasAwakeningColors => category == RelicCategory.Orb && overrideAwakeningColors;
    public Color AwakeningGlowColor => awakeningGlowColor;
    public Color AwakeningAuraColor => awakeningAuraColor;
    public Color AwakeningLightColor => awakeningLightColor;

    public Sprite OrbSprite => orbSprite;
    public OrbHUDStyle OrbHUDStyle => orbHUDStyle;
    public string RelicId => relicId;
    public string RelicName => relicName;
    public Sprite Icon => icon;
    public string Description => description;
    public int Cost => cost;
    public RelicCategory Category => category;
    public IReadOnlyList<RelicEffect> Effects => effects;
    public bool IsClassRelic
    {
        get
        {
            if (effects == null) return false;
            foreach (RelicEffect effect in effects)
                if (effect != null && effect.IsClassRelic) return true;
            return false;
        }
    }


}