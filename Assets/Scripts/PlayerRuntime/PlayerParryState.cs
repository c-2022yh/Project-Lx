using System;
using UnityEngine;

namespace ProjectLx.PlayerRuntime
{
/// <summary>Per-player state; never stored on a shared skill asset.</summary>
public sealed class PlayerParryState
{
    private float windowEnds = float.NegativeInfinity;
    private GameObject guardVisual;
    private GameObject barrierVisual;
    private Action playSuccessFeedback;
    public bool IsWindowOpen => Time.time < windowEnds;
    public event Action<DamageInfo> OnSucceeded;

    public void Begin(float duration)
    {
        End();
        windowEnds = Time.time + Mathf.Max(0f, duration);
    }

    internal void SetFeedback(GameObject guard, GameObject barrier, Action onSuccess)
    {
        guardVisual = guard;
        barrierVisual = barrier;
        playSuccessFeedback = onSuccess;
    }

    public void End()
    {
        windowEnds = float.NegativeInfinity;
        playSuccessFeedback = null;
        StopVisual(ref guardVisual);
        StopVisual(ref barrierVisual);
    }

    private static void StopVisual(ref GameObject visual)
    {
        GameObject instance = visual;
        visual = null;
        if (instance == null) return;
        instance.SetActive(false);
        UnityEngine.Object.Destroy(instance);
    }

    public bool TryParry(PlayerActor player, DamageInfo damage)
    {
        AttackParryContext attack = damage.parryContext;
        if (player == null || attack == null) return false;
        // A consumed window still suppresses additional colliders from that attack.
        if (attack.WasParriedBy(player)) return true;
        if (!IsWindowOpen || !player.isActiveAndEnabled || player.Health == null
            || player.Health.IsDead || player.ActionState == null || !player.ActionState.isSkillActive
            || SceneFader.IsPlayerControlBlocked || Time.timeScale <= 0f) return false;

        Action onSuccess = playSuccessFeedback;
        End();
        attack.Confirm(player);
        OnSucceeded?.Invoke(damage);
        onSuccess?.Invoke();
        return true;
    }
}
}
