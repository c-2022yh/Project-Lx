using System.Collections.Generic;
// Season 2 modules implement the shared contracts without extra components.
public partial class PlayerStats
{


    OffensiveStats global::ProjectLx.PlayerRuntime.IPlayerStats.Offense { get => Offense; }
    DefensiveStats global::ProjectLx.PlayerRuntime.IPlayerStats.Defense { get => Defense; }
}
