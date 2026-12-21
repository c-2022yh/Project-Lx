using System.Collections;
using UnityEngine;
using ProjectLx.PlayerRuntime;

/// <summary>
/// 보주와의 첫 만남 (1막, 동굴 제단). 10초 안팎의 짧은 연출.
///   1. 제단 위 흐린 보주가 둥실 떠 있고, 가까이 가면 더 빨리 깜빡인다.
///   2. ↑(살피기) → 조작 잠김 · 위아래 검은 띠 → 보주가 떠올라 다가오고 빛이 번쩍
///   3. 대사 (보주 · 나) → 보주가 몸에 스며들며 진짜 보주를 얻는다
///   4. "이것도 챙겨!" → 클래스 유물 선택 또는 설정된 유물 획득.
/// 유물 인계까지 마치면 "story.orbMeeting" 기록이 남는다.
/// 무대 도구(StoryStage)·떠 있는 키(KeyPrompt)는 따로 붙은 부품이다.
/// </summary>
public class OrbMeeting : MonoBehaviour, IInteractable
{
    public const string Flag = "story.orbMeeting";

    [Header("그림")]
    public SpriteRenderer orb;
    public SpriteRenderer glow;

    [Header("주는 것")]
    [Tooltip("클래스 유물 고르기를 쓰지 않을 때만 주는 유물 (예전: 깃털구름 = 더블 점프)")]
    public RelicData relic;

    [Header("클래스 유물 고르기 (12.16: 깃털구름 대신)")]
    [Tooltip("보주가 건네는 자리에서 이 중 하나를 고른다. 비어 있으면 위 relic을 준다.")]
    public RelicData[] classChoices = new RelicData[0];
    [Tooltip("giftLines 중 몇 줄을 말한 뒤 고르기 창을 띄울지 (\"나가려면 이게 필요할거야\" 다음)")]
    public int choiceAfterLine = 2;
    [SerializeField] private RelicSelectionPanelUI relicSelectionPanel;

    [Header("대사")]
    public DialogueData.Line[] meetLines = new DialogueData.Line[0];
    public DialogueData.Line[] giftLines = new DialogueData.Line[0];

    private PlayerActor nearby;
    private bool playing, done;
    private bool classChoicePending;
    private Vector3 home;
    private Color glowColor;

    public string InteractionText => "살피기";

    private void Start()
    {
        if (orb != null) home = orb.transform.position;
        if (glow != null) glowColor = glow.color;

        PlayerActor p = FindAnyObjectByType<PlayerActor>();
        PlayerEnergyComponent energy = p != null ? p.GetComponent<PlayerEnergyComponent>() : null;
        bool alreadyMet = RunState.Current != null && RunState.Current.HasFlag(Flag);
        if (!alreadyMet && energy != null && energy.HasOrb && HasClassChoices())
            classChoicePending = true;
        else if (alreadyMet || (energy != null && energy.HasOrb))
            Finish();
    }

    private void Update()
    {
        if (done || playing || orb == null) return;
        // 둥실 · 가까이 오면 더 빨리 깜빡임
        float near = nearby != null ? 1f : 0f;
        orb.transform.position = home + Vector3.up * (Mathf.Sin(Time.time * 1.6f) * 0.08f);
        if (glow == null) return;
        float speed = Mathf.Lerp(1.4f, 4.5f, near);
        float k = 0.5f + 0.5f * Mathf.Sin(Time.time * speed);
        Color c = glowColor;
        c.a = glowColor.a * Mathf.Lerp(0.35f, 1f, k * (0.6f + 0.4f * near));
        glow.color = c;
        glow.transform.position = orb.transform.position;
    }

    public void Interact(PlayerActor player)
    {
        if (done || playing || DialogueBox.IsBusy || player == null) return;
        StartCoroutine(Play(player));
    }

    private IEnumerator Play(PlayerActor p)
    {
        playing = true;
        p.ClearInteractable(this);
        SetPrompt(false);
        StoryStage stage = StoryStage.On(gameObject);
        stage.Lock(p);
        stage.Bars(true);
        yield return StoryStage.WaitReal(0.45f);

        if (!classChoicePending)
            yield return MeetOrb(p, stage);

        PlayerRelicManager relics = p.GetComponent<PlayerRelicManager>();
        if (HasClassChoices())
        {
            int split = Mathf.Clamp(choiceAfterLine, 0, giftLines.Length);
            if (!classChoicePending)
                yield return StoryStage.Talk(Slice(giftLines, 0, split));

            classChoicePending = true;
            yield return ChooseClass(relics);
            if (!classChoicePending)
                yield return StoryStage.Talk(Slice(giftLines, split, giftLines.Length - split));
        }
        else
        {
            yield return StoryStage.Talk(giftLines);
            if (relic != null && relics != null && !relics.HasRelic(relic) && relics.AcquireRelic(relic))
            {
                relics.EquipRelic(relic);
                yield return null;
                yield return null;
                while (AcquirePopup.IsOpen) yield return null;
            }
        }

        stage.Bars(false);
        yield return StoryStage.WaitReal(0.2f);
        stage.Unlock();
        if (classChoicePending)
        {
            playing = false;
            SetPrompt(true);
            if (nearby == p) p.SetInteractable(this);
            yield break;
        }

        RunState.Current?.SetFlag(Flag);
        Finish();
    }

    private IEnumerator MeetOrb(PlayerActor p, StoryStage stage)
    {
        // 보주가 떠올라 다가온다
        Vector3 from = orb.transform.position;
        Vector3 to = p.transform.position + new Vector3(p.isFacingRight ? 1.1f : -1.1f, 1.6f, 0f);
        yield return Move(from, to, 0.9f, 1f, 1.6f);
        CameraShake.Shake(0.2f);
        yield return stage.Flash(new Color(1f, 0.97f, 0.9f, 0.85f), 0.35f);

        yield return StoryStage.Talk(meetLines);

        // 몸에 스며든다 → 진짜 보주
        yield return Move(orb.transform.position, p.transform.position + Vector3.up * 0.8f, 0.35f, 0f, 0.2f);
        orb.enabled = false;
        if (glow != null) glow.enabled = false;
        PlayerEnergyComponent energy = p.GetComponent<PlayerEnergyComponent>();
        if (energy != null && !energy.HasOrb) energy.AcquireOrb();
        yield return stage.Flash(new Color(0.85f, 0.85f, 1f, 0.5f), 0.25f);
        yield return StoryStage.WaitReal(0.4f);
    }

    private bool HasClassChoices()
    {
        if (classChoices == null) return false;
        foreach (RelicData r in classChoices) if (r != null && r.IsClassRelic) return true;
        return false;
    }

    private IEnumerator ChooseClass(PlayerRelicManager relics)
    {
        if (relics == null)
        {
            Debug.LogWarning("[OrbMeeting] 플레이어의 PlayerRelicManager를 찾지 못했어요.", this);
            yield break;
        }

        foreach (RelicData equipped in relics.EquippedRelics)
        {
            if (equipped == null || !equipped.IsClassRelic) continue;
            CompleteClassChoice();
            yield break;
        }

        if (relicSelectionPanel == null)
            relicSelectionPanel = FindFirstObjectByType<RelicSelectionPanelUI>(FindObjectsInactive.Include);
        if (relicSelectionPanel == null)
        {
            Debug.LogWarning("[OrbMeeting] RelicSelectionPanelUI를 씬의 Canvas에 연결해 주세요.", this);
            yield break;
        }

        if (!relicSelectionPanel.OpenClassSelection(classChoices, relics, CompleteClassChoice))
            yield break;

        while (RelicSelectionPanelUI.IsOpen) yield return null;
        yield return null;
        while (AcquirePopup.IsOpen) yield return null;
    }

    private void CompleteClassChoice()
    {
        classChoicePending = false;
        RunState.Current?.SetFlag(ClassChosenFlag);
    }

    public const string ClassChosenFlag = "story.classChosen";

    private static DialogueData.Line[] Slice(DialogueData.Line[] src, int start, int count)
    {
        if (src == null || count <= 0) return new DialogueData.Line[0];
        var dst = new DialogueData.Line[count];
        System.Array.Copy(src, start, dst, 0, count);
        return dst;
    }

    // 위치·크기·밝기를 같이 옮긴다 (보주 + 빛)
    private IEnumerator Move(Vector3 from, Vector3 to, float time, float alphaTo, float glowScaleTo)
    {
        float a0 = orb.color.a;
        Vector3 g0 = glow != null ? glow.transform.localScale : Vector3.one;
        for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / time);
            orb.transform.position = Vector3.Lerp(from, to, k);
            Color c = orb.color;
            c.a = Mathf.Lerp(a0, alphaTo, k);
            orb.color = c;
            if (glow != null)
            {
                glow.transform.position = orb.transform.position;
                glow.transform.localScale = Vector3.Lerp(g0, g0 * glowScaleTo, k);
                Color gc = glowColor;
                gc.a = Mathf.Lerp(glowColor.a, alphaTo > 0f ? 1f : 0f, k);
                glow.color = gc;
            }
            yield return null;
        }
    }

    private void Finish()
    {
        done = true;
        playing = false;
        if (orb != null) orb.enabled = false;
        if (glow != null) glow.enabled = false;
        SetPrompt(false);
        if (nearby != null) nearby.ClearInteractable(this);
        nearby = null;
    }

    private void SetPrompt(bool on)
    {
        KeyPrompt prompt = GetComponent<KeyPrompt>();
        if (prompt != null) prompt.enabled = on;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (done || playing) return;
        PlayerActor p = other.GetComponentInParent<PlayerActor>();
        if (p == null) return;
        nearby = p;
        p.SetInteractable(this);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        PlayerActor p = other.GetComponentInParent<PlayerActor>();
        if (p == null || p != nearby) return;
        p.ClearInteractable(this);
        nearby = null;
    }
}
