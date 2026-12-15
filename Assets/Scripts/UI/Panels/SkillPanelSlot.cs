using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ProjectLx.PlayerRuntime;

/// <summary>스킬 칸이 속한 영역.</summary>
public enum SkillSlotArea
{
    /// <summary>장착 스킬 및 기본 동작 표시.</summary>
    Equip,

    /// <summary>아래쪽 보유 스킬 목록.</summary>
    Storage
}

/// <summary>
/// 스킬 한 칸. 장착칸과 보유 목록 양쪽에서 같은 프리팹을 쓴다.
///
/// 유물 칸(RelicSlotView)과 같은 구조다. Button을 쓰지 않는 이유도 같다.
/// Button은 좌클릭만 이벤트로 주고 hover/press마다 색을 덧칠해서
/// 아래 RefreshBackground가 정한 색과 싸운다.
///
/// X칸은 잠긴 칸이다. PlayerSkill이 X 슬롯의 수동 변경과 해제를 거절하므로
/// 여기서도 드래그를 시작하지 않고 드롭도 받지 않는다.
/// </summary>
public class SkillPanelSlot : MonoBehaviour,
    IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler,
    IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
{
    [Header("연결")]
    [SerializeField] private Image background;
    [SerializeField] private Image icon;
    [SerializeField] private Image selectionOutline;

    [Tooltip("키 표시. K창에서는 아이콘 아래에 항상 표시한다.")]
    [SerializeField] private TextMeshProUGUI keyText;

    [Tooltip("아이콘이 없는 스킬에 이름을 대신 띄운다. 빈 칸으로 오해하지 않게.")]
    [SerializeField] private TextMeshProUGUI iconFallbackText;

    [Tooltip("칸 테두리(10.16 시안). 장착칸은 하늘색, 보유 목록은 회색.")]
    [SerializeField] private Image frameBorder;

    // 10.16 시안의 칸 색. 칸 판 그림이 흰색이라 여기 색이 그대로 보인다.
    private static readonly Color FilledBg = new Color(0.17f, 0.175f, 0.20f, 1f);
    private static readonly Color EmptyBg = new Color(0.17f, 0.175f, 0.20f, 1f);
    private static readonly Color HoverBg = new Color(0.26f, 0.27f, 0.31f, 1f);

    /// <summary>잠긴 칸(X)도 시안에서는 빈 칸과 같은 판이다. 글자 색으로만 구분한다.</summary>
    private static readonly Color LockedBg = new Color(0.17f, 0.175f, 0.20f, 1f);

    private static readonly Color KeyNormal = new Color(1f, 1f, 1f, 0.16f);
    private static readonly Color KeyLocked = new Color(0.62f, 0.70f, 0.95f, 0.22f);

    private static readonly Color EquipBorder = new Color(0.69f, 0.84f, 0.93f, 1f);
    private static readonly Color StorageBorder = new Color(1f, 1f, 1f, 0.16f);

    /// <summary>드래그 중인 원본 칸은 흐리게 해서 "들려 있다"는 걸 보여준다.</summary>
    private const float DraggingIconAlpha = 0.25f;

    public SkillData Skill { get; private set; }

    public SkillSlotArea Area { get; private set; }

    /// <summary>장착칸이면 PlayerSkill의 슬롯 번호. 보유 목록이면 -1.</summary>
    public int SlotIndex { get; private set; }

    /// <summary>X칸처럼 플레이어가 바꿀 수 없는 칸.</summary>
    public bool IsLocked { get; private set; }

    public PlayerActionId? Action { get; private set; }

    public bool IsEmpty => Skill == null && Action != PlayerActionId.Attack && Action != PlayerActionId.Jump;

    private ISkillSlotHost host;
    private bool isHovered;

    public void Bind(ISkillSlotHost slotHost, SkillData skill, SkillSlotArea area,
                     int slotIndex, string keyLabel, bool locked,
                     global::ProjectLx.PlayerRuntime.PlayerActor player = null)
    {
        host = slotHost;
        Action = null;
        Skill = skill;
        Area = area;
        SlotIndex = slotIndex;
        IsLocked = locked;

        isHovered = false;

        bool hasSkill = skill != null;

        Sprite skillIcon = hasSkill ? skill.GetIcon(player) : null;
        bool hasIcon = skillIcon != null;

        if (icon != null)
        {
            icon.sprite = skillIcon;
            icon.enabled = hasIcon;
            icon.color = Color.white;
        }

        // 지금 프로젝트의 SkillData는 여덟 개 전부 icon이 비어 있다.
        // 그대로 두면 장착된 스킬도 빈 칸으로 보여서 "장착이 안 됐다"고 오해하게 된다.
        // 아트가 붙기 전까지는 이름을 대신 띄운다.
        if (iconFallbackText != null)
        {
            bool showFallback = hasSkill && !hasIcon;
            iconFallbackText.enabled = showFallback;

            if (showFallback)
            {
                string name = skill.skillName;
                iconFallbackText.text = string.IsNullOrEmpty(name) ? skill.name : name;
            }
        }

        if (frameBorder != null)
            frameBorder.color = area == SkillSlotArea.Equip ? EquipBorder : StorageBorder;

        if (keyText != null)
        {
            keyText.text = keyLabel;
            // 스킬 그림이 칸을 채우면 키 글자는 숨긴다 (시안).
            bool showKey = !string.IsNullOrEmpty(keyLabel) && !hasSkill;
            keyText.enabled = showKey;

            if (showKey)
            {
                keyText.text = keyLabel;
                keyText.color = locked ? KeyLocked : KeyNormal;
            }
        }

        SetSelected(false);
        RefreshBackground();
    }

    public void BindAction(PlayerActionId action, Sprite actionIcon)
    {
        Action = action;
        if (keyText != null)
        {
            keyText.enabled = true;
            keyText.color = Color.white;
            keyText.enableAutoSizing = false;
            keyText.fontSize = 18f;
            keyText.alignment = TextAlignmentOptions.Center;
            RectTransform rect = keyText.rectTransform;
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(0f, 24f);
            rect.anchoredPosition = new Vector2(0f, -4f);
        }
        if (action != PlayerActionId.Attack && action != PlayerActionId.Jump) return;

        if (icon != null)
        {
            icon.sprite = actionIcon;
            icon.enabled = actionIcon != null;
        }
        if (iconFallbackText != null)
        {
            iconFallbackText.enabled = actionIcon == null;
            iconFallbackText.text = action == PlayerActionId.Attack ? "공격" : "점프";
        }
    }

    public void SetSelected(bool selected)
    {
        if (selectionOutline != null) selectionOutline.enabled = selected;
    }

    public void SetDraggingFrom(bool dragging)
    {
        if (icon == null) return;

        Color c = icon.color;
        c.a = dragging ? DraggingIconAlpha : 1f;
        icon.color = c;
    }

    private void RefreshBackground()
    {
        if (background == null) return;

        if (IsLocked) background.color = LockedBg;
        else if (isHovered) background.color = HoverBg;
        else background.color = IsEmpty ? EmptyBg : FilledBg;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        isHovered = true;
        RefreshBackground();
        if (!IsEmpty) GameAudio.Play(GameSound.UIHover);

        if (host != null) host.OnSkillSlotHoverEnter(this);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isHovered = false;
        RefreshBackground();

        if (host != null) host.OnSkillSlotHoverExit(this);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (host == null) return;

        // 드래그가 끝나는 순간에도 Click이 한 번 더 들어온다. 그건 무시한다.
        if (eventData.dragging) return;

        if (eventData.button == PointerEventData.InputButton.Right)
            host.OnSkillSlotRightClick(this);
        else if (eventData.button == PointerEventData.InputButton.Left)
            host.OnSkillSlotLeftClick(this);
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (host == null) return;
        if (eventData.button != PointerEventData.InputButton.Left) return;
        if (IsEmpty || IsLocked) return;

        host.OnSkillSlotBeginDrag(this, eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (host == null) return;

        host.OnSkillSlotDrag(this, eventData);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (host == null) return;

        host.OnSkillSlotEndDrag(this, eventData);
    }

    public void OnDrop(PointerEventData eventData)
    {
        if (host == null) return;

        host.OnSkillSlotDrop(this, eventData);
    }
}
