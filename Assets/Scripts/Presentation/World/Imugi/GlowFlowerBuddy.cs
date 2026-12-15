using ProjectLx.PlayerRuntime;
using UnityEngine;

/// <summary>
/// 빛꽃(GlowFlower) 옆 잔꽃 발판. 큰 꽃이 피는 같은 순간에 같이 피어 밟히고, 닫힐 때 같이 오므라든다.
/// GlowFlower는 고치지 않고 IsOpen만 읽는다.
///   - 잔꽃을 밟고 있는 동안에는 큰 꽃이 닫혀도 잔꽃은 닫히지 않는다 (발밑이 갑자기 꺼지지 않게).
///   - 닫힌 동안: 작고 어둡게 보이고 밟히지 않는다.
/// 구성: 그림(SpriteRenderer) + 발판(Collider2D, 위에서만 밟힘).
/// </summary>
public class GlowFlowerBuddy : MonoBehaviour
{
    public GlowFlower flower;
    public SpriteRenderer art;
    public Collider2D platform;

    [Tooltip("큰 꽃보다 늦게 피는 시간 (초). 0이면 같은 순간에 핀다")]
    [Min(0f)] public float delay = 0f;
    [Tooltip("밟고 있다가 떠난 뒤에도 피어 있는 시간 (초)")]
    [Min(0f)] public float holdAfterLeave = 0.35f;
    [Range(0.1f, 1f)] public float closedScale = 0.55f;
    public Color closedTint = new Color(0.5f, 0.55f, 0.65f, 0.8f);

    private PlayerActor player;
    private Vector3 openScale;
    private float openSince = -1f, heldUntil, amount;

    private void Awake()
    {
        if (art != null) openScale = art.transform.localScale;
    }

    // GlowFlower가 Update에서 IsOpen을 정한 뒤에 읽어야 같은 프레임에 같이 열린다
    private void LateUpdate()
    {
        if (flower == null) return;
        if (player == null) player = FindAnyObjectByType<PlayerActor>();

        if (flower.IsOpen) { if (openSince < 0f) openSince = Time.time; }
        else openSince = -1f;

        if (IsRidden()) heldUntil = Time.time + holdAfterLeave;
        bool open = (openSince >= 0f && Time.time - openSince >= delay) || Time.time < heldUntil;

        if (platform != null) platform.enabled = open;
        // 큰 꽃처럼 피는 순간 바로 활짝 (닫힐 때만 살짝 오므라든다)
        amount = open ? 1f : Mathf.MoveTowards(amount, 0f, Time.deltaTime * 8f);
        if (art != null)
        {
            float k = Mathf.Lerp(closedScale, 1f, amount) * (1f + 0.12f * Mathf.Sin(amount * Mathf.PI));   // 필 때 살짝 튀어나옴
            art.transform.localScale = openScale * k;
            art.color = Color.Lerp(closedTint, Color.white, amount);
        }
    }

    private bool IsRidden()
    {
        if (player == null || platform == null || !platform.enabled || !player.isGrounded) return false;
        return player.TryGetGroundSupport(out Collider2D ground, out _) && ground == platform;
    }
}
