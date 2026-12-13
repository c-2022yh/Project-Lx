using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using ProjectLx.PlayerRuntime;

/// <summary>
/// 짧은 연출에 쓰는 무대 도구. 연출 오브젝트에 붙여서 쓴다 (상속 대신 붙이는 부품).
///   - 조작 잠금: Player 액션 맵을 끈다. 대화창이 닫히면서 맵을 다시 켜도 잠긴 동안은 다시 끈다.
///   - 위아래 검은 띠 (영화처럼)
///   - 화면 번쩍임
///   - 대사 띄우고 다 볼 때까지 기다리기
/// 플레이어 코드·프리팹은 고치지 않는다.
/// </summary>
public class StoryStage : MonoBehaviour
{
    private const float BarHeight = 0.11f;   // 화면 높이 비율
    private const float BarSpeed = 5f;

    private PlayerActor player;
    private InputActionMap map;
    private bool locked;

    private RectTransform top, bottom;
    private Image flash;
    private float bars, barsTarget;

    public static StoryStage On(GameObject host)
    {
        StoryStage s = host.GetComponent<StoryStage>();
        return s != null ? s : host.AddComponent<StoryStage>();
    }

    // ── 조작 잠금 ──

    public void Lock(PlayerActor p)
    {
        player = p;
        PlayerInput input = p != null ? p.GetComponent<PlayerInput>() : null;
        map = input != null && input.actions != null ? input.actions.FindActionMap("Player", false) : null;
        locked = true;
        Hold();
    }

    public void Unlock()
    {
        if (!locked) return;
        locked = false;
        if (map == null) return;
        if (UIManager.Instance != null) UIManager.Instance.RefreshInputBlock();   // 다른 창이 떠 있으면 계속 막힌다
        else map.Enable();
    }

    private void Hold()
    {
        if (player != null)
        {
            player.moveInput = Vector2.zero;
            player.ClearBufferedActionInputs();
            if (player.rb != null) player.rb.linearVelocity = new Vector2(0f, player.rb.linearVelocity.y);
        }
        if (map != null && map.enabled) map.Disable();
    }

    private void LateUpdate()
    {
        if (locked && map != null && map.enabled) Hold();
        if (Mathf.Approximately(bars, barsTarget)) return;
        bars = Mathf.MoveTowards(bars, barsTarget, Time.unscaledDeltaTime * BarSpeed);
        ApplyBars();
    }

    private void OnDisable()
    {
        Unlock();
        bars = barsTarget = 0f;
        ApplyBars();
        if (flash != null) flash.enabled = false;
    }

    // ── 검은 띠 · 번쩍임 ──

    public void Bars(bool on)
    {
        EnsureOverlay();
        barsTarget = on ? 1f : 0f;
    }

    public IEnumerator Flash(Color color, float time)
    {
        EnsureOverlay();
        flash.enabled = true;
        for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
        {
            Color c = color;
            c.a = color.a * (1f - t / time);
            flash.color = c;
            yield return null;
        }
        flash.enabled = false;
    }

    private void ApplyBars()
    {
        if (top == null) return;
        float h = BarHeight * Mathf.SmoothStep(0f, 1f, bars);
        top.anchorMin = new Vector2(0f, 1f - h);
        bottom.anchorMax = new Vector2(1f, h);
    }

    private void EnsureOverlay()
    {
        if (top != null) return;
        var root = new GameObject("Stage_Overlay", typeof(RectTransform), typeof(Canvas));
        root.transform.SetParent(transform, false);
        Canvas c = root.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 470;   // 획득 알림(500)·대화창(505) 아래

        top = Panel(root.transform, "Bar_Top", new Vector2(0f, 1f), Vector2.one, Color.black).rectTransform;
        bottom = Panel(root.transform, "Bar_Bottom", Vector2.zero, new Vector2(1f, 0f), Color.black).rectTransform;
        flash = Panel(root.transform, "Flash", Vector2.zero, Vector2.one, Color.clear);
        flash.enabled = false;
        ApplyBars();
    }

    private static Image Panel(Transform parent, string name, Vector2 min, Vector2 max, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Image img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        RectTransform r = img.rectTransform;
        r.anchorMin = min;
        r.anchorMax = max;
        r.offsetMin = r.offsetMax = Vector2.zero;
        return img;
    }

    // ── 대사 ──

    /// <summary>대사를 띄우고 다 넘길 때까지 기다린다.</summary>
    public static IEnumerator Talk(DialogueData.Line[] lines)
    {
        if (lines == null || lines.Length == 0) yield break;
        var data = ScriptableObject.CreateInstance<DialogueData>();
        data.style = DialogueData.Style.Box;
        data.lines = lines;
        DialogueBox.Play(data);
        yield return null;
        while (DialogueBox.IsBusy) yield return null;
        Destroy(data);
    }

    public static IEnumerator WaitReal(float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) yield return null;
    }
}
