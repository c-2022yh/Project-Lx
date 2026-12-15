using ProjectLx.PlayerRuntime;
using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public sealed class BossRushRelicChest : MonoBehaviour
{
    private enum RewardKind { Class, Support }

    [SerializeField] private RewardKind kind;
    private BossRushSession openedSession;
    private bool attempted;

    private BossRushPhase SelectionPhase => kind == RewardKind.Class
        ? BossRushPhase.ChoosingClass : BossRushPhase.ChoosingReward;

    private void Reset() => GetComponent<Collider2D>().isTrigger = true;

    private void OnTriggerStay2D(Collider2D other)
    {
        if (attempted || openedSession != null) return;
        BossRushSession session = BossRushSession.Instance;
        PlayerActor player = other.GetComponentInParent<PlayerActor>();
        if (session == null || !session.CanOpenChoices(player, SelectionPhase)) return;

        attempted = true;
        bool opened = kind == RewardKind.Class ? session.OpenClassChoices(player) : session.OpenRewards(player);
        if (!opened) return;
        openedSession = session;
        session.OnChanged += HandleProgressChanged;
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        BossRushSession session = BossRushSession.Instance;
        if (session != null && other.GetComponentInParent<PlayerActor>() == session.Player) attempted = false;
    }

    private void HandleProgressChanged()
    {
        if (openedSession.Progress.Phase == BossRushPhase.Ready) gameObject.SetActive(false);
    }

    private void OnDisable()
    {
        if (openedSession != null) openedSession.OnChanged -= HandleProgressChanged;
        openedSession = null;
        attempted = false;
    }
}
