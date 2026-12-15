using System;
using System.Collections;
using System.Collections.Generic;
using ProjectLx.PlayerRuntime;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>Separate, in-memory boss run. Place on a root object in the starting map.</summary>
public sealed class BossRushSession : MonoBehaviour
{
    [Serializable]
    private sealed class Stage
    {
        public string sceneName;
        [Tooltip("Body relics offered in the next stage's preparation room. Provide at least three eligible rewards for non-final stages.")]
        public RelicData[] rewards;
    }

    [SerializeField] private RelicData[] classes;
    [SerializeField] private Stage[] stages;
    [SerializeField, Min(0f)] private float respawnDelay = 1f;
    [SerializeField, Min(0)] private int retryCount = 2;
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

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Instance = null;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        if (transform.parent != null || stages == null || stages.Length == 0 || GameSession.HasSlot)
        {
            Debug.LogError("[BossRush] Start from a separate map without a campaign slot. Use a root session object with at least one stage.", this);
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
        Instance = this;
        Progress = new BossRushProgress(stages.Length, Mathf.Max(0, retryCount));
        gameObject.AddComponent<BossRushRunUI>();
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
        if (changing || prefab == null || spawn == null || nextArena == null || arena != null || GameSession.HasSlot
            || (Progress.Phase != BossRushPhase.ChoosingClass && Progress.Phase != BossRushPhase.Loading)
            || nextArena.gameObject.scene.name != stages[Progress.StageIndex].sceneName) return false;
        if (prefab.GetComponent<PlayerRelicManager>() != null)
        {
            Debug.LogError("[BossRush] Use a copied player prefab without PlayerRelicManager; this run has a fixed loadout.", prefab);
            return false;
        }
        if (Player == null)
        {
            if (FindFirstObjectByType<PlayerActor>() != null)
            {
                Debug.LogError("[BossRush] Remove scene players and campaign spawners from the dedicated run map.", this);
                return false;
            }
            Player = Instantiate(prefab, spawn.position, spawn.rotation);
            DontDestroyOnLoad(Player.gameObject);
            if (Player.Respawn != null) Player.Respawn.enabled = false;
            if (Player.Health == null)
            {
                Destroy(Player.gameObject);
                Player = null;
                return false;
            }
            Player.Health.OnDied += HandlePlayerDied;
            loadout = Player.gameObject.AddComponent<BossRushLoadout>();
        }
        arena = nextArena;
        respawnPosition = spawn.position;
        PlacePlayer();
        if (Progress.Phase == BossRushPhase.Loading)
        {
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

    internal bool OpenClassChoices(PlayerActor player)
    {
        if (!CanOpenChoices(player, BossRushPhase.ChoosingClass)) return false;
        List<RelicData> choices = new();
        foreach (RelicData relic in classes ?? Array.Empty<RelicData>())
        {
            if (relic != null && relic.IsClassRelic && !choices.Contains(relic)) choices.Add(relic);
        }
        if (choices.Count == 0)
        {
            Debug.LogError("[BossRush] Assign at least one class relic to Classes.", this);
            return false;
        }
        return BossRushRewardPanel.Show(choices, player, "클래스 유물 선택", relic => SelectClass(relic, player));
    }

    public bool SelectClass(RelicData relic, PlayerActor player)
    {
        if (SelectedClass != null || changing || loadout == null || Progress.Phase != BossRushPhase.ChoosingClass
            || player != Player || !CanChangeLoadout() || relic == null || !relic.IsClassRelic
            || Array.IndexOf(classes ?? Array.Empty<RelicData>(), relic) < 0) return false;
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
        && Progress.BeginFight();

    public bool CanFight(BossRushArena source) => source == arena && !respawning && Player != null
        && !Player.Health.IsDead && Progress.Phase == BossRushPhase.Fighting
        && !SceneFader.IsPlayerControlBlocked;

    internal void BossCleared(BossRushArena source)
    {
        if (!CanFight(source) || !Progress.ClearBoss()) return;
        Player.Health.FullHeal();
        if (Progress.Phase == BossRushPhase.Completed) StopPlayer();
        OnChanged?.Invoke();
    }

    private RelicData[] PendingRewards => stages[Progress.StageIndex - 1].rewards ?? Array.Empty<RelicData>();

    internal bool OpenRewards(PlayerActor player)
    {
        if (!CanOpenChoices(player, BossRushPhase.ChoosingReward)) return false;
        List<RelicData> eligible = new();
        foreach (RelicData reward in PendingRewards)
        {
            if (reward == null || reward.Category != RelicCategory.Body || reward.IsClassRelic
                || earnedRewards.Contains(reward) || eligible.Contains(reward)) continue;
            eligible.Add(reward);
        }
        if (eligible.Count < 3)
        {
            Debug.LogError("[BossRush] A non-final stage needs at least three eligible Body rewards. Include enough alternatives for previously earned rewards.", this);
            return false;
        }
        return BossRushRewardPanel.Show(eligible, player, "보조 유물 선택", SelectReward, randomThree: true);
    }

    private bool SelectReward(RelicData relic)
    {
        if (changing || !CanChangeLoadout() || Progress.Phase != BossRushPhase.ChoosingReward || relic == null
            || relic.Category != RelicCategory.Body || relic.IsClassRelic || earnedRewards.Contains(relic)
            || Array.IndexOf(PendingRewards, relic) < 0) return false;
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

    public bool EnterNextBoss()
    {
        if (changing || respawning || !CanChangeLoadout() || Progress.Phase != BossRushPhase.StageCleared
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
        if (respawning || Progress.Phase == BossRushPhase.Completed || Progress.Phase == BossRushPhase.Failed) return;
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
        Player.Health.RestoreHealthOnRespawn();
        Player.ClassSkills.RefillAfterRetry();
        ResetSkillCooldowns();
        if (Player.ActionState != null) Player.ActionState.RespawnToNormal();
        if (Player.Animation != null) Player.Animation.ResetOnRespawn();
        Player.SetPhysicsFreeze(false);
        if (Player.HitReaction != null) Player.HitReaction.StartRespawnInvincible();
        respawning = false;
        Progress.ResumeFight();
        OnChanged?.Invoke();
    }
}
