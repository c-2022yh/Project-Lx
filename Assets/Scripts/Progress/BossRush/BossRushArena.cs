using System.Collections;
using ProjectLx.PlayerRuntime;
using UnityEngine;

/// <summary>Runs the encounter itself, or delegates combat and presentation to a BossRoom on the same object.</summary>
[RequireComponent(typeof(Collider2D))]
public sealed class BossRushArena : MonoBehaviour
{
    [SerializeField] private EnemyHealth bossPrefab;
    [SerializeField] private Transform bossSpawn;
    [SerializeField] private GameObject preparationGate;
    [SerializeField] private GameObject[] doors;
    [SerializeField] private GameObject exitGate;
    [SerializeField, Min(0f)] private float victoryDelay = 1f;
    private GameObject bossRoot;
    private EnemyHealth boss;
    private GolemBossController golem;
    private GaksiFoxBossController fox;
    private bool fighting;
    private bool cleared;
    private Coroutine victory;
    private bool configurationError;
    private BossRoom room;

    private void Reset() => GetComponent<Collider2D>().isTrigger = true;
    private void Awake()
    {
        room = GetComponent<BossRoom>();
        if (room == null) SetDoors(false);
        SetPreparationLocked(true);
        if (exitGate != null) exitGate.SetActive(true);
    }

    private void Start()
    {
        // 스토리에 복사한 보스방은 클래스 선택용 준비 문으로 막지 않는다.
        if (BossRushSession.Instance == null && room != null)
        {
            SetPreparationLocked(false);
            if (room.IsCleared && exitGate != null) exitGate.SetActive(false);
        }
    }
    private void OnTriggerEnter2D(Collider2D other) => TryStart(other);
    private void OnTriggerStay2D(Collider2D other) => TryStart(other);

    private void TryStart(Collider2D other)
    {
        BossRushSession session = BossRushSession.Instance;
        if (room != null || configurationError || fighting || cleared || session == null || session.Progress.Phase != BossRushPhase.Ready
            || other.GetComponentInParent<PlayerActor>() != session.Player) return;
        if (bossPrefab == null || bossSpawn == null)
        {
            Debug.LogError("[BossRush] Assign Boss Prefab and Boss Spawn.", this);
            configurationError = true;
            return;
        }
        if (!session.BeginFight(this)) return;
        bossRoot = new GameObject("BossRushEncounter");
        bossRoot.transform.SetParent(transform, false);
        bossRoot.SetActive(false);
        boss = Instantiate(bossPrefab, bossSpawn.position, bossSpawn.rotation, bossRoot.transform);
        boss.gameObject.SetActive(true);
        golem = boss.GetComponent<GolemBossController>();
        fox = boss.GetComponent<GaksiFoxBossController>();
        bossRoot.SetActive(true);
        Bounds bounds = GetComponent<Collider2D>().bounds;
        if (golem != null)
        {
            golem.ConfigureArena(bounds.min.x, bounds.max.x, bounds.min.y, bounds.max.y);
            golem.BeginEncounter(session.Player.Health);
        }
        if (fox != null) fox.BeginEncounter(bounds);
        fighting = true;
        ShadowSwapRuntime.CancelPlacementFor(session.Player);
        SetDoors(true);
    }

    private void Update()
    {
        BossRushSession session = BossRushSession.Instance;
        if (!fighting || session == null || !session.CanFight(this)) return;
        // Split golems keep the original body alive until every fragment is defeated.
        if (boss == null || !(golem != null ? golem.IsDefeated || boss.IsDead : boss.IsDead)) return;
        fighting = false;
        cleared = true;
        victory = StartCoroutine(FinishVictory());
    }

    private IEnumerator FinishVictory()
    {
        yield return new WaitForSecondsRealtime(victoryDelay);
        while (Time.timeScale == 0f || (fox != null && fox.IsPlayingDeath)) yield return null;
        SetDoors(false);
        if (exitGate != null) exitGate.SetActive(false);
        if (bossRoot != null) Destroy(bossRoot);
        victory = null;
        if (BossRushSession.Instance != null) BossRushSession.Instance.BossCleared(this);
    }

    public void ResetFight()
    {
        if (room != null)
        {
            room.ResetRushFight();
            return;
        }
        if (cleared && victory == null) return;
        if (victory != null) StopCoroutine(victory);
        victory = null;
        fighting = cleared = false;
        if (bossRoot != null)
        {
            bossRoot.SetActive(false);
            Destroy(bossRoot);
        }
        boss = null;
        golem = null;
        fox = null;
        SetDoors(false);
    }

    internal bool TryBeginRoomFight(PlayerActor player)
    {
        BossRushSession session = BossRushSession.Instance;
        return session != null && session.Player == player && session.BeginFight(this);
    }

    internal void CompleteRoomFight()
    {
        if (exitGate != null) exitGate.SetActive(false);
        BossRushSession.Instance?.BossCleared(this);
    }

    internal void SetPreparationLocked(bool locked)
    {
        if (preparationGate != null) preparationGate.SetActive(locked);
    }

    private void SetDoors(bool closed)
    {
        if (doors == null) return;
        foreach (GameObject door in doors) if (door != null) door.SetActive(closed);
    }
}
