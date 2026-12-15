using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 타이틀 "게임하기" 다음에 뜨는 작은 메뉴: 스토리 / 보스러시 (12.15).
///   스토리   → 지금처럼 저장 슬롯 → Intro → 맵1
///   보스러시 → 세이브 없이 보스러시 대기실 (BossRushRoute)
/// 조작법 화면(ControlGuideView)처럼 코드로 그려서 타이틀 씬은 고치지 않는다. Esc · X는 뒤로.
/// </summary>
public class PlayModeChooser : MonoBehaviour
{
    private static PlayModeChooser current;
    public static bool IsOpen => current != null;

    private Action onStory;
    private Action onBack;
    private Button first;
    private bool chosen;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => current = null;

    public static void Open(Action onStory, Action onBack)
    {
        if (current != null) return;
        GameObject go = new GameObject("[PlayModeChooser]");
        current = go.AddComponent<PlayModeChooser>();
        current.onStory = onStory;
        current.onBack = onBack;
        current.Build();
    }

    private void OnDestroy()
    {
        if (current == this) current = null;
    }

    private void Close(Action then)
    {
        if (current == this) current = null;
        Destroy(gameObject);
        then?.Invoke();
    }

    private void Update()
    {
        if (chosen) return;
        Keyboard kb = Keyboard.current;
        if (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.xKey.wasPressedThisFrame))
        {
            GameAudio.Play(GameSound.UIClick);
            Close(onBack);
            return;
        }

        if (EventSystem.current != null && first != null &&
            (EventSystem.current.currentSelectedGameObject == null || !EventSystem.current.currentSelectedGameObject.transform.IsChildOf(transform)))
            EventSystem.current.SetSelectedGameObject(first.gameObject);
    }

    private void Build()
    {
        TextMeshProUGUI anyText = FindAnyObjectByType<TextMeshProUGUI>();
        TMP_FontAsset font = anyText != null ? anyText.font : TMP_Settings.defaultFontAsset;

        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 460;   // 조작법 화면과 같은 층
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();

        RectTransform root = UnifiedStyle.NewRect("Root", transform);
        UnifiedStyle.Stretch(root);
        UnifiedStyle.Backdrop(root, 0.9f, 0.8f);

        TextMeshProUGUI title = UnifiedStyle.NewText("Title", root, font, "무엇을 할까요", 40f, UnifiedStyle.MoonText, TextAlignmentOptions.Center);
        title.characterSpacing = 18f;
        Center(title.rectTransform, 0f, 200f, 900f, 60f);

        first = CreateButton(root, font, "스토리", "여울을 따라 처음부터", 40f, UnifiedStyle.ButtonKind.Primary, () =>
        {
            chosen = true;
            Close(onStory);
        });
        CreateButton(root, font, "보스러시", "대기실에서 보스를 골라 바로 싸우기", -110f, UnifiedStyle.ButtonKind.Normal, () =>
        {
            chosen = true;
            Destroy(gameObject);
            BossRushRoute.StartFromTitle();
        });

        Navigation nav = new Navigation { mode = Navigation.Mode.Automatic };
        foreach (Button b in GetComponentsInChildren<Button>()) b.navigation = nav;

        TextMeshProUGUI hint = UnifiedStyle.NewText("Hint", root, font, "Esc  뒤로", 18f,
            new Color(UnifiedStyle.Text.r, UnifiedStyle.Text.g, UnifiedStyle.Text.b, 0.45f), TextAlignmentOptions.Center);
        Center(hint.rectTransform, 0f, -300f, 600f, 30f);

        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(first.gameObject);
    }

    private static Button CreateButton(Transform parent, TMP_FontAsset font, string label, string note, float y,
        UnifiedStyle.ButtonKind kind, Action onClick)
    {
        RectTransform r = UnifiedStyle.NewRect("Button_" + label, parent);
        Center(r, 0f, y, 520f, 120f);
        Image bg = r.gameObject.AddComponent<Image>();
        Button button = r.gameObject.AddComponent<Button>();
        button.targetGraphic = bg;

        TextMeshProUGUI main = UnifiedStyle.NewText("Label", r, font, label, 36f, UnifiedStyle.Text, TextAlignmentOptions.Center);
        UnifiedStyle.Stretch(main.rectTransform, 0f, 40f, 0f, 14f);
        TextMeshProUGUI sub = UnifiedStyle.NewText("Note", r, font, note, 19f, UnifiedStyle.TextMuted, TextAlignmentOptions.Center);
        UnifiedStyle.Stretch(sub.rectTransform, 0f, 12f, 0f, 76f);

        UnifiedStyle.StyleButton(button, kind, font);
        sub.color = UnifiedStyle.TextMuted;   // StyleButton이 모든 글씨 색을 바꾸므로 설명 줄만 다시 흐리게
        sub.characterSpacing = 4f;

        button.onClick.AddListener(() =>
        {
            GameAudio.Play(GameSound.UIClick);
            onClick();
        });
        return button;
    }

    private static void Center(RectTransform r, float x, float y, float w, float h)
    {
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = new Vector2(x, y);
        r.sizeDelta = new Vector2(w, h);
    }
}
