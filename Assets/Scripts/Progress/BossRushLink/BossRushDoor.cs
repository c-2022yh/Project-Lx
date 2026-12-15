using ProjectLx.PlayerRuntime;
using TMPro;
using UnityEngine;

/// <summary>
/// 보스러시 대기실의 보스 문. 가까이 가서 상호작용(↑)하면 그 보스 아레나 앞으로 간다.
///   Boss: 고른 보스 하나에게 가기 / Run: 연속 도전(다음 보스로)
/// 스토리 모드에서는 꺼진다. 이 물체에 Trigger 콜라이더가 있어야 한다.
/// label을 연결하면 문 위 이름표 글씨를 지금 상태에 맞춰 바꾼다 (연속 도전 순번 등).
/// </summary>
[RequireComponent(typeof(Collider2D))]
public sealed class BossRushDoor : MonoBehaviour, IInteractable
{
    public enum Kind { Boss, Run }

    public Kind kind = Kind.Boss;
    public BossRushRoute.Boss boss;
    [Tooltip("문 위 이름표 (없어도 됨)")]
    public TextMeshPro label;

    private PlayerActor nearbyPlayer;

    public string InteractionText
    {
        get
        {
            if (kind == Kind.Boss) return $"{BossRushRoute.StopOf(boss).displayName}에게 가기";
            if (BossRushRoute.RunFinished) return "연속 도전 다시 시작";
            BossRushRoute.Boss next = BossRushRoute.RunOrder[BossRushRoute.RunIndex];
            return $"연속 도전 {BossRushRoute.RunIndex + 1}/{BossRushRoute.RunOrder.Length} · {BossRushRoute.StopOf(next).displayName}";
        }
    }

    private void Reset() => GetComponent<Collider2D>().isTrigger = true;

    private void Awake()
    {
        // 스토리 모드거나, 보스러시에서 뺀 보스(이무기)의 문이면 끈다.
        if (!BossRushRoute.IsActive || (kind == Kind.Boss && !BossRushRoute.IsSelectable(boss))) gameObject.SetActive(false);
    }

    private void Start() => RefreshLabel();

    private void RefreshLabel()
    {
        if (label == null) return;
        if (kind == Kind.Boss) { label.text = BossRushRoute.StopOf(boss).displayName; return; }
        label.text = BossRushRoute.RunFinished
            ? "연속 도전\n<size=60%>모두 깼어요 · 다시 시작</size>"
            : $"연속 도전\n<size=60%>{BossRushRoute.RunIndex + 1}/{BossRushRoute.RunOrder.Length} · {BossRushRoute.StopOf(BossRushRoute.RunOrder[BossRushRoute.RunIndex]).displayName}</size>";
    }

    public void Interact(PlayerActor player)
    {
        if (player == null || !isActiveAndEnabled || SceneFader.IsPlayerControlBlocked) return;
        bool going = kind == Kind.Boss ? BossRushRoute.GoToBoss(boss) : BossRushRoute.GoToNextRunBoss();
        if (going) ClearPlayer();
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
