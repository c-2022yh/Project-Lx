using UnityEngine;

[CreateAssetMenu(fileName = "RFX_DarkMoon", menuName = "Relics/Effects/Dark Moon")]

//그믐
//최대 기력을 낮춰 각성을 막고 평상시 피해량을 높인다.
public class DarkMoonRelicEffect : RelicEffect
{
    [Header("Dark Moon Settings")]
    [SerializeField, Min(0f), Tooltip("장착 중 실제 기력 상한. 기본 최대 기력과 별도로 적용")]
    private float maxEnergyCap = 30f;

    [SerializeField, Min(0f), Tooltip("OffensiveStats.damageAmplification에 더할 값. 0.25는 25% 보너스")]
    private float damageAmplificationBonus = 0.25f;

    public override IRelicRuntime CreateRuntime(global::ProjectLx.PlayerRuntime.PlayerActor player)
    {
        return new DarkMoonRuntime(player, maxEnergyCap, damageAmplificationBonus);
    }

    private sealed class DarkMoonRuntime : IRelicRuntime
    {
        private readonly global::ProjectLx.PlayerRuntime.PlayerActor player;
        private readonly float cap;
        private readonly float damageBonus;
        private global::ProjectLx.PlayerRuntime.IPlayerEnergy energy;
        private global::ProjectLx.PlayerRuntime.IPlayerAwakening awakening;
        private OffensiveStats offense;
        private bool equipped;

        public DarkMoonRuntime(global::ProjectLx.PlayerRuntime.PlayerActor player, float cap, float damageBonus)
        {
            this.player = player;
            this.cap = cap;
            this.damageBonus = damageBonus;
        }

        public void Equip()
        {
            if (equipped || player == null) return;

            energy = player.Energy;
            awakening = player.Awakening;

            offense = player.Stats != null ? player.Stats.Offense : null;

            if (!global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(energy) || !global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(awakening) || offense == null) return;

            if (awakening.IsAwakened || awakening.IsAwakening) awakening.EndAwakening();

            energy.SetMaxEnergyLimit(this, cap);
            awakening.SetAwakeningBlocked(true);
            offense.damageAmplification += damageBonus;

            equipped = true;
        }

        public void Unequip()
        {
            if (!equipped) return;

            if (offense != null) offense.damageAmplification -= damageBonus;
            if (global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(energy)) energy.RemoveMaxEnergyLimit(this);
            if (global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(awakening)) awakening.SetAwakeningBlocked(false);

            equipped = false;
            energy = null;
            awakening = null;
            offense = null;
        }
    }
}
