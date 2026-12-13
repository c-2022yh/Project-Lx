using System;
using System.Collections.Generic;
using ProjectLx.PlayerRuntime;

/// <summary>Share one instance across all hitboxes belonging to the same attack.</summary>
public sealed class AttackParryContext
{
    private readonly HashSet<PlayerActor> parriedBy = new();
    public event Action<PlayerActor> OnParried;

    public bool WasParriedBy(PlayerActor player) => parriedBy.Contains(player);

    internal void Confirm(PlayerActor player)
    {
        if (parriedBy.Add(player)) OnParried?.Invoke(player);
    }
}
