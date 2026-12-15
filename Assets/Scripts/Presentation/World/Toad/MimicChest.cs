using System.Collections;
using ProjectLx.PlayerRuntime;
using UnityEngine;

/// <summary>
/// 업구렁이가 흉내 낸 상자. 겉은 숨는 상자와 똑같고, 숨으려고 ↑를 누르면 문다 (피해 + 뒤로 밀림 + 대사).
///   한 번 물고 나면 정체가 드러난 그림(revealedArt)으로 바뀌고 더는 숨을 수 없다.
///   관찰 단서처럼 구별할 틈: 가끔 혀를 날름거리듯 tellArt가 잠깐 켜진다 (가까이 와 있을 때만).
/// 플레이어 코드는 건드리지 않고 체력 컴포넌트에 피해만 준다 (HazardTouch.HurtPlayer와 같은 길).
/// 대사 글은 biteLines에서 고친다.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class MimicChest : MonoBehaviour, IInteractable
{
    public string interactionText = "상자에 숨기";
    public GameObject closedArt;
    public GameObject revealedArt;
    [Tooltip("가끔 잠깐 켜지는 표시 (혀 · 눈빛)")]
    public GameObject tellArt;
    [Min(0.5f)] public float tellEvery = 3.5f;
    [Min(0)] public int damage = 20;
    public Vector2 push = new Vector2(7f, 6f);
    public SoundCue biteSound = new SoundCue();
    public DialogueData.Line[] biteLines = new DialogueData.Line[0];

    public string InteractionText => interactionText;

    private PlayerActor nearby;
    private bool revealed;
    private float tellAt;

    private void Awake()
    {
        GetComponent<Collider2D>().isTrigger = true;
        if (revealedArt != null) revealedArt.SetActive(false);
        if (tellArt != null) tellArt.SetActive(false);
        tellAt = Time.time + tellEvery;
    }

    private void Update()
    {
        if (revealed || tellArt == null || nearby == null || Time.time < tellAt) return;
        tellAt = Time.time + tellEvery;
        StartCoroutine(Tell());
    }

    private IEnumerator Tell()
    {
        tellArt.SetActive(true);
        yield return new WaitForSeconds(0.35f);
        if (tellArt != null) tellArt.SetActive(false);
    }

    public void Interact(PlayerActor p)
    {
        if (revealed || p == null || HideChest.PlayerHidden) return;
        revealed = true;
        if (nearby != null) nearby.ClearInteractable(this);
        nearby = null;
        KeyPrompt prompt = GetComponent<KeyPrompt>();
        if (prompt != null) prompt.enabled = false;
        if (closedArt != null) closedArt.SetActive(false);
        if (revealedArt != null) revealedArt.SetActive(true);
        if (tellArt != null) tellArt.SetActive(false);

        Collider2D body = p.GetComponentInChildren<Collider2D>();
        if (body != null) HazardTouch.HurtPlayer(body, damage, transform.position, biteSound);
        if (p.rb != null)
        {
            float dir = p.transform.position.x >= transform.position.x ? 1f : -1f;
            p.rb.linearVelocity = new Vector2(push.x * dir, push.y);
        }
        if (biteLines.Length > 0) StartCoroutine(StoryStage.Talk(biteLines));
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (revealed) return;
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
