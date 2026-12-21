using ProjectLx.PlayerRuntime;
using UnityEngine;

/// <summary>스토리 각시여우의 Standalone Arena Size 안에 있는 플레이어만 전투 대상으로 삼는다.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(GaksiFoxBossController))]
[DefaultExecutionOrder(-50)]
public sealed class GaksiFoxStoryDetection : MonoBehaviour
{
    private readonly Collider2D[] hits = new Collider2D[32];
    private GaksiFoxBossController boss;
    private EnemyHealth health;
    private ContactFilter2D playerFilter;
    private Vector3 areaCenter;
    private IPlayerHealth target;
    private bool ownsEncounter;

    internal bool ControlsEncounter => isActiveAndEnabled
        && BossRushSession.Instance == null && !BossRushRoute.IsActive;

    private Bounds DetectionBounds
    {
        get
        {
            Vector2 size = boss.StandaloneArenaSize;
            return new Bounds(areaCenter,
                new Vector3(Mathf.Max(0.1f, size.x), Mathf.Max(0.1f, size.y), 0f));
        }
    }

    private void Awake()
    {
        boss = GetComponent<GaksiFoxBossController>();
        health = GetComponent<EnemyHealth>();
        areaCenter = transform.position;
        playerFilter = new ContactFilter2D { useTriggers = false };
        playerFilter.SetLayerMask(LayerMask.GetMask("Player"));
    }

    private void OnEnable()
    {
        target = null;
        ownsEncounter = false;
    }

    private void FixedUpdate()
    {
        if (!ControlsEncounter) return;
        if (!boss.isActiveAndEnabled || health.IsDead)
        {
            target = null;
            ownsEncounter = false;
            return;
        }

        Bounds bounds = DetectionBounds;
        int count = Physics2D.OverlapBox(bounds.center, bounds.size, 0f, playerFilter, hits);
        IPlayerHealth nextTarget = null;
        float nearest = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            PlayerActor actor = hits[i].GetComponentInParent<PlayerActor>();
            IPlayerHealth candidate = actor != null ? actor.Health : null;
            if (!PlayerServices.IsAlive(candidate) || !candidate.isActiveAndEnabled || candidate.IsDead) continue;
            if (candidate == target)
            {
                nextTarget = target;
                break;
            }
            float distance = ((Vector2)actor.transform.position - (Vector2)boss.transform.position).sqrMagnitude;
            if (distance >= nearest) continue;
            nearest = distance;
            nextTarget = candidate;
        }

        if (nextTarget == null)
        {
            ReleaseEncounter();
            return;
        }
        if (ownsEncounter && nextTarget == target) return;

        target = nextTarget;
        boss.BeginEncounter(bounds, target);
        ownsEncounter = true;
    }

    private void OnDisable() => ReleaseEncounter();

    private void ReleaseEncounter()
    {
        if (ownsEncounter && boss != null) boss.StopEncounter();
        ownsEncounter = false;
        target = null;
    }

    private void OnDrawGizmosSelected()
    {
        GaksiFoxBossController controller = GetComponent<GaksiFoxBossController>();
        if (controller == null) return;
        Vector3 center = Application.isPlaying ? areaCenter : transform.position;
        Vector2 size = controller.StandaloneArenaSize;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(center, new Vector3(Mathf.Max(0.1f, size.x), Mathf.Max(0.1f, size.y), 0f));
    }
}
