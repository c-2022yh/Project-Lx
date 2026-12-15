using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;


public class UIManager : MonoBehaviour
{
    public static UIManager Instance { get; private set; }

   
    //  패널 참조 (Inspector에서 드래그로 연결)
  
    [Header("Panels")]
    [SerializeField] private HUDPanel hudPanel;
    // [TODO] 아래 패널들은 만들면서 하나씩 활성화
    [SerializeField] private InventoryPanel inventoryPanel;

    // 새 유물 인벤토리(카테고리별 장착칸 + 보관함).
    // 연결되어 있으면 I키가 이쪽을 연다. 비어 있으면 기존 inventoryPanel이 그대로 열린다.
    [SerializeField] private RelicInventoryPanel relicInventoryPanel;
    [SerializeField] private MapPanel mapPanel;
    [SerializeField] private SkillPanel skillPanel;
    [SerializeField] private PausePanel pausePanel;
    [SerializeField] private GameOverPanel gameOverPanel;
    // [SerializeField] private NotificationPanel notificationPanel;
    [SerializeField] private ControlGuidePanel controlGuidePanel;
    [SerializeField] private TutorialTooltip tutorialTooltip;

    // ─────────────────────────────────────────
    //  더미 스탯 (UI 테스트용)
    // ─────────────────────────────────────────
    // [PLAYER_HOOK] 플레이어 붙으면 이 영역 통째로 제거.
    // 대신 PlayerStats 같은 컴포넌트가 동일 시그니처 이벤트 발행.
    [Header("Dummy Stats (UI 테스트용)")]
    [SerializeField] private int maxHealth = 100;
    [SerializeField] private int maxSoul = 5;  // 5칸 게이지
    private int currentHealth;
    private int currentSoul;

    public event Action<int, int> OnHealthChanged;  // (current, max)
    public event Action<int, int> OnSoulChanged;

    
    //  팝업 상태

    private bool isInventoryOpen, isSkillOpen, isMapOpen, isPaused;
    private float? timeScaleBeforeBossRushWindow;

    /// <summary>플레이어 입력을 껐다 켜려고 들고 있는다. 씬이 바뀌면 다시 찾는다.</summary>
    private PlayerInput playerInput;
    public bool IsAnyPopupOpen => isInventoryOpen || isSkillOpen || isMapOpen || isPaused;

    // TutorialDirector가 읽는다.
    public TutorialTooltip Tooltip => tutorialTooltip;
    public bool IsRelicWindowOpen => isInventoryOpen;
    public bool IsMapOpen => isMapOpen;

    /// <summary>화면을 가리는 창(유물·스킬·일시정지·조작법·게임오버)이 떠 있는지.</summary>
    public bool IsBlockingWindowOpen => IsAnyWindowOpen;

    /// <summary>
    /// 화면을 점유하는 "창"이 하나라도 떠 있는지. 맵을 막는 기준이다.
    /// IsAnyPopupOpen과 달리 맵은 세지 않는다. 맵은 창이 아니라
    /// 누르고 있는 동안만 겹쳐 보이는 오버레이라서 서로 막을 이유가 없다.
    /// </summary>
    private bool IsAnyWindowOpen =>
        isInventoryOpen || isSkillOpen || isPaused ||
        (controlGuidePanel != null && controlGuidePanel.gameObject.activeSelf) ||
        (gameOverPanel != null && gameOverPanel.gameObject.activeSelf) ||
        AcquirePopup.IsOpen || RelicSelectionPanelUI.IsOpen || BossRushRewardPanel.IsOpen || DialogueBox.IsOpen ||
        IntroCutscene.IsPlaying;

   
    //  Input System 연결
  
    //private UIInputActions uiInput;

    void Awake()
    {
        Debug.Log($"[UIManager] Awake 호출됨 - GameObject: {gameObject.name}");

        if (Instance != null && Instance != this)
        {
            Debug.Log($"[UIManager] 중복 발견! {gameObject.name} 파괴함");
            Destroy(gameObject);
            return;
        }
        Instance = this;
       // DontDestroyOnLoad(gameObject);  UI_root로 관리한다고 해서 오류날까봐 주석처리함. 대신 씬마다 새로 넣을 것
       //얘의 원래 기능은 씬 넘어가도 안 죽는거임
        /*
        uiInput = new UIInputActions();
        uiInput.UI.ToggleInventory.performed += ctx => ToggleInventory();
        uiInput.UI.ToggleMap.performed += ctx => ToggleMap();
        uiInput.UI.TogglePause.performed += ctx => TogglePause();
        */

        currentHealth = maxHealth;
        currentSoul = maxSoul;
    }

    void OnEnable()
    {
        //uiInput?.UI.Enable();
    }

    void OnDisable()
    {
        RestoreBossRushWindowTime();
    }

    void Start()
    {
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
        OnSoulChanged?.Invoke(currentSoul, maxSoul);
    }

    void Update()

    {
        if (Keyboard.current == null) return;

        // 획득 알림창·유물 선택창·대화창이 떠 있으면 키는 그 창 몫이다. 맵만 손을 떼면 내린다.
        if (AcquirePopup.BlocksInput || RelicSelectionPanelUI.BlocksInput || BossRushRewardPanel.IsOpen
            || DialogueBox.BlocksInput || IntroCutscene.IsPlaying)
        {
            if (Keyboard.current.tabKey.wasReleasedThisFrame) SetMapVisible(false);
            return;
        }

        if (Keyboard.current.escapeKey.wasPressedThisFrame) HandleCancelKey();
        if (Keyboard.current.iKey.wasPressedThisFrame) ShowWindowTab(UITabBar.RelicTab);
        if (Keyboard.current.kKey.wasPressedThisFrame) ShowWindowTab(UITabBar.SkillTab);

        // Q/E로 유물 ↔ 스킬 탭 이동. 창이 떠 있을 때만 본다.
        // Q는 게임에서 각성 키라, 창이 닫혀 있을 때 가로채면 각성이 안 나간다.
        if (isInventoryOpen || isSkillOpen)
        {
            if (Keyboard.current.qKey.wasPressedThisFrame ||
                Keyboard.current.eKey.wasPressedThisFrame)
            {
                ShowWindowTab(isInventoryOpen ? UITabBar.SkillTab : UITabBar.RelicTab);
            }
        }

        // 맵은 탭을 누르고 있는 동안만 보인다.
        // 손을 떼면 조건 없이 내려가므로 켜진 채로 남는 상태가 생기지 않는다.
        if (Keyboard.current.tabKey.wasPressedThisFrame) SetMapVisible(true);
        if (Keyboard.current.tabKey.wasReleasedThisFrame) SetMapVisible(false);

        // 제단 앞에서 상호작용(↑)을 누르면 유물창을 연다.
        // 제단 활성화(리스폰·회복)는 Player.OnInteract가 따로 처리하므로 여기서는 창만 연다.
        // 처음 밝히는 제단이면 석등에 파란 불이 붙는 걸 먼저 보여주고 창을 연다 (ShrineFire).
        if (!IsAnyPopupOpen && InteractPressedThisFrame())
        {
            Shrine shrine = ShrineAccess.NearbyShrine;
            if (shrine != null && !ShrineFire.IgniteThen(shrine, OpenShrineWindow))
                OpenShrineWindow();
        }

    }

    // 제단 유물창. 불이 붙는 동안 다른 창이 떴으면 열지 않는다.
    private void OpenShrineWindow()
    {
        if (!IsAnyPopupOpen) ShowWindowTab(UITabBar.RelicTab);
    }

    //  스탯 조작

    public void ModifyHealth(int delta)
    {
        currentHealth = Mathf.Clamp(currentHealth + delta, 0, maxHealth);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
        if (currentHealth == 0) ShowGameOver();
    }

    public void ModifySoul(int delta)
    {
        currentSoul = Mathf.Clamp(currentSoul + delta, 0, maxSoul);
        OnSoulChanged?.Invoke(currentSoul, maxSoul);
    }

    public bool TryUseSoul(int amount)
    {
        if (currentSoul < amount) return false;
        ModifySoul(-amount);
        return true;
    }

    //  팝업 토글

    /// <summary>
    /// ESC: 지금 열려 있는 창을 닫는다. 닫을 게 없을 때만 일시정지를 연다.
    ///
    /// 창을 열어둔 채 습관적으로 ESC를 누르기 때문에, 그때 일시정지가 뜨면
    /// 창이 두 겹으로 쌓인다. 위에 떠 있는 것부터 하나씩 닫는다.
    /// </summary>
    private void HandleCancelKey()
    {
        // 일시정지에서 연 설정창이 제일 위에 있다. 닫으면 일시정지 창으로 돌아간다.
        if (pausePanel != null && pausePanel.IsSettingsOpen)
        {
            pausePanel.CloseSettings();
            return;
        }

        // 조작법은 일시정지 위에 떠 있으므로 가장 먼저 본다.
        if (ControlGuideView.IsOpen)
        {
            CloseControlGuide();
            return;
        }

        if (controlGuidePanel != null && controlGuidePanel.gameObject.activeSelf)
        {
            controlGuidePanel.SetVisible(false);
            ShowPause();
            return;
        }

        if (isInventoryOpen)
        {
            ToggleInventory();
            return;
        }

        if (isSkillOpen)
        {
            ToggleSkill();
            return;
        }

        if (isMapOpen)
        {
            ToggleMap();
            return;
        }

        // 보스러시 중 보스 쪽 씬: 닫을 창이 없으면 일시정지 대신 대기실로 간다 (12.15).
        // 일시정지가 열려 있으면 위 순서대로 먼저 닫히고(아래 TogglePause), 스토리 모드·대기실에서는 false라 평소대로.
        if (!isPaused && (gameOverPanel == null || !gameOverPanel.gameObject.activeSelf)
            && BossRushRoute.TryEscapeToLobby())
            return;

        TogglePause();
    }

    /// <summary>
    /// 유물/스킬 탭을 연다. 같은 탭을 다시 부르면 닫는다.
    /// I·K 키와 탭 버튼, Q/E가 모두 이 함수를 지난다.
    /// </summary>
    public void ShowWindowTab(int tab)
    {
        bool wantRelic = tab == UITabBar.RelicTab;

        // 이미 그 탭이 떠 있으면 토글로 닫는다. I를 두 번 누르면 닫히던 동작 유지.
        if (wantRelic ? isInventoryOpen : isSkillOpen)
        {
            if (wantRelic) ToggleInventory();
            else ToggleSkill();
            return;
        }

        if (wantRelic) ToggleInventory();
        else ToggleSkill();
    }

    /// <summary>
    /// PlayerInput의 Interact 액션을 그대로 읽는다. 키를 직접 박지 않아서
    /// 바인딩이 ↑에서 바뀌어도 따라간다.
    /// </summary>
    private bool InteractPressedThisFrame()
    {
        if (playerInput == null) playerInput = FindAnyObjectByType<PlayerInput>();
        if (playerInput == null || playerInput.actions == null) return false;

        InputAction interact = playerInput.actions.FindAction("Interact", false);
        return interact != null && interact.WasPressedThisFrame();
    }

    /// <summary>
    /// 창이 떠 있는 동안 플레이어 조작을 막는다.
    ///
    /// 막지 않으면 Q로 탭을 넘길 때 각성이 같이 나간다.
    /// 창을 열면 조작이 멈춰야 한다는 건 기획에서도 정해진 사항이다.
    /// PlayerInput의 "Player" 액션맵만 끄므로 UI 입력은 그대로 살아 있다.
    /// </summary>
    /// <summary>창 밖에서 뜨는 것(획득 알림창 등)이 열리고 닫힐 때 조작 잠금을 다시 맞춘다.</summary>
    public void RefreshInputBlock() => RefreshPlayerControl();

    private void RefreshPlayerControl()
    {
        if (playerInput == null) playerInput = FindAnyObjectByType<PlayerInput>();

        if (playerInput == null)
        {
            Debug.LogWarning("[UI] 씬에서 PlayerInput을 찾지 못했습니다. 창을 열어도 조작이 안 막힙니다.");
            return;
        }

        if (playerInput.actions == null)
        {
            Debug.LogWarning("[UI] PlayerInput에 Actions 에셋이 없습니다. 조작을 막을 수 없습니다.");
            return;
        }

        InputActionMap map = playerInput.actions.FindActionMap("Player", false);

        if (map == null)
        {
            Debug.LogWarning("[UI] Actions 에셋에 \"Player\" 액션맵이 없습니다. " +
                             "이름이 바뀌었다면 UIManager도 같이 고쳐야 합니다.");
            return;
        }

        // 창이 하나도 없을 때만 켠다. 어떤 경로로 닫혔든 여기서 되살아난다.
        if (IsAnyWindowOpen) map.Disable();
        else map.Enable();
    }

    public void ToggleInventory() => ToggleInventory(true);

    private void ToggleInventory(bool playSound)
    {
        // 여는 것만 막는다. 이미 열려 있으면 언제든 닫을 수 있어야 한다.
        if (!isInventoryOpen && isPaused) return;
        if (!isInventoryOpen && BossRushSession.Instance != null
            && (relicInventoryPanel == null || !CanOpenBossRushWindow())) return;

        // 12.15: 씬에 유물창이 없으면(UI_Root의 Popup_Canvas가 빠진 씬) 열린 걸로 치지 않는다.
        // 열린 걸로 치면 화면엔 아무것도 없는데 조작만 막혀 캐릭터가 멈춘다.
        if (!isInventoryOpen && relicInventoryPanel == null && inventoryPanel == null)
        {
            Debug.LogWarning("[UI] 이 씬에 유물창이 없습니다. UI_Root 안의 Popup_Canvas가 빠졌는지 확인하세요.");
            return;
        }

        // 창이 뜨면 맵은 내린다. (겹침 규칙 (2))
        SetMapVisible(false);

        // 스킬 창과는 한 번에 하나만 뜬다.
        bool switchingTab = !isInventoryOpen && isSkillOpen;
        if (switchingTab) ToggleSkill(false);

        isInventoryOpen = !isInventoryOpen;
        Debug.Log($"[UI] Inventory: {(isInventoryOpen ? "Open" : "Close")}");

        if (relicInventoryPanel != null)
            relicInventoryPanel.SetVisible(isInventoryOpen);
        else if (inventoryPanel != null)
            inventoryPanel.SetVisible(isInventoryOpen);

        SyncBossRushWindowTime();
        RefreshPlayerControl();
        if (playSound)
            GameAudio.Play(switchingTab ? GameSound.UITabChange
                : isInventoryOpen ? GameSound.WindowOpen : GameSound.WindowClose);
    }

    /// <summary>
    /// 스킬 창. 유물창과 같은 창의 두 탭이라 한 번에 하나만 뜬다.
    /// 여는 쪽은 ShowWindowTab을 거치고, 여기는 실제로 켜고 끄는 일만 한다.
    /// </summary>
    public void ToggleSkill() => ToggleSkill(true);

    private void ToggleSkill(bool playSound)
    {
        // 여는 것만 막는다. 이미 열려 있으면 언제든 닫을 수 있어야 한다.
        if (!isSkillOpen && isPaused) return;
        if (!isSkillOpen && BossRushSession.Instance != null
            && (skillPanel == null || !CanOpenBossRushWindow())) return;

        // 12.15: 스킬창이 없는 씬에서 열린 걸로 치면 조작만 막힌다. 유물창과 같은 이유.
        if (!isSkillOpen && skillPanel == null)
        {
            Debug.LogWarning("[UI] 이 씬에 스킬창이 없습니다. UI_Root 안의 Popup_Canvas가 빠졌는지 확인하세요.");
            return;
        }

        SetMapVisible(false);

        // 인벤토리가 떠 있으면 먼저 닫는다.
        bool switchingTab = !isSkillOpen && isInventoryOpen;
        if (switchingTab) ToggleInventory(false);

        isSkillOpen = !isSkillOpen;
        Debug.Log($"[UI] Skill: {(isSkillOpen ? "Open" : "Close")}");

        if (skillPanel != null) skillPanel.SetVisible(isSkillOpen);

        SyncBossRushWindowTime();
        RefreshPlayerControl();
        if (playSound)
            GameAudio.Play(switchingTab ? GameSound.UITabChange
                : isSkillOpen ? GameSound.WindowOpen : GameSound.WindowClose);
    }

    public void ToggleMap()
    {
        SetMapVisible(!isMapOpen);
    }

    private static bool CanOpenBossRushWindow()
    {
        BossRushSession run = BossRushSession.Instance;
        return run.Player != null && run.Player.Health != null && !run.Player.Health.IsDead
            && run.Progress.Phase != BossRushPhase.Completed && run.Progress.Phase != BossRushPhase.Failed
            && !SceneFader.IsPlayerControlBlocked && !BossRushRewardPanel.IsOpen;
    }

    private void SyncBossRushWindowTime()
    {
        if (BossRushSession.Instance != null && (isInventoryOpen || isSkillOpen))
        {
            timeScaleBeforeBossRushWindow ??= Time.timeScale;
            Time.timeScale = 0f;
        }
        else RestoreBossRushWindowTime();
    }

    private void RestoreBossRushWindowTime()
    {
        if (!timeScaleBeforeBossRushWindow.HasValue) return;
        Time.timeScale = timeScaleBeforeBossRushWindow.Value;
        timeScaleBeforeBossRushWindow = null;
    }

    /// <summary>
    /// 맵을 켜고 끈다.
    ///
    /// 맵은 탭을 누르고 있는 동안만 뜨는 오버레이라 창과 겹칠 수 있다.
    /// 규칙은 두 개뿐이다.
    ///   (1) 창이 떠 있으면 켜지 않는다  - 여기서
    ///   (2) 창이 열리면 내린다          - ToggleInventory / TogglePause에서
    /// 끄는 쪽은 아무 조건도 보지 않는다. 손을 떼면 무조건 내려가야
    /// 맵이 켜진 채 남는 상태가 생기지 않는다.
    /// </summary>
    public void SetMapVisible(bool visible)
    {
        if (visible && IsAnyWindowOpen) return;
        if (isMapOpen == visible) return;

        isMapOpen = visible;
        Debug.Log($"[UI] Map: {(isMapOpen ? "Open" : "Close")}");

        if (mapPanel != null) mapPanel.SetVisible(isMapOpen);
        GameAudio.Play(isMapOpen ? GameSound.WindowOpen : GameSound.WindowClose);
    }

    public void TogglePause()
    {
        if (pausePanel == null) return;
        // 시작 연출 중에는 Esc가 "건너뛰기"다. 일시정지창을 열지 않는다.
        if (!isPaused && IntroCutscene.IsPlaying) return;

        SetMapVisible(false);

        isPaused = !isPaused;
        Time.timeScale = isPaused ? 0f : 1f;
        Debug.Log($"[UI] Pause: {isPaused}");
        pausePanel.SetVisible(isPaused);

        RefreshPlayerControl();
        GameAudio.Play(isPaused ? GameSound.WindowOpen : GameSound.WindowClose);
    }


    public void ShowGameOver()
    {
        Time.timeScale = 0f;
        Debug.Log("[UI] Game Over");
        gameOverPanel.SetVisible(true);
        // [PLAYER_HOOK] 플레이어 사망 처리
    }

    //가이드
    
    public void ShowControlGuide()
    {
        pausePanel.SetVisible(false);      // 일시정지 끄기
        ControlGuideView.Open(null);       // 조작법 켜기 (10.31: 타이틀 가이드와 같은 새 화면)
    }

    /// <summary>조작법을 닫고 일시정지로 돌아간다 (Esc·돌아가기 버튼).</summary>
    public void CloseControlGuide()
    {
        ControlGuideView.CloseCurrent();
        ShowPause();
    }
    //되돌아가기
    public void ShowPause()
    {
        pausePanel.SetVisible(true);
    }
}
