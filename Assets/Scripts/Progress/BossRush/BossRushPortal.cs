using ProjectLx.PlayerRuntime;
using UnityEngine;

/// <summary>Use instead of ScenePortal at the starting map and each arena exit.</summary>
[RequireComponent(typeof(Collider2D))]
public sealed class BossRushPortal : MonoBehaviour, IInteractable
{
    private PlayerActor nearbyPlayer;
    public string InteractionText
    {
        get
        {
            BossRushSession session = BossRushSession.Instance;
            if (session == null || session.Progress == null) return "보스 러시 준비 필요";
            return session.Progress.Phase switch
            {
                BossRushPhase.ChoosingClass => "클래스를 먼저 선택하세요",
                BossRushPhase.ChoosingReward => "보상 선택",
                BossRushPhase.Ready => "다음 보스 입장",
                BossRushPhase.Completed => "완주 · 타이틀로",
                BossRushPhase.Failed => "도전 종료 · 타이틀로",
                _ => "보스 처치 후 이용 가능"
            };
        }
    }

    private void Reset() => GetComponent<Collider2D>().isTrigger = true;

    public void Interact(PlayerActor player)
    {
        if (player == null || !isActiveAndEnabled || SceneFader.IsPlayerControlBlocked
            || BossRushRewardPanel.IsOpen) return;
        BossRushSession session = BossRushSession.Instance;
        if (session == null) return;
        if (session.Progress.Phase == BossRushPhase.Completed || session.Progress.Phase == BossRushPhase.Failed) GameFlow.GoToTitle();
        else if (session.Progress.Phase == BossRushPhase.ChoosingReward) session.OpenRewards();
        else session.EnterNextBoss();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        PlayerActor player = other.GetComponentInParent<PlayerActor>();
        if (player == null) return;
        nearbyPlayer = player;
        player.SetInteractable(this);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.GetComponentInParent<PlayerActor>() == nearbyPlayer) ClearPlayer();
    }

    private void OnDisable() => ClearPlayer();
    private void ClearPlayer()
    {
        if (nearbyPlayer != null) nearbyPlayer.ClearInteractable(this);
        nearbyPlayer = null;
    }
}
