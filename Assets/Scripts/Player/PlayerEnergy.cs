#pragma warning disable CS0108 // Concrete API intentionally hides the shared compatibility view.
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

//플레이어의 기력과 보주 표시를 관리하는 스크립트
[System.Serializable]
public partial class PlayerEnergy : global::ProjectLx.PlayerRuntime.PlayerModule, global::ProjectLx.PlayerRuntime.IPlayerEnergy
{
    [Header("Energy")]
    [SerializeField, Min(0f)] private float currentEnergy;
    [SerializeField, Min(0f)] private float maxEnergy = 100f;

    [Header("Orb")]
    [SerializeField] private EnergyOrb orbPrefab;
    [SerializeField] private bool startWithOrb = false;
    [SerializeField] private VitalConversionSkillData orbAcquisitionSkill;

    [System.NonSerialized]
    private PlayerAwakening awakening;
    [System.NonSerialized]
    private EnergyOrb currentOrb;
    [System.NonSerialized]
    private bool hasOrb;
    [System.NonSerialized]
    private bool isEnergyGainBlocked;
    [System.NonSerialized]
    private float energyGainMultiplier = 1f;
    private readonly Dictionary<object, float> maxEnergyLimits = new();

    //현재 기력 또는 최대 기력이 바뀌면 유물 효과에 알림
    public event Action OnEnergyChanged;

    public float CurrentEnergy => currentEnergy;
    public float MaxEnergy
    {
        get
        {
            float maximum = maxEnergy;
            foreach (float limit in maxEnergyLimits.Values) maximum = Mathf.Min(maximum, limit);
            return maximum;
        }
    }
    public float EnergyRatio => MaxEnergy <= 0f ? 0f : currentEnergy / MaxEnergy;
    public bool IsFull => MaxEnergy > 0f && currentEnergy >= MaxEnergy;
    public bool HasOrb => hasOrb;
    public EnergyOrb CurrentOrb => currentOrb;
    public bool IsEnergyGainBlocked => isEnergyGainBlocked
        || (awakening != null && (awakening.IsAwakening || awakening.IsAwakened));

    internal override void ModuleAwake()
    {
        awakening = GetComponent<PlayerAwakening>();
    }

    //테스트용 시작 보주가 설정되어 있으면 생성
    internal override void ModuleStart()
    {
        if (startWithOrb) AcquireOrb();
    }

    //보주를 한 번만 생성하고 플레이어를 따라가도록 초기화
    public void AcquireOrb()
    {
        if (hasOrb || orbPrefab == null) return;
        hasOrb = true;
        currentOrb = Presentation.CreateOrbVisual(orbPrefab);
        StartCoroutine(GrantOrbAcquisitionSkill());

        NotifyEnergyChanged();
    }

    // Wait for an active skill to finish so acquiring the orb never loses its reward.
    private IEnumerator GrantOrbAcquisitionSkill()
    {
        PlayerSkill playerSkill = GetComponent<PlayerSkill>();
        if (playerSkill == null || orbAcquisitionSkill == null)
        {
            Debug.LogWarning("[PlayerEnergy] Assign PlayerSkill and Orb Acquisition Skill to grant the orb reward.", Owner);
            yield break;
        }

        while (playerSkill.IsUsingSkill) yield return null;

        if (!playerSkill.GrantSkill(orbAcquisitionSkill, this))
            Debug.LogWarning("[PlayerEnergy] Could not grant the orb acquisition skill.", Owner);
    }

    //획득 배율을 적용한 뒤 기력을 최대치 안에서 증가
    public void FillEnergy()
    {
        if (!hasOrb || Mathf.Approximately(currentEnergy, MaxEnergy)) return;
        currentEnergy = MaxEnergy;
        NotifyEnergyChanged();
    }

    public void GainEnergy(float amount) => GainEnergyCapped(amount, float.PositiveInfinity);

    public float GainEnergyCapped(float amount, float cap)
    {
        if (!hasOrb || IsEnergyGainBlocked || amount <= 0f || cap <= 0f) return 0f;
        float gained = Mathf.Min(amount * Mathf.Max(0f, energyGainMultiplier), cap);
        float next = Mathf.Clamp(currentEnergy + gained, 0f, MaxEnergy);
        if (Mathf.Approximately(currentEnergy, next)) return 0f;
        gained = next - currentEnergy;
        currentEnergy = next;
        NotifyEnergyChanged();
        return gained;
    }

    //유물이 장착되거나 해제될 때 획득 배율의 증감분을 반영
    //예: 50% 추가 획득은 +0.5, 해제할 때는 -0.5.
    public void ModifyEnergyGainMultiplier(float bonus)
    {
        energyGainMultiplier = Mathf.Max(0f, energyGainMultiplier + bonus);
    }

    //현재 기력이 각성이나 스킬에 필요한 양 이상인지 확인
    public bool HasEnergy(float requiredEnergy) => currentEnergy >= requiredEnergy;

    //최대 기력을 바꾸고 현재 기력이 새 최대치를 넘으면 조정
    public void SetMaxEnergy(float newMaxEnergy)
    {
        maxEnergy = Mathf.Max(0f, newMaxEnergy);
        currentEnergy = Mathf.Clamp(currentEnergy, 0f, MaxEnergy);

        NotifyEnergyChanged();
    }

    //최대 기력을 유물의 보너스 연산
    public void ModifyMaxEnergy(float amount) => SetMaxEnergy(maxEnergy + amount);

    // Capacity caps do not overwrite the base maximum or discard other relic stat changes.
    public void SetMaxEnergyLimit(object source, float limit)
    {
        if (source == null) return;
        maxEnergyLimits[source] = Mathf.Max(0f, limit);
        currentEnergy = Mathf.Clamp(currentEnergy, 0f, MaxEnergy);
        NotifyEnergyChanged();
    }

    public void RemoveMaxEnergyLimit(object source)
    {
        if (source != null && maxEnergyLimits.Remove(source)) NotifyEnergyChanged();
    }

    //각성이 끝난 뒤 기력을 비우고 유물에 변경 사실을 알림
    public void ResetEnergy()
    {
        if (currentEnergy <= 0f) return;
        currentEnergy = 0f;

        NotifyEnergyChanged();
    }

    //기력 획득을 막는다. 기존 그믐 데이터를 사용하는 다른 코드의 호환성을 유지
    public void SetEnergyGainBlocked(bool blocked)
    {
        isEnergyGainBlocked = blocked;

        if (blocked) ResetEnergy();
    }

    //보주를 보유하고 있고 기력이 충분한지 확인
    public bool CanSpendEnergy(float amount)
    {
        if (amount <= 0f) return true;

        return hasOrb && currentEnergy >= amount;
    }

    //기력을 실제로 소모하고 성공 여부를 돌려줌
    public bool TrySpendEnergy(float amount)
    {
        if (!CanSpendEnergy(amount)) return false;
        if (amount <= 0f) return true;

        currentEnergy = Mathf.Clamp(currentEnergy - amount, 0f, MaxEnergy);

        NotifyEnergyChanged();

        return true;
    }

    //기력을 조건 없이 감소시키고 남은 기력이 있는지 반환
    public bool DrainEnergy(float amount)
    {
        if (amount <= 0f) return currentEnergy > 0f;
        if (currentEnergy <= 0f) return false;

        currentEnergy = Mathf.Max(0f, currentEnergy - amount);

        NotifyEnergyChanged();

        return currentEnergy > 0f;
    }

    //기력 UI와 유물 효과에 변경 사실을 전달
    private void NotifyEnergyChanged()
    {
        OnEnergyChanged?.Invoke();
    }
}

#pragma warning restore CS0108
