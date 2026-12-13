using ProjectLx.PlayerRuntime;
using UnityEngine;
using System.Collections;

/// <summary>All-energy use rule layered over the shared slash motion.</summary>
[CreateAssetMenu(fileName = "FinishingSlash", menuName = "Skills/Finishing Slash")]
public sealed class FinishingSlashSkillData : SlashSkillData
{
    [Header("Energy Use Rule")]
    [Min(0f)] public float minimumEnergy = 1f;
    [Tooltip("Enable if this skill should require a full energy gauge.")]
    public bool requireFullEnergy;

    public override float GetEnergyCost(PlayerActor p) => p != null && p.Energy != null
        ? Mathf.Max(0f, p.Energy.CurrentEnergy) : 0f;

    public override string GetEnergyCostLabel() => "전량";

    public override bool CanUse(PlayerActor p)
    {
        return p != null && p.Energy != null && p.Energy.HasOrb
            && p.Energy.CurrentEnergy > 0f && p.Energy.CurrentEnergy >= minimumEnergy
            && (!requireFullEnergy || p.Energy.IsFull) && base.CanUse(p);
    }

    protected override IEnumerator WaitForWindup(PlayerActor p)
    {
        FinishingSlashVisual preparation = null;
        if (p != null && slashEffectPrefab != null && slashRotations != null && slashRotations.Length > 0)
        {
            FinishingSlashVisual template = slashEffectPrefab.GetComponentInChildren<FinishingSlashVisual>();
            if (template != null) preparation = template.CreatePreparation(p, this);
        }

        yield return base.WaitForWindup(p);
        if (preparation != null) preparation.EndPreparation();
    }

    public override void OnCastCancelled(PlayerActor p)
    {
        base.OnCastCancelled(p);
        if (p == null) return;

        foreach (FinishingSlashVisual visual in p.GetComponentsInChildren<FinishingSlashVisual>(true))
            if (visual.PreparingSkill == this) visual.EndPreparation();
    }
}
