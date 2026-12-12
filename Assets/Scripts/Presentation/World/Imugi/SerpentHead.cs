using System;
using UnityEngine;

/// <summary>
/// 뱀 머리: 물·땅 속에 숨어 있다가 플레이어를 포착하면 물결로 예고한 뒤 솟아올라 몸통으로 친다.
///   숨음 → 예고(warnTime, 물결) → 솟음(riseTime) → 버팀(holdTime) → 가라앉음(sinkTime) → 쉼(cooldown) → 숨음
/// 물체를 돌리면 옆·아래로도 솟는다 (솟는 방향 = 이 물체의 위쪽).
/// 구성: 이 물체(바닥 = 솟는 자리) + 자식 Body(움직이는 몸, 그림·HazardTouch 공격 칸) + 자식 Warn(물결 그림, 선택)
///       + 자식 Sense(PlayerSensor2D, 혼자 쓸 때). 묶음(SerpentHeadChain)에 들어가면 묶음이 Strike()를 부른다.
/// </summary>
public class SerpentHead : MonoBehaviour
{
    [Header("움직임")]
    [Tooltip("솟는 높이 (칸)")]
    [Min(0.5f)] public float riseHeight = 4f;
    [Min(0f)] public float warnTime = 0.6f;
    [Min(0.02f)] public float riseTime = 0.12f;
    [Min(0f)] public float holdTime = 0.7f;
    [Min(0.02f)] public float sinkTime = 0.35f;
    [Min(0f)] public float cooldown = 1.6f;

    [Header("부품")]
    public Transform body;
    public HazardTouch hit;
    public SpriteRenderer warn;
    [Tooltip("혼자 쓸 때의 감지 칸. 묶음에 넣으면 비워 두거나 꺼 둔다")]
    public PlayerSensor2D sensor;
    [Tooltip("감지 칸에 플레이어가 머무르면 쉼이 끝난 뒤 다시 친다")]
    public bool repeatWhileInside = true;

    [Header("소리 (비워 두면 조용)")]
    public SoundCue warnSound = new SoundCue();
    public SoundCue riseSound = new SoundCue();

    public event Action Rose;
    public bool IsIdle => state == State.Hidden;

    private enum State { Hidden, Warn, Rise, Hold, Sink, Rest }
    private State state = State.Hidden;
    private float stateAt;
    private const float HiddenDepth = 0.6f;   // 숨었을 때 바닥 아래로 들어가 있는 깊이 (칸)

    private void Awake()
    {
        if (sensor != null) sensor.Entered += _ => Strike();
        Apply(0f);
        SetHit(false);
        if (warn != null) warn.enabled = false;
        if (body != null) body.gameObject.SetActive(false);
    }

    /// <summary>숨어 있으면 예고를 시작한다. 이미 움직이는 중이면 무시.</summary>
    public void Strike()
    {
        if (state != State.Hidden || !isActiveAndEnabled) return;
        Go(State.Warn);
        GameAudio.Play(warnSound, transform.position);
    }

    private void Go(State s)
    {
        state = s;
        stateAt = Time.time;
        if (warn != null) warn.enabled = s == State.Warn;
        if (body != null) body.gameObject.SetActive(s == State.Rise || s == State.Hold || s == State.Sink);
        SetHit(s == State.Rise || s == State.Hold);
        if (s == State.Rise) { GameAudio.Play(riseSound, transform.position); Rose?.Invoke(); }
    }

    private void Update()
    {
        float t = Time.time - stateAt;
        switch (state)
        {
            case State.Warn:
                if (warn != null)
                {
                    float k = Mathf.Repeat(t * 3f, 1f);
                    warn.transform.localScale = new Vector3(0.6f + k * 1.2f, 0.3f + k * 0.3f, 1f);
                    Color c = warn.color; c.a = 1f - k * 0.8f; warn.color = c;
                }
                if (t >= warnTime) Go(State.Rise);
                break;
            case State.Rise:
                Apply(Mathf.Clamp01(t / riseTime));
                if (t >= riseTime) Go(State.Hold);
                break;
            case State.Hold:
                Apply(1f + Mathf.Sin(t * 14f) * 0.03f);
                if (t >= holdTime) Go(State.Sink);
                break;
            case State.Sink:
                Apply(1f - Mathf.SmoothStep(0f, 1f, t / sinkTime));
                if (t >= sinkTime) Go(State.Rest);
                break;
            case State.Rest:
                if (t >= cooldown)
                {
                    Go(State.Hidden);
                    if (repeatWhileInside && sensor != null && sensor.HasPlayer) Strike();
                }
                break;
        }
    }

    // 0 = 숨음, 1 = 다 솟음. 몸 그림은 아래 가운데가 기준점이라 위로 밀어 올린다.
    private void Apply(float k)
    {
        if (body == null) return;
        body.localPosition = new Vector3(0f, Mathf.LerpUnclamped(-riseHeight - HiddenDepth, 0f, k), 0f);
    }

    private void SetHit(bool on)
    {
        if (hit == null) return;
        foreach (Collider2D c in hit.GetComponents<Collider2D>()) c.enabled = on;
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.2f, 0.9f, 0.6f, 0.5f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(new Vector3(0f, riseHeight * 0.5f, 0f), new Vector3(1f, riseHeight, 0f));
    }
}
