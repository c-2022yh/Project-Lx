using System.Collections;
using UnityEngine;

/// <summary>
/// 아레나 입구 잠금 (테스트 씬용). 이 물체에 붙인 트리거(Is Trigger) 안으로 플레이어가 들어오면
/// 입구 기둥이 잠깐 올라갔다가 쿵 내려와 길을 막는다 (흔들림 + 돌가루 + 파편).
///
/// 기둥 그림(pillar)은 놓아 둔 자리를 그대로 두고, 닫힐 때만 위로 올렸다가 제자리로 떨어뜨린다.
/// 길을 막는 건 wall(충돌 상자)이고, 기둥이 내려앉은 순간에만 켠다.
///
/// 열리는 조건
///   - boss를 연결해 두면: 그 보스가 죽으면 열린다
///   - boss가 없으면(아직 이무기가 없을 때): openAfterSeconds 초 뒤에 임시로 열린다. 0이면 안 열린다
///   - 닫힌 채 플레이어가 죽으면: 부활한 뒤 처음 상태로 돌아간다 (다시 들어오면 또 닫힘)
///
/// BossRoom(보스전 연출 전체)은 건드리지 않는다. 이 컴포넌트는 문 닫기만 한다.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class ArenaGate : MonoBehaviour
{
    [Header("문")]
    [Tooltip("문으로 쓸 기둥 그림. 놓인 자리는 그대로 두고, 닫힐 때만 올라갔다 내려온다.")]
    public Transform pillar;
    [Tooltip("닫혔을 때만 켜지는 충돌 상자(길을 막는 벽). 평소에는 꺼 둔다.")]
    public Collider2D wall;
    [Min(0f)] public float liftHeight = 3f;
    [Tooltip("켜면 열려 있는 동안 기둥 그림을 숨긴다 (출입구 한가운데 세우는 문용). 닫힐 때만 보인다.")]
    public bool hidePillarWhenOpen;
    [Tooltip("올라가는 시간 (초)")]
    [Min(0.05f)] public float liftSeconds = 0.3f;
    [Tooltip("쿵 내려오는 시간 (초)")]
    [Min(0.05f)] public float slamSeconds = 0.22f;

    [Header("열리는 조건")]
    [Tooltip("연결하면 이 보스가 죽을 때 문이 열린다. 비워 두면 아래 시간 뒤에 임시로 열린다.")]
    public EnemyHealth boss;
    [Tooltip("보스가 없을 때만: 닫힌 뒤 몇 초 만에 다시 열지 (0 = 안 열림)")]
    [Min(0f)] public float openAfterSeconds = 10f;
    [Tooltip("보스를 잡고 문이 열릴 때 남길 기록 (RunState 플래그). 비우면 안 남긴다. 예: boss.imugi")]
    public string clearFlag = "";
    [Tooltip("보스가 없어 시간 뒤에 임시로 열릴 때도 위 기록을 남긴다 (보스가 생기기 전 테스트용)")]
    public bool markClearOnTimedOpen = true;

    [Header("소리")]
    public SoundCue closeSound = new SoundCue();
    public SoundCue openSound = new SoundCue();

    private enum State { Open, Closing, Closed }

    private State state = State.Open;
    private Vector3 restPosition;
    private Coroutine routine;
    private global::ProjectLx.PlayerRuntime.IPlayerHealth playerHealth;

    public bool IsClosed => state != State.Open;

    private void Reset()
    {
        GetComponent<Collider2D>().isTrigger = true;
    }

    private void Awake()
    {
        if (pillar != null) restPosition = pillar.position;
        if (wall != null) wall.enabled = false;
        ShowPillar(false);
    }

    // hidePillarWhenOpen일 때만 기둥 그림을 켜고 끈다
    private void ShowPillar(bool closed)
    {
        if (!hidePillarWhenOpen || pillar == null) return;
        foreach (SpriteRenderer r in pillar.GetComponentsInChildren<SpriteRenderer>(true)) r.enabled = closed;
    }

    private void OnDisable()
    {
        Unwatch();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (state != State.Open) return;
        global::ProjectLx.PlayerRuntime.PlayerActor player = other.GetComponentInParent<global::ProjectLx.PlayerRuntime.PlayerActor>();
        if (player == null) return;
        global::ProjectLx.PlayerRuntime.IPlayerHealth health = player.Health;
        if (health == null || health.IsDead) return;

        ShadowSwapRuntime.CancelPlacementFor(player);
        Watch(health);
        routine = StartCoroutine(CloseRoutine(player));
    }

    private IEnumerator CloseRoutine(global::ProjectLx.PlayerRuntime.PlayerActor player)
    {
        state = State.Closing;
        yield return Slam();
        ShadowSwapRuntime.CancelPlacementFor(player);
        state = State.Closed;

        bool cleared;
        if (boss != null)
        {
            while (boss != null && !boss.IsDead) yield return null;
            cleared = true;
        }
        else if (openAfterSeconds > 0f)
        {
            yield return new WaitForSecondsRealtime(openAfterSeconds);
            cleared = markClearOnTimedOpen;
        }
        else
        {
            yield break;   // 안 열림
        }

        if (cleared && !string.IsNullOrEmpty(clearFlag)) RunState.Current?.SetFlag(clearFlag);
        Open();
        routine = null;
    }

    // 위로 올라갔다가(예고) 가속하며 쿵 내려온다. 내려앉는 순간 벽이 켜진다.
    private IEnumerator Slam()
    {
        Vector3 up = Vector3.up * liftHeight;
        ShowPillar(true);
        if (pillar != null)
        {
            float t = 0f;
            while (t < liftSeconds)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / liftSeconds);
                pillar.position = restPosition + up * (1f - (1f - k) * (1f - k));   // 부드럽게 올라감
                yield return null;
            }
            pillar.position = restPosition + up;

            t = 0f;
            while (t < slamSeconds)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / slamSeconds);
                pillar.position = restPosition + up * (1f - k * k);   // 가속하며 떨어짐
                yield return null;
            }
            pillar.position = restPosition;
        }

        if (wall != null) wall.enabled = true;
        CameraShake.Shake(CameraShake.Medium);
        GameAudio.Play(closeSound, restPosition);
        Vector3 ground = new Vector3(restPosition.x, restPosition.y, 0f);
        BossFog.DoorDust(ground, 3f);
        BossStageFx.Debris(ground + Vector3.up * 0.3f, 5, 3f, 5f);
    }

    private void Open()
    {
        if (wall != null) wall.enabled = false;
        ShowPillar(false);
        state = State.Open;
        Unwatch();
        GameAudio.Play(openSound, restPosition);
        CameraShake.Shake(CameraShake.Light);
        if (pillar != null) BossFog.DoorDust(new Vector3(restPosition.x, restPosition.y, 0f), 2f);
    }

    // ───────────── 플레이어가 죽었을 때 ─────────────

    private void Watch(global::ProjectLx.PlayerRuntime.IPlayerHealth health)
    {
        Unwatch();
        playerHealth = health;
        playerHealth.OnDied += HandlePlayerDied;
    }

    private void Unwatch()
    {
        if (playerHealth != null) playerHealth.OnDied -= HandlePlayerDied;
        playerHealth = null;
    }

    private void HandlePlayerDied()
    {
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(ResetAfterRespawn());
    }

    private IEnumerator ResetAfterRespawn()
    {
        global::ProjectLx.PlayerRuntime.IPlayerHealth health = playerHealth;
        while (health != null && health.IsDead) yield return null;

        if (pillar != null) pillar.position = restPosition;
        if (wall != null) wall.enabled = false;
        ShowPillar(false);
        Unwatch();
        state = State.Open;
        routine = null;
    }

    private void OnDrawGizmos()
    {
        Collider2D col = GetComponent<Collider2D>();
        if (col == null) return;
        Gizmos.color = new Color(0.9f, 0.25f, 0.2f, 0.6f);
        Gizmos.DrawWireCube(col.bounds.center, col.bounds.size);
        if (wall != null)
        {
            Gizmos.color = new Color(1f, 0.55f, 0.2f, 0.9f);
            Gizmos.DrawWireCube(wall.bounds.center, wall.bounds.size);
        }
    }
}
