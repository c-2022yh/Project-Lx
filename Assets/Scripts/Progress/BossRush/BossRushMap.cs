using System.Collections;
using ProjectLx.PlayerRuntime;
using UnityEngine;

/// <summary>One per dedicated run map, instead of the campaign SceneSpawnManager.</summary>
/// <remarks>
/// Setup without modifying campaign assets:
/// 1. Copy the player prefab and remove PlayerRelicManager from the copy.
/// 2. Starting map: add BossRushSession, this map component, class pedestals and a BossRushPortal.
/// 3. Assign the session's Classes and ordered Stages; assign this map's Player Prefab/Player Spawn.
/// 4. Boss maps: add this component with Arena assigned, BossRushArena and an exit BossRushPortal.
/// 5. Arena: assign the existing enemy prefab, a boss spawn and optional door objects.
/// 6. Use trigger Collider2D components on arenas, class pedestals and portals.
/// 7. Add the new maps and Title to the active Build Profile and play the starting map.
/// Keep campaign SceneSpawnManager, BossRoom, relic inventory and GameOver UI out of these maps.
/// Rewards use existing Body relic effects, without campaign inventory cost limits. No disk save.
/// Non-final stages need at least three eligible rewards after excluding already earned relics.
/// Final victory opens the result screen without a reward. Retry Count defaults to two per run.
/// The session creates a temporary status/result UI; no campaign GameOver UI is required.
/// </remarks>
public sealed class BossRushMap : MonoBehaviour
{
    [SerializeField] private PlayerActor playerPrefab;
    [SerializeField] private Transform playerSpawn;
    [Tooltip("Leave empty on the class-selection map.")]
    [SerializeField] private BossRushArena arena;

    private IEnumerator Start()
    {
        yield return null;
        BossRushSession session = BossRushSession.Instance;
        if (session == null || !session.BindMap(playerPrefab, playerSpawn, arena))
            Debug.LogError("[BossRush] Map binding failed. Check the session, dedicated player prefab, spawn and arena.", this);
    }
}
