using System;
using ProjectLx.PlayerRuntime;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

[MovedFrom(true, sourceNamespace: "", sourceAssembly: "Assembly-CSharp", sourceClassName: "TorrentRelicEffect")]
[CreateAssetMenu(fileName = "RFX_Mirage", menuName = "Relics/Effects/Class/Mirage")]
public sealed class MirageRelicEffect : RelicEffect
{
    public override bool IsClassRelic => true;

    [Serializable]
    public sealed class SkillSettings
    {
        public SkillData skill;
        [Min(0f)] public float energyCost;
    }

    [Header("ASDF - fixed energy costs, no Q")]
    [SerializeField] private SkillSettings ranged = new SkillSettings();
    [SerializeField] private SkillSettings thrust = new SkillSettings();
    [SerializeField] private SkillSettings dash = new SkillSettings();
    [SerializeField] private SkillSettings finisher = new SkillSettings();

    [Header("First confirmed hit per cast")]
    [Min(0f), SerializeField] private float cooldownReductionSeconds;
    [SerializeField, Min(0f), Tooltip("Attack increase per stack. 0.1 = 10%. Defaults to zero pending balance.")]
    private float attackIncreasePerStack = 0f;
    [SerializeField] private ClassEnergyReward finisherEnergy = new ClassEnergyReward();
    [Header("Energy recovery")]
    [SerializeField] private ClassEnergyReward basicAttack = new ClassEnergyReward();
    [Min(0f), SerializeField] private float energyRegenerationPerSecond;

    public override IRelicRuntime CreateRuntime(PlayerActor player)
    {
        var rules = new[]
        {
            Rule(1, ranged), Rule(2, thrust), Rule(3, dash), Rule(4, finisher, finisherEnergy)
        };
        return new ClassRelicRuntime(player, rules, basicAttack, energyRegenerationPerSecond,
            fillOnSelection: true, fillOnRetry: true, mirageAttackIncreasePerStack: attackIncreasePerStack);
    }

    private ClassSkillRule Rule(int slot, SkillSettings settings, ClassEnergyReward reward = null)
    {
        return new ClassSkillRule(slot, settings?.skill, reward, 1,
            fixedEnergyCost: settings != null ? settings.energyCost : 0f,
            cooldownReductionSeconds: cooldownReductionSeconds, startsCooldownOnCast: true);
    }
}
