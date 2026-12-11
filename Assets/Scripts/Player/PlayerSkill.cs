#pragma warning disable CS0108 // Concrete API intentionally hides the shared compatibility view.
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public partial class PlayerSkill : global::ProjectLx.PlayerRuntime.PlayerModule, global::ProjectLx.PlayerRuntime.IPlayerSkill
{
    [Header("Equipped Skills - 0:Common, 1-4:Class Skills, 5:Heal")]
    public SkillData[] equippedSkills = new SkillData[SlotCount];

    [Header("Starting Skills - Test")]
    [SerializeField] private List<SkillData> startingSkills = new();

    [Header("Common Parry - slot 0")]
    [SerializeField] private ParrySkillData commonParrySkill;
    [System.NonSerialized] private bool ownsDefaultParry;

    private readonly List<SkillData> ownedSkills = new();
    private readonly Dictionary<SkillData, HashSet<object>> skillSources = new();
    private readonly Dictionary<SkillData, float> cooldownEnds = new();
    private readonly Dictionary<SkillData, float> cooldownDurations = new();

    [System.NonSerialized]
    private Player player;
    [System.NonSerialized]
    private SkillData exclusiveSkill;
    [System.NonSerialized]
    private object exclusiveSource;
    [System.NonSerialized]
    private SkillData activeSkill;
    [System.NonSerialized]
    private SkillAudioSession activeAudio;

    // A cast owns its sound handles; the shared skill asset owns settings only.
    public SkillAudioSession GetAudioSession(SkillData skill) => activeSkill == skill ? activeAudio : null;
    [System.NonSerialized]
    private Coroutine skillCoroutine;
    [System.NonSerialized]
    private int activeSlotIndex = -1;
    [System.NonSerialized]
    private bool isInitialized;
    [System.NonSerialized]
    private bool isChangingEquipment;
    [System.NonSerialized]
    private bool skillsChanged;
    private readonly bool[] cooldownChanged = new bool[SlotCount];

    [System.NonSerialized]
    private ScorchedEarthSkillData awakeningSkill;
    [System.NonSerialized]
    private bool awakeningSkillAvailable;
    [System.NonSerialized]
    private Coroutine awakeningSkillRoutine;
    [System.NonSerialized]
    private ScorchedEarthBarrage activeBarrage;

    public const int SlotCount = global::ProjectLx.PlayerRuntime.PlayerActions.SkillSlotCount;
    public const int HealSlot = global::ProjectLx.PlayerRuntime.PlayerActions.HealSkillSlot;
    public const int ExclusiveSlot = 0;
    public const int FirstNormalSlot = 1;

    public IReadOnlyList<SkillData> OwnedSkills
    {
        get { Initialize(); return ownedSkills.AsReadOnly(); }
    }

    public IReadOnlyList<SkillData> EquippedSkills
    {
        get { Initialize(); return Array.AsReadOnly(equippedSkills); }
    }

    public SkillData ExclusiveSkill => exclusiveSkill;
    public bool IsUsingSkill => activeSkill != null || awakeningSkillRoutine != null;
    // One-use awakening entitlement, independent of temporary action/input locks.
    public bool HasAwakeningSkillCharge => awakeningSkill != null && awakeningSkillAvailable;

    public event Action OnSkillsChanged;
    public event Action<SkillData> OnSkillUsed;
    public event Action<int, float, float> OnSkillCooldownChanged;

    //초기 데이터와 필요한 컴포넌트 연결
    internal override void ModuleAwake()
    {
        Initialize();
    }

    //시작 일반 스킬을 한 번만 등록하고 X는 유물이 지급하도록 초기화
    private void Initialize()
    {
        if (isInitialized) return;
        isInitialized = true;
        player = GetComponent<Player>();

        if (equippedSkills == null) equippedSkills = new SkillData[SlotCount];
        if (equippedSkills.Length != SlotCount) Array.Resize(ref equippedSkills, SlotCount);
        if (commonParrySkill == null)
        {
            commonParrySkill = ScriptableObject.CreateInstance<ParrySkillData>();
            commonParrySkill.name = "Common Parry (Runtime)";
            commonParrySkill.skillName = "Parry";
            commonParrySkill.hideFlags = HideFlags.HideAndDontSave;
            ownsDefaultParry = true;
        }
        equippedSkills[ExclusiveSlot] = commonParrySkill;

        foreach (SkillData skill in startingSkills) AddSkillSource(skill, this);

        for (int i = FirstNormalSlot; i < SlotCount; i++)
        {
            SkillData skill = equippedSkills[i];
            if (skill == null) continue;
            if (Array.IndexOf(equippedSkills, skill) != i)
            {
                equippedSkills[i] = null;
                continue;
            }
            AddSkillSource(skill, this);
        }
        MoveHealToRecoverySlot();
    }

    private void MoveHealToRecoverySlot()
    {
        for (int i = FirstNormalSlot; i < HealSlot && equippedSkills[HealSlot] == null; i++)
        {
            if (!(equippedSkills[i] is VitalConversionSkillData)) continue;
            equippedSkills[HealSlot] = equippedSkills[i];
            equippedSkills[i] = null;
        }
    }

    //일반 스킬 또는 현재 X 전용 스킬 보유 여부 확인
    public bool HasSkill(SkillData skill)
    {
        Initialize();
        return skill != null && (skill == commonParrySkill || skill == exclusiveSkill || ownedSkills.Contains(skill));
    }

    //슬롯의 스킬 조회. 0=X, 1=A, 2=S, 3=D, 4=F
    public SkillData GetEquippedSkill(int slotIndex)
    {
        Initialize();
        if (!IsValidSlot(slotIndex)) return null;
        return slotIndex == ExclusiveSlot ? commonParrySkill : equippedSkills[slotIndex];
    }

    //스킬의 현재 슬롯 번호 반환. 장착되지 않았으면 -1
    public int GetEquippedSlot(SkillData skill)
    {
        Initialize();
        if (skill == null) return -1;
        if (skill == commonParrySkill) return ExclusiveSlot;
        if (skill == exclusiveSkill) return -1;
        for (int i = FirstNormalSlot; i < SlotCount; i++)
        {
            if (equippedSkills[i] == skill) return i;
        }
        return -1;
    }

    //스킬 장착 여부 확인
    public bool IsSkillEquipped(SkillData skill) => GetEquippedSlot(skill) >= 0;

    //X와 ASDF를 포함한 슬롯 번호 유효성 확인
    private bool IsValidSlot(int slotIndex) => slotIndex >= 0 && slotIndex < SlotCount;

    //일반 스킬 지급권 등록. 새로 보유하면 A→S→D→F 첫 빈칸에 장착하며 꽉 차면 보유만 유지
    public bool GrantSkill(SkillData skill, object source)
    {
        Initialize();
        if (skill == null || source == null || skill == exclusiveSkill || skill is ParrySkillData) return false;
        if (IsUsingSkill) return false;

        bool wasOwned = ownedSkills.Contains(skill);
        bool added = AddSkillSource(skill, source);
        if (!added) return true;

        if (!wasOwned || (skill is VitalConversionSkillData && !IsSkillEquipped(skill))) TryAutoEquipSkill(skill);
        NotifySkillsChanged();
        return true;
    }

    //지급 출처를 기록하고 같은 출처의 중복 지급 방지
    private bool AddSkillSource(SkillData skill, object source)
    {
        if (skill == null || source == null || skill is ParrySkillData) return false;
        if (!skillSources.TryGetValue(skill, out HashSet<object> sources))
        {
            sources = new HashSet<object>();
            skillSources.Add(skill, sources);
            ownedSkills.Add(skill);
        }
        return sources.Add(source);
    }

    //기존 배치를 유지하면서 첫 빈 ASDF 슬롯에 자동 장착
    private void TryAutoEquipSkill(SkillData skill)
    {
        if (IsSkillEquipped(skill)) return;
        if (skill is VitalConversionSkillData)
        {
            if (equippedSkills[HealSlot] == null)
            {
                equippedSkills[HealSlot] = skill;
                NotifyCooldown(HealSlot);
            }
            return;
        }
        for (int i = FirstNormalSlot; i < HealSlot; i++)
        {
            if (equippedSkills[i] != null) continue;
            equippedSkills[i] = skill;
            NotifyCooldown(i);
            return;
        }
    }

    //해당 지급권만 회수. 마지막 지급권이면 보유와 슬롯에서 제거하며 쿨타임 유지
    public bool RevokeSkill(SkillData skill, object source)
    {
        Initialize();
        if (skill == null || source == null || IsUsingSkill) return false;
        if (!skillSources.TryGetValue(skill, out HashSet<object> sources)) return false;
        if (!sources.Remove(source)) return false;

        if (sources.Count == 0)
        {
            for (int i = FirstNormalSlot; i < SlotCount; i++)
            {
                if (equippedSkills[i] == skill) ClearSlot(i);
            }
            skillSources.Remove(skill);
            ownedSkills.Remove(skill);
        }
        NotifySkillsChanged();
        return true;
    }

    //유물 Runtime이 X 스킬을 등록. 일반 보유 목록에 넣지 않고 다른 지급자는 덮어쓰지 않음
    public bool SetExclusiveSkill(SkillData skill, object source)
    {
        Initialize();
        if (skill == null || source == null || IsUsingSkill) return false;
        if (exclusiveSource != null && !ReferenceEquals(exclusiveSource, source)) return false;
        if (ownedSkills.Contains(skill)) return false;
        exclusiveSkill = skill;
        exclusiveSource = source;
        // Retain legacy relic ownership without replacing the common action.
        equippedSkills[ExclusiveSlot] = commonParrySkill;
        NotifySkillsChanged();
        NotifyCooldown(ExclusiveSlot);
        return true;
    }

    //해당 Runtime이 지급한 X 스킬만 회수
    public bool ClearExclusiveSkill(object source)
    {
        Initialize();
        if (source == null || IsUsingSkill || !ReferenceEquals(exclusiveSource, source)) return false;
        exclusiveSkill = null;
        exclusiveSource = null;
        equippedSkills[ExclusiveSlot] = commonParrySkill;
        NotifySkillsChanged();
        return true;
    }

    //일반 스킬의 ASDF 장착 조건 확인. X 수동 변경과 X 스킬의 ASDF 배치 거절
    public bool CanEquipSkill(int slotIndex, SkillData skill, out string reason)
    {
        Initialize();
        reason = null;
        if (!IsValidSlot(slotIndex)) reason = "잘못된 스킬 슬롯입니다.";
        else if (slotIndex == ExclusiveSlot) reason = "공통 패링 슬롯은 변경할 수 없습니다.";
        else if (skill == null) reason = "스킬이 없습니다.";
        else if ((slotIndex == HealSlot) != (skill is VitalConversionSkillData))
            reason = "회복 스킬은 회복 행동 슬롯에 장착해야 합니다.";
        else if (isChangingEquipment || IsUsingSkill) reason = "스킬 사용 또는 유물 변경 중입니다.";
        else if (skill == exclusiveSkill) reason = "전용 스킬은 클래스 스킬 슬롯에 장착할 수 없습니다.";
        else if (!ownedSkills.Contains(skill)) reason = "보유하지 않은 일반 스킬입니다.";
        else if (equippedSkills[slotIndex] != null && equippedSkills[slotIndex] != skill)
            reason = "이미 다른 스킬이 장착된 슬롯입니다.";
        else if (IsSkillEquipped(skill) && GetEquippedSlot(skill) != slotIndex)
            reason = "다른 슬롯에서 먼저 해제해야 합니다.";
        return reason == null;
    }

    //보유한 일반 스킬을 빈 ASDF 슬롯에 장착. 슬롯 이동은 기존 슬롯 해제 후 호출
    public bool EquipSkill(int slotIndex, SkillData skill)
    {
        if (!CanEquipSkill(slotIndex, skill, out string reason)) return false;
        if (equippedSkills[slotIndex] == skill) return true;
        equippedSkills[slotIndex] = skill;
        NotifySkillsChanged();
        NotifyCooldown(slotIndex);
        return true;
    }

    //ASDF 슬롯만 비우고 보유·쿨타임 유지. X 수동 해제는 거절
    public bool UnequipSkill(int slotIndex)
    {
        Initialize();
        if (!IsValidSlot(slotIndex) || slotIndex == ExclusiveSlot) return false;
        if (isChangingEquipment || IsUsingSkill || equippedSkills[slotIndex] == null) return false;
        ClearSlot(slotIndex);
        NotifySkillsChanged();
        return true;
    }

    //ASDF 슬롯만 비우고 보유·쿨타임 유지. X 수동 해제는 거절
    public bool UnequipSkill(int slotIndex, SkillData expectedSkill)
    {
        if (expectedSkill == null || GetEquippedSkill(slotIndex) != expectedSkill) return false;
        return UnequipSkill(slotIndex);
    }

    //슬롯을 비우고 쿨타임 표시 변경을 알림
    private void ClearSlot(int slotIndex)
    {
        equippedSkills[slotIndex] = null;
        NotifyCooldown(slotIndex);
    }

    //유물 변경 중 수동 스킬 장착을 막고 변경 이벤트를 모음
    internal void BeginEquipmentChange()
    {
        Initialize();
        isChangingEquipment = true;
    }

    //유물 변경 완료 후 최종 스킬 목록과 쿨타임 상태를 UI에 알림
    internal void EndEquipmentChange()
    {
        isChangingEquipment = false;
        bool changed = skillsChanged;
        skillsChanged = false;
        if (changed) OnSkillsChanged?.Invoke();
        for (int i = 0; i < SlotCount; i++)
        {
            if (!cooldownChanged[i]) continue;
            cooldownChanged[i] = false;
            NotifyCooldown(i);
        }
    }

    //해당 Runtime이 지급한 일반 스킬과 X 스킬을 모두 회수
    internal void RevokeSource(object source)
    {
        SkillData[] snapshot = ownedSkills.ToArray();
        foreach (SkillData skill in snapshot) RevokeSkill(skill, source);
        ClearExclusiveSkill(source);
    }

    //교체 실패 시 복구할 기존 슬롯 배치를 복사
    internal SkillData[] CaptureSlots()
    {
        Initialize();
        return (SkillData[])equippedSkills.Clone();
    }

    //기존 보유권 복구 후 ASDF 슬롯 배치를 되돌림
    internal void RestoreSlots(SkillData[] snapshot)
    {
        if (snapshot == null || snapshot.Length < HealSlot || snapshot.Length > SlotCount) return;
        for (int i = FirstNormalSlot; i < SlotCount; i++)
        {
            equippedSkills[i] = i < snapshot.Length && snapshot[i] != null && ownedSkills.Contains(snapshot[i]) ? snapshot[i] : null;
        }
        MoveHealToRecoverySlot();
        for (int i = FirstNormalSlot; i < SlotCount; i++) NotifyCooldown(i);
        equippedSkills[ExclusiveSlot] = commonParrySkill;
        NotifySkillsChanged();
    }

    //일반 보유 스킬 또는 X/ASDF 장착 변경을 UI에 알림
    private void NotifySkillsChanged()
    {
        if (isChangingEquipment)
        {
            skillsChanged = true;
            return;
        }
        OnSkillsChanged?.Invoke();
    }

    //스킬 또는 해당 슬롯의 남은 쿨타임 조회. 해제·재장착해도 종료 시각 유지
    public float GetCooldownRemaining(SkillData skill)
    {
        if (skill == null || !cooldownEnds.TryGetValue(skill, out float endTime)) return 0f;
        return Mathf.Max(0f, endTime - Time.time);
    }

    //스킬 또는 해당 슬롯의 남은 쿨타임 조회. 해제·재장착해도 종료 시각 유지
    public float GetCooldownRemaining(int slotIndex) => GetCooldownRemaining(GetEquippedSkill(slotIndex));

    public float GetCooldownDuration(SkillData skill)
    {
        if (skill == null) return 0f;
        return cooldownDurations.TryGetValue(skill, out float duration) ? duration : skill.cooldownTime;
    }

    //해당 슬롯 스킬의 쿨타임이 남아 있는지 확인
    public bool IsOnCooldown(int slotIndex) => GetCooldownRemaining(slotIndex) > 0f;

    //슬롯 번호·남은 시간·전체 쿨타임을 UI에 전달
    private void NotifyCooldown(int slotIndex)
    {
        if (isChangingEquipment)
        {
            cooldownChanged[slotIndex] = true;
            return;
        }
        SkillData skill = GetEquippedSkill(slotIndex);
        OnSkillCooldownChanged?.Invoke(
            slotIndex, GetCooldownRemaining(skill), GetCooldownDuration(skill));
    }

    //현재 슬롯 스킬의 쿨타임을 명시적으로 초기화
    public void ResetCooldown(int slotIndex)
    {
        SkillData skill = GetEquippedSkill(slotIndex);
        if (skill == null) return;
        cooldownEnds.Remove(skill);
        cooldownDurations.Remove(skill);
        NotifyCooldown(slotIndex);
    }

    //X 입력을 전용 스킬 실행으로 연결
    public void ExecuteSkillX(Player p) { UseSkill(p, 0); }
    //A 입력을 스킬 실행으로 연결
    public void ExecuteSkillA(Player p) { UseSkill(p, 1); }
    //S 입력을 스킬 실행으로 연결
    public void ExecuteSkillS(Player p) { UseSkill(p, 2); }
    //D 입력을 스킬 실행으로 연결
    public void ExecuteSkillD(Player p) { UseSkill(p, 3); }
    //F 입력을 스킬 실행으로 연결
    public void ExecuteSkillF(Player p) { UseSkill(p, 4); }

    //보유·행동 상태·쿨타임·개별 사용 조건을 검사하고 스킬 실행
    public void UseSkill(Player p, int slotIndex)
    {
        Initialize();
        if (p == null || p != player || !IsValidSlot(slotIndex) || IsUsingSkill) return;
        if (!p.isActiveAndEnabled || p.Health == null || p.Health.IsDead
            || SceneFader.IsPlayerControlBlocked || Time.timeScale <= 0f) return;
        if (isChangingEquipment || !p.ActionState.CanSkill() || IsOnCooldown(slotIndex)) return;
        SkillData skill = GetEquippedSkill(slotIndex);
        if (!HasSkill(skill) || !skill.CanUse(p)) return;
        if (!skill.TryPayCost(p)) return;
        skillCoroutine = StartCoroutine(SkillRoutine(p, skill, slotIndex));
    }

    //실제 스킬 실행 후 행동을 복구하고 쿨타임 시작. HUD 미연결이어도 실행 가능
    private IEnumerator SkillRoutine(Player p, SkillData skill, int slotIndex)
    {
        activeSkill = skill;
        activeAudio = new SkillAudioSession(skill.audio, p.transform);
        activeSlotIndex = slotIndex;
        p.ActionState.EnterSkill();
        skill.ApplyStartMovement(p);
        try
        {
            if (skill is ParrySkillData)
            {
                p.Parry.Begin(skill.activeTime);
                float duration = Mathf.Max(0f, skill.GetCooldownAfterCast(p));
                cooldownDurations[skill] = duration;
                cooldownEnds[skill] = Time.time + duration;
                NotifyCooldown(slotIndex);
            }
            OnSkillUsed?.Invoke(skill);
            yield return skill.ExecuteWithTiming(p, skill.ProcessSkill(p));
        }
        finally
        {
            if (activeSkill == skill)
            {
                ClearRunningSkill();
                FinishSkill(p, skill, slotIndex);
            }
        }
    }

    private void ClearRunningSkill()
    {
        if (activeSkill is ParrySkillData && player != null) player.Parry.End();
        activeAudio?.Finish(false);
        activeAudio = null;
        activeSkill = null;
        skillCoroutine = null;
        awakeningSkillRoutine = null;
        activeSlotIndex = -1;
        activeBarrage = null;
    }

    private void FinishSkill(Player p, SkillData skill, int slotIndex)
    {
        if (p != null && p.ActionState.isSkillActive) p.ActionState.EnterNormal();
        if (skill is ParrySkillData || slotIndex < 0) return; // Awakening Q retains its existing once-per-awakening rule.
        float duration = Mathf.Max(0f, skill.GetCooldownAfterCast(p));
        cooldownDurations[skill] = duration;
        cooldownEnds[skill] = Time.time + duration;
        NotifyCooldown(slotIndex);
    }

    public void CancelCurrentSkill()
    {
        if (activeSkill == null) return;
        SkillData skill = activeSkill;
        int slotIndex = activeSlotIndex;
        Coroutine normalRoutine = skillCoroutine;
        Coroutine awakeningRoutine = awakeningSkillRoutine;
        ScorchedEarthBarrage barrage = activeBarrage;
        activeAudio?.Finish(true);
        // Detach first: coroutine finalizers must not finish this cast a second time.
        ClearRunningSkill();
        if (normalRoutine != null) StopCoroutine(normalRoutine);
        if (awakeningRoutine != null) StopCoroutine(awakeningRoutine);
        if (barrage != null) barrage.Cancel();
        skill.OnCastCancelled(player);
        FinishSkill(player, skill, slotIndex);
    }

    //폭주의 Q 스킬을 일반 슬롯과 별도로 등록
    public bool RegisterAwakeningSkill(ScorchedEarthSkillData skill)
    {
        if (skill == null || (awakeningSkill != null && awakeningSkill != skill))
        {
            return false;
        }
        awakeningSkill = skill;
        awakeningSkillAvailable = false;
        return true;
    }

    //등록된 Q 스킬을 해제하고 진행 중인 Q 판정 정리
    public void UnregisterAwakeningSkill(ScorchedEarthSkillData expectedSkill)
    {
        if (awakeningSkill != expectedSkill) return;
        awakeningSkillAvailable = false;
        awakeningSkill = null;
        if (awakeningSkillRoutine != null) CancelCurrentSkill();
    }

    //각성 시작·종료에 따라 Q 스킬의 1회 사용권 설정
    public void SetAwakeningSkillAvailable(bool available)
    {
        awakeningSkillAvailable = awakeningSkill != null && available;
    }

    //Q 스킬의 피해를 확정해 실행한다. 각성은 전탄 명중·소멸 또는 취소 시 종료한다.
    public bool TryUseAwakeningSkill(Player p)
    {
        Initialize();
        if (p == null || p != player || isChangingEquipment || activeSkill != null || awakeningSkill == null || !awakeningSkillAvailable) return false;
        if (awakeningSkillRoutine != null || !awakeningSkill.CanUse(p)) return false;

        ScorchedEarthSkillData skill = awakeningSkill;
        ScorchedEarthSkillData.PreparedDamage damageInfo = skill.PrepareDamage(p);
        if (!skill.TryPayCost(p)) return false;
        awakeningSkillAvailable = false;
        awakeningSkillRoutine = StartCoroutine(AwakeningSkillRoutine(p, skill, damageInfo));

        return true;
    }

    //Q 스킬을 실행하고 행동 상태 복구
    private IEnumerator AwakeningSkillRoutine(Player p, ScorchedEarthSkillData skill, ScorchedEarthSkillData.PreparedDamage damageInfo)
    {
        activeSkill = skill;
        activeAudio = new SkillAudioSession(skill.audio, p.transform);
        activeSlotIndex = -1;
        p.ActionState.EnterSkill(true);
        p.Awakening.BeginFinisher();
        try
        {
            OnSkillUsed?.Invoke(skill);
            activeBarrage = skill.CreateBarrage(p, damageInfo);
            yield return skill.ExecuteWithTiming(p, activeBarrage.Process());
        }
        finally
        {
            if (activeSkill == skill)
            {
                if (activeBarrage != null) activeBarrage.Cancel();
                ClearRunningSkill();
                FinishSkill(p, skill, -1);
            }
        }
    }

    internal override void ModuleOnDisable() { CancelCurrentSkill(); }

    internal override void ModuleOnDestroy()
    {
        CancelCurrentSkill();
        if (ownsDefaultParry && commonParrySkill != null) Destroy(commonParrySkill);
    }

}

#pragma warning restore CS0108
