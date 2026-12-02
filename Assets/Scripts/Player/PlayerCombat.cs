using UnityEngine;

[DisallowMultipleComponent]
public sealed class PlayerCombat : MonoBehaviour
{
    [SerializeField] private PlayerAttack attack = new PlayerAttack();
    [SerializeField] private PlayerSkill skills = new PlayerSkill();
    [SerializeField] private PlayerAwakening awakening = new PlayerAwakening();
    [SerializeField] private PlayerKillTracker kills = new PlayerKillTracker();

    public PlayerAttack Attack => attack;
    public PlayerSkill Skill => skills;
    public PlayerAwakening Awakening => awakening;
    public PlayerKillTracker KillTracker => kills;
}
