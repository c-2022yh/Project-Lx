using System.Collections;
using UnityEngine;
using ProjectLx.PlayerRuntime;

/// <summary>
/// 가람(검은 검사)과의 첫 만남 → 추격 시작. 동굴 출구에서 한 번.
///   1. 조작 잠김 · 검은 띠 · 등 뒤에서 그을음이 뭉쳐 가람이 나타난다 (주인공이 뒤돌아봄)
///   2. "…그 보주를 내놓아라."
///   3. 칼질 (멈칫 · 흔들림 · 붉은 번쩍)
///   4. 보주 "일단 여기서 도망치자!" → 띠 걷히고 바로 추격 구간(GaramChaseSection) 시작
/// 연출을 본 뒤에야 추격 상자가 반응한다. 한 번 보면 "story.garamFirstMeet" 기록이 남는다.
/// </summary>
[RequireComponent(typeof(BoxCollider2D))]
public class GaramFirstMeeting : MonoBehaviour
{
    public const string Flag = "story.garamFirstMeet";

    public GaramChaseSection chase;
    [Tooltip("가람이 플레이어 등 뒤 몇 칸에서 나타나는지")]
    [Min(1f)] public float appearBehind = 4.5f;
    [Tooltip("켜면 상자 안에서 땅에 섰을 때 시작한다 (뛰어내리는 길에 둘 때)")]
    public bool waitForGround = false;

    [Header("기억 장면 (칼질 뒤, 도망가기 전)")]
    [Tooltip("켜면 기억 장면을 보여 준다. 끄면 건너뛴다")]
    public bool playMemory = true;
    [Tooltip("12.15: 켜면 붉은 베기 연출(SlashFlash). 끄면 예전 기억 장면(MemoryFlash: 컷 그림 + 흰 칼 선)")]
    public bool useSlashFlash = true;
    [Tooltip("베기 연출 설정. 비우면 기본 설정(Resources/Story/Fx/SlashFlashSettings)")]
    public SlashFlashSettings memorySlash;
    [Tooltip("예전 기억 장면용: Resources/Story/Prologue/ 의 인트로 컷 그림 이름. 비우면 기억 장면을 건너뛴다")]
    public string memoryShot = "Intro_C08_Cut";
    [Tooltip("예전 기억 장면용: 칼 선이 머무는 시간")]
    [Min(0.3f)] public float memoryHold = 1.1f;

    [Header("대사")]
    public DialogueData.Line[] garamLines = new DialogueData.Line[0];
    public DialogueData.Line[] runLines = new DialogueData.Line[0];

    private bool playing, done;

    private void Awake()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;
        if (gameObject.scene.name == GaramChaseSection.RemovedStoryScene)
        {
            done = true;
            enabled = false;
            return;
        }
        done = RunState.Current != null && RunState.Current.HasFlag(Flag);
        if (!done && chase != null) chase.HeldForIntro = true;
    }

    private void OnTriggerEnter2D(Collider2D other) => TryStart(other);

    private void OnTriggerStay2D(Collider2D other) => TryStart(other);

    private void TryStart(Collider2D other)
    {
        if (done || playing) return;
        PlayerActor p = other.GetComponentInParent<PlayerActor>();
        if (p == null) return;
        if (waitForGround && !p.isGrounded) return;
        StartCoroutine(Play(p));
    }

    private IEnumerator Play(PlayerActor p)
    {
        playing = true;
        StoryStage stage = StoryStage.On(gameObject);
        stage.Lock(p);
        stage.Bars(true);
        yield return StoryStage.WaitReal(0.3f);

        // 등 뒤에서 그을음이 뭉친다
        SpriteRenderer psr = p.sr;
        int layer = psr != null ? psr.sortingLayerID : 0;
        int order = psr != null ? psr.sortingOrder - 1 : 0;
        Vector3 pp = p.transform.position;
        float back = p.isFacingRight ? -1f : 1f;
        StartCoroutine(stage.Flash(new Color(0.02f, 0.02f, 0.03f, 0.8f), 0.3f));
        GaramGreybox garam = GaramGreybox.Create(new Vector2(pp.x + back * appearBehind, pp.y), pp.z, layer, order);
        CameraShake.Shake(0.25f);
        yield return StoryStage.WaitReal(0.35f);
        p.isFacingRight = back > 0f;   // 뒤돌아본다
        yield return StoryStage.WaitReal(0.4f);

        yield return StoryStage.Talk(garamLines);

        // 칼질
        garam.Strike();
        HitStop.Freeze(0.12f, 0.1f);
        CameraShake.Shake(CameraShake.Medium);
        yield return stage.Flash(new Color(0.9f, 0.2f, 0.15f, 0.45f), 0.18f);
        yield return StoryStage.WaitReal(0.3f);

        // 기억: 나를 벤 검은 검사 (자막 없음)
        if (playMemory && useSlashFlash)
        {
            yield return SlashFlash.Play(memorySlash);
            yield return StoryStage.WaitReal(0.2f);
        }
        else if (playMemory && !string.IsNullOrEmpty(memoryShot))
        {
            yield return MemoryFlash.Play(memoryShot, 0.45f, memoryHold, 0.5f);
            yield return StoryStage.WaitReal(0.2f);
        }

        p.isFacingRight = back < 0f;   // 다시 도망갈 쪽
        yield return StoryStage.WaitReal(0.3f);

        yield return StoryStage.Talk(runLines);

        garam.Vanish(0.15f);
        stage.Bars(false);
        stage.Unlock();
        RunState.Current?.SetFlag(Flag);
        done = true;
        playing = false;

        if (chase != null)
        {
            chase.HeldForIntro = false;
            chase.Begin(p);
        }
    }
}
