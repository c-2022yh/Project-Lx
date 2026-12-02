using System.Collections.Generic;
// Season 2 modules implement the shared contracts without extra components.
public partial class PlayerMove
{


    float global::ProjectLx.PlayerRuntime.IPlayerMove.moveSpeed { get => moveSpeed; set => moveSpeed = value; }
    float global::ProjectLx.PlayerRuntime.IPlayerMove.jumpForce { get => jumpForce; set => jumpForce = value; }
    float global::ProjectLx.PlayerRuntime.IPlayerMove.jumpCooldown { get => jumpCooldown; set => jumpCooldown = value; }
    float global::ProjectLx.PlayerRuntime.IPlayerMove.coyoteTime { get => coyoteTime; set => coyoteTime = value; }
    float global::ProjectLx.PlayerRuntime.IPlayerMove.bufferTime { get => bufferTime; set => bufferTime = value; }
    float global::ProjectLx.PlayerRuntime.IPlayerMove.dashSpeed { get => dashSpeed; set => dashSpeed = value; }
    float global::ProjectLx.PlayerRuntime.IPlayerMove.dashDuration { get => dashDuration; set => dashDuration = value; }
    float global::ProjectLx.PlayerRuntime.IPlayerMove.dashCooldown { get => dashCooldown; set => dashCooldown = value; }
    float global::ProjectLx.PlayerRuntime.IPlayerMove.lastDashTime { get => lastDashTime; set => lastDashTime = value; }
    bool global::ProjectLx.PlayerRuntime.IPlayerMove.IsDashUnlocked { get => IsDashUnlocked; }
    float global::ProjectLx.PlayerRuntime.IPlayerMove.airControlMin { get => airControlMin; set => airControlMin = value; }
    float global::ProjectLx.PlayerRuntime.IPlayerMove.groundSmooth { get => groundSmooth; set => groundSmooth = value; }
    float global::ProjectLx.PlayerRuntime.IPlayerMove.airSmooth { get => airSmooth; set => airSmooth = value; }
    int global::ProjectLx.PlayerRuntime.IPlayerMove.MaxAirJumps { get => MaxAirJumps; }
}
