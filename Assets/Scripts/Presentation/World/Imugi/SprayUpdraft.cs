using ProjectLx.PlayerRuntime;
using UnityEngine;

/// <summary>
/// 물보라 상승 구간. 이 Trigger 상자 안에 있는 플레이어를 위로 밀어 올린다 (좌우는 플레이어가 평소처럼 조종).
/// topY보다 위에서는 밀지 않아서, 꼭대기에서 옆 바닥으로 내릴 수 있다.
/// 구간 안에서는 중력이 약해지고(gravityCancel), 들어가는 순간 위로 휙 떠올랐다가(entryKick · surge) 평소 빠르기로 가라앉는다.
/// 중력은 플레이어의 gravityScale을 바꾸지 않고 반대 힘을 더해서 덜어 준다 (플레이어 코드가 gravityScale을 직접 쓰기 때문).
/// 바람 · 안개 효과는 SprayUpdraftFx가 맡는다 (없어도 동작한다).
/// </summary>
[RequireComponent(typeof(BoxCollider2D))]
public class SprayUpdraft : MonoBehaviour
{
    [Tooltip("올라가는 빠르기 (칸/초)")]
    [Min(0f)] public float riseSpeed = 9f;
    [Tooltip("그 빠르기로 맞춰지는 세기 (칸/초²). 클수록 바로 붙는다")]
    [Min(0f)] public float accel = 120f;
    [Tooltip("이 높이(월드 y)보다 위에서는 밀지 않는다")]
    public float topY = 80f;

    [Header("들어갈 때 붕 뜨는 느낌")]
    [Tooltip("들어가는 순간 위로 한 번 더해 주는 빠르기 (칸/초)")]
    [Min(0f)] public float entryKick = 4f;
    [Tooltip("들어간 직후 잠깐 더 빨리 올라가는 시간 (초)")]
    [Min(0f)] public float surgeSeconds = 0.5f;
    [Tooltip("그 동안 riseSpeed에 더하는 빠르기 (칸/초). 시간이 지나면 부드럽게 0으로 줄어든다")]
    [Min(0f)] public float surgeExtra = 5f;

    [Header("약한 중력")]
    [Tooltip("구간 안에서 덜어 주는 중력 비율 (0 = 그대로, 0.5 = 절반, 1 = 없음). topY 위 꼭대기에서도 적용돼 붕 떠 있는 느낌이 난다")]
    [Range(0f, 1f)] public float gravityCancel = 0.5f;

    /// <summary>플레이어가 구간에 들어온 순간 (그 자리). 연출 부품이 쓴다.</summary>
    public event System.Action<Vector2> Entered;
    /// <summary>지금 플레이어가 구간 안에 있는지</summary>
    public bool PlayerInside => lastStep >= 0f && Time.fixedTime - lastStep < 0.1f;

    private float lastStep = -1f;
    private float enterTime = -10f;

    private void Reset() => GetComponent<BoxCollider2D>().isTrigger = true;
    private void Awake() => GetComponent<BoxCollider2D>().isTrigger = true;

    private void OnTriggerStay2D(Collider2D other)
    {
        PlayerActor player = other.GetComponentInParent<PlayerActor>();
        if (player == null || player.rb == null) return;
        if (Mathf.Approximately(lastStep, Time.fixedTime)) return;   // 플레이어 콜라이더가 여럿이어도 한 번만
        bool fresh = lastStep < 0f || Time.fixedTime - lastStep > Time.fixedDeltaTime * 1.5f;   // 지난 물리 단계에 없었으면 막 들어온 것
        lastStep = Time.fixedTime;

        Rigidbody2D rb = player.rb;
        if (fresh)
        {
            enterTime = Time.fixedTime;
            Entered?.Invoke(rb.position);
        }

        // 약한 중력: 이번 물리 단계 중력의 일부를 반대로 밀어 준다
        if (gravityCancel > 0f && rb.simulated && rb.gravityScale > 0f)
            rb.AddForce(-Physics2D.gravity * rb.gravityScale * rb.mass * gravityCancel, ForceMode2D.Force);

        if (rb.position.y > topY) return;

        float k = surgeSeconds > 0f ? Mathf.Clamp01(1f - (Time.fixedTime - enterTime) / surgeSeconds) : 0f;
        float target = riseSpeed + surgeExtra * k * k * (3f - 2f * k);

        Vector2 v = rb.linearVelocity;
        if (fresh) v.y += entryKick;
        v.y = Mathf.MoveTowards(v.y, target, accel * Time.fixedDeltaTime);
        rb.linearVelocity = v;
    }
}
