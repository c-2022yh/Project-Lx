using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ProjectLx.PlayerRuntime;

// 실제 장착과 쿨타임은 PlayerSkill이 관리하고 HUDPanel이 전달한다.
public class SkillSlotUI : MonoBehaviour
{
    [Header("Slot Identity")]
    [SerializeField] private PlayerActionId slotType = PlayerActionId.Skill1;

    [Header("References")]
    [SerializeField] private Image iconImage;
    [SerializeField] private Image cooldownOverlay; // Filled Radial 360
    [SerializeField] private TMP_Text keyText;
    [SerializeField] private Sprite actionIcon;

    [Header("Empty Slot")]
    [SerializeField] private Sprite emptySlotSprite; // 미장착 시 표시할 빈 프레임

    private SkillData currentSkill;
    private bool isOnCooldown;
    private bool isActive;
    private Material originalIconMaterial;
    private Material grayscaleIconMaterial;
    private Color originalIconColor;
    private bool iconVisualCached;

    public void Bind(Sprite icon, float cooldown)
    {
        SetEnergyUnavailable(false);
        UpdateIcon(icon);
        isActive = true;
        SetCooldown(0f, cooldown);
    }

    private void UpdateIcon(Sprite icon)
    {
        if (iconImage == null) return;
        Sprite displayed = icon != null ? icon : emptySlotSprite;
        if (iconImage.sprite != displayed) iconImage.sprite = displayed;
        bool visible = displayed != null;
        if (iconImage.enabled != visible) iconImage.enabled = visible;
    }

    public void BindSkill(SkillData skill)
    {
        if (skill == null) { Clear(); return; }
        currentSkill = skill;
        Bind(skill.GetIcon(), skill.cooldownTime);
    }

    public void Clear()
    {
        SetEnergyUnavailable(false);
        currentSkill = null;
        isActive = false;
        SetCooldown(0f, 0f);
        if (iconImage != null)
        {
            // 스킬을 해제해도 슬롯 테두리는 유지한다.
            iconImage.sprite = emptySlotSprite;
            iconImage.enabled = emptySlotSprite != null;
        }
    }

    // 독립 타이머 없이 실제 남은 시간을 표시한다.
    public void SetCooldown(float remaining, float duration)
    {
        isOnCooldown = isActive && remaining > 0f && duration > 0f;
        if (cooldownOverlay != null)
            cooldownOverlay.fillAmount = isOnCooldown
                ? Mathf.Clamp01(remaining / duration) : 0f;
    }

    public SkillData CurrentSkill => currentSkill;
    public SkillSlotType SlotType => (SkillSlotType)(int)slotType;
    public PlayerActionId Action => slotType;
    public bool IsActive => isActive;
    public bool IsOnCooldown => isOnCooldown;

    public void RefreshAction(PlayerActor player)
    {
        int index = PlayerActions.GetSkillSlot(slotType);
        SkillData skill = player != null && player.Skill != null && index >= 0
            ? player.Skill.GetEquippedSkill(index) : null;
        if (index >= 0)
        {
            if (currentSkill != skill || !isActive) BindSkill(skill);
            if (skill != null) UpdateIcon(skill.GetIcon(player));
            SetCooldown(skill != null ? player.Skill.GetCooldownRemaining(skill) : 0f,
                skill != null ? player.Skill.GetCooldownDuration(skill) : 0f);
            SetEnergyUnavailable(skill != null && !skill.CanPayCost(player));
        }
        else
        {
            currentSkill = null;
            if (player != null)
            {
                Sprite playerIcon = player.GetActionIcon(slotType);
                Bind(playerIcon != null ? playerIcon : actionIcon, 0f);
            }
            else Clear();
        }
    }

    public void RefreshKey(PlayerActionBindings bindings)
    {
        if (keyText != null) keyText.text = bindings != null
            ? bindings.GetKeyLabel(slotType) : PlayerActions.GetDefaultKey(slotType);
    }

    private void SetEnergyUnavailable(bool unavailable)
    {
        if (iconImage == null) return;
        if (!iconVisualCached)
        {
            originalIconMaterial = iconImage.material;
            originalIconColor = iconImage.color;
            iconVisualCached = true;
        }
        if (unavailable && grayscaleIconMaterial == null)
        {
            Shader shader = Resources.Load<Shader>("UI/SkillIconGrayscale");
            if (shader != null && shader.isSupported)
                grayscaleIconMaterial = new Material(shader)
                {
                    name = "Skill Icon Unavailable", hideFlags = HideFlags.DontSave
                };
        }
        Material material = unavailable && grayscaleIconMaterial != null ? grayscaleIconMaterial : originalIconMaterial;
        if (iconImage.material != material) iconImage.material = material;
        Color tint = unavailable ? originalIconColor * new Color(0.65f, 0.65f, 0.65f, 1f) : originalIconColor;
        if (iconImage.color != tint) iconImage.color = tint;
    }

    private void OnDisable() => SetEnergyUnavailable(false);

    private void OnDestroy()
    {
        if (grayscaleIconMaterial != null) Destroy(grayscaleIconMaterial);
    }
}

public enum SkillSlotType
{
    SlotX,
    SlotA,
    SlotS,
    SlotD,
    SlotF,
    Attack,
    Jump,
    Heal,
    SlotQ
}
