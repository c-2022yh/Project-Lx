using System;
using UnityEngine;

namespace ProjectLx.PlayerRuntime
{
/// <summary>Per-player state; never stored on a shared skill asset.</summary>
public sealed class PlayerParryState
{
    private float windowEnds = float.NegativeInfinity;
    public bool IsWindowOpen => Time.time < windowEnds;
    public event Action<DamageInfo> OnSucceeded;

    public void Begin(float duration) => windowEnds = Time.time + Mathf.Max(0f, duration);
    public void End() => windowEnds = float.NegativeInfinity;

    public bool TryParry(PlayerActor player, DamageInfo damage)
    {
        AttackParryContext attack = damage.parryContext;
        if (player == null || attack == null) return false;
        // A consumed window still suppresses additional colliders from that attack.
        if (attack.WasParriedBy(player)) return true;
        if (!IsWindowOpen || !player.isActiveAndEnabled || player.Health == null
            || player.Health.IsDead || player.ActionState == null || !player.ActionState.isSkillActive
            || SceneFader.IsPlayerControlBlocked || Time.timeScale <= 0f) return false;

        End();
        attack.Confirm(player);
        OnSucceeded?.Invoke(damage);
        return true;
    }
}
}
