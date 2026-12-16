using ProjectLx.PlayerRuntime;
using UnityEngine;

/// <summary>
/// 두꺼비 보스방 기둥 사이 구덩이. 플레이어가 빠지면 체력을 깎고 마지막으로 밟은 기둥 위로 돌려보낸다.
/// 플레이어 프리팹은 건드리지 않고, 실행 중에 위치·속도만 바꾼다.
/// 구성: 트리거 Collider2D (구덩이 바닥 근처 전체) + field.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class ToadPitFall : MonoBehaviour
{
    public ToadPillarField field;
    [Tooltip("떨어졌을 때 깎이는 체력")]
    [Min(0f)] public float damage = 15f;
    [Tooltip("돌아온 뒤 이 시간 안에 다시 빠지면 피해 없이 돌려보내기만 한다 (초)")]
    [Min(0f)] public float graceSeconds = 0.6f;
    public SoundCue fallSound = new SoundCue();

    private float lastAt = -10f;

    private void Reset() => GetComponent<Collider2D>().isTrigger = true;

    private void OnTriggerEnter2D(Collider2D other) => Catch(other);
    private void OnTriggerStay2D(Collider2D other) => Catch(other);

    private void Catch(Collider2D other)
    {
        if (field == null || Time.time - lastAt < 0.15f) return;
        var actor = StoryPlayer.Of(other);
        var hp = actor != null ? actor.Health : null;
        if (hp == null || hp.IsDead) return;
        bool hurt = Time.time - lastAt >= graceSeconds;
        lastAt = Time.time;
        GameAudio.Play(fallSound, actor.transform.position);
        if (hurt && damage > 0f) hp.TakeDamage(damage, (Vector2)actor.transform.position + Vector2.down);
        if (hp.IsDead) return;

        Vector2 to = field.ReturnPoint();
        Rigidbody2D rb = hp.GetComponent<Rigidbody2D>();
        if (rb != null) { rb.linearVelocity = Vector2.zero; rb.position = to; }
        actor.transform.position = new Vector3(to.x, to.y, actor.transform.position.z);
        Physics2D.SyncTransforms();
    }
}
