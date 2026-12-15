using System;
using ProjectLx.PlayerRuntime;
using UnityEngine;

[CreateAssetMenu(fileName = "RFX_OneStrike", menuName = "Relics/Effects/Class/One Strike")]
public sealed class OneStrikeRelicEffect : RelicEffect
{
    public override bool IsClassRelic => true;
    [Serializable]
    public sealed class SkillSettings
    {
        public SkillData skill;
        public ClassEnergyReward energy = new ClassEnergyReward();
    }

    [Header("Basic Attack - first confirmed hit per attack")]
    [SerializeField] private ClassEnergyReward basicAttack = new ClassEnergyReward();
    [Header("A - Triple Slash: one reward per strike, up to three strikes")]
    [SerializeField] private SkillSettings tripleSlash = new SkillSettings();
    [Header("S - Diagonal Slash")]
    [SerializeField] private SkillSettings diagonalSlash = new SkillSettings();
    [Header("D - Dash Slash")]
    [SerializeField] private SkillSettings dashSlash = new SkillSettings();
    [Header("F - Projectile: first confirmed hit per cast")]
    [SerializeField] private SkillSettings projectile = new SkillSettings();
    [Header("Q - full gauge required, consumes all energy, no energy gain")]
    [SerializeField] private SlashSkillData finishingSlash;

    public override IRelicRuntime CreateRuntime(PlayerActor player)
    {
        var rules = new[]
        {
            new ClassSkillRule(1, tripleSlash?.skill, tripleSlash?.energy, 3),
            new ClassSkillRule(2, diagonalSlash?.skill, diagonalSlash?.energy, 1),
            new ClassSkillRule(3, dashSlash?.skill, dashSlash?.energy, 1),
            new ClassSkillRule(4, projectile?.skill, projectile?.energy, 1),
            new ClassSkillRule(PlayerActions.FifthSkillSlot, finishingSlash, null, 0, true)
        };
        return new ClassRelicRuntime(player, rules, basicAttack, showFullEnergyEffects: true);
    }


}
