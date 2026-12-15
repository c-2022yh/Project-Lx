using ProjectLx.PlayerRuntime;
using UnityEngine;

/// <summary>
/// 화살 장치(ArrowWallTrap)가 쏘는 화살 하나. 곧게 날아가다가 플레이어에 닿으면 피해를 주고 사라지고,
/// 벽(blockers)에 닿으면 잠깐 꽂혀 있다가 사라진다. range만큼 날아가도 사라진다.
/// 장치 아래에 꺼 둔 복제 원본으로 두고, 장치가 쏠 때마다 복제해서 Launch를 부른다.
/// 구성: 트리거 Collider2D + Rigidbody2D(Kinematic) + 그림 (오른쪽을 향한 화살).
/// </summary>
[RequireComponent(typeof(Collider2D), typeof(Rigidbody2D))]
public class TrapArrow : MonoBehaviour
{
    [Tooltip("벽에 꽂힌 채 남아 있는 시간 (초)")]
    [Min(0f)] public float stuckSeconds = 0.6f;
    public SoundCue hitSound = new SoundCue();

    private Rigidbody2D body;
    private Vector2 velocity;
    private Vector2 start;
    private float damage;
    private float range;
    private LayerMask blockers;
    private bool flying;

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Kinematic;
        GetComponent<Collider2D>().isTrigger = true;
    }

    /// <summary>velocity 방향 · 빠르기로 쏜다. 이 물체를 켜고 날아가기 시작한다.</summary>
    public void Launch(Vector2 velocity, float damage, float range, LayerMask blockers)
    {
        this.velocity = velocity; this.damage = damage; this.range = range; this.blockers = blockers;
        gameObject.SetActive(true);
        if (body == null) body = GetComponent<Rigidbody2D>();
        start = transform.position;
        body.position = start;
        transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg);
        flying = true;
    }

    private void FixedUpdate()
    {
        if (!flying) return;
        Vector2 pos = body.position;
        Vector2 step = velocity * Time.fixedDeltaTime;
        RaycastHit2D wall = Physics2D.Raycast(pos, velocity.normalized, step.magnitude, blockers);
        if (wall.collider != null && !wall.collider.isTrigger)
        {
            body.MovePosition(wall.point);
            Stick();
            return;
        }
        body.MovePosition(pos + step);
        if (((pos + step) - start).sqrMagnitude > range * range) Destroy(gameObject);
    }

    private void Stick()
    {
        flying = false;
        Destroy(gameObject, stuckSeconds);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!flying) return;
        var hp = other.GetComponentInParent<PlayerHealthComponent>();
        if (hp == null || hp.IsDead) return;
        flying = false;
        GameAudio.Play(hitSound, transform.position);
        if (damage > 0f) hp.TakeDamage(damage, (Vector2)transform.position);
        Destroy(gameObject);
    }
}
