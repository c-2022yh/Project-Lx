using System.Collections;
using ProjectLx.PlayerRuntime;
using UnityEngine;

/// <summary>
/// 열쇠(기록 하나)가 있어야 열리는 문. StoryDoor와 같이 쓴다 (상속 없음).
///   구성: 문 뿌리 아래
///     - 막는 벽 (Collider2D, StoryDoor.solid로 연결)
///     - 문짝 그림 (StoryDoor.panel)
///     - 잠김 안내: 이 컴포넌트 + Trigger + KeyPrompt. 열쇠가 없을 때 ↑를 누르면 lockedLines를 띄운다.
///     - opener: StoryDoor + Trigger + KeyPrompt (처음엔 꺼 둠). 열쇠가 생기면 이쪽을 켜고 안내를 끈다.
///   이미 연 문(door.아이디 기록)이면 StoryDoor가 스스로 열린 채로 시작한다.
/// 대사 글은 lockedLines에서 고친다.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class StoryKeyLock : MonoBehaviour, IInteractable
{
    [Tooltip("이 기록이 있으면 열 수 있다 (예: wt06.keyring)")]
    public string keyFlag = "wt06.keyring";
    public string interactionText = "잠겨 있다";
    [Tooltip("열쇠가 생기면 켤 StoryDoor 오브젝트")]
    public GameObject opener;
    [Tooltip("열쇠 없이 ↑를 눌렀을 때 대사")]
    public DialogueData.Line[] lockedLines = new DialogueData.Line[0];

    public string InteractionText => interactionText;

    private PlayerActor nearby;
    private bool talking;

    private void Awake() => GetComponent<Collider2D>().isTrigger = true;

    private void Start() => Refresh();

    private void Update()
    {
        if (HasKey) Refresh();
    }

    private bool HasKey => RunState.Current != null && RunState.Current.HasFlag(keyFlag);

    private void Refresh()
    {
        if (!HasKey) return;
        if (opener != null && !opener.activeSelf) opener.SetActive(true);
        if (nearby != null) nearby.ClearInteractable(this);
        nearby = null;
        gameObject.SetActive(false);
    }

    public void Interact(PlayerActor player)
    {
        if (HasKey) { Refresh(); return; }
        if (!talking) StartCoroutine(Talk());
    }

    private IEnumerator Talk()
    {
        talking = true;
        yield return StoryStage.Talk(lockedLines);
        talking = false;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        var p = other.GetComponentInParent<PlayerActor>();
        if (p == null) return;
        nearby = p;
        p.SetInteractable(this);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        var p = other.GetComponentInParent<PlayerActor>();
        if (p == null || p != nearby) return;
        p.ClearInteractable(this);
        nearby = null;
    }

    private void OnDisable()
    {
        if (nearby != null) nearby.ClearInteractable(this);
        nearby = null;
    }
}
