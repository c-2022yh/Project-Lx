using System.Collections.Generic;
using UnityEngine;

namespace ProjectLx.PlayerRuntime
{
/// <summary>Passive reductions add together. Only future cooldowns use the current total.</summary>
public sealed class PlayerCooldownModifiers
{
    private readonly Dictionary<object, float> reductions = new();

    public void Set(object source, float reduction)
    {
        if (source != null) reductions[source] = Mathf.Clamp01(reduction);
    }

    public void Remove(object source)
    {
        if (source != null) reductions.Remove(source);
    }

    public float Apply(float duration)
    {
        float total = 0f;
        foreach (float reduction in reductions.Values) total += reduction;
        return Mathf.Max(0f, duration) * (1f - Mathf.Clamp01(total));
    }
}
}
