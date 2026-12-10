using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 번쩍 펼침 / 번쩍 접힘 (팝인·팝아웃 연출). 안내 패널과 수록 정보 창이 붙여 쓴다.
///   펼침 0.34초: 하얀 선 → 옆으로 펴짐 → 위아래로 펴짐(살짝 넘쳤다 돌아옴) → 하양이 빠지며 내용이 보임
///   접힘 0.26초: 내용이 빠지고 하얗게 → 납작하게 → 옆으로 줄어들어 사라짐
/// 게임이 멈춰 있어도(시간 0) 돈다.
/// </summary>
public class PopFold : MonoBehaviour
{
    public float showTime = 0.34f;
    public float hideTime = 0.26f;

    [Tooltip("하얗게 번쩍이는 덮개 (맨 위)")]
    public Image flash;
    [Tooltip("펼친 뒤에 보이는 내용")]
    public CanvasGroup content;

    private RectTransform rt;
    private float t = -1f;
    private bool showing;
    private Action onHidden;

    /// <summary>펼쳐져 있거나 펼치는 중</summary>
    public bool IsShown => showing;
    public bool IsAnimating => t >= 0f;

    private void Awake() => rt = (RectTransform)transform;

    public void Show()
    {
        gameObject.SetActive(true);
        if (rt == null) rt = (RectTransform)transform;
        if (showing && t < 0f) return;
        showing = true;
        onHidden = null;
        t = 0f;
        Apply();
    }

    public void Hide(Action done = null)
    {
        if (!showing && !gameObject.activeSelf) { done?.Invoke(); return; }
        if (!showing) { onHidden += done; return; }
        showing = false;
        onHidden = done;
        t = 0f;
        Apply();
    }

    /// <summary>연출 없이 바로 숨긴다.</summary>
    public void HideNow()
    {
        showing = false;
        t = -1f;
        gameObject.SetActive(false);
    }

    private void Update()
    {
        if (t < 0f) return;
        t += Time.unscaledDeltaTime / (showing ? showTime : hideTime);
        if (t >= 1f)
        {
            t = 1f;
            Apply();
            t = -1f;
            if (!showing)
            {
                gameObject.SetActive(false);
                Action a = onHidden;
                onHidden = null;
                a?.Invoke();
            }
            return;
        }
        Apply();
    }

    private void Apply()
    {
        float p = Mathf.Clamp01(t < 0f ? 1f : t);
        float sx, sy, white, alpha;
        if (showing)
        {
            if (p < 0.38f) { float k = Ease(p / 0.38f); sx = Mathf.Lerp(0.04f, 1.04f, k); sy = 0.05f; }
            else if (p < 0.72f) { float k = Ease((p - 0.38f) / 0.34f); sx = Mathf.Lerp(1.04f, 1f, k); sy = Mathf.Lerp(0.05f, 1.06f, k); }
            else { float k = Ease((p - 0.72f) / 0.28f); sx = 1f; sy = Mathf.Lerp(1.06f, 1f, k); }
            white = p < 0.55f ? 1f : 1f - (p - 0.55f) / 0.45f;
            alpha = p < 0.6f ? 0f : (p - 0.6f) / 0.4f;
        }
        else
        {
            if (p < 0.35f) { float k = p / 0.35f; sx = Mathf.Lerp(1f, 1.03f, k); sy = 1f; }
            else if (p < 0.65f) { float k = EaseIn((p - 0.35f) / 0.3f); sx = 1.03f; sy = Mathf.Lerp(1f, 0.05f, k); }
            else { float k = EaseIn((p - 0.65f) / 0.35f); sx = Mathf.Lerp(1.03f, 0f, k); sy = 0.05f; }
            white = Mathf.Clamp01(p / 0.3f);
            alpha = 1f - Mathf.Clamp01(p / 0.35f);
        }
        rt.localScale = new Vector3(sx, sy, 1f);
        if (flash != null)
        {
            Color c = flash.color;
            c.a = white;
            flash.color = c;
            flash.enabled = white > 0.001f;
        }
        if (content != null) content.alpha = alpha;
    }

    private static float Ease(float x) => 1f - (1f - x) * (1f - x) * (1f - x);
    private static float EaseIn(float x) => x * x;
}
