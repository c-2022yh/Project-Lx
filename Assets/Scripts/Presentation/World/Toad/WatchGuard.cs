using System.Collections;
using ProjectLx.PlayerRuntime;
using UnityEngine;

/// <summary>
/// 보물 문지기 (싸우지 않는 감시꾼). 앞쪽 시야(sight)에 숨지 않은 플레이어가 들어오면 들켜서 returnPoint로 쫓겨난다.
///   - awaySeconds > 0 이면 고개를 돌린다: lookSeconds 동안 지켜보고, 돌리기 전 cue를 잠깐 띄운 뒤 awaySeconds 동안 반대쪽을 본다.
///     반대쪽을 보는 동안은 시야가 꺼진다 (그때 상자를 갈아타면 된다).
///   - awaySeconds = 0 이면 늘 지켜본다 (정문).
///   - 상자에 숨어 있으면(HideChest.PlayerHidden) 못 본다.
/// 구성: 이 오브젝트 아래 body(그림, 오른쪽을 보게 그린 그림), sight(PlayerSensor2D + Trigger), cue(돌아보기 전 표시, 없어도 됨),
///   sightArt(시야 범위를 보여 주는 반투명 그림. 오른쪽을 볼 때 기준으로 그린 그림. 지켜보는 동안만 보인다. 없어도 됨).
/// 고개를 돌리기 전 cueSeconds 동안 cue가 깜빡이고 시야 그림도 깜빡인다.
/// 대사 글은 caughtLines에서 고친다.
/// </summary>
public class WatchGuard : MonoBehaviour
{
    public SpriteRenderer body;
    public PlayerSensor2D sight;
    [Tooltip("고개를 돌리기 전에 잠깐 켜지는 표시")]
    public GameObject cue;
    [Tooltip("시야 범위를 보여 주는 반투명 그림 (sight 아래에 두면 같이 뒤집힌다)")]
    public SpriteRenderer sightArt;
    [Tooltip("돌아보기 직전 깜빡이는 빠르기 (초마다 몇 번)")]
    [Min(1f)] public float blinkRate = 8f;
    [Tooltip("처음에 오른쪽을 지켜보면 켬")]
    public bool watchRight;

    [Min(0.1f)] public float lookSeconds = 3.2f;
    [Tooltip("0이면 고개를 돌리지 않는다")]
    [Min(0f)] public float awaySeconds = 2.4f;
    [Min(0f)] public float cueSeconds = 0.7f;
    [Tooltip("시작할 때 순서를 얼마나 밀지 (초). 여러 문지기가 엇갈리게")]
    [Min(0f)] public float phase;

    public Transform returnPoint;
    public DialogueData.Line[] caughtLines = new DialogueData.Line[0];

    public bool Watching { get; private set; } = true;

    private float sightX;
    private bool catching;
    private Color sightColor = Color.white;

    private void Awake()
    {
        if (sight != null) sightX = Mathf.Abs(sight.transform.localPosition.x);
        if (sightArt != null) sightColor = sightArt.color;
        Face(watchRight);
        if (cue != null) cue.SetActive(false);
        ShowSight(true, 1f);
    }

    private void OnEnable() { if (awaySeconds > 0f) StartCoroutine(Turn()); }

    private void Face(bool right)
    {
        if (body != null) body.flipX = !right;
        if (sight != null)
        {
            Vector3 p = sight.transform.localPosition;
            p.x = right ? sightX : -sightX;
            sight.transform.localPosition = p;
        }
        if (sightArt != null) sightArt.flipX = !right;
    }

    private void ShowSight(bool on, float alpha)
    {
        if (sightArt == null) return;
        sightArt.enabled = on;
        Color c = sightColor; c.a *= alpha; sightArt.color = c;
    }

    // 돌아보기 직전: cue와 시야 그림이 같이 깜빡인다. watching = 지금 지켜보는 중인지 (시야를 보여 줄지)
    private IEnumerator Warn(bool watching)
    {
        float t = 0f;
        while (t < cueSeconds)
        {
            bool on = Mathf.Repeat(t * blinkRate, 1f) < 0.5f;
            if (cue != null) cue.SetActive(on);
            ShowSight(true, watching ? (on ? 1f : 0.35f) : (on ? 0.5f : 0f));
            yield return null;
            t += Time.deltaTime;
        }
        if (cue != null) cue.SetActive(false);
    }

    private IEnumerator Turn()
    {
        if (phase > 0f) yield return new WaitForSeconds(phase);
        while (true)
        {
            Watching = true; Face(watchRight); ShowSight(true, 1f);
            yield return new WaitForSeconds(Mathf.Max(0f, lookSeconds - cueSeconds));
            yield return Warn(true);
            Watching = false; Face(!watchRight); ShowSight(false, 0f);
            yield return new WaitForSeconds(Mathf.Max(0f, awaySeconds - cueSeconds));
            // 다시 돌아보기 직전: 원래 지켜보던 쪽 시야가 깜빡이며 미리 보인다
            Face(watchRight);   // 시야 그림을 원래 쪽으로 (판정은 Watching이 false라 아직 안 함)
            if (body != null) body.flipX = watchRight;   // 몸은 아직 반대쪽을 본다
            yield return Warn(false);
        }
    }

    private void Update()
    {
        if (catching || !Watching || sight == null || !sight.HasPlayer || HideChest.PlayerHidden) return;
        PlayerActor p = sight.Player != null ? sight.Player.GetComponentInParent<PlayerActor>() : null;
        if (p != null) StartCoroutine(Catch(p));
    }

    private IEnumerator Catch(PlayerActor p)
    {
        catching = true;
        StoryStage stage = StoryStage.On(gameObject);
        stage.Lock(p);
        if (cue != null) cue.SetActive(true);
        yield return StoryStage.Talk(caughtLines);
        if (cue != null) cue.SetActive(false);
        yield return stage.Flash(new Color(0f, 0f, 0f, 1f), 0.5f);
        if (returnPoint != null)
        {
            p.transform.position = returnPoint.position;
            if (p.rb != null) { p.rb.position = returnPoint.position; p.rb.linearVelocity = Vector2.zero; }
        }
        stage.Unlock();
        yield return new WaitForSeconds(0.5f);
        catching = false;
    }
}
