
using UnityEngine;

//리스폰 지점을 설정하는 제단 스크립트
public class Shrine : MonoBehaviour, IInteractable
{
    //현재 활성화된 제단
    private static Shrine activeShrine;

    [Header("Respawn")]
    [SerializeField] private Transform respawnPoint;

    [Header("Audio")]
    [Tooltip("Plays when interaction makes this the active checkpoint. RestoreActive stays silent.")]
    [SerializeField] private SoundCue activationSound = new SoundCue();
    [Tooltip("Plays on repeat interaction only when health actually increases.")]
    [SerializeField] private SoundCue healSound = new SoundCue();

    [Header("Visual")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Color inactiveColor = Color.gray;
    [SerializeField] private Color activeColor = Color.white;
    [SerializeField] private ShrineVisual shrineVisual;

    public string InteractionText => "활성화";

    private global::ProjectLx.PlayerRuntime.PlayerActor player;
    private global::ProjectLx.PlayerRuntime.IPlayerRespawn playerRespawn;
    private global::ProjectLx.PlayerRuntime.IPlayerHealth playerHealth;

    public bool IsPlayerInRange { get; private set; }
    public bool IsActive { get; private set; }

    public Vector2 RespawnPosition
    {
        get
        {
            if (respawnPoint != null)
            {
                return respawnPoint.position;
            }

            return transform.position;
        }
    }

    //플레이어가 제단과 상호작용 시 호출되는 함수
    public void Interact(global::ProjectLx.PlayerRuntime.PlayerActor player)
    {
        Activate();
    }

    private void Awake()
    {
        SetInactiveVisual();
    }

    //제단 활성화
    public void Activate()
    {
        if (!IsPlayerInRange) return;
        if (!global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(playerRespawn)) return;

        //이미 활성화된 제단이면 회복만
        if (activeShrine == this)
        {
            float healthBefore = global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(playerHealth) ? playerHealth.CurrentHealth : 0f;
            playerHealth?.FullHeal();
            if (global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(playerHealth) && playerHealth.CurrentHealth > healthBefore)
                GameAudio.Play(healSound, transform.position, transform);
            GameSession.SaveAtShrine(RespawnPosition);
            return;
        }

        //기존 활성 제단 비활성화
        if (activeShrine != null)
        {
            activeShrine.Deactivate();
        }

        activeShrine = this;
        IsActive = true;

        //리스폰 지점 변경
        playerRespawn.SetRespawnPoint(RespawnPosition);

        //체력 전체 회복
        playerHealth?.FullHeal();

        SetActiveVisual(true);
        GameAudio.Play(activationSound, transform.position, transform);
        GameSession.SaveAtShrine(RespawnPosition);

        Debug.Log("Shrine Activated : " + gameObject.name);
    }

    //이어하기/리스폰 때 마지막 제단을 켜진 상태로 되돌림 (저장·회복은 하지 않음)
    public void RestoreActive()
    {
        if (activeShrine != null && activeShrine != this)
        {
            activeShrine.Deactivate();
        }

        activeShrine = this;
        IsActive = true;
        SetActiveVisual();
    }

    //제단 비활성화
    private void Deactivate()
    {
        IsActive = false;

        SetInactiveVisual();

        Debug.Log("Shrine Deactivated : " + gameObject.name);
    }

    private void SetActiveVisual(bool ignite = false)
    {
        if (shrineVisual != null) shrineVisual.SetLit(true, ignite);
        if (spriteRenderer != null)
        {
            spriteRenderer.color = activeColor;
        }
    }

    private void SetInactiveVisual()
    {
        if (shrineVisual != null) shrineVisual.SetLit(false, false);
        if (spriteRenderer != null)
        {
            spriteRenderer.color = inactiveColor;
        }
    }

    //플레이어가 제단 범위에 들어옴
    private void OnTriggerEnter2D(Collider2D other)
    {
        global::ProjectLx.PlayerRuntime.PlayerActor foundPlayer =  other.GetComponentInParent<global::ProjectLx.PlayerRuntime.PlayerActor>();

        if (foundPlayer == null) return;

        player = foundPlayer;

        playerRespawn = foundPlayer.GetPlayerService<global::ProjectLx.PlayerRuntime.IPlayerRespawn>();

        playerHealth = foundPlayer.GetPlayerService<global::ProjectLx.PlayerRuntime.IPlayerHealth>();

        IsPlayerInRange = true;

        player.SetInteractable(this);
    }

    //플레이어가 제단 범위에서 나감
    private void OnTriggerExit2D(Collider2D other)
    {
        global::ProjectLx.PlayerRuntime.PlayerActor foundPlayer =  other.GetComponentInParent<global::ProjectLx.PlayerRuntime.PlayerActor>();

        if (foundPlayer == null || foundPlayer != player)  return;

        player.ClearInteractable(this);

        player = null;
        playerRespawn = null;
        playerHealth = null;

        IsPlayerInRange = false;
    }
}