using System.Collections.Generic;
// Season 2 modules implement the shared contracts without extra components.
public partial class PlayerEnergy
{


    float global::ProjectLx.PlayerRuntime.IPlayerEnergy.CurrentEnergy { get => CurrentEnergy; }
    float global::ProjectLx.PlayerRuntime.IPlayerEnergy.MaxEnergy { get => MaxEnergy; }
    float global::ProjectLx.PlayerRuntime.IPlayerEnergy.EnergyRatio { get => EnergyRatio; }
    bool global::ProjectLx.PlayerRuntime.IPlayerEnergy.IsFull { get => IsFull; }
    bool global::ProjectLx.PlayerRuntime.IPlayerEnergy.HasOrb { get => HasOrb; }
    EnergyOrb global::ProjectLx.PlayerRuntime.IPlayerEnergy.CurrentOrb { get => CurrentOrb; }
    bool global::ProjectLx.PlayerRuntime.IPlayerEnergy.IsEnergyGainBlocked { get => IsEnergyGainBlocked; }
}
