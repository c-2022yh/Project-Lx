using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectLx.PlayerRuntime
{
// Values 0-4 preserve the serialized identities of the original X/A/S/D/F HUD.
public enum PlayerActionId { Parry = 0, Skill1 = 1, Skill2 = 2, Skill3 = 3, Skill4 = 4, Attack = 5, Jump = 6, Heal = 7, Skill5 = 8 }

/// <summary>Action identity is independent of both the assigned skill and the user's key.</summary>
public static class PlayerActions
{
    public const int SkillSlotCount = 7;
    public const int FifthSkillSlot = 6;
    public const int HealSkillSlot = 5;

    public static string GetName(PlayerActionId action) => action.ToString();

    public static string GetDefaultKey(PlayerActionId action) => action switch
    {
        PlayerActionId.Skill1 => "A", PlayerActionId.Skill2 => "S",
        PlayerActionId.Skill3 => "D", PlayerActionId.Skill4 => "F",
        PlayerActionId.Attack => "Z", PlayerActionId.Parry => "X",
        PlayerActionId.Skill5 => "Q", PlayerActionId.Jump => "C", PlayerActionId.Heal => "V", _ => string.Empty
    };

    public static int GetSkillSlot(PlayerActionId action) => action switch
    {
        PlayerActionId.Parry => 0, PlayerActionId.Skill1 => 1,
        PlayerActionId.Skill2 => 2, PlayerActionId.Skill3 => 3,
        PlayerActionId.Skill4 => 4, PlayerActionId.Skill5 => FifthSkillSlot, PlayerActionId.Heal => HealSkillSlot, _ => -1
    };

    public static PlayerActionId FromSkillSlot(int slot) => slot == HealSkillSlot
        ? PlayerActionId.Heal : slot == FifthSkillSlot ? PlayerActionId.Skill5 : (PlayerActionId)slot;

    public static InputAction FindInputAction(InputActionAsset asset, PlayerActionId action)
    {
        if (asset == null) return null;
        string name = GetName(action);
        InputAction result = asset.FindAction("Player/" + name, false) ?? asset.FindAction(name, false);
        if (result != null) return result;
        // Older input assets and serialized UnityEvent callbacks remain usable.
        string legacy = action switch
        {
            PlayerActionId.Parry => "SkillX", PlayerActionId.Skill1 => "SkillA",
            PlayerActionId.Skill2 => "SkillS", PlayerActionId.Skill3 => "SkillD",
            PlayerActionId.Skill4 => "SkillF", PlayerActionId.Skill5 => "Awaken", _ => null
        };
        return legacy == null ? null : asset.FindAction("Player/" + legacy, false) ?? asset.FindAction(legacy, false);
    }

    public static void UseSkill(PlayerActor player, PlayerActionId action)
    {
        int slot = GetSkillSlot(action);
        if (slot < 0 || player == null || player.Skill == null || player.ActionState == null
            || player.Health == null || player.Health.IsDead || !player.isActiveAndEnabled
            || SceneFader.IsPlayerControlBlocked || Time.timeScale <= 0f) return;
        if (player.ActionState.CanSkill()) player.Skill.UseSkill(player, slot);
    }
}
}
