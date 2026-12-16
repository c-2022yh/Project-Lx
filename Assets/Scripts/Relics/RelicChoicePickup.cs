using UnityEngine;

//상호작용 시 랜덤 선택 또는 지정 유물을 지급하는 보물상자
public class RelicChest : MonoBehaviour, IInteractable
{
    public enum RewardMode
    {
        RandomChoice = 0,
        FixedRelic = 1,
        SupportChoice = 2,
        ClassChoice = 3
    }

    [Header("Reward")]
    [Tooltip("RandomChoice: choose a relic. FixedRelic: grant a specific relic. SupportChoice: choose and equip a Body relic. ClassChoice: touch to choose and equip a class relic.")]
    [SerializeField] private RewardMode rewardMode = RewardMode.RandomChoice;
    [Tooltip("FixedRelic 방식에서 지급할 유물 SO. 자동 장착하지 않고 보유 목록에 추가합니다.")]
    [SerializeField] private RelicData fixedRelic;

    [Header("UI")]
    [SerializeField] private RelicSelectionPanelUI relicSelectionPanel;

    [Header("Relic Pool")]
    [SerializeField] private RelicData[] relicPool;

    [Header("After Acquisition")]
    [Tooltip("Hide the chest after it is consumed. Otherwise keep its opened sprite in the map.")]
    [SerializeField] private bool hideAfterAcquisition;

    [Header("Chest Sprites")]
    [Tooltip("미지정 시 상자 또는 자식의 SpriteRenderer를 자동으로 찾습니다.")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [Tooltip("상자를 열기 전 스프라이트. 미지정 시 기존 스프라이트를 유지합니다.")]
    [SerializeField] private Sprite closedSprite;
    [Tooltip("유물 선택창이 열려 있는 동안 표시할 스프라이트.")]
    [SerializeField] private Sprite selectingSprite;
    [Tooltip("선택창이 닫힌 후 필드에 남는 열린 상자 스프라이트.")]
    [SerializeField] private Sprite openedSprite;

    [Header("Audio")]
    [SerializeField] private SoundCue fixedOpenSound = new SoundCue();

    private bool isOpened;
    private bool touchAttempted;
    private bool isSelectingSupport;
    private global::ProjectLx.PlayerRuntime.PlayerActor nearbyPlayer;

    public string InteractionText => "열기";

    private void Awake()
    {
        if (rewardMode != RewardMode.FixedRelic && relicSelectionPanel == null)
        {
            relicSelectionPanel = FindFirstObjectByType<RelicSelectionPanelUI>(FindObjectsInactive.Include);
        }

        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (closedSprite == null && spriteRenderer != null) closedSprite = spriteRenderer.sprite;
        SetSprite(closedSprite);
    }

    private void Start()
    {
        //이미 연 상자면 열린 모습으로 두고 다시 못 열게
        if (BossRushSession.Instance == null && FieldObjectState.IsDone(this))
        {
            isOpened = true;
            ApplyOpenedAppearance();
        }
    }

    public void Interact(global::ProjectLx.PlayerRuntime.PlayerActor player)
    {
        if (!isActiveAndEnabled || isOpened || isSelectingSupport || player == null) return;
        BossRushSession rush = BossRushSession.Instance;
        if (rush != null)
        {
            BossRushPhase phase = rewardMode == RewardMode.ClassChoice
                ? BossRushPhase.ChoosingClass : BossRushPhase.ChoosingReward;
            if (!rush.CanOpenChoices(player, phase)) return;
        }

        if (rewardMode == RewardMode.FixedRelic)
        {
            AcquireFixedRelic(player);
            return;
        }
        if (relicSelectionPanel == null) return;

        if (rewardMode == RewardMode.SupportChoice || rewardMode == RewardMode.ClassChoice)
        {
            PlayerRelicManager manager = player.GetComponent<PlayerRelicManager>();
            if (manager == null) return;
            bool openedSelection = rewardMode == RewardMode.ClassChoice
                ? relicSelectionPanel.OpenClassSelection(relicPool, manager, ClaimSupportReward)
                : relicSelectionPanel.OpenSupportSelection(relicPool, manager, ClaimSupportReward);
            if (!openedSelection)
            {
                GameAudio.Play(GameSound.UIReject);
                return;
            }

            isSelectingSupport = true;
            relicSelectionPanel.OnSelectionClosed += HandleSelectionClosed;
            SetSprite(selectingSprite != null ? selectingSprite : closedSprite);
            return;
        }

        bool opened = relicSelectionPanel.OpenSelection(relicPool);
        if (!opened) return;

        isOpened = true;
        FieldObjectState.MarkDone(this);
        relicSelectionPanel.OnSelectionClosed += HandleSelectionClosed;
        SetSprite(selectingSprite != null ? selectingSprite : closedSprite);

        //열린 상자는 범위 안에 남아 있어도 다시 상호작용하지 못하게 정리.
        if (player != null) player.ClearInteractable(this);
        ClearNearbyPlayer();

        Debug.Log("Relic Chest Opened : " + gameObject.name);
    }

    private void AcquireFixedRelic(global::ProjectLx.PlayerRuntime.PlayerActor player)
    {
        if (fixedRelic == null)
        {
            Debug.LogWarning("[RelicChest] Fixed Relic에 지급할 유물 SO를 지정해 주세요.", this);
            return;
        }

        PlayerRelicManager manager = player.GetComponent<PlayerRelicManager>();
        if (manager == null) return;
        if (manager.HasRelic(fixedRelic))
        {
            Debug.LogWarning("[RelicChest] 이미 보유한 유물이므로 상자를 열지 않습니다.", this);
            return;
        }

        //획득 이벤트에서 다시 상호작용하더라도 중복 지급하지 않도록 먼저 잠금.
        isOpened = true;
        if (!manager.AcquireRelic(fixedRelic))
        {
            isOpened = false;
            Debug.LogWarning("[RelicChest] 유물을 획득하지 못했습니다. 다시 상호작용할 수 있습니다.", this);
            return;
        }

        FieldObjectState.MarkDone(this);
        SetSprite(openedSprite != null ? openedSprite : selectingSprite);
        GameAudio.Play(fixedOpenSound, transform.position);
        player.ClearInteractable(this);
        ClearNearbyPlayer();
        Debug.Log("Relic Chest Reward Acquired : " + fixedRelic.RelicName, this);
        ApplyOpenedAppearance();
    }

    private void ClaimSupportReward()
    {
        isOpened = true;
        BossRushSession rush = BossRushSession.Instance;
        if (rush != null)
            rush.ConfirmChestReward(nearbyPlayer != null ? nearbyPlayer : rush.Player, relicPool, rewardMode == RewardMode.ClassChoice);
        else
            FieldObjectState.MarkDone(this);
        ClearNearbyPlayer();
    }

    private void HandleSelectionClosed()
    {
        relicSelectionPanel.OnSelectionClosed -= HandleSelectionClosed;
        isSelectingSupport = false;
        if (isOpened) ApplyOpenedAppearance();
        else SetSprite(closedSprite);
    }

    private void ApplyOpenedAppearance()
    {
        SetSprite(openedSprite != null ? openedSprite : selectingSprite);
        if (hideAfterAcquisition) gameObject.SetActive(false);
    }

    private void SetSprite(Sprite sprite)
    {
        if (spriteRenderer != null && sprite != null) spriteRenderer.sprite = sprite;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        global::ProjectLx.PlayerRuntime.PlayerActor player = other.GetComponentInParent<global::ProjectLx.PlayerRuntime.PlayerActor>();
        if (player == null || isOpened || !isActiveAndEnabled) return;

        if (rewardMode == RewardMode.ClassChoice)
        {
            TryOpenOnTouch(player);
            return;
        }

        nearbyPlayer = player;
        player.SetInteractable(this);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (rewardMode == RewardMode.ClassChoice)
            TryOpenOnTouch(other.GetComponentInParent<global::ProjectLx.PlayerRuntime.PlayerActor>());
    }

    private void TryOpenOnTouch(global::ProjectLx.PlayerRuntime.PlayerActor player)
    {
        if (player == null || touchAttempted || isOpened || !isActiveAndEnabled
            || SceneFader.IsPlayerControlBlocked || RelicSelectionPanelUI.BlocksInput
            || BossRushRewardPanel.IsOpen || AcquirePopup.IsOpen || Time.timeScale <= 0f) return;

        BossRushSession session = BossRushSession.Instance;
        if (session != null && !session.CanOpenChoices(player, BossRushPhase.ChoosingClass)) return;
        touchAttempted = true;
        Interact(player);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        global::ProjectLx.PlayerRuntime.PlayerActor player = other.GetComponentInParent<global::ProjectLx.PlayerRuntime.PlayerActor>();
        if (player == null) return;
        touchAttempted = false;

        player.ClearInteractable(this);
        if (player == nearbyPlayer) nearbyPlayer = null;
    }

    private void OnDisable()
    {
        touchAttempted = false;
        if (isSelectingSupport && relicSelectionPanel != null) relicSelectionPanel.CloseSelection();
        ClearNearbyPlayer();
    }

    private void OnDestroy()
    {
        if (relicSelectionPanel != null)
            relicSelectionPanel.OnSelectionClosed -= HandleSelectionClosed;
    }

    private void ClearNearbyPlayer()
    {
        if (nearbyPlayer != null) nearbyPlayer.ClearInteractable(this);
        nearbyPlayer = null;
    }
}
