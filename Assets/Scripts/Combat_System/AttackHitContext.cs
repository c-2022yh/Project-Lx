using System;

/// <summary>One strike/projectile shares one confirmation across copied damage payloads.</summary>
public sealed class AttackHitContext
{
    private bool confirmed;
    private readonly Action onDamageApplied;

    public AttackHitContext(Action onDamageApplied) => this.onDamageApplied = onDamageApplied;

    public void ConfirmDamageApplied()
    {
        if (confirmed) return;
        confirmed = true;
        onDamageApplied?.Invoke();
    }
}
