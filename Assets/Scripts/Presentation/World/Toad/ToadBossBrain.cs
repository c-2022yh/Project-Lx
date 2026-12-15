using System.Collections;
using ProjectLx.PlayerRuntime;
using UnityEngine;

/// <summary>
/// 업두꺼비 보스전 순서 (지형 기믹 시험용). 플레이어가 아레나(arena)에 들어오면 시작하고, 나가면 그 판이 끝난 뒤 쉰다.
///   한 판 = 혀 공격 lashesPerRound번 (가끔 바로 한 번 더) → 점프 광역기.
///   점프: 위로 뛰어올라 warnSeconds 동안 머문다. 그동안 다음 기둥 배치가 예고 그림으로 깜빡인다.
///         착지 순간 땅(기둥 · 단)에 서 있으면 slamDamage 피해, 공중에 있으면 피한다. 그리고 기둥 배치가 통째로 바뀐다.
///   두꺼비 몸에 닿으면 touchDamage (점프로 공중에 있는 동안은 없음).
/// 체력 · 쓰러짐은 아직 없다 (기믹만).
/// 구성: body(몸 그림 + 닿기 감지를 담은 물체, 점프 때 위로 움직임), tongue, field, arena(PlayerSensor2D), bodyTouch(PlayerSensor2D, 없어도 됨),
///   landingMark(착지 예고 그림, 없어도 됨).
/// </summary>
public class ToadBossBrain : MonoBehaviour
{
    public ToadPillarField field;
    public ToadTongueAttack tongue;
    [Tooltip("두꺼비 몸. 점프할 때 이 물체가 위로 올라갔다 내려온다")]
    public Transform body;
    [Tooltip("플레이어가 이 안에 있으면 싸운다")]
    public PlayerSensor2D arena;
    [Tooltip("몸에 닿았는지 보는 감지 칸 (body 아래)")]
    public PlayerSensor2D bodyTouch;
    [Tooltip("공중에 있는 동안 착지 자리에 깜빡이는 표시 (없어도 됨)")]
    public SpriteRenderer landingMark;

    [Header("순서")]
    [Tooltip("아레나에 들어온 뒤 첫 공격까지 (초)")]
    [Min(0f)] public float startDelay = 1.2f;
    [Tooltip("점프 사이 혀 공격 횟수")]
    [Min(0)] public int lashesPerRound = 3;
    [Tooltip("혀 공격 사이 쉬는 시간 (초)")]
    [Min(0f)] public float lashGap = 0.55f;
    [Tooltip("혀 공격 뒤 바로 한 번 더 칠 확률")]
    [Range(0f, 1f)] public float followUpChance = 0.35f;
    [Tooltip("바로 한 번 더 칠 때 조준 · 멈춤 시간 배수 (작을수록 빠름)")]
    [Range(0.1f, 1f)] public float followUpTimeScale = 0.55f;

    [Header("점프 광역기")]
    [Min(1f)] public float jumpHeight = 18f;
    [Min(0.05f)] public float riseSeconds = 0.45f;
    [Tooltip("공중에 머무는 시간 = 기둥 재배치 예고 시간 (초)")]
    [Min(0f)] public float warnSeconds = 0.9f;
    [Min(0.05f)] public float fallSeconds = 0.16f;
    [Tooltip("착지 때 땅에 서 있으면 받는 피해")]
    [Min(0f)] public float slamDamage = 25f;
    [Tooltip("착지 뒤 다음 공격까지 (초)")]
    [Min(0f)] public float landRecoverSeconds = 0.9f;
    [Min(0f)] public float landShake = 0.6f;

    [Header("몸 닿기")]
    [Min(0f)] public float touchDamage = 10f;
    [Min(0.1f)] public float touchCooldown = 1f;

    [Header("소리")]
    public SoundCue jumpSound = new SoundCue();
    public SoundCue landSound = new SoundCue();

    public bool Fighting { get; private set; }
    public bool Airborne { get; private set; }

    private Vector3 bodyHome;
    private float lastTouch = -10f;
    private Coroutine loop;
    private Color markColor = Color.white;

    private void Awake()
    {
        if (body != null) bodyHome = body.localPosition;
        if (landingMark != null) { markColor = landingMark.color; landingMark.enabled = false; }
    }

    private void OnDisable()
    {
        loop = null; Fighting = false; Airborne = false;
        if (body != null) body.localPosition = bodyHome;
        if (landingMark != null) landingMark.enabled = false;
        if (field != null) field.HideGhosts();
    }

    private void Update()
    {
        if (loop == null && arena != null && arena.HasPlayer) loop = StartCoroutine(Fight());
        Touch();
    }

    private PlayerActor Player()
    {
        Transform t = arena != null ? arena.Player : null;
        return t != null ? t.GetComponentInParent<PlayerActor>() : null;
    }

    private bool PlayerHere => arena != null && arena.HasPlayer;

    private IEnumerator Fight()
    {
        Fighting = true;
        yield return new WaitForSeconds(startDelay);
        while (PlayerHere)
        {
            for (int i = 0; i < lashesPerRound && PlayerHere; i++)
            {
                if (tongue != null)
                {
                    yield return tongue.Lash(Player());
                    if (PlayerHere && Random.value < followUpChance) yield return tongue.Lash(Player(), followUpTimeScale);
                }
                yield return new WaitForSeconds(lashGap);
            }
            if (!PlayerHere) break;
            yield return Jump();
            yield return new WaitForSeconds(landRecoverSeconds);
        }
        Fighting = false;
        loop = null;
    }

    private IEnumerator Jump()
    {
        if (body == null) yield break;
        int next = field != null ? field.Next : 0;
        Airborne = true;
        GameAudio.Play(jumpSound, body.position);
        Vector3 up = bodyHome + Vector3.up * jumpHeight;
        for (float t = 0f; t < riseSeconds; t += Time.deltaTime)
        {
            float k = 1f - Mathf.Pow(1f - t / riseSeconds, 3f);
            body.localPosition = Vector3.LerpUnclamped(bodyHome, up, k);
            yield return null;
        }
        body.localPosition = up;

        // 공중: 다음 배치 예고 + 착지 자리 깜빡임
        if (field != null) StartCoroutine(field.Preview(next, warnSeconds));
        for (float t = 0f; t < warnSeconds; t += Time.deltaTime)
        {
            if (landingMark != null)
            {
                landingMark.enabled = true;
                Color c = markColor; c.a *= Mathf.Repeat(t * 8f, 1f) < 0.5f ? 1f : 0.4f;
                landingMark.color = c;
            }
            yield return null;
        }

        for (float t = 0f; t < fallSeconds; t += Time.deltaTime)
        {
            body.localPosition = Vector3.Lerp(up, bodyHome, (t / fallSeconds) * (t / fallSeconds));
            yield return null;
        }
        body.localPosition = bodyHome;
        if (landingMark != null) landingMark.enabled = false;
        Airborne = false;

        // 착지 순간
        GameAudio.Play(landSound, body.position);
        if (landShake > 0f) CameraShake.Shake(landShake);
        PlayerActor p = Player();
        if (p != null && p.isGrounded && slamDamage > 0f)
        {
            var hp = p.GetComponentInParent<PlayerHealthComponent>();
            if (hp != null && !hp.IsDead) hp.TakeDamage(slamDamage, (Vector2)body.position);
        }
        if (field != null) field.Shift(next);
    }

    private void Touch()
    {
        if (Airborne || touchDamage <= 0f || bodyTouch == null || !bodyTouch.HasPlayer) return;
        if (Time.time - lastTouch < touchCooldown) return;
        var hp = bodyTouch.Player != null ? bodyTouch.Player.GetComponentInParent<PlayerHealthComponent>() : null;
        if (hp == null || hp.IsDead) return;
        lastTouch = Time.time;
        hp.TakeDamage(touchDamage, body != null ? (Vector2)body.position : (Vector2)transform.position);
    }
}
