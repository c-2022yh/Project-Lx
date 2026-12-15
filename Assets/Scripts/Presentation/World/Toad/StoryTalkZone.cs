using System.Collections;
using ProjectLx.PlayerRuntime;
using UnityEngine;

/// <summary>
/// 지나가면 대사가 한 번 나오는 칸 (주인공 혼잣말 · 보주 말 · 들려오는 소리).
///   - 처음 들어올 때 한 번. 보면 flag 기록이 남아 다시 들어와도 안 나온다.
///   - needFlag를 넣으면 그 기록이 있을 때만, blockFlag를 넣으면 그 기록이 없을 때만 나온다.
///   - lockPlayer를 켜면 대사 동안 조작을 잠근다 (StoryStage를 붙여 씀, 상속 없음).
/// 대사 글은 이 컴포넌트의 lines에서 고친다.
/// </summary>
[RequireComponent(typeof(BoxCollider2D))]
public class StoryTalkZone : MonoBehaviour
{
    [Tooltip("한 번 보면 남는 기록 이름")]
    public string flag = "talk.zone";
    [Tooltip("이 기록이 있을 때만 나온다 (비우면 상관없음)")]
    public string needFlag = "";
    [Tooltip("이 기록이 있으면 안 나온다 (비우면 상관없음)")]
    public string blockFlag = "";
    [Tooltip("대사 동안 조작을 잠근다")]
    public bool lockPlayer;
    [Tooltip("들어오고 나서 대사가 뜨기까지 (초)")]
    [Min(0f)] public float delay = 0.2f;

    public DialogueData.Line[] lines = new DialogueData.Line[0];

    private bool playing;

    private void Reset() => GetComponent<BoxCollider2D>().isTrigger = true;
    private void Awake() => GetComponent<BoxCollider2D>().isTrigger = true;

    private bool Has(string f) => !string.IsNullOrEmpty(f) && RunState.Current != null && RunState.Current.HasFlag(f);

    private void OnTriggerEnter2D(Collider2D other) => TryPlay(other);
    private void OnTriggerStay2D(Collider2D other) => TryPlay(other);   // needFlag가 안에 있는 동안 생겨도 나오게

    private void TryPlay(Collider2D other)
    {
        if (playing || Has(flag)) return;
        if (!string.IsNullOrEmpty(needFlag) && !Has(needFlag)) return;
        if (Has(blockFlag)) return;
        PlayerActor p = other.GetComponentInParent<PlayerActor>();
        if (p == null) return;
        StartCoroutine(Play(p));
    }

    private IEnumerator Play(PlayerActor p)
    {
        playing = true;
        RunState.Current?.SetFlag(flag);
        if (delay > 0f) yield return StoryStage.WaitReal(delay);
        StoryStage stage = lockPlayer ? StoryStage.On(gameObject) : null;
        if (stage != null) stage.Lock(p);
        yield return StoryStage.Talk(lines);
        if (stage != null) stage.Unlock();
        playing = false;
    }
}
