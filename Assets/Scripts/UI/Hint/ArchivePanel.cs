using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 수록 정보 창. 단서를 관찰하면 빛이 터진 뒤 번쩍 펼쳐진다.
///   [수록 정보]
///   이름 / 사진(관찰한 순간의 게임 화면을 잘라 넣음) / 금빛 한 줄 요약 / 기울인 인용 / 본문 / [Z 확인]
/// 떠 있는 동안 게임 시간을 멈춘다. Z · Enter · Space로 닫는다 (Esc는 일시정지 메뉴가 쓰므로 안 씀).
/// </summary>
public class ArchivePanel : MonoBehaviour
{
    public struct Entry
    {
        public string title, summary, quote, body;
    }

    // 12.13 창살 장식이 글자와 겹치던 것: 그림·글자는 거의 원래대로 두고, 창살 장식을 작게 해 가장자리에 붙임
    private const float Width = 800f;
    private const float PictureHeight = 250f;
    private const float LatticeScale = 0.32f;   // 창살 모서리·가운데 장식 크기 (예전 0.7)
    private const float InputGuard = 0.3f;

    private static ArchivePanel instance;

    private Canvas canvas;
    private Image dim;
    private PopFold pop;
    private TextMeshProUGUI title, summary, quote, body;
    private RawImage picture;
    private Action onClosed;
    private float shownAt;
    private float savedTimeScale = 1f;
    private bool open;

    public static bool IsOpen => instance != null && instance.open;

    /// <summary>창을 띄운다. picture가 있으면 uv 범위만큼 잘라 보여준다.</summary>
    public static void Show(Entry entry, Texture picture, Rect uv, Action closed = null)
    {
        if (instance == null)
        {
            var go = new GameObject("[수록 정보]");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<ArchivePanel>();
            instance.Build();
        }
        instance.Open(entry, picture, uv, closed);
    }

    private void Build()
    {
        canvas = HintStyle.CreateCanvas("ArchiveCanvas", 490);
        canvas.transform.SetParent(transform, false);

        dim = HintStyle.Image("Dim", canvas.transform, HintStyle.Dim);
        HintStyle.Stretch(dim.rectTransform);
        dim.gameObject.SetActive(false);

        // 전체 묶음 (머리글 + 판 + 확인)
        RectTransform root = HintStyle.Rect("Archive", canvas.transform);
        root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 0.5f);
        var v = root.gameObject.AddComponent<VerticalLayoutGroup>();
        v.childAlignment = TextAnchor.UpperCenter;
        v.spacing = 16f;
        v.childControlWidth = v.childControlHeight = true;
        v.childForceExpandWidth = v.childForceExpandHeight = false;
        var fit = root.gameObject.AddComponent<ContentSizeFitter>();
        fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var group = root.gameObject.AddComponent<CanvasGroup>();

        BuildHeader(root);
        BuildSheet(root);
        BuildButton(root);

        Image flash = HintStyle.Fill("Flash", root, HintStyle.Flash, 10f);
        pop = root.gameObject.AddComponent<PopFold>();
        pop.showTime = 0.38f;
        pop.flash = flash;
        pop.content = group;
        root.gameObject.SetActive(false);
    }

    private void BuildHeader(Transform parent)
    {
        RectTransform head = HintStyle.Rect("Header", parent);
        var h = head.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.childAlignment = TextAnchor.MiddleCenter;
        h.spacing = 40f;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = h.childForceExpandHeight = false;
        HeaderLine(head);
        TextMeshProUGUI t = HintStyle.Text("Title", head, "수록 정보", 42f, HintStyle.TextMain);
        t.characterSpacing = 8f;
        HeaderLine(head);
    }

    // 머리글 양옆: 자개 선 + 작은 마름모
    private static void HeaderLine(Transform parent)
    {
        Image line = HintStyle.Image("Line", parent, HintStyle.PearlLine, PearlStyle.Pearl(null, 40f));
        var le = line.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = 130f;
        le.preferredHeight = 2f;
        Image bead = HintStyle.Image("Bead", line.transform, HintStyle.PearlLine, PearlStyle.Pearl(null, 1f));
        RectTransform b = bead.rectTransform;
        b.anchorMin = b.anchorMax = new Vector2(0.5f, 0.5f);
        b.sizeDelta = new Vector2(9f, 9f);
        b.localRotation = Quaternion.Euler(0f, 0f, 45f);
    }

    private void BuildSheet(Transform parent)
    {
        RectTransform sheet = HintStyle.Rect("Sheet", parent);
        var le = sheet.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = Width;
        var v = sheet.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(60, 60, 54, 58);   // 작아진 창살 모서리를 피해서
        v.spacing = 16f;
        v.childControlWidth = v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;

        HintStyle.Fill("Bg", sheet, HintStyle.Sheet);
        HintStyle.LatticeOn(sheet, 720f, 2f, LatticeScale, 1);   // 획득 알림창과 같은 창살
        HintStyle.PearlBorder(sheet, 3f);

        title = HintStyle.Text("Name", sheet, "", 40f, Color.white, FontStyles.Bold);

        // 사진 칸 + 양옆 괄호
        Image frame = HintStyle.Image("PictureBox", sheet, new Color(0.03f, 0.06f, 0.1f, 1f));
        frame.gameObject.AddComponent<LayoutElement>().preferredHeight = PictureHeight;
        picture = new GameObject("Picture", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        picture.transform.SetParent(frame.transform, false);
        HintStyle.Stretch(picture.rectTransform);
        picture.raycastTarget = false;
        picture.color = new Color(0.88f, 0.9f, 0.95f, 1f);
        Corner(frame.transform, new Vector2(0, 1), 0f);
        Corner(frame.transform, new Vector2(1, 1), -90f);
        Corner(frame.transform, new Vector2(1, 0), 180f);
        Corner(frame.transform, new Vector2(0, 0), 90f);

        Image divider = HintStyle.Image("Divider", sheet, HintStyle.LineDim);
        divider.gameObject.AddComponent<LayoutElement>().preferredHeight = 2f;

        summary = Para(sheet, "Summary", 25f, HintStyle.Accent, FontStyles.Normal);
        quote = Para(sheet, "Quote", 24f, HintStyle.TextQuote, FontStyles.Italic);
        quote.margin = new Vector4(8f, 0f, 0f, 0f);
        body = Para(sheet, "Body", 23f, HintStyle.TextBody, FontStyles.Normal);
        body.lineSpacing = 10f;
    }

    private static TextMeshProUGUI Para(Transform parent, string name, float size, Color color, FontStyles style)
    {
        TextMeshProUGUI t = HintStyle.Text(name, parent, "", size, color, style);
        t.textWrappingMode = TextWrappingModes.Normal;
        t.lineSpacing = 8f;
        return t;
    }

    // 사진 칸 네 모서리 꺾쇠 (자개 빛)
    private static void Corner(Transform parent, Vector2 corner, float angle)
    {
        Sprite s = PearlStyle.Load("UIFrame/Bracket_Corner");
        Image img = HintStyle.Image("Corner", parent, HintStyle.PearlLine, s != null ? s : HintStyle.White);
        RectTransform r = img.rectTransform;
        r.anchorMin = r.anchorMax = corner;
        r.sizeDelta = new Vector2(24f, 24f);
        r.pivot = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = new Vector2(corner.x > 0.5f ? -11f : 11f, corner.y > 0.5f ? -11f : 11f);
        r.localRotation = Quaternion.Euler(0f, 0f, angle);
        img.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
    }

    private void BuildButton(Transform parent)
    {
        RectTransform b = HintStyle.Rect("Confirm", parent);
        var h = b.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.padding = new RectOffset(40, 44, 10, 10);
        h.spacing = 14f;
        h.childAlignment = TextAnchor.MiddleCenter;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = h.childForceExpandHeight = false;
        HintStyle.Fill("Bg", b, HintStyle.Panel);
        HintStyle.PearlBorder(b, 2f, 0.7f);
        HintStyle.KeyCap(b, "Z", 38f);
        HintStyle.Text("Text", b, "확인", 26f, HintStyle.TextMain);
    }

    private void Open(Entry e, Texture pic, Rect uv, Action closed)
    {
        onClosed = closed;
        e.title = StoryText.Clean(e.title);
        e.summary = StoryText.Clean(e.summary);
        e.quote = StoryText.Clean(e.quote);
        e.body = StoryText.Clean(e.body);
        title.text = e.title;
        summary.text = e.summary;
        summary.gameObject.SetActive(!string.IsNullOrEmpty(e.summary));
        quote.text = e.quote;
        quote.gameObject.SetActive(!string.IsNullOrEmpty(e.quote));
        body.text = e.body;
        body.gameObject.SetActive(!string.IsNullOrEmpty(e.body));
        picture.texture = pic;
        picture.uvRect = uv;
        picture.transform.parent.gameObject.SetActive(pic != null);

        dim.gameObject.SetActive(true);
        if (!open)
        {
            savedTimeScale = Time.timeScale;
            Time.timeScale = 0f;
        }
        open = true;
        shownAt = Time.unscaledTime;
        LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)pop.transform);
        pop.Show();
    }

    private void Update()
    {
        if (!open || pop.IsAnimating || Time.unscaledTime - shownAt < InputGuard) return;
        Keyboard k = Keyboard.current;
        if (k == null) return;
        if (k.zKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame)
            Close();
    }

    private void Close()
    {
        open = false;
        pop.Hide(() =>
        {
            dim.gameObject.SetActive(false);
            Time.timeScale = savedTimeScale;
            Action a = onClosed;
            onClosed = null;
            a?.Invoke();
        });
    }

    private void OnDestroy()
    {
        if (open) Time.timeScale = savedTimeScale;
        if (instance == this) instance = null;
    }
}
