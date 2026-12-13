using System.Collections.Generic;
// Season 2 modules implement the shared contracts without extra components.
public partial class PlayerActionState
{


    PlayerActionType global::ProjectLx.PlayerRuntime.IPlayerActionState.CurrentState { get => CurrentState; }
    bool global::ProjectLx.PlayerRuntime.IPlayerActionState.isNormal { get => isNormal; }
    bool global::ProjectLx.PlayerRuntime.IPlayerActionState.isAttacking { get => isAttacking; }
    bool global::ProjectLx.PlayerRuntime.IPlayerActionState.isDashing { get => isDashing; }
    bool global::ProjectLx.PlayerRuntime.IPlayerActionState.isSkillActive { get => isSkillActive; }
    bool global::ProjectLx.PlayerRuntime.IPlayerActionState.isAwakening { get => isAwakening; }
    bool global::ProjectLx.PlayerRuntime.IPlayerActionState.isHitStunned { get => isHitStunned; }
    bool global::ProjectLx.PlayerRuntime.IPlayerActionState.isDead { get => isDead; }
}
