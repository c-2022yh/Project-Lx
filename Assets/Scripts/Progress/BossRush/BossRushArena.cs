using System.Collections;
using ProjectLx.PlayerRuntime;
using UnityEngine;

/// <summary>Independent arena. Do not also attach the campaign BossRoom.</summary>
[RequireComponent(typeof(Collider2D))]
public sealed class BossRushArena : MonoBehaviour
{
    [SerializeField] private EnemyHealth bossPrefab;
    [SerializeField] private Transform bossSpawn;
    [SerializeField] private GameObject[] doors;
    [SerializeField, Min(0f)] private float victoryDelay = 1f;
    private GameObject bossRoot;
    private EnemyHealth boss;
    private GolemBossController golem;
    private bool fighting;
    private bool cleared;
    private Coroutine victory;
    private bool configurationError;

    private void Reset() => GetComponent<Collider2D>().isTrigger = true;
    private void Awake() => SetDoors(false);
    private void OnTriggerEnter2D(Collider2D other) => TryStart(other);
    private void OnTriggerStay2D(Collider2D other) => TryStart(other);

    private void TryStart(Collider2D other)
    {
        BossRushSession session = BossRushSession.Instance;
        if (configurationError || fighting || cleared || session == null || !session.CanFight(this)
            || other.GetComponentInParent<PlayerActor>() != session.Player) return;
        if (bossPrefab == null || bossSpawn == null)
        {
            Debug.LogError("[BossRush] Assign Boss Prefab and Boss Spawn.", this);
            configurationError = true;
            return;
        }
        bossRoot = new GameObject("BossRushEncounter");
        bossRoot.transform.SetParent(transform, false);
        bossRoot.SetActive(false);
        boss = Instantiate(bossPrefab, bossSpawn.position, bossSpawn.rotation, bossRoot.transform);
        boss.gameObject.SetActive(true);
        golem = boss.GetComponent<GolemBossController>();
        bossRoot.SetActive(true);
        if (golem != null)
        {
            Bounds bounds = GetComponent<Collider2D>().bounds;
            golem.ConfigureArena(bounds.min.x, bounds.max.x, bounds.min.y, bounds.max.y);
            golem.BeginEncounter();
        }
        fighting = true;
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
        SetDoors(false);
        if (bossRoot != null) Destroy(bossRoot);
        victory = null;
        if (BossRushSession.Instance != null) BossRushSession.Instance.BossCleared(this);
    }

    public void ResetFight()
    {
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
        SetDoors(false);
    }

    private void SetDoors(bool closed)
    {
        if (doors == null) return;
        foreach (GameObject door in doors) if (door != null) door.SetActive(closed);
    }
}
