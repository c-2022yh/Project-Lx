using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectLx.PlayerRuntime
{
/// <summary>Passive reductions add together. Only future cooldowns use the current total.</summary>
public sealed class PlayerCooldownModifiers
{
    [Flags]
    public enum Scope { None = 0, Asdf = 1, Q = 2, Heal = 4, Combat = Asdf | Q }

    private readonly Dictionary<object, (float reduction, Scope scope)> reductions = new();

    public void Set(object source, float reduction, Scope scope = Scope.Combat)
    {
        if (source != null) reductions[source] = (Mathf.Clamp01(reduction), scope);
    }

    public void Remove(object source)
    {
        if (source != null) reductions.Remove(source);
    }

    public float Apply(float duration, int slot)
    {
        duration = Mathf.Max(0f, duration);
        if (slot < 0 || slot >= PlayerActions.SkillSlotCount) return duration;
        Scope slotScope = PlayerActions.FromSkillSlot(slot) switch
        {
            PlayerActionId.Skill1 or PlayerActionId.Skill2 or PlayerActionId.Skill3 or PlayerActionId.Skill4 => Scope.Asdf,
            PlayerActionId.Skill5 => Scope.Q,
            PlayerActionId.Heal => Scope.Heal,
            _ => Scope.None
        };
        float total = 0f;
        foreach (var modifier in reductions.Values)
            if ((modifier.scope & slotScope) != 0) total += modifier.reduction;
        return duration * (1f - Mathf.Clamp01(total));
    }
}
}
