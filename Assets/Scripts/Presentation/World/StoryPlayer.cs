using ProjectLx.PlayerRuntime;
using UnityEngine;

/// <summary>
/// 기믹이 플레이어와 체력을 찾을 때 쓴다. 새 Player · 옛 Player(Player_Before) 둘 다 PlayerActor로 찾는다.
/// 새 Player에는 PlayerHealthComponent가 없으므로 체력은 PlayerActor.Health로 읽는다.
/// </summary>
public static class StoryPlayer
{
    /// <summary>이 충돌체 · 오브젝트의 플레이어 (없으면 null).</summary>
    public static PlayerActor Of(Component c) => c != null ? c.GetComponentInParent<PlayerActor>() : null;

    /// <summary>이 충돌체 · 오브젝트의 플레이어 체력 (없으면 null).</summary>
    public static IPlayerHealth HealthOf(Component c)
    {
        PlayerActor p = Of(c);
        return p != null ? p.Health : null;
    }
}
