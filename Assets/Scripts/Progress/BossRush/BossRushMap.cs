using System.Collections;
using ProjectLx.PlayerRuntime;
using UnityEngine;

/// <summary>One per dedicated run map, instead of the campaign SceneSpawnManager.</summary>
/// <remarks>
/// Setup without modifying campaign assets:
/// 1. Copy the player prefab and remove PlayerRelicManager from the copy.
/// 2. Put BossRushSession on a root object in the first stage. List each map in Stages, starting with this map.
/// 3. Assign Classes and the Body rewards from each non-final boss, which appear in the next stage.
/// 4. Every stage needs this map component, a player spawn, a BossRushArena and a BossRushRelicChest.
/// 5. Use a Class chest on the first stage and Support chests after that. Put them before the arena trigger.
/// 6. Add a BossRushPortal at each non-final exit. Use trigger Collider2D components for chests, arenas and portals.
/// 7. Add the new maps and Title to the active Build Profile and play the starting map.
/// Keep campaign SceneSpawnManager, BossRoom and GameOver UI out of these maps.
/// For the read-only loadout window, connect the existing RelicInventoryPanel to UIManager in each stage.
/// Rewards use existing Body relic effects, without campaign inventory cost limits. No disk save.
/// Non-final stages need at least three eligible rewards after excluding already earned relics.
/// Final victory opens the result screen without a reward. Retry Count defaults to two per run.
/// The session creates a temporary status/result UI; no campaign GameOver UI is required.
/// </remarks>
public sealed class BossRushMap : MonoBehaviour
{
    [SerializeField] private PlayerActor playerPrefab;
    [SerializeField] private Transform playerSpawn;
    [SerializeField] private BossRushArena arena;

    private IEnumerator Start()
    {
        yield return null;
        BossRushSession session = BossRushSession.Instance;
        if (session == null || !session.BindMap(playerPrefab, playerSpawn, arena))
            Debug.LogError("[BossRush] Map binding failed. Check the session, dedicated player prefab, spawn and arena.", this);
    }
}
