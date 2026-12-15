using ProjectLx.PlayerRuntime;
using UnityEngine;

/// <summary>
/// (12.15부터 꺼 둠) 보스러시에서 대기실로 돌아가는 건 Esc가 한다 (BossRushRoute.TryEscapeToLobby).
/// 씬의 포탈 물체는 지우지 않고, 여기서 늘 꺼지게 했다. 다시 쓰려면 UseReturnPortal을 true로.
///
/// 스토리 맵 보스 아레나 안에 두는 "대기실로" 포탈. 보스러시 모드에서만 보이고, 스토리 모드에서는 통째로 꺼진다.
/// 상호작용(↑)하면 대기실로 돌아간다. 연속 도전 중이면 지금 보스를 깬 것으로 치고 다음 순번으로 넘긴다
/// (보스 싸움 장치가 아직 없어서 임시로. 보스가 생기면 보스를 깬 뒤에만 열리게 바꾼다).
/// 이 물체에 Trigger 콜라이더가 있어야 한다.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public sealed class BossRushReturnPortal : MonoBehaviour, IInteractable
{
    /// <summary>false면 보스러시에서도 포탈을 꺼 둔다 (Esc로 대기실에 간다).</summary>
    public static readonly bool UseReturnPortal = false;

    private PlayerActor nearbyPlayer;

    public string InteractionText
    {
        get
        {
            if (!BossRushRoute.IsRun) return "대기실로 돌아가기";
            return "대기실로 (연속 도전 다음 순서로)";
        }
    }

    private void Reset() => GetComponent<Collider2D>().isTrigger = true;

    private void Awake()
    {
        if (!UseReturnPortal || !BossRushRoute.IsActive) gameObject.SetActive(false);
    }

    public void Interact(PlayerActor player)
    {
        if (player == null || !isActiveAndEnabled || SceneFader.IsPlayerControlBlocked) return;
        BossRushRoute.NotifyBossCleared();
        if (BossRushRoute.ReturnToLobby()) ClearPlayer();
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
