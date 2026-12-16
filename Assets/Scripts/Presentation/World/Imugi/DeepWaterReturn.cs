using UnityEngine;

/// <summary>
/// 깊은 물: 플레이어가 빠지면 피해를 조금 주고 정해 둔 자리(returnPoint, 보통 방 입구)로 되돌려 보낸다.
/// 플레이어 프리팹은 건드리지 않고, 실행 중에 위치·속도만 바꾼다.
/// 구성: 트리거 BoxCollider2D (물 칸 전체) + returnPoint.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class DeepWaterReturn : MonoBehaviour
{
    public Transform returnPoint;
    [Min(0)] public int damage = 20;   // 가시(ThornBush)와 같은 값
    public SoundCue splashSound = new SoundCue();

    private float lastAt = -10f;

    private void Reset() => GetComponent<Collider2D>().isTrigger = true;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (returnPoint == null || Time.time - lastAt < 0.3f) return;
        var actor = StoryPlayer.Of(other);
        var hp = actor != null ? actor.Health : null;
        if (hp == null || hp.IsDead) return;
        lastAt = Time.time;
        GameAudio.Play(splashSound, actor.transform.position);
        if (damage > 0) hp.TakeDamage(damage, actor.transform.position + Vector3.down);

        Rigidbody2D rb = actor.GetComponent<Rigidbody2D>();
        if (rb != null) { rb.linearVelocity = Vector2.zero; rb.position = returnPoint.position; }
        actor.transform.position = returnPoint.position;
    }
}
