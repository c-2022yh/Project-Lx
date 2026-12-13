using UnityEngine;

[DisallowMultipleComponent]
public sealed class PlayerVitals : MonoBehaviour
{
    [SerializeField] private PlayerStats stats = new PlayerStats();
    [SerializeField] private PlayerHealth health = new PlayerHealth();
    [SerializeField] private PlayerEnergy energy = new PlayerEnergy();
    [SerializeField] private PlayerHitReaction hitReaction = new PlayerHitReaction();
    [SerializeField] private PlayerRespawn respawn = new PlayerRespawn();

    public PlayerStats Stats => stats;
    public PlayerHealth Health => health;
    public PlayerEnergy Energy => energy;
    public PlayerHitReaction HitReaction => hitReaction;
    public PlayerRespawn Respawn => respawn;
}
