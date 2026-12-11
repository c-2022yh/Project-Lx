using System.Collections;
using ProjectLx.PlayerRuntime;
using UnityEngine;

[CreateAssetMenu(fileName = "Parry", menuName = "Skills/Parry")]
public sealed class ParrySkillData : UtilitySkillData
{
    public override float GetEnergyCost(PlayerActor p) => 0f;

    protected override IEnumerator WaitForWindup(PlayerActor p) { yield break; }

    public override IEnumerator ProcessSkill(PlayerActor p)
    {
        if (p == null) yield break;
        BeginEffectAudio(p);
        while (p != null && p.Parry.IsWindowOpen && p.ActionState.isSkillActive)
            yield return null;
        if (p != null) p.Parry.End();
    }

    public override void OnCastCancelled(PlayerActor p)
    {
        if (p != null) p.Parry.End();
        base.OnCastCancelled(p);
    }
}
