using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ProjectLx.PlayerRuntime;

/// <summary>Key-bound actions in ASDF / ZXCV order; Q and storage are hidden.</summary>
public class SkillPanel : MonoBehaviour, ISkillSlotHost
{
    /// <summary>Skill identity and the user's current binding are independent.</summary>
    private string SlotKeyLabel(int index)
    {
        var action = ProjectLx.PlayerRuntime.PlayerActions.FromSkillSlot(index);
        return bindings != null ? bindings.GetKeyLabel(action)
            : ProjectLx.PlayerRuntime.PlayerActions.GetDefaultKey(action);
    }

    [Header("연결")]
    [SerializeField] private Transform equipSlotContainer;
    [SerializeField] private Transform storageContainer;
    [SerializeField] private GameObject slotPrefab;
    [SerializeField] private SkillDragLayer dragLayer;

    [Tooltip("보유 목록이 비었을 때 대신 띄울 안내문.")]
    [SerializeField] private GameObject storageEmptyNotice;

    [Header("설명창")]
    [SerializeField] private Image descIcon;
    [SerializeField] private TextMeshProUGUI descName;
    [SerializeField] private TextMeshProUGUI descMeta;
    [SerializeField] private TextMeshProUGUI descText;
    [SerializeField] private TextMeshProUGUI hintText;

    // 기존 직렬화 필드 보존. 새 배치에서는 X를 항상 표시한다.
    [HideInInspector, SerializeField] private bool showExclusiveSlot = true;

    private readonly List<SkillPanelSlot> spawnedSlots = new List<SkillPanelSlot>();

    private global::ProjectLx.PlayerRuntime.IPlayerSkill playerSkill;
    private ProjectLx.PlayerRuntime.PlayerActionBindings bindings;
    private SkillData selected;
    private PlayerActionId? selectedAction;

    private static readonly PlayerActionId[] DisplayActions =
    {
        PlayerActionId.Skill1, PlayerActionId.Skill2, PlayerActionId.Skill3, PlayerActionId.Skill4,
        PlayerActionId.Attack, PlayerActionId.Parry, PlayerActionId.Jump, PlayerActionId.Heal
    };

    public void SetVisible(bool visible)
    {
        gameObject.SetActive(visible);

        if (!visible) return;

        playerSkill = global::ProjectLx.PlayerRuntime.PlayerServices.Find<global::ProjectLx.PlayerRuntime.IPlayerSkill>();
        if (bindings != null) bindings.OnChanged -= Refresh;
        bindings = global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(playerSkill)
            ? ProjectLx.PlayerRuntime.PlayerActionBindings.Ensure(playerSkill.gameObject) : null;
        if (bindings != null) bindings.OnChanged += Refresh;

        if (!global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(playerSkill))
        {
            Debug.LogWarning("[SkillPanel] 씬에서 PlayerSkill을 찾지 못했습니다. 플레이어가 없는 씬인가요?");
        }
        else
        {
            // 이미 열린 패널에 SetVisible(true)를 또 부르면 OnDisable이 돌지 않아
            // 구독이 쌓인다. 먼저 떼고 붙인다 (없는 핸들러를 떼는 건 무해하다).
            playerSkill.OnSkillsChanged -= Refresh;
            playerSkill.OnSkillsChanged += Refresh;
        }

        selected = null;
        selectedAction = null;
        Refresh();

        if (!ShrineAccess.CanEditLoadout) SetHint(ShrineAccess.ViewOnlyMessage);
    }

    private void OnDisable()
    {
        EndDrag();
        Unsubscribe();
        ClearSlots();
    }

    private void Unsubscribe()
    {
        if (bindings != null) bindings.OnChanged -= Refresh;
        bindings = null;
        if (!global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(playerSkill)) return;

        playerSkill.OnSkillsChanged -= Refresh;
    }

    // ── 화면 그리기 ─────────────────────────

    public void Refresh()
    {
        if (selectedAction.HasValue)
        {
            int index = PlayerActions.GetSkillSlot(selectedAction.Value);
            selected = index >= 0 ? EquippedAt(index) : null;
        }
        ClearSlots();
        BuildEquipRow();
        BuildStorage();
        UpdateSelectedDescription();

        SetHint(!global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(playerSkill) ? "PlayerSkill을 찾지 못했습니다" : "");
    }

    private void ClearSlots()
    {
        foreach (SkillPanelSlot slot in spawnedSlots)
        {
            if (slot != null) Destroy(slot.gameObject);
        }

        spawnedSlots.Clear();
    }

    private void BuildEquipRow()
    {
        if (equipSlotContainer == null) return;

        foreach (PlayerActionId action in DisplayActions)
        {
            int index = PlayerActions.GetSkillSlot(action);
            string key = bindings != null ? bindings.GetKeyLabel(action) : PlayerActions.GetDefaultKey(action);
            SkillPanelSlot view = SpawnSlot(equipSlotContainer, index >= 0 ? EquippedAt(index) : null,
                SkillSlotArea.Equip, index, key, index <= 0);
            if (view == null) continue;
            var actor = global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(playerSkill)
                ? playerSkill.GetPlayerService<PlayerActor>() : null;
            view.BindAction(action, actor != null ? actor.GetActionIcon(action) : null);
            view.SetSelected(selectedAction == action);
        }
    }

    /// <summary>기존 보유 목록 참조를 유지하되 표시하지 않는다.</summary>
    private void BuildStorage()
    {
        if (storageContainer != null) storageContainer.gameObject.SetActive(false);
        if (storageEmptyNotice != null) storageEmptyNotice.SetActive(false);
    }

    private SkillPanelSlot SpawnSlot(Transform parent, SkillData skill, SkillSlotArea area,
                           int slotIndex, string keyLabel, bool locked)
    {
        if (slotPrefab == null) return null;

        // UI는 worldPositionStays를 false로 넣어야 한다.
        // true(기본값)면 월드 스케일을 보존하려고 localScale을 멋대로 바꾼다.
        GameObject go = Instantiate(slotPrefab, parent, false);
        go.SetActive(true);

        SkillPanelSlot view = go.GetComponent<SkillPanelSlot>();

        if (view == null)
        {
            Debug.LogWarning("[SkillPanel] slotPrefab에 SkillPanelSlot이 없습니다.");
            Destroy(go);
            return null;
        }

        var actor = global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(playerSkill)
            ? playerSkill.GetPlayerService<PlayerActor>() : null;
        view.Bind(this, skill, area, slotIndex, keyLabel, locked, actor);
        view.SetSelected(skill != null && skill == selected);

        spawnedSlots.Add(view);
        return view;
    }

    // ── 입력 ───────────────────────────────

    public void OnSkillSlotHoverEnter(SkillPanelSlot slot)
    {
        if (slot == null) return;

        if (slot.SlotIndex == 0) SetHint("전용 스킬은 유물로만 바뀝니다");

        if (slot.IsEmpty) return;
        if (selected != null || selectedAction.HasValue) return;

        if (slot.Skill != null) UpdateDescription(slot.Skill);
        else UpdateActionDescription(slot.Action);
    }

    public void OnSkillSlotHoverExit(SkillPanelSlot slot)
    {
        if (slot != null && slot.IsLocked) SetHint("");

        if (selected != null || selectedAction.HasValue) return;

        UpdateDescription(null);
    }

    public void OnSkillSlotLeftClick(SkillPanelSlot slot)
    {
        if (slot == null) return;

        selected = slot.IsEmpty ? null : slot.Skill;
        selectedAction = slot.IsEmpty ? null : slot.Action;

        foreach (SkillPanelSlot other in spawnedSlots)
        {
            if (other != null) other.SetSelected(selectedAction.HasValue && other.Action == selectedAction);
        }

        UpdateSelectedDescription();
    }

    public void OnSkillSlotRightClick(SkillPanelSlot slot)
    {
        // Loadout removal is unavailable without a storage list.
    }

    // ── 드래그 ─────────────────────────────

    public void OnSkillSlotBeginDrag(SkillPanelSlot slot, PointerEventData eventData)
    {
        if (dragLayer == null || slot == null || slot.IsEmpty || slot.IsLocked) return;
        if (!CheckShrine()) return;

        dragLayer.Begin(slot, slot.Skill, eventData.position);
        slot.SetDraggingFrom(true);
    }

    public void OnSkillSlotDrag(SkillPanelSlot slot, PointerEventData eventData)
    {
        if (dragLayer == null) return;

        dragLayer.Move(eventData.position);
    }

    public void OnSkillSlotEndDrag(SkillPanelSlot slot, PointerEventData eventData)
    {
        // 드롭이 먼저 처리됐으면 이미 끝나 있다. 여기 남는 건 허공에 놓은 경우다.
        EndDrag();
    }

    public void OnSkillSlotDrop(SkillPanelSlot target, PointerEventData eventData)
    {
        if (dragLayer == null || !dragLayer.IsDragging) return;
        if (target == null) return;

        SkillPanelSlot source = dragLayer.SourceSlot;
        SkillData skill = dragLayer.DraggedSkill;

        // 장착이 바뀌면 OnSkillsChanged로 Refresh가 돌아 칸이 전부 지워진다.
        // 무엇을 할지 정하기 전에 드래그부터 끝내야 지워진 칸을 가리키는 고스트가 남지 않는다.
        EndDrag();

        if (source == null || skill == null) return;
        if (source == target) return;

        if (!global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(playerSkill))
        {
            Reject("PlayerSkill을 찾지 못했습니다");
            return;
        }

        if (target.IsLocked)
        {
            Reject("이 칸은 변경할 수 없습니다");
            return;
        }

        if (target.Area == SkillSlotArea.Storage)
        {
            return;
        }

        if (source.Area == SkillSlotArea.Equip) SwapSlots(source.SlotIndex, target.SlotIndex);

    }

    /// <summary>기존 드롭 영역 콜백을 보존하며 장착은 해제하지 않는다.</summary>
    public void OnStorageDrop(PointerEventData eventData)
    {
        EndDrag();
    }

    private void EndDrag()
    {
        if (dragLayer == null) return;

        SkillPanelSlot source = dragLayer.SourceSlot;
        if (source != null) source.SetDraggingFrom(false);

        dragLayer.End();
    }

    // ── PlayerSkill 조작 ────────────────────

    /// <summary>
    /// 두 칸의 스킬을 맞바꾼다.
    /// EquipSkill은 빈 칸에만 넣어주므로 둘 다 비운 다음에 넣어야 한다.
    /// </summary>
    private void SwapSlots(int a, int b)
    {
        if (a == b) return;
        if (!CheckShrine()) return;
        if (a == ProjectLx.PlayerRuntime.PlayerActions.HealSkillSlot
            || b == ProjectLx.PlayerRuntime.PlayerActions.HealSkillSlot)
        {
            Reject("회복 슬롯과 클래스 스킬 슬롯은 교환할 수 없습니다");
            return;
        }

        SkillData first = EquippedAt(a);
        SkillData second = EquippedAt(b);
        if (first == second) return;

        if (first != null) playerSkill.UnequipSkill(a);
        if (second != null) playerSkill.UnequipSkill(b);

        if (second != null) playerSkill.EquipSkill(a, second);
        if (first != null) playerSkill.EquipSkill(b, first);

        if (EquippedAt(a) != second || EquippedAt(b) != first)
        {
            Reject("지금은 교체할 수 없습니다");
            return;
        }
        SetHint($"{SlotKeyLabel(a)} ↔ {SlotKeyLabel(b)}");
        GameAudio.Play(GameSound.UIEquip);
    }

    private SkillData EquippedAt(int index)
    {
        if (!global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(playerSkill)) return null;

        return playerSkill.GetEquippedSkill(index);
    }

    // ── 설명창 ─────────────────────────────

    private void UpdateSelectedDescription()
    {
        if (selected != null) UpdateDescription(selected);
        else UpdateActionDescription(selectedAction);
    }

    private void UpdateActionDescription(PlayerActionId? action)
    {
        UpdateDescription(null);
        if (action != PlayerActionId.Attack && action != PlayerActionId.Jump) return;
        if (descName != null) descName.text = action == PlayerActionId.Attack ? "기본 공격" : "점프";
        if (descText != null) descText.text = action == PlayerActionId.Attack
            ? "장착한 무기로 기본 공격합니다." : "점프합니다.";
    }

    private void UpdateDescription(SkillData skill)
    {
        bool has = skill != null;

        if (descIcon != null)
        {
            var actor = global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(playerSkill)
                ? playerSkill.GetPlayerService<PlayerActor>() : null;
            descIcon.sprite = has ? skill.GetIcon(actor) : null;
            descIcon.enabled = descIcon.sprite != null;
        }

        if (descName != null) descName.text = has ? NameOf(skill) : "스킬을 선택하세요";

        if (descMeta != null)
        {
            descMeta.text = has
                ? $"쿨타임 {SkillCooldownDuration(skill):0.#}초     소모 기력 {SkillEnergyCostLabel(skill)}"
                : "";
        }

        if (descText != null) descText.text = has ? skill.description : "";
    }

    private float SkillCooldownDuration(SkillData skill)
    {
        var actor = global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(playerSkill)
            ? playerSkill.GetPlayerService<global::ProjectLx.PlayerRuntime.PlayerActor>() : null;
        if (actor == null || skill is ParrySkillData) return skill.cooldownTime;
        int slot = skill is VitalConversionSkillData ? PlayerActions.HealSkillSlot : playerSkill.GetEquippedSlot(skill);
        return actor.CooldownModifiers.Apply(skill.cooldownTime, slot);
    }

    private string SkillEnergyCostLabel(SkillData skill)
    {
        var actor = global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(playerSkill)
            ? playerSkill.GetPlayerService<global::ProjectLx.PlayerRuntime.PlayerActor>() : null;
        return actor != null ? actor.ClassSkills.GetEnergyCostLabel(skill) : skill.GetEnergyCostLabel();
    }

    /// <summary>제단 밖이면 안내하고 false. 바꾸는 동작마다 맨 앞에서 부른다.</summary>
    private bool CheckShrine()
    {
        if (ShrineAccess.CanEditLoadout) return true;

        Reject(ShrineAccess.LockedHint);
        return false;
    }

    private void Reject(string message)
    {
        SetHint(message);
        GameAudio.Play(GameSound.UIReject);
    }

    private void SetHint(string message)
    {
        if (hintText != null) hintText.text = message;
    }

    /// <summary>이름이 비어 있는 에셋도 있어서 파일 이름으로 대신한다.</summary>
    private static string NameOf(SkillData skill)
    {
        if (skill == null) return "";

        return string.IsNullOrEmpty(skill.skillName) ? skill.name : skill.skillName;
    }
}
