using System;
using ProjectLx.PlayerRuntime;
using UnityEngine;

public enum RelicStatType
{
    PhysicalAttack,
    MagicalAttack,
    PhysicalPenetration,
    MagicalPenetration,
    CriticalChance,
    CriticalMultiplier,
    DamageAmplification,
    PhysicalDefense,
    MagicalDefense,
    Durability,
    MaxHealth,
    SkillCooldownReduction,
    AsdfCooldownReduction,
    HealCooldownReduction
}

[CreateAssetMenu(
    fileName = "RFX_StatRelic",
    menuName = "Relics/Effects/Stat Relic"
)]

//플레이어의 전투 스탯을 일정 수치만큼 증가시키는 유물 효과
public class StatRelicEffect : RelicEffect
{
    [Header("Stat Relic Settings")]
    [SerializeField]
    private RelicStatType statType;

    [SerializeField, Min(0f)]
    private float amount = 1f;

    public static IRelicRuntime CreateStatRuntime(global::ProjectLx.PlayerRuntime.PlayerActor player, RelicStatType statType, float amount)
    {
        if (!Enum.IsDefined(typeof(RelicStatType), statType) || float.IsNaN(amount) || float.IsInfinity(amount) || amount < 0f)
            throw new ArgumentOutOfRangeException(nameof(amount), "Use a valid stat and a finite non-negative amount.");
        if (statType == RelicStatType.MaxHealth && (amount != Mathf.Floor(amount) || (double)amount > int.MaxValue))
            throw new ArgumentException("MaxHealth requires a whole-number bonus.", nameof(amount));
        PlayerCooldownModifiers.Scope cooldownScope = statType switch
        {
            RelicStatType.SkillCooldownReduction => PlayerCooldownModifiers.Scope.Combat,
            RelicStatType.AsdfCooldownReduction => PlayerCooldownModifiers.Scope.Asdf,
            RelicStatType.HealCooldownReduction => PlayerCooldownModifiers.Scope.Heal,
            _ => PlayerCooldownModifiers.Scope.None
        };
        if (cooldownScope != PlayerCooldownModifiers.Scope.None && amount > 1f)
            throw new ArgumentException("Cooldown reduction uses 0 to 1; 0.1 means 10%.", nameof(amount));
        return new StatRelicRuntime(player, statType, amount, cooldownScope);
    }

    //플레이어별 스탯 유물 Runtime 생성
    public override IRelicRuntime CreateRuntime(global::ProjectLx.PlayerRuntime.PlayerActor player)
    {
        return CreateStatRuntime(player, statType, amount);
    }

    private sealed class StatRelicRuntime : IRelicRuntime
    {
        private readonly global::ProjectLx.PlayerRuntime.PlayerActor player;
        private readonly RelicStatType statType;
        private readonly float amount;
        private readonly PlayerCooldownModifiers.Scope cooldownScope;

        private global::ProjectLx.PlayerRuntime.IPlayerStats playerStats;
        private bool isEquipped;
        private global::ProjectLx.PlayerRuntime.IPlayerHealth playerHealth;
        private global::ProjectLx.PlayerRuntime.PlayerCooldownModifiers cooldownModifiers;

        //스탯 효과에 필요한 플레이어와 증가 수치 보관
        public StatRelicRuntime(global::ProjectLx.PlayerRuntime.PlayerActor player, RelicStatType statType, float amount,
            PlayerCooldownModifiers.Scope cooldownScope)
        {
            this.player = player;
            this.statType = statType;
            this.amount = amount;
            this.cooldownScope = cooldownScope;
        }

        //선택한 스탯 증가
        public void Equip()
        {
            if (isEquipped) return;
            if (player == null) throw new InvalidOperationException("[StatRelic] Player가 없습니다.");

            if (cooldownScope != PlayerCooldownModifiers.Scope.None)
            {
                cooldownModifiers = player.CooldownModifiers;
                cooldownModifiers.Set(this, amount, cooldownScope);
                isEquipped = true;
                return;
            }
            if (statType == RelicStatType.MaxHealth)
            {
                playerHealth = player.Health;
                if (!global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(playerHealth))
                    throw new InvalidOperationException("[StatRelic] PlayerHealth is required.");
                isEquipped = true;
                playerHealth.AddMaxHealth((int)amount, false);
                return;
            }
            playerStats = player.Stats != null
                ? player.Stats
                : player.GetPlayerService<global::ProjectLx.PlayerRuntime.IPlayerStats>();

            if (!global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(playerStats))
                throw new InvalidOperationException("[StatRelic] PlayerStats가 없습니다.");

            if (playerStats.Offense == null || playerStats.Defense == null)
                throw new InvalidOperationException("[StatRelic] Offensive and defensive stats are required.");
            ApplyStat(1f);
            isEquipped = true;
        }

        //적용한 스탯 증가분 제거
        public void Unequip()
        {
            if (!isEquipped) return;

            try
            {
                if (cooldownScope != PlayerCooldownModifiers.Scope.None) cooldownModifiers?.Remove(this);
                else if (statType == RelicStatType.MaxHealth)
                {
                    if (global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(playerHealth)) playerHealth.RemoveMaxHealth((int)amount);
                }
                else if (global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(playerStats)) ApplyStat(-1f);
            }
            finally
            {
                isEquipped = false;
                playerStats = null;
                playerHealth = null;
                cooldownModifiers = null;
            }
        }

        //선택한 스탯에 증가량 적용
        private void ApplyStat(float sign)
        {
            OffensiveStats offense = playerStats.Offense;
            DefensiveStats defense = playerStats.Defense;
            float value = amount * sign;

            switch (statType)
            {
                case RelicStatType.PhysicalAttack:
                    offense.physicalAttack += value;
                    break;
                case RelicStatType.MagicalAttack:
                    offense.magicalAttack += value;
                    break;
                case RelicStatType.PhysicalPenetration:
                    offense.physicalPenetration += value;
                    break;
                case RelicStatType.MagicalPenetration:
                    offense.magicalPenetration += value;
                    break;
                case RelicStatType.CriticalChance:
                    offense.criticalChance += value;
                    break;
                case RelicStatType.CriticalMultiplier:
                    offense.criticalMultiplier += value;
                    break;
                case RelicStatType.DamageAmplification:
                    offense.damageAmplification += value;
                    break;
                case RelicStatType.PhysicalDefense:
                    defense.physicalDefense += value;
                    break;
                case RelicStatType.MagicalDefense:
                    defense.magicalDefense += value;
                    break;
                case RelicStatType.Durability:
                    defense.durability += value;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
    }
}
