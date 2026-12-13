using UnityEngine;

public class ScreenFXController : MonoBehaviour
{
    [SerializeField] private GameObject awakeningEdgeFX;

    private global::ProjectLx.PlayerRuntime.IPlayerAwakening playerAwakening;
    private PlayerAwakeningVisual awakeningVisual;
    private global::ProjectLx.PlayerRuntime.IPlayerHealth health;

    private void Start()
    {
        if (awakeningEdgeFX != null)
            awakeningEdgeFX.SetActive(false);

        playerAwakening = global::ProjectLx.PlayerRuntime.PlayerServices.Find<global::ProjectLx.PlayerRuntime.IPlayerAwakening>();

        if (!global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(playerAwakening))
        {
            Debug.LogWarning("ScreenFXController: PlayerAwakening을 찾을 수 없습니다.", this);
            return;
        }

        awakeningVisual = playerAwakening.GetComponent<PlayerAwakeningVisual>();
        health = playerAwakening.GetPlayerService<global::ProjectLx.PlayerRuntime.IPlayerHealth>();

        playerAwakening.OnAwakeningStarted += ShowAwakening;
        playerAwakening.OnAwakeningEnded += HideAwakening;

        // 혹시 시작 시점부터 이미 각성 상태라면 동기화
        if (awakeningEdgeFX != null)
            RefreshEdge();
    }

    private void LateUpdate() => RefreshEdge();

    private void RefreshEdge()
    {
        if (awakeningEdgeFX == null) return;
        bool show = global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(playerAwakening) && (!global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(health) || !health.IsDead)
            && (awakeningVisual != null && awakeningVisual.UsesIntroSequence
                ? awakeningVisual.ShouldShowScreenEdge : playerAwakening.IsAwakened);
        if (awakeningEdgeFX.activeSelf != show) awakeningEdgeFX.SetActive(show);
    }

    private void OnDestroy()
    {
        if (!global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(playerAwakening)) return;

        playerAwakening.OnAwakeningStarted -= ShowAwakening;
        playerAwakening.OnAwakeningEnded -= HideAwakening;
    }

    private void ShowAwakening()
    {
        if (awakeningEdgeFX != null)
            awakeningEdgeFX.SetActive(true);
    }

    private void HideAwakening()
    {
        if (awakeningEdgeFX != null)
            awakeningEdgeFX.SetActive(false);
    }
}