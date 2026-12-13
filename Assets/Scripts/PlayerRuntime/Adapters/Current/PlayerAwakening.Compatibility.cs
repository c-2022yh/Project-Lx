using System.Collections.Generic;
// Season 2 modules implement the shared contracts without extra components.
public partial class PlayerAwakening
{
    void global::ProjectLx.PlayerRuntime.IPlayerAwakening.TryAwaken(global::ProjectLx.PlayerRuntime.PlayerActor p) => TryAwaken((Player)p);

    bool global::ProjectLx.PlayerRuntime.IPlayerAwakening.IsAwakened { get => IsAwakened; }
    bool global::ProjectLx.PlayerRuntime.IPlayerAwakening.IsAwakening { get => IsAwakening; }
    float global::ProjectLx.PlayerRuntime.IPlayerAwakening.IntroDuration { get => IntroDuration; }
    float global::ProjectLx.PlayerRuntime.IPlayerAwakening.IntroElapsed { get => IntroElapsed; }
    bool global::ProjectLx.PlayerRuntime.IPlayerAwakening.IsDrainingEnergy { get => IsDrainingEnergy; }
}
