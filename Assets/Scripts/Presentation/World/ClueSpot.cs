using System;
using System.Collections;
using UnityEngine;
using ProjectLx.PlayerRuntime;

/// <summary>
/// 살필 수 있는 단서. 가까이 가서 ↑(관찰)를 누르면:
///   조작 잠김 → 그 순간 화면을 찍어 둠 → 빛이 터짐(ClueAura) → 수록 정보 창이 펼쳐짐 → Z로 닫으면 끝.
/// 한 번 보면 "clue.아이디" 기록이 남는다 (빛이 약해진다). 다시 봐도 된다.
/// 무엇을 보여줄지는 그림 · 위 안내 패널(KeyPrompt) · 힌트 빛(ClueAura) 같은 다른 부품이 맡는다.
/// 이 물체에 Trigger 콜라이더가 있어야 한다.
/// </summary>
public class ClueSpot : MonoBehaviour, IInteractable
{
    [Tooltip("기록 이름 (clue.이 아이디). 다른 단서와 겹치지 않게")]
    public string id = "clue";
    public string interactionText = "관찰";

    [Header("수록 정보")]
    public string title = "";
    [Tooltip("금빛 한 줄 (무엇인지)")]
    public string summary = "";
    [Tooltip("기울인 글씨 (새겨진 글 · 떠오른 말)")]
    [TextArea(1, 3)] public string quote = "";
    [TextArea(2, 4)] public string body = "";
    [Tooltip("사진 칸에 찍을 자리 (이 물체 기준). 그림 가운데쯤")]
    public Vector3 photoOffset = new Vector3(0f, 1.5f, 0f);

    [Header("예전 방식 (수록 정보가 비었을 때 대사로)")]
    public string speaker = "나";
    public Sprite bust;
    [TextArea(2, 4)] public string[] lines = new string[0];

    /// <summary>살필 때마다 불린다.</summary>
    public event Action<ClueSpot> Inspected;

    public string InteractionText => interactionText;
    public string Flag => "clue." + id;
    public bool Seen => RunState.Current != null && RunState.Current.HasFlag(Flag);

    private PlayerActor nearby;
    private bool busy;

    public void Interact(PlayerActor player)
    {
        if (busy || DialogueBox.IsBusy || ArchivePanel.IsOpen) return;
        StartCoroutine(Observe(player));
    }

    private IEnumerator Observe(PlayerActor player)
    {
        busy = true;
        StoryStage stage = StoryStage.On(gameObject);
        stage.Lock(player);
        KeyPrompt prompt = GetComponent<KeyPrompt>();
        if (prompt != null) prompt.enabled = false;

        if (string.IsNullOrEmpty(title))
        {
            yield return StoryStage.Talk(OldLines());
        }
        else
        {
            // 접히는 안내 패널이 안 찍히게 잠깐 기다렸다가 화면을 찍는다
            yield return StoryStage.WaitReal(0.28f);
            yield return new WaitForEndOfFrame();
            Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
            Rect uv = PhotoRect(shot);

            ClueAura aura = GetComponent<ClueAura>();
            if (aura != null) aura.Burst();
            CameraShake.Shake(0.15f);
            yield return stage.Flash(new Color(0.9f, 1f, 0.97f, 0.55f), 0.3f);

            bool closed = false;
            ArchivePanel.Show(new ArchivePanel.Entry { title = title, summary = summary, quote = quote, body = body },
                shot, uv, () => closed = true);
            while (!closed) yield return null;
            Destroy(shot);
        }

        RunState.Current?.SetFlag(Flag);
        Inspected?.Invoke(this);
        stage.Unlock();
        if (prompt != null) prompt.enabled = true;
        busy = false;
    }

    // 사진 칸(가로로 긴 2.8:1)에 맞게 단서 둘레를 잘라낸다
    private Rect PhotoRect(Texture2D shot)
    {
        Camera cam = Camera.main;
        Vector2 c = cam != null ? (Vector2)cam.WorldToViewportPoint(transform.position + photoOffset) : new Vector2(0.5f, 0.5f);
        float w = 0.46f;
        float h = w * shot.width / shot.height / 2.8f;
        float x = Mathf.Clamp(c.x - w * 0.5f, 0f, 1f - w);
        float y = Mathf.Clamp(c.y - h * 0.5f, 0f, 1f - h);
        return new Rect(x, y, w, h);
    }

    private DialogueData.Line[] OldLines()
    {
        var l = new DialogueData.Line[lines.Length];
        for (int i = 0; i < lines.Length; i++)
            l[i] = new DialogueData.Line { speaker = speaker, bust = bust, side = DialogueData.BustSide.Left, text = lines[i] };
        return l;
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
