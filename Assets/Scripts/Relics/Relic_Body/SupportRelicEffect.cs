using System;
using ProjectLx.PlayerRuntime;
using UnityEngine;

[CreateAssetMenu(fileName = "RFX_Support", menuName = "Relics/Effects/Support Relic")]
public sealed class SupportRelicEffect : RelicEffect
{
    [Serializable]
    public struct Bonus
    {
        public RelicStatType statType;
        [Min(0f), Tooltip("Flat attack/defense values; MaxHealth requires an integer. Ratios use 0.1 = 10%. Cooldown bonuses affect future casts of their matching slots.")]
        public float amount;
    }

    [SerializeField] private Bonus[] bonuses = Array.Empty<Bonus>();

    public override IRelicRuntime CreateRuntime(PlayerActor player)
    {
        if (bonuses == null || bonuses.Length == 0)
            throw new InvalidOperationException("[SupportRelic] Configure at least one bonus.");
        var effects = new IRelicRuntime[bonuses.Length];
        for (int i = 0; i < bonuses.Length; i++)
            effects[i] = StatRelicEffect.CreateStatRuntime(player, bonuses[i].statType, bonuses[i].amount);
        return new Runtime(effects);
    }

    private sealed class Runtime : IRelicRuntime
    {
        private readonly IRelicRuntime[] effects;
        private int applied;
        private bool equipped;

        public Runtime(IRelicRuntime[] effects) => this.effects = effects;

        public void Equip()
        {
            if (equipped) return;
            try
            {
                while (applied < effects.Length)
                {
                    IRelicRuntime effect = effects[applied++];
                    effect.Equip();
                }
                equipped = true;
            }
            catch { Unequip(); throw; }
        }

        public void Unequip()
        {
            Exception error = null;
            while (applied > 0)
            {
                try { effects[--applied].Unequip(); }
                catch (Exception failure) { error ??= failure; }
            }
            equipped = false;
            if (error != null) throw error;
        }
    }
}
