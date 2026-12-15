using ProjectLx.PlayerRuntime;
using UnityEngine;

/// <summary>
/// 물보라 상승 구간의 가시. 닿으면 체력이 깎이고 아래로 조금 튕겨 나간다 (위로 밀리는 중에 계속 맞지 않게).
/// 피해는 HazardTouch와 같은 길(플레이어 체력의 무적 시간)을 쓴다.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class UpdraftSpike : MonoBehaviour
{
    [Min(0)] public int damage = 10;
    [Tooltip("맞았을 때 아래로 튕기는 빠르기 (칸/초)")]
    [Min(0f)] public float knockDown = 7f;
    [Tooltip("맞았을 때 가시 반대쪽 옆으로 튕기는 빠르기 (칸/초)")]
    [Min(0f)] public float knockSide = 3f;
    public SoundCue hitSound = new SoundCue();

    private void Reset() => GetComponent<Collider2D>().isTrigger = true;

    private void OnTriggerEnter2D(Collider2D other) => Hit(other);
    private void OnTriggerStay2D(Collider2D other) => Hit(other);

    private void Hit(Collider2D other)
    {
        if (!isActiveAndEnabled) return;
        if (!HazardTouch.HurtPlayer(other, damage, transform.position, hitSound)) return;
        PlayerActor player = other.GetComponentInParent<PlayerActor>();
        if (player == null || player.rb == null) return;
        float side = Mathf.Sign(player.rb.position.x - GetComponent<Collider2D>().bounds.center.x);
        player.rb.linearVelocity = new Vector2(side * knockSide, -knockDown);
    }
}
