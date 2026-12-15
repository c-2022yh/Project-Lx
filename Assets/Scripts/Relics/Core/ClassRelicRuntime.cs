using System;
using ProjectLx.PlayerRuntime;

public sealed class ClassRelicRuntime : IRelicRuntime
{
    private readonly PlayerActor player;
    private readonly ClassSkillRule[] rules;
    private readonly ClassEnergyReward basic;
    private SkillData[] previousSlots;
    private bool equipped;
    private readonly float regeneration;
    private readonly bool fillOnSelection, fillOnRetry;
    private readonly bool showFullEnergyEffects;
    private readonly float? mirageAttackIncreasePerStack;
    private readonly bool allowEmptyDF;

    public ClassRelicRuntime(PlayerActor player, ClassSkillRule[] rules, ClassEnergyReward basic,
        float regeneration = 0f, bool fillOnSelection = false, bool fillOnRetry = false,
        bool showFullEnergyEffects = false, float? mirageAttackIncreasePerStack = null,
        bool allowEmptyDF = false)
    {
        this.player = player; this.rules = rules; this.basic = basic;
        this.regeneration = regeneration;
        this.fillOnSelection = fillOnSelection; this.fillOnRetry = fillOnRetry;
        this.showFullEnergyEffects = showFullEnergyEffects;
        this.mirageAttackIncreasePerStack = mirageAttackIncreasePerStack;
        this.allowEmptyDF = allowEmptyDF;
    }

    public void Equip()
    {
        if (equipped) return;
        if (player == null || player.Skill == null || player.Skill.IsUsingSkill || player.ClassSkills.IsLocked)
            throw new InvalidOperationException("[ClassRelic] A player with an unassigned class is required.");
        if (rules == null)
            throw new InvalidOperationException("[ClassRelic] Assign the required skills.");
        var unique = new System.Collections.Generic.HashSet<SkillData>();
        var slots = new System.Collections.Generic.HashSet<int>();
        foreach (ClassSkillRule rule in rules)
            if (rule == null || rule.Skill == null || rule.Skill is ParrySkillData || rule.Skill is VitalConversionSkillData
                || !unique.Add(rule.Skill) || !slots.Add(rule.Slot)
                || (rule.Slot < 1 || rule.Slot > 4) && rule.Slot != PlayerActions.FifthSkillSlot)
                throw new InvalidOperationException("[ClassRelic] Assign distinct, valid class skills.");
        int lastRequiredSlot = allowEmptyDF ? 2 : 4;
        for (int slot = 1; slot <= lastRequiredSlot; slot++)
            if (!slots.Contains(slot)) throw new InvalidOperationException("[ClassRelic] A required skill slot is empty.");

        IPlayerSkill skills = player.Skill;
        previousSlots = skills.CaptureSlots();
        try
        {
            // The run loadout batches equipment notifications. Its class assignment
            // owns these slots; public drag/drop APIs intentionally reject batch edits.
            for (int slot = 1; slot <= 4; slot++) skills.equippedSkills[slot] = null;
            skills.equippedSkills[PlayerActions.FifthSkillSlot] = null;
            foreach (ClassSkillRule rule in rules)
            {
                if (!skills.GrantSkill(rule.Skill, this))
                    throw new InvalidOperationException("[ClassRelic] Could not grant a class skill.");
            }
            foreach (ClassSkillRule rule in rules) skills.equippedSkills[rule.Slot] = rule.Skill;
            skills.RestoreSlots((SkillData[])skills.equippedSkills.Clone());
            if (!player.ClassSkills.Bind(this, rules, basic, regeneration, fillOnSelection, fillOnRetry,
                showFullEnergyEffects, mirageAttackIncreasePerStack, allowEmptyDF))
                throw new InvalidOperationException("[ClassRelic] Class is already assigned.");
            if (showFullEnergyEffects) PlayerScreenEffects.Ensure(player);
            equipped = true;
        }
        catch { Restore(); throw; }
    }

    public void Unequip()
    {
        // Only lifecycle cleanup/failed selection calls this; gameplay selection is permanent.
        if (previousSlots == null) return;
        if (player == null || player.Skill == null) { previousSlots = null; equipped = false; return; }
        Restore();
    }

    private void Restore()
    {
        player.ClassSkills.Unbind(this);
        player.Skill.CancelCurrentSkill();
        player.Skill.RevokeSource(this);
        player.Skill.RestoreSlots(previousSlots);
        previousSlots = null;
        equipped = false;
    }
}
