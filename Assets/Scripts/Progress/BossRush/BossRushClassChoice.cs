using ProjectLx.PlayerRuntime;
using UnityEngine;

/// <summary>Place one trigger pedestal per class in the starting map; press Interact to confirm.</summary>
[RequireComponent(typeof(Collider2D))]
public sealed class BossRushClassChoice : MonoBehaviour, IInteractable
{
    [SerializeField] private RelicData relic;
    private PlayerActor nearbyPlayer;
    public string InteractionText => BossRushSession.Instance != null
        && BossRushSession.Instance.SelectedClass != null ? "클래스 선택 완료"
        : $"클래스 선택: {(relic != null ? relic.RelicName : "미설정")}";

    private void Reset() => GetComponent<Collider2D>().isTrigger = true;

    public void Interact(PlayerActor player)
    {
        if (BossRushSession.Instance != null && BossRushSession.Instance.SelectClass(relic, player))
            ClearPlayer();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        PlayerActor player = other.GetComponentInParent<PlayerActor>();
        if (player == null || BossRushSession.Instance == null
            || BossRushSession.Instance.SelectedClass != null) return;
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
