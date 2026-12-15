using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 짧은 기억 장면: 검은 화면이 페이드인 → (그림이 있으면 그림) + 흰 칼 선이 화면을 가른다 → 페이드아웃.
/// 자막은 없다. 가람 첫 만남(GaramFirstMeeting)에서 칼질 뒤, 도망가기 전에 부른다.
///
/// 그림: Resources/Story/Prologue/ 에 있는 인트로 컷 그림을 이름으로 찾는다 (예: Intro_C08_Cut).
///   없으면 거의 검은 화면 위에 칼 선만 보인다 (임시 화면). 그림을 넣으면 바로 바뀐다.
/// 씬에 놓지 않는다. 부를 때 화면 위에 만들었다가 끝나면 지운다.
/// </summary>
public static class MemoryFlash
{
    private const int SortingOrder = 490;   // 추격 암전(480) 위, 획득 알림(500)·대화창(505) 아래

    public static IEnumerator Play(string shotFile, float fadeIn = 0.45f, float hold = 1.1f, float fadeOut = 0.5f)
    {
        GameObject root = new GameObject("MemoryFlash", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;
        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        CanvasGroup group = root.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;

        Image black = NewImage("Black", root.transform, new Color(0.01f, 0.01f, 0.015f, 1f));
        Stretch(black.rectTransform);

        Texture2D still = string.IsNullOrEmpty(shotFile) ? null : Resources.Load<Texture2D>(PrologueFilm.Folder + shotFile);
        RawImage picture = null;
        if (still != null)
        {
            GameObject go = new GameObject("Picture", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
            go.transform.SetParent(root.transform, false);
            picture = go.GetComponent<RawImage>();
            picture.texture = still;
            picture.raycastTarget = false;
            picture.color = new Color(0.75f, 0.75f, 0.78f, 1f);   // 기억이라 살짝 어둡게
            AspectRatioFitter fit = go.GetComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = (float)still.width / Mathf.Max(1, still.height);
        }

        // 흰 칼 선: 화면을 비스듬히 가로지른다
        Image slash = NewImage("Slash", root.transform, Color.white);
        RectTransform sr = slash.rectTransform;
        sr.anchorMin = sr.anchorMax = new Vector2(0.5f, 0.5f);
        sr.sizeDelta = new Vector2(2600f, 10f);
        sr.localRotation = Quaternion.Euler(0f, 0f, -18f);
        sr.localScale = new Vector3(0f, 1f, 1f);

        Image flash = NewImage("Flash", root.transform, new Color(1f, 1f, 1f, 0f));
        Stretch(flash.rectTransform);

        // 1) 페이드인
        for (float t = 0f; t < fadeIn; t += Time.unscaledDeltaTime)
        {
            group.alpha = t / fadeIn;
            yield return null;
        }
        group.alpha = 1f;
        yield return new WaitForSecondsRealtime(0.15f);

        // 2) 칼 선이 그어진다 (빠르게 늘어남 + 흰 번쩍)
        const float draw = 0.12f;
        for (float t = 0f; t < draw; t += Time.unscaledDeltaTime)
        {
            float k = t / draw;
            sr.localScale = new Vector3(Mathf.SmoothStep(0f, 1f, k), 1f, 1f);
            yield return null;
        }
        sr.localScale = Vector3.one;
        CameraShake.Shake(0.2f);

        // 3) 선이 가늘어지며 사라지고 번쩍임이 빠진다
        float rest = Mathf.Max(0.2f, hold - 0.15f - draw);
        for (float t = 0f; t < rest; t += Time.unscaledDeltaTime)
        {
            float k = t / rest;
            flash.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.55f, 0f, Mathf.Clamp01(k * 3f)));
            sr.localScale = new Vector3(1f, Mathf.Lerp(1f, 0.15f, k), 1f);
            slash.color = new Color(1f, 1f, 1f, Mathf.Lerp(1f, 0f, k));
            yield return null;
        }

        // 4) 페이드아웃
        for (float t = 0f; t < fadeOut; t += Time.unscaledDeltaTime)
        {
            group.alpha = 1f - t / fadeOut;
            yield return null;
        }
        Object.Destroy(root);
    }

    private static Image NewImage(string name, Transform parent, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Image img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = new Vector2(-40f, -40f);
        r.offsetMax = new Vector2(40f, 40f);
    }
}
