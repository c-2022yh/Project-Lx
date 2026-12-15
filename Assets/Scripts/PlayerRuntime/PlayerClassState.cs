using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectLx.PlayerRuntime
{
[Serializable]
public sealed class ClassEnergyReward
{
    [Min(0f)] public float energyPerHit;
    [Min(0f), Tooltip("Maximum actual energy gained per cast, including energy-gain bonuses. 0 disables gain.")]
    public float energyPerCastCap;
}

public sealed class ClassSkillRule
{
    public readonly int Slot;
    public readonly SkillData Skill;
    public readonly ClassEnergyReward Reward;
    public readonly int RewardedHits;
    public readonly bool FullEnergyFinisher;
    public readonly float FixedEnergyCost;
    public readonly float CooldownReductionSeconds;
    public readonly bool StartsCooldownOnCast;

    public ClassSkillRule(int slot, SkillData skill, ClassEnergyReward reward, int rewardedHits, bool fullEnergyFinisher = false,
        float fixedEnergyCost = 0f, float cooldownReductionSeconds = 0f, bool startsCooldownOnCast = false)
    {
        Slot = slot;
        Skill = skill;
        Reward = reward;
        RewardedHits = rewardedHits;
        FullEnergyFinisher = fullEnergyFinisher;
        FixedEnergyCost = Mathf.Max(0f, fixedEnergyCost);
        CooldownReductionSeconds = Mathf.Max(0f, cooldownReductionSeconds);
        StartsCooldownOnCast = startsCooldownOnCast;
    }
}

/// <summary>Class rules and cast bookkeeping belong to a player, never to shared skill assets.</summary>
public sealed class PlayerClassState
{
    private readonly PlayerActor player;
    private readonly Dictionary<SkillData, ClassSkillRule> rules = new();
    private object source;
    private ClassEnergyReward basicReward;
    private SkillData castingSkill;
    private ClassEnergyCast currentCast;
    private int generation;
    private float regenerationPerSecond;
    private bool fillOnSelection, fillOnRetry, pendingFill;
    private bool showFullEnergyEffects;
    private bool mirageEnabled;
    internal MoonSwordRelicEffect.Runtime MoonSword { get; private set; }
    public RelicData MoonOrbDesign => MoonSword?.OrbDesign;
    public Color? MoonOrbColor => MoonSword?.OrbColor;
    public event Action MoonPhaseChanged;

    internal void SetMoonSword(MoonSwordRelicEffect.Runtime runtime) => MoonSword = runtime;

    internal void NotifyMoonPhaseChanged() => MoonPhaseChanged?.Invoke();
    public MirageStackBuff MirageBuff { get; }
    public bool IsLocked => source != null;
    public bool IsFullEnergyPresentationActive => showFullEnergyEffects && player.isActiveAndEnabled
        && player.Health != null && !player.Health.IsDead
        && player.Energy != null && player.Energy.HasOrb && player.Energy.IsFull;

    public PlayerClassState(PlayerActor player)
    {
        this.player = player;
        MirageBuff = new MirageStackBuff(player);
    }

    public bool Bind(object owner, IReadOnlyList<ClassSkillRule> entries, ClassEnergyReward basic,
        float regenerationPerSecond = 0f, bool fillOnSelection = false, bool fillOnRetry = false,
        bool showFullEnergyEffects = false, float? mirageAttackIncreasePerStack = null, bool allowEmptyDF = false)
    {
        if (owner == null || IsLocked || entries == null) return false;
        var unique = new HashSet<SkillData>();
        var slots = new HashSet<int>();
        foreach (ClassSkillRule entry in entries)
            if (entry == null || entry.Skill == null || !unique.Add(entry.Skill) || !slots.Add(entry.Slot)
                || (entry.Slot != 1 && entry.Slot != 2 && entry.Slot != 3 && entry.Slot != 4 && entry.Slot != PlayerActions.FifthSkillSlot)) return false;
        int lastRequiredSlot = allowEmptyDF ? 2 : 4;
        for (int slot = 1; slot <= lastRequiredSlot; slot++) if (!slots.Contains(slot)) return false;
        foreach (ClassSkillRule entry in entries) rules.Add(entry.Skill, entry);
        source = owner;
        basicReward = basic;
        this.regenerationPerSecond = Mathf.Max(0f, regenerationPerSecond);
        this.fillOnSelection = fillOnSelection;
        this.fillOnRetry = fillOnRetry;
        this.showFullEnergyEffects = showFullEnergyEffects;
        mirageEnabled = mirageAttackIncreasePerStack.HasValue;
        MirageBuff.Configure(mirageAttackIncreasePerStack.GetValueOrDefault());
        generation++;
        if (player.Health != null) player.Health.OnDied += InvalidateCasts;
        RefillAfterSelection();
        return true;
    }

    public void Unbind(object owner)
    {
        if (!ReferenceEquals(source, owner)) return;
        if (player.Health != null) player.Health.OnDied -= InvalidateCasts;
        InvalidateCasts();
        rules.Clear();
        basicReward = null;
        source = null;
        regenerationPerSecond = 0f;
        fillOnSelection = fillOnRetry = pendingFill = false;
        showFullEnergyEffects = false;
        mirageEnabled = false;
    }

    private void InvalidateCasts()
    {
        generation++;
        EndSkillCast();
        MirageBuff.Clear();
    }

    public void OnPlayerDisabled() => InvalidateCasts();

    public bool CanUse(SkillData skill)
    {
        return !TryRule(skill, out ClassSkillRule rule) || !rule.FullEnergyFinisher
            || (player.Energy != null && player.Energy.HasOrb && player.Energy.IsFull);
    }

    public bool AllowsSlot(int slot)
    {
        if (!IsLocked || slot == 0 || slot == PlayerActions.HealSkillSlot) return true;
        foreach (ClassSkillRule rule in rules.Values) if (rule.Slot == slot) return true;
        return false;
    }

    public void RefillAfterSelection()
    {
        if (IsLocked && fillOnSelection) { pendingFill = true; TryPendingFill(); }
    }

    public void RefillAfterRetry()
    {
        if (IsLocked && fillOnRetry) { pendingFill = true; TryPendingFill(); }
    }

    private void TryPendingFill()
    {
        if (!pendingFill || player == null || player.Health == null || player.Health.IsDead
            || player.Energy == null || !player.Energy.HasOrb) return;
        player.Energy.FillEnergy();
        pendingFill = false;
    }

    public void Tick(float deltaTime)
    {
        // Like existing awakening/burning buffs, use scaled game time, including non-fighting phases.
        MirageBuff.Tick(deltaTime);
        if (!IsLocked || player == null || !player.isActiveAndEnabled
            || player.Health == null || player.Health.IsDead) return;
        TryPendingFill();
        if (deltaTime <= 0f || Time.timeScale <= 0f || SceneFader.IsPlayerControlBlocked
            || player.Energy == null || regenerationPerSecond <= 0f) return;
        BossRushSession run = BossRushSession.Instance;
        if (run != null && run.Player == player && run.Progress.Phase != BossRushPhase.Fighting) return;
        PlayerInput input = player.GetComponent<PlayerInput>();
        if (input != null && (!input.enabled || input.currentActionMap == null || !input.currentActionMap.enabled)) return;
        player.Energy.GainEnergy(regenerationPerSecond * deltaTime);
    }

    public float ResolveEnergyCost(SkillData skill, float fallback)
    {
        if (!TryRule(skill, out ClassSkillRule rule)) return fallback;
        return rule.FullEnergyFinisher && player.Energy != null ? player.Energy.CurrentEnergy : rule.FixedEnergyCost;
    }

    public string GetEnergyCostLabel(SkillData skill)
    {
        return TryRule(skill, out ClassSkillRule rule)
            ? rule.FullEnergyFinisher ? "전량 (만충 시)" : rule.FixedEnergyCost.ToString("0.#")
            : skill != null ? skill.GetEnergyCostLabel() : "0";
    }

    public bool StartsCooldownOnCast(SkillData skill) =>
        TryRule(skill, out ClassSkillRule rule) && rule.StartsCooldownOnCast;

    private bool TryRule(SkillData skill, out ClassSkillRule rule)
    {
        rule = null;
        return skill != null && rules.TryGetValue(skill, out rule);
    }

    public void BeginSkillCast(SkillData skill)
    {
        castingSkill = skill;
        currentCast = TryRule(skill, out ClassSkillRule rule)
            ? CreateCast(rule.Reward, rule.RewardedHits,
                rule.CooldownReductionSeconds > 0f || mirageEnabled ? () => ConfirmSkillHit(rule) : null) : null;
    }

    public void EndSkillCast() { castingSkill = null; currentCast = null; }

    public DamageInfo AttachSkillHit(SkillData skill, DamageInfo damage)
    {
        if (castingSkill == skill && currentCast != null) damage.hitContext = currentCast.CreateStrike();
        return damage;
    }

    public ClassEnergyCast BeginBasicAttack() => CreateCast(basicReward, 1);

    private void ConfirmSkillHit(ClassSkillRule rule)
    {
        // Both effects share the cast's first confirmation; neither consumes the other's trigger.
        if (mirageEnabled && rule.Slot >= 1 && rule.Slot <= 4) MirageBuff.ConfirmHit();
        if (rule.CooldownReductionSeconds > 0f) ReduceOtherCooldowns(rule);
    }

    private void ReduceOtherCooldowns(ClassSkillRule hitRule)
    {
        if (player.Skill == null) return;
        foreach (ClassSkillRule rule in rules.Values)
            if (rule.Slot != hitRule.Slot && rule.Slot >= 1 && rule.Slot <= 4)
                player.Skill.ReduceCooldown(rule.Slot, hitRule.CooldownReductionSeconds);
    }

    private ClassEnergyCast CreateCast(ClassEnergyReward reward, int rewardedHits, Action onFirstHit = null)
    {
        if (!IsLocked || ((reward == null || rewardedHits <= 0) && onFirstHit == null)) return null;
        int castGeneration = generation;
        return new ClassEnergyCast(player, reward != null ? reward.energyPerHit : 0f,
            reward != null ? reward.energyPerCastCap : 0f, rewardedHits,
            () => IsLocked && generation == castGeneration, onFirstHit);
    }
}

/// <summary>Per-player Mirage state, exposed to UI without mutating shared class assets.</summary>
public sealed class MirageStackBuff
{
    private readonly PlayerActor player;
    private float increasePerStack;
    private OffensiveStats modifiedStats;
    private PlayerAwakeningVisual visual;
    public int Stacks { get; private set; }
    public int MaxStacks => 6;
    public float RemainingTime { get; private set; }
    public float Duration => 5f;
    internal uint HitVersion { get; private set; }
    public event Action Changed;

    internal MirageStackBuff(PlayerActor player) => this.player = player;

    internal void Configure(float increase)
    {
        Clear();
        increasePerStack = float.IsNaN(increase) || float.IsInfinity(increase) ? 0f : Mathf.Max(0f, increase);
    }

    internal void ConfirmHit()
    {
        bool reachesFullStacks = Stacks == MaxStacks - 1;
        Stacks = Mathf.Min(MaxStacks, Stacks + 1);
        RemainingTime = Duration;
        HitVersion++;
        OffensiveStats offense = player.Stats?.Offense;
        if (!ReferenceEquals(modifiedStats, offense)) modifiedStats?.RemoveAttackModifier(this);
        modifiedStats = offense;
        modifiedStats?.SetAttackModifier(this, Stacks * increasePerStack);
        if (Stacks == MaxStacks)
        {
            if (visual == null) visual = player.GetComponentInChildren<PlayerAwakeningVisual>(true);
            if (visual != null)
            {
                visual.SetGlowRequest(this, true);
                if (reachesFullStacks) visual.PulseGlowRequest(this);
            }
        }
        Changed?.Invoke();
    }

    internal void Tick(float deltaTime)
    {
        if (Stacks == 0) return;
        if (player == null || !player.isActiveAndEnabled || player.Health == null || player.Health.IsDead)
        {
            Clear();
            return;
        }
        if (deltaTime <= 0f || Time.timeScale <= 0f) return;
        RemainingTime = Mathf.Max(0f, RemainingTime - deltaTime);
        if (RemainingTime <= 0f) Clear();
        else Changed?.Invoke();
    }

    internal void Clear()
    {
        bool changed = Stacks != 0 || RemainingTime != 0f;
        Stacks = 0;
        RemainingTime = 0f;
        modifiedStats?.RemoveAttackModifier(this);
        modifiedStats = null;
        if (visual != null) visual.SetGlowRequest(this, false);
        visual = null;
        if (changed) Changed?.Invoke();
    }
}

public sealed class ClassEnergyCast
{
    private readonly PlayerActor player;
    private readonly float perHit, cap;
    private readonly int maxHits;
    private readonly Func<bool> isValid;
    private int hits;
    private float gained;
    private bool granting;
    private bool firstHitConfirmed;
    private readonly Action onFirstHit;

    public ClassEnergyCast(PlayerActor player, float perHit, float cap, int maxHits, Func<bool> isValid, Action onFirstHit = null)
    {
        this.player = player;
        this.perHit = Mathf.Max(0f, perHit);
        this.cap = Mathf.Max(0f, cap);
        this.maxHits = maxHits;
        this.isValid = isValid;
        this.onFirstHit = onFirstHit;
    }

    public AttackHitContext CreateStrike() => new AttackHitContext(RewardHit);

    private void RewardHit()
    {
        if (granting || !isValid() || player == null || !player.isActiveAndEnabled
            || player.Health == null || player.Health.IsDead) return;
        if (!firstHitConfirmed)
        {
            firstHitConfirmed = true;
            onFirstHit?.Invoke();
        }
        if (player.Energy == null || hits >= maxHits || gained >= cap || perHit <= 0f) return;
        hits++;
        granting = true;
        try { gained += player.Energy.GainEnergyCapped(perHit, cap - gained); }
        finally { granting = false; }
    }
}
}
