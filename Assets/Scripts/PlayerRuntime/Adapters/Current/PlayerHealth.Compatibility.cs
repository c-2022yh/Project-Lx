using System.Collections.Generic;
// Season 2 modules implement the shared contracts without extra components.
public partial class PlayerHealth
{


    float global::ProjectLx.PlayerRuntime.IPlayerHealth.CurrentHealth { get => CurrentHealth; }
    float global::ProjectLx.PlayerRuntime.IPlayerHealth.MaxHealth { get => MaxHealth; }
    bool global::ProjectLx.PlayerRuntime.IPlayerHealth.IsDead { get => IsDead; }
}
