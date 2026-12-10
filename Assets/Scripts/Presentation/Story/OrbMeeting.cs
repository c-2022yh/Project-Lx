using System.Collections;
using UnityEngine;
using ProjectLx.PlayerRuntime;

/// <summary>
/// 보주와의 첫 만남 (1막, 동굴 제단). 10초 안팎의 짧은 연출.
///   1. 제단 위 흐린 보주가 둥실 떠 있고, 가까이 가면 더 빨리 깜빡인다.
///   2. ↑(살피기) → 조작 잠김 · 위아래 검은 띠 → 보주가 떠올라 다가오고 빛이 번쩍
///   3. 대사 (보주 · 나) → 보주가 몸에 스며들며 진짜 보주를 얻는다
///   4. "이것도 챙겨!" → 깃털구름 유물 (공중 점프 +1 = 더블 점프). 획득 알림창이 뜬다.
/// 한 번 보면 "story.orbMeeting" 기록이 남고, 이미 보주가 있으면 연출 없이 사라진다.
/// 무대 도구(StoryStage)·떠 있는 키(KeyPrompt)는 따로 붙은 부품이다.
/// </summary>
public class OrbMeeting : MonoBehaviour, IInteractable
{
    public const string Flag = "story.orbMeeting";

    [Header("그림")]
    public SpriteRenderer orb;
    public SpriteRenderer glow;

    [Header("주는 것")]
    [Tooltip("보주를 얻은 뒤 받는 유물 (깃털구름 = 더블 점프)")]
    public RelicData relic;

    [Header("대사")]
    public DialogueData.Line[] meetLines = new DialogueData.Line[0];
    public DialogueData.Line[] giftLines = new DialogueData.Line[0];

    private PlayerActor nearby;
    private bool playing, done;
    private Vector3 home;
    private Color glowColor;

    public string InteractionText => "살피기";

    private void Start()
    {
        if (orb != null) home = orb.transform.position;
        if (glow != null) glowColor = glow.color;

        PlayerActor p = FindAnyObjectByType<PlayerActor>();
        PlayerEnergyComponent energy = p != null ? p.GetComponent<PlayerEnergyComponent>() : null;
        if ((RunState.Current != null && RunState.Current.HasFlag(Flag)) || (energy != null && energy.HasOrb))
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

        // 유물
        yield return StoryStage.Talk(giftLines);
        PlayerRelicManager relics = p.GetComponent<PlayerRelicManager>();
        if (relic != null && relics != null && !relics.HasRelic(relic) && relics.AcquireRelic(relic))
        {
            relics.EquipRelic(relic);
            yield return null;
            yield return null;
            while (AcquirePopup.IsOpen) yield return null;   // 획득 알림창 닫을 때까지
        }

        stage.Bars(false);
        yield return StoryStage.WaitReal(0.2f);
        stage.Unlock();
        RunState.Current?.SetFlag(Flag);
        Finish();
        // 더블 점프 안내는 기둥 구간의 안내 영역(TutorialTrigger: DoubleJump)이 필요한 순간에 띄운다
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
