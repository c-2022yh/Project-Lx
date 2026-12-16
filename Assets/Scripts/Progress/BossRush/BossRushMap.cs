using System.Collections;
using ProjectLx.PlayerRuntime;
using Unity.Cinemachine;
using UnityEngine;

/// <summary>Binds the test map's player and boss room to the run session.</summary>
/// <remarks>
/// Reuses the existing player. Player Prefab is an optional fallback.
/// An unassigned spawn uses TestSpawnPoint in this scene, then the world origin.
/// Add BossRushArena to the copied BossRoom object to use its combat and presentation.
/// Use RelicChest ClassChoice in the first map and SupportChoice in later maps.
/// Place BossRushSession only in the first map and register all stages in the active Build Profile.
/// </remarks>
public sealed class BossRushMap : MonoBehaviour
{
    [SerializeField, Tooltip("Optional fallback. Reuses the player created by the test map when available.")]
    private PlayerActor playerPrefab;
    [SerializeField, Tooltip("Optional. Uses this scene's TestSpawnPoint when empty, then world position (0, 0, 0).")]
    private Transform playerSpawn;
    [SerializeField] private BossRushArena arena;
    [SerializeField] private CinemachineCamera followCamera;

    private IEnumerator Start()
    {
        yield return null;
        if (arena == null)
        {
            foreach (BossRushArena candidate in FindObjectsByType<BossRushArena>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (candidate.gameObject.scene == gameObject.scene)
                {
                    arena = candidate;
                    break;
                }
            }
        }
        if (playerSpawn == null)
        {
            foreach (Transform candidate in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (candidate.gameObject.scene == gameObject.scene && candidate.name == "TestSpawnPoint")
                {
                    playerSpawn = candidate;
                    break;
                }
            }
        }
        BossRushSession session = BossRushSession.Instance;
        if (session == null)
        {
            Debug.LogError("[BossRush] No active BossRushSession. Add it to a root object in the first stage and check its Console errors.", this);
            yield break;
        }
        if (!session.BindMap(playerPrefab, playerSpawn, arena))
        {
            Debug.LogError("[BossRush] Map binding failed. Check the preceding Console error.", this);
            yield break;
        }

        if (followCamera != null)
        {
            followCamera.Follow = session.Player.transform;
            followCamera.PreviousStateIsValid = false;
        }
    }
}
