using System.Collections.Generic;
// Season 2 modules implement the shared contracts without extra components.
public partial class PlayerSkill
{
    void global::ProjectLx.PlayerRuntime.IPlayerSkill.ExecuteSkillX(global::ProjectLx.PlayerRuntime.PlayerActor p) => ExecuteSkillX((Player)p);
    void global::ProjectLx.PlayerRuntime.IPlayerSkill.ExecuteSkillA(global::ProjectLx.PlayerRuntime.PlayerActor p) => ExecuteSkillA((Player)p);
    void global::ProjectLx.PlayerRuntime.IPlayerSkill.ExecuteSkillS(global::ProjectLx.PlayerRuntime.PlayerActor p) => ExecuteSkillS((Player)p);
    void global::ProjectLx.PlayerRuntime.IPlayerSkill.ExecuteSkillD(global::ProjectLx.PlayerRuntime.PlayerActor p) => ExecuteSkillD((Player)p);
    void global::ProjectLx.PlayerRuntime.IPlayerSkill.ExecuteSkillF(global::ProjectLx.PlayerRuntime.PlayerActor p) => ExecuteSkillF((Player)p);
    void global::ProjectLx.PlayerRuntime.IPlayerSkill.UseSkill(global::ProjectLx.PlayerRuntime.PlayerActor p, int slotIndex) => UseSkill((Player)p, slotIndex);
    bool global::ProjectLx.PlayerRuntime.IPlayerSkill.TryUseAwakeningSkill(global::ProjectLx.PlayerRuntime.PlayerActor p) => TryUseAwakeningSkill((Player)p);

    SkillData[] global::ProjectLx.PlayerRuntime.IPlayerSkill.equippedSkills { get => equippedSkills; set => equippedSkills = value; }
    IReadOnlyList<SkillData> global::ProjectLx.PlayerRuntime.IPlayerSkill.OwnedSkills { get => OwnedSkills; }
    IReadOnlyList<SkillData> global::ProjectLx.PlayerRuntime.IPlayerSkill.EquippedSkills { get => EquippedSkills; }
    SkillData global::ProjectLx.PlayerRuntime.IPlayerSkill.ExclusiveSkill { get => ExclusiveSkill; }
    bool global::ProjectLx.PlayerRuntime.IPlayerSkill.IsUsingSkill { get => IsUsingSkill; }
    bool global::ProjectLx.PlayerRuntime.IPlayerSkill.HasAwakeningSkillCharge { get => HasAwakeningSkillCharge; }

    void global::ProjectLx.PlayerRuntime.IPlayerSkill.BeginEquipmentChange() => BeginEquipmentChange();
    void global::ProjectLx.PlayerRuntime.IPlayerSkill.EndEquipmentChange() => EndEquipmentChange();
    void global::ProjectLx.PlayerRuntime.IPlayerSkill.RevokeSource(object source) => RevokeSource(source);
    SkillData[] global::ProjectLx.PlayerRuntime.IPlayerSkill.CaptureSlots() => CaptureSlots();
    void global::ProjectLx.PlayerRuntime.IPlayerSkill.RestoreSlots(SkillData[] snapshot) => RestoreSlots(snapshot);
}
