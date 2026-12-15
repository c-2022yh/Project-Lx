using ProjectLx.PlayerRuntime;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 빛나는 꽃 발판. 처음에는 닫혀 있고(밟을 수 없음), 플레이어가 반경 안에 들어오면 깨어난다.
/// 깨어난 꽃은 박자에 맞춰 열리고 닫힌다. 열려 있을 때만 밟을 수 있고, 밟고 있는 동안에는 닫히지 않는다.
/// 플레이어가 멀어지면(sleepRadius 밖) 다시 잠든다.
/// 구성: 닫힌 그림 · 열린 그림 + 발판(Ground 레이어 Collider2D, 위에서만 밟힘) + 빛(Light2D, 없어도 됨).
/// </summary>
public class GlowFlower : MonoBehaviour
{
    [Header("깨어나기")]
    [Min(0f)] public float noticeRadius = 6f;
    [Tooltip("이 반경 밖으로 멀어지면 다시 잠든다")]
    [Min(0f)] public float sleepRadius = 14f;

    [Header("박자")]
    [Min(0.1f)] public float openSeconds = 1.4f;
    [Min(0f)] public float closedSeconds = 0.9f;
    [Tooltip("박자 어긋남 (초)")]
    public float phase;
    [Tooltip("밟고 있다가 떠난 뒤에도 열려 있는 시간 (초)")]
    [Min(0f)] public float holdAfterLeave = 0.35f;

    [Header("부품")]
    public SpriteRenderer closedArt;
    public SpriteRenderer openArt;
    public Collider2D platform;
    public Light2D glow;
    [Min(0f)] public float glowAwake = 0.9f;
    [Min(0f)] public float glowAsleep = 0.15f;

    public bool IsAwake { get; private set; }
    public bool IsOpen { get; private set; }

    private PlayerActor player;
    private float heldUntil;

    private void Update()
    {
        if (player == null) player = FindAnyObjectByType<PlayerActor>();
        float d = player != null ? Vector2.Distance(player.transform.position, transform.position) : float.MaxValue;
        if (d <= noticeRadius) IsAwake = true;
        else if (d > sleepRadius) IsAwake = false;

        bool ridden = IsRidden();
        if (ridden) heldUntil = Time.time + holdAfterLeave;

        bool open = false;
        if (IsAwake)
        {
            float cycle = openSeconds + closedSeconds;
            open = Mathf.Repeat(Time.time + phase, cycle) < openSeconds || Time.time < heldUntil;
        }
        Set(open);
    }

    private void Set(bool open)
    {
        IsOpen = open;
        if (platform != null) platform.enabled = open;
        if (openArt != null) openArt.enabled = open;
        if (closedArt != null) closedArt.enabled = !open;
        if (glow != null) glow.intensity = Mathf.MoveTowards(glow.intensity, IsAwake ? glowAwake : glowAsleep, Time.deltaTime * 2f);
    }

    private bool IsRidden()
    {
        if (player == null || platform == null || !platform.enabled || !player.isGrounded) return false;
        return player.TryGetGroundSupport(out Collider2D ground, out _) && ground == platform;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.9f, 0.5f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, noticeRadius);
    }
}
