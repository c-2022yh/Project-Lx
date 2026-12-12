using System.Collections;
using UnityEngine;
using ProjectLx.PlayerRuntime;

/// <summary>
/// 여닫이·미닫이 문. 가까이 가서 ↑(상호작용)를 누르면 열린다.
///   닫혀 있는 동안 solid(충돌 상자)가 길을 막고, 열리면 문짝 그림(panel)이 openOffset만큼 밀려 들어가며 solid가 꺼진다.
///   한 판에 한 번 열면 "door.아이디" 기록이 남아, 다시 들어와도 열린 채로 시작한다.
/// 이 물체에 Trigger 콜라이더가 있어야 한다 (가까이 왔는지 보는 범위). 안내 패널은 KeyPrompt를 같이 붙인다.
/// </summary>
public class StoryDoor : MonoBehaviour, IInteractable
{
    [Tooltip("기록 이름 (door.이 아이디). 다른 문과 겹치지 않게")]
    public string id = "door";
    public string interactionText = "문 열기";

    [Tooltip("움직일 문짝 그림")]
    public Transform panel;
    [Tooltip("열릴 때 문짝이 움직이는 양 (월드, 문짝 기준)")]
    public Vector3 openOffset = new Vector3(0f, 0f, 0f);
    [Tooltip("열리면서 문짝을 얼마나 흐리게 할지 (1 = 그대로, 0 = 다 사라짐)")]
    [Range(0f, 1f)] public float openAlpha = 0.35f;
    [Min(0.05f)] public float openTime = 0.45f;

    [Tooltip("닫혀 있을 때 길을 막는 충돌 상자")]
    public Collider2D solid;

    public SoundCue openSound = new SoundCue();

    public string InteractionText => interactionText;
    public string Flag => "door." + id;
    public bool IsOpen { get; private set; }

    private PlayerActor nearby;
    private Vector3 closedPos;

    private void Awake()
    {
        if (panel != null) closedPos = panel.localPosition;
    }

    private void Start()
    {
        if (RunState.Current != null && RunState.Current.HasFlag(Flag)) SetOpen(1f);
    }

    public void Interact(PlayerActor player)
    {
        if (IsOpen) return;
        IsOpen = true;
        RunState.Current?.SetFlag(Flag);
        if (nearby != null) nearby.ClearInteractable(this);
        KeyPrompt prompt = GetComponent<KeyPrompt>();
        if (prompt != null) prompt.enabled = false;
        GameAudio.Play(openSound, transform.position, transform);
        StartCoroutine(Open());
    }

    private IEnumerator Open()
    {
        if (solid != null) solid.enabled = false;   // 길은 바로 열고, 그림만 천천히 움직인다
        for (float t = 0f; t < openTime; t += Time.deltaTime)
        {
            SetOpen(Mathf.SmoothStep(0f, 1f, t / openTime));
            yield return null;
        }
        SetOpen(1f);
    }

    private void SetOpen(float k)
    {
        if (k >= 1f)
        {
            IsOpen = true;
            if (solid != null) solid.enabled = false;
            KeyPrompt prompt = GetComponent<KeyPrompt>();
            if (prompt != null) prompt.enabled = false;
        }
        if (panel == null) return;
        panel.localPosition = closedPos + openOffset * k;
        foreach (SpriteRenderer r in panel.GetComponentsInChildren<SpriteRenderer>(true))
        {
            Color c = r.color;
            c.a = Mathf.Lerp(1f, openAlpha, k);
            r.color = c;
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (IsOpen) return;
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
