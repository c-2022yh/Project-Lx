using System;
using System.Collections;
using System.Collections.Generic;
using ProjectLx.PlayerRuntime;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>Scene configuration creates an independent persistent run session.</summary>
public sealed class BossRushSession : MonoBehaviour
{
    public const string FirstSceneName = "BossRush_Shinmok";

    [Serializable]
    private sealed class Stage
    {
        public string sceneName;
        [Tooltip("Fallback Body relic pool for the next stage when its chest has no assigned pool.")]
        public RelicData[] rewards;
    }

    [SerializeField] private RelicData[] classes;
    [SerializeField] private Stage[] stages =
    {
        new Stage { sceneName = FirstSceneName },
        new Stage { sceneName = "BossRush_GaksiFox" },
        new Stage { sceneName = "BossRush_Seorin" }
    };
    [SerializeField, Min(0f)] private float respawnDelay = 1f;
    [SerializeField, Min(0)] private int retryCount = 2;
    [SerializeField] private bool unlimitedRetries = true;
    public static BossRushSession Instance { get; private set; }
    public BossRushProgress Progress { get; private set; }
    public RelicData SelectedClass { get; private set; }
    public IReadOnlyList<RelicData> SupportRelics => earnedRewards.AsReadOnly();
    public PlayerActor Player { get; private set; }
    public event Action OnChanged;
    private readonly List<RelicData> earnedRewards = new();
    private BossRushLoadout loadout;
    private BossRushArena arena;
    private Vector3 respawnPosition;
    private bool changing;
    private bool respawning;
    private bool runtimeInstance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Instance = null;

    public static bool StartFromTitle()
    {
        if (SceneFader.IsTransitioning || GameSession.HasSlot) return false;
        if (!Application.CanStreamedLevelBeLoaded(FirstSceneName))
        {
            Debug.LogError($"[BossRush] Add scene '{FirstSceneName}' to the active Build Profile.");
            return false;
        }
        Time.timeScale = 1f;
        SceneFader.LoadScene(FirstSceneName);
        return true;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        if (stages == null || stages.Length == 0 || GameSession.HasSlot)
        {
            Debug.LogError("[BossRush] Start without a campaign slot and assign at least one stage.", this);
            enabled = false;
            return;
        }
        foreach (Stage stage in stages)
        {
            if (stage != null && !string.IsNullOrWhiteSpace(stage.sceneName)
                && stage.sceneName != GameFlow.TitleSceneName) continue;
            Debug.LogError("[BossRush] Every stage needs a non-title scene name.", this);
            enabled = false;
            return;
        }
        if (!runtimeInstance)
        {
            // Persist only session state, even when this component shares the map hierarchy.
            GameObject host = new GameObject("BossRushSession_Runtime");
            host.SetActive(false);
            BossRushSession runtime = host.AddComponent<BossRushSession>();
            runtime.classes = classes;
            runtime.stages = stages;
            runtime.respawnDelay = respawnDelay;
            runtime.retryCount = retryCount;
            runtime.unlimitedRetries = unlimitedRetries;
            runtime.runtimeInstance = true;
            host.SetActive(true);
            enabled = false;
            Destroy(this);
            return;
        }
        Instance = this;
        Progress = new BossRushProgress(stages.Length, Mathf.Max(0, retryCount), unlimitedRetries);
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        if (Player != null && Player.Health != null) Player.Health.OnDied -= HandlePlayerDied;
        if (Instance != this) return;
        Instance = null;
        if (Player != null) Destroy(Player.gameObject);
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        if (scene.name == GameFlow.TitleSceneName) { Destroy(gameObject); return; }
        if (Progress.Phase == BossRushPhase.Loading && scene.name != stages[Progress.StageIndex].sceneName)
            Debug.LogError("[BossRush] Unexpected scene. Use BossRushPortal for travel.", this);
    }

    internal bool BindMap(PlayerActor prefab, Transform spawn, BossRushArena nextArena)
    {
        if (nextArena == null)
        {
            Debug.LogError("[BossRush] Assign Arena on BossRushMap.", this);
            return false;
        }
        // Multiple map binders may reference the same encounter in a copied test scene.
        if (arena == nextArena && Player != null) return true;
        if (arena != null)
        {
            Debug.LogError($"[BossRush] Two different arenas are being registered. Already bound '{arena.name}', requested '{nextArena.name}'. Keep one BossRushMap and one encounter per scene.", nextArena);
            return false;
        }
        if (nextArena.gameObject.scene.name != stages[Progress.StageIndex].sceneName)
        {
            Debug.LogError($"[BossRush] Stage scene mismatch. Expected '{stages[Progress.StageIndex].sceneName}', got '{nextArena.gameObject.scene.name}'. Match Stages to the actual scene names.", this);
            return false;
        }
        if (changing || GameSession.HasSlot
            || (Progress.Phase != BossRushPhase.ChoosingClass && Progress.Phase != BossRushPhase.Loading))
        {
            Debug.LogError($"[BossRush] Cannot bind map. Phase={Progress.Phase}, ArenaAlreadyBound={arena != null}, CampaignSlot={GameSession.HasSlot}.", this);
            return false;
        }
        if (Player == null)
        {
            Player = FindFirstObjectByType<PlayerActor>();
            if (Player == null && prefab == null)
            {
                Debug.LogError("[BossRush] No player found. Keep the test map's player spawner or assign Player Prefab.", this);
                return false;
            }
            if (Player == null)
                Player = Instantiate(prefab, spawn != null ? spawn.position : Vector3.zero,
                    spawn != null ? spawn.rotation : Quaternion.identity);
            Player.transform.SetParent(null);
            DontDestroyOnLoad(Player.gameObject);
            if (Player.Respawn != null) Player.Respawn.enabled = false;
            if (Player.Health == null)
            {
                Debug.LogError("[BossRush] Player has no health service.", Player);
                Player = null;
                return false;
            }
            Player.Health.OnDied += HandlePlayerDied;
            loadout = Player.GetComponent<BossRushLoadout>();
            if (loadout == null) loadout = Player.gameObject.AddComponent<BossRushLoadout>();
        }
        arena = nextArena;
        respawnPosition = spawn != null ? spawn.position : Player.transform.position;
        PlacePlayer();
        if (Progress.Phase == BossRushPhase.Loading)
        {
            if (Player.Health.IsDead) RestorePlayer();
            ResetSkillCooldowns();
            Progress.Arrive();
        }
        OnChanged?.Invoke();
        return true;
    }

    private void PlacePlayer()
    {
        Player.transform.position = respawnPosition;
        if (Player.rb != null)
        {
            Player.rb.position = respawnPosition;
            Player.rb.linearVelocity = Vector2.zero;
        }
        Player.moveInput = Vector2.zero;
        Player.ClearBufferedActionInputs();
    }

    internal bool OpenClassChoices(PlayerActor player, RelicData[] pool = null, Action onClaimed = null)
    {
        if (!CanOpenChoices(player, BossRushPhase.ChoosingClass)) return false;
        if (pool == null || pool.Length == 0) pool = classes ?? Array.Empty<RelicData>();
        List<RelicData> choices = new();
        foreach (RelicData relic in pool)
        {
            if (relic != null && relic.IsClassRelic && !choices.Contains(relic)) choices.Add(relic);
        }
        if (choices.Count == 0)
        {
            Debug.LogError("[BossRush] Assign at least one class relic to Classes.", this);
            return false;
        }
        RelicSelectionPanelUI panel = FindFirstObjectByType<RelicSelectionPanelUI>(FindObjectsInactive.Include);
        PlayerRelicManager manager = player.GetComponent<PlayerRelicManager>();
        if (panel == null || manager == null)
        {
            Debug.LogError("[BossRush] Connect the existing RelicSelectionPanelUI and player relic manager.", this);
            return false;
        }
        return panel.OpenClassSelection(choices.ToArray(), manager, () =>
        {
            ConfirmChestReward(player, pool, true);
            onClaimed?.Invoke();
        });
    }

    public bool SelectClass(RelicData relic, PlayerActor player)
        => SelectClass(relic, player, classes ?? Array.Empty<RelicData>());

    private bool SelectClass(RelicData relic, PlayerActor player, RelicData[] pool)
    {
        if (SelectedClass != null || changing || loadout == null || Progress.Phase != BossRushPhase.ChoosingClass
            || player != Player || !CanChangeLoadout() || relic == null || !relic.IsClassRelic
            || Array.IndexOf(pool, relic) < 0) return false;
        changing = true;
        try
        {
            if (!loadout.Apply(relic, Player)) return false;
            SelectedClass = relic;
            if (Player.Energy != null && !Player.Energy.HasOrb) Player.Energy.AcquireOrb();
            Player.ClassSkills.RefillAfterSelection();
            Progress.ConfirmClass();
            arena.SetPreparationLocked(false);
            OnChanged?.Invoke();
            return true;
        }
        finally { changing = false; }
    }

    private bool CanChangeLoadout() => Player != null && Player.Health != null && !Player.Health.IsDead
        && (Player.Skill == null || !Player.Skill.IsUsingSkill)
        && (Player.ActionState == null || Player.ActionState.isNormal);

    internal bool CanOpenChoices(PlayerActor player, BossRushPhase phase) => player == Player && arena != null
        && !changing && !respawning && Progress.Phase == phase && CanChangeLoadout()
        && !BossRushRewardPanel.IsOpen && !SceneFader.IsPlayerControlBlocked;

    internal bool BeginFight(BossRushArena source) => source == arena && !respawning && Player != null
        && !Player.Health.IsDead && !SceneFader.IsPlayerControlBlocked && !BossRushRewardPanel.IsOpen
        && !RelicSelectionPanelUI.BlocksInput && !AcquirePopup.IsOpen
        && Progress.BeginFight();

    public bool CanFight(BossRushArena source) => source == arena && !respawning && Player != null
        && !Player.Health.IsDead && Progress.Phase == BossRushPhase.Fighting
        && !SceneFader.IsPlayerControlBlocked;

    internal void BossCleared(BossRushArena source)
    {
        if (!CanFight(source) || !Progress.ClearBoss()) return;
        Player.Health.FullHeal();
        if (Progress.Phase == BossRushPhase.Completed)
        {
            StopPlayer();
            BossEnding.Play();
        }
        else if (EnterNextBoss(afterVictory: true)) return;
        OnChanged?.Invoke();
    }

    private RelicData[] PendingRewards => stages[Progress.StageIndex - 1].rewards ?? Array.Empty<RelicData>();

    internal bool OpenRewards(PlayerActor player, RelicData[] pool = null, Action onClaimed = null)
    {
        if (!CanOpenChoices(player, BossRushPhase.ChoosingReward)) return false;
        if (pool == null || pool.Length == 0) pool = PendingRewards;
        List<RelicData> eligible = new();
        foreach (RelicData reward in pool)
        {
            if (reward == null || reward.Category != RelicCategory.Body || reward.IsClassRelic
                || earnedRewards.Contains(reward) || eligible.Contains(reward)) continue;
            eligible.Add(reward);
        }
        if (eligible.Count == 0)
        {
            Debug.LogError("[BossRush] Assign at least one Body relic the player has not already earned.", this);
            return false;
        }
        RelicSelectionPanelUI panel = FindFirstObjectByType<RelicSelectionPanelUI>(FindObjectsInactive.Include);
        PlayerRelicManager manager = player.GetComponent<PlayerRelicManager>();
        if (panel == null || manager == null)
        {
            Debug.LogError("[BossRush] Connect the existing RelicSelectionPanelUI and player relic manager.", this);
            return false;
        }
        return panel.OpenSupportSelection(eligible.ToArray(), manager, () =>
        {
            ConfirmChestReward(player, pool, false);
            onClaimed?.Invoke();
        });
    }

    internal void ConfirmChestReward(PlayerActor player, RelicData[] pool, bool classReward)
    {
        if (player != Player || pool == null) return;
        PlayerRelicManager manager = player.GetComponent<PlayerRelicManager>();
        if (manager == null) return;
        foreach (RelicData relic in pool)
        {
            if (relic == null || !manager.IsRelicEquipped(relic)) continue;
            bool confirmed = classReward ? SelectClass(relic, player, pool)
                : !earnedRewards.Contains(relic) && SelectReward(relic, pool);
            if (confirmed) return;
        }
    }

    private bool SelectReward(RelicData relic, RelicData[] pool)
    {
        if (changing || !CanChangeLoadout() || Progress.Phase != BossRushPhase.ChoosingReward || relic == null
            || relic.Category != RelicCategory.Body || relic.IsClassRelic || earnedRewards.Contains(relic)
            || Array.IndexOf(pool, relic) < 0) return false;
        changing = true;
        try
        {
            if (!loadout.Apply(relic, Player)) return false;
            earnedRewards.Add(relic);
            Progress.ResolveReward();
            arena.SetPreparationLocked(false);
            OnChanged?.Invoke();
            return true;
        }
        finally { changing = false; }
    }

    public bool EnterNextBoss() => EnterNextBoss(afterVictory: false);

    private bool EnterNextBoss(bool afterVictory)
    {
        if (changing || respawning || (!afterVictory && !CanChangeLoadout()) || Progress.Phase != BossRushPhase.StageCleared
            || SceneFader.IsPlayerControlBlocked || BossRushRewardPanel.IsOpen) return false;
        Stage next = stages[Progress.StageIndex + 1];
        if (!Application.CanStreamedLevelBeLoaded(next.sceneName))
        {
            Debug.LogError($"[BossRush] Add scene '{next.sceneName}' to the active Build Profile.", this);
            return false;
        }
        if (!Progress.EnterNextStage()) return false;
        arena = null;
        Time.timeScale = 1f;
        SceneFader.LoadScene(next.sceneName);
        OnChanged?.Invoke();
        return true;
    }

    private void HandlePlayerDied()
    {
        if (respawning || Progress.Phase == BossRushPhase.Loading
            || Progress.Phase == BossRushPhase.Completed || Progress.Phase == BossRushPhase.Failed) return;
        if (Progress.RegisterDeath())
        {
            OnChanged?.Invoke();
            if (Progress.Phase == BossRushPhase.Failed)
            {
                if (arena != null) arena.ResetFight();
                StopPlayer();
                if (Player.HitReaction != null) Player.HitReaction.ResetReaction();
                if (Player.ActionState != null) Player.ActionState.EnterDead();
                if (Player.Animation != null) Player.Animation.PlayDeath();
                return;
            }
        }
        StartCoroutine(Respawn());
    }

    private void ResetSkillCooldowns()
    {
        if (Player.Skill == null) return;
        for (int i = 0; i < Player.Skill.EquippedSkills.Count; i++) Player.Skill.ResetCooldown(i);
    }

    private void StopPlayer()
    {
        if (Player.Attack != null) Player.Attack.CancelCurrentAttack();
        if (Player.Skill != null) Player.Skill.CancelCurrentSkill();
        if (Player.Awakening != null) Player.Awakening.EndAwakening();
        PlayerInput input = Player.GetComponent<PlayerInput>();
        if (input != null) input.enabled = false;
        Player.moveInput = Vector2.zero;
        Player.ClearBufferedActionInputs();
        Player.SetPhysicsFreeze(true);
    }

    private IEnumerator Respawn()
    {
        respawning = true;
        HitStop.Cancel();
        if (arena != null) arena.ResetFight();
        if (Player.Awakening != null) Player.Awakening.EndAwakening();
        if (Player.Attack != null) Player.Attack.CancelCurrentAttack();
        if (Player.Skill != null) Player.Skill.CancelCurrentSkill();
        if (Player.HitReaction != null) Player.HitReaction.ResetReaction();
        if (Player.ActionState != null) Player.ActionState.EnterDead();
        if (Player.Animation != null) Player.Animation.PlayDeath();
        Player.SetPhysicsFreeze(true);
        yield return new WaitForSecondsRealtime(respawnDelay);
        if (Player == null) yield break;
        PlacePlayer();
        RestorePlayer();
        ResetSkillCooldowns();
        respawning = false;
        Progress.ResumeFight();
        OnChanged?.Invoke();
    }

    private void RestorePlayer()
    {
        Player.Health.RestoreHealthOnRespawn();
        Player.ClassSkills.RefillAfterRetry();
        if (Player.ActionState != null) Player.ActionState.RespawnToNormal();
        if (Player.Animation != null) Player.Animation.ResetOnRespawn();
        Player.SetPhysicsFreeze(false);
        if (Player.HitReaction != null) Player.HitReaction.StartRespawnInvincible();
    }
}
