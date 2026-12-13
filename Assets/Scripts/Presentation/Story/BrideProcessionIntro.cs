using System.Collections;
using ProjectLx.PlayerRuntime;
using UnityEngine;

/// <summary>
/// 맵4 중문: 혼례가 이미 시작돼 신부 행렬이 안쪽(마당 쪽)으로 지나가는 도입 장면. 트리거에 처음 들어오면 한 번.
///   1. 조작 잠김 · 검은 띠 · 카메라는 그대로
///   2. 신부 행렬(procession 아래 그림들)이 오른쪽으로 걸어간다 (사람마다 BeatSway가 있으면 그대로 흔들림)
///   3. 대사 (보주 → 나)
///   4. 행렬이 마저 걸어가며 사라지고, 띠가 걷히고 조작이 풀린다
/// 한 번 보면 flag 기록이 남아 다시 들어와도 안 나온다 (행렬도 처음부터 꺼 둠).
/// 연출 도구는 StoryStage를 붙여 쓴다 (상속 없음). Player 코드 · 프리팹은 건드리지 않는다.
/// </summary>
[RequireComponent(typeof(BoxCollider2D))]
public class BrideProcessionIntro : MonoBehaviour
{
    [Tooltip("한 번 보면 남는 기록 이름")]
    public string flag = "story.wt04.brideProcession";

    [Header("행렬")]
    [Tooltip("움직일 행렬 묶음 (자식 그림들이 같이 움직인다)")]
    public Transform procession;
    [Tooltip("대사 전에 걸어가는 거리 (칸, 오른쪽이 +)")]
    public float walkBeforeTalk = 6f;
    [Tooltip("대사 뒤에 마저 걸어가는 거리 (칸)")]
    public float walkAfterTalk = 10f;
    [Tooltip("걷는 빠르기 (칸/초)")]
    [Min(0.1f)] public float walkSpeed = 2.2f;
    [Tooltip("마지막에 사라지는 시간 (초)")]
    [Min(0f)] public float fadeSeconds = 0.8f;

    [Header("대사")]
    public DialogueData.Line[] lines = new DialogueData.Line[0];

    private bool playing, done;

    private void Awake()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;
        done = RunState.Current != null && RunState.Current.HasFlag(flag);
        if (done && procession != null) procession.gameObject.SetActive(false);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (done || playing) return;
        PlayerActor p = other.GetComponentInParent<PlayerActor>();
        if (p == null) return;
        StartCoroutine(Play(p));
    }

    private IEnumerator Play(PlayerActor p)
    {
        playing = true;
        StoryStage stage = StoryStage.On(gameObject);
        stage.Lock(p);
        stage.Bars(true);
        if (procession != null) p.isFacingRight = procession.position.x >= p.transform.position.x;
        yield return StoryStage.WaitReal(0.4f);

        yield return Walk(walkBeforeTalk);
        yield return StoryStage.Talk(lines);

        stage.Bars(false);
        stage.Unlock();
        RunState.Current?.SetFlag(flag);
        done = true;

        // 조작이 풀린 뒤에도 행렬은 마저 걸어가 사라진다
        yield return Walk(walkAfterTalk, fadeSeconds);
        if (procession != null) procession.gameObject.SetActive(false);
        playing = false;
    }

    private IEnumerator Walk(float distance, float fadeAtEnd = 0f)
    {
        if (procession == null || Mathf.Approximately(distance, 0f)) yield break;
        var renderers = procession.GetComponentsInChildren<SpriteRenderer>(true);
        var startAlpha = new float[renderers.Length];
        for (int i = 0; i < renderers.Length; i++) startAlpha[i] = renderers[i].color.a;

        float time = Mathf.Abs(distance) / walkSpeed;
        Vector3 from = procession.position, to = from + new Vector3(distance, 0f, 0f);
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float k = t / time;
            procession.position = Vector3.Lerp(from, to, k);
            if (fadeAtEnd > 0f)
            {
                float left = time - t;
                float a = Mathf.Clamp01(left / fadeAtEnd);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Color c = renderers[i].color; c.a = startAlpha[i] * a; renderers[i].color = c;
                }
            }
            yield return null;
        }
        procession.position = to;
    }

    private void OnDrawGizmos()
    {
        var b = GetComponent<BoxCollider2D>();
        if (b == null) return;
        Gizmos.color = new Color(1f, 0.4f, 0.6f, 0.6f);
        Gizmos.DrawWireCube(transform.TransformPoint(b.offset), Vector3.Scale(b.size, transform.lossyScale));
        if (procession != null)
        {
            Gizmos.DrawLine(procession.position, procession.position + Vector3.right * (walkBeforeTalk + walkAfterTalk));
        }
    }
}
