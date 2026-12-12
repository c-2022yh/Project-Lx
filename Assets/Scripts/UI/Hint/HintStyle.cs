using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 안내 패널 · 수록 정보 창이 같이 쓰는 색과 만드는 도구. 우리 자개 시안(PearlStyle)에 맞췄다.
///   옻칠 바탕(아주 어두운 남색) + 자개 그라데이션 테두리 + 창살 장식, 강조색은 청자빛.
/// </summary>
public static class HintStyle
{
    public static readonly Color Panel = WithAlpha(PearlStyle.Lacquer, 0.92f);
    public static readonly Color Sheet = WithAlpha(PearlStyle.Lacquer, 0.96f);
    /// <summary>자개 선 (그라데이션 그림에 곱하는 색)</summary>
    public static readonly Color PearlLine = new Color(1f, 1f, 1f, 0.9f);
    public static readonly Color LineDim = PearlStyle.DimLine;
    /// <summary>강조 (한 줄 요약 등) — 청자빛</summary>
    public static readonly Color Accent = PearlStyle.Neutral;
    public static readonly Color Lattice = new Color(0.91f, 0.89f, 0.94f, 0.55f);
    public static readonly Color TextMain = PearlStyle.TextTitle;
    public static readonly Color TextBody = PearlStyle.TextBody;
    public static readonly Color TextQuote = PearlStyle.TextTitle;
    public static readonly Color KeyRing = new Color(0.93f, 0.91f, 0.97f, 1f);
    public static readonly Color Flash = new Color(0.96f, 0.95f, 1f, 1f);
    public static readonly Color Dim = new Color(0.03f, 0.04f, 0.06f, 0.62f);

    private static Color WithAlpha(Color c, float a) { c.a = a; return c; }

    private static Sprite white, ring;

    public static Sprite White
    {
        get
        {
            if (white == null)
                white = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100f);
            return white;
        }
    }

    public static Sprite Ring => ring != null ? ring : ring = Resources.Load<Sprite>("UI/Hint/UI_KeyRing");

    /// <summary>화면 덮개 캔버스 (1920x1080 기준으로 늘고 줄어든다).</summary>
    public static Canvas CreateCanvas(string name, int order)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        Object.DontDestroyOnLoad(go);
        Canvas c = go.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = order;
        CanvasScaler s = go.GetComponent<CanvasScaler>();
        s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        s.referenceResolution = new Vector2(1920f, 1080f);
        s.matchWidthOrHeight = 0.5f;
        return c;
    }

    public static RectTransform Rect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    public static Image Image(string name, Transform parent, Color color, Sprite sprite = null)
    {
        RectTransform r = Rect(name, parent);
        Image img = r.gameObject.AddComponent<Image>();
        img.sprite = sprite != null ? sprite : White;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    /// <summary>부모를 가득 채우는 그림 (자동 배치에서 빠진다).</summary>
    public static Image Fill(string name, Transform parent, Color color, float inset = 0f)
    {
        Image img = Image(name, parent, color);
        Stretch(img.rectTransform, inset);
        img.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        return img;
    }

    public static void Stretch(RectTransform r, float inset = 0f)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = new Vector2(-inset, -inset);
        r.offsetMax = new Vector2(inset, inset);
    }

    /// <summary>네 변에 자개 그라데이션 선 (자동 배치에서 빠진다).</summary>
    public static void PearlBorder(Transform parent, float width, float alpha = 0.9f)
    {
        Color c = new Color(1f, 1f, 1f, alpha);
        Sprite h = PearlStyle.Pearl(null, 12f), v = PearlStyle.Pearl(null, 0.2f);
        Line(parent, c, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -width), Vector2.zero).sprite = h;
        Line(parent, c, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, width)).sprite = h;
        Line(parent, c, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(width, 0)).sprite = v;
        Line(parent, c, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-width, 0), Vector2.zero).sprite = v;
    }

    /// <summary>창살 장식 테두리 (자동 배치에서 빠지고, 바탕 바로 위에 깔린다).</summary>
    public static void LatticeOn(RectTransform target, float height, float outset, float scale, int siblingIndex)
    {
        GameObject frame = LatticeFrame.Attach(target, height, Lattice, outset, scale);
        if (frame == null) return;
        frame.AddComponent<LayoutElement>().ignoreLayout = true;
        frame.transform.SetSiblingIndex(siblingIndex);
    }

    /// <summary>네 변에 가는 선 (자동 배치에서 빠진다).</summary>
    public static void Border(Transform parent, Color color, float width)
    {
        Line(parent, color, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -width), Vector2.zero);
        Line(parent, color, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, width));
        Line(parent, color, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(width, 0));
        Line(parent, color, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-width, 0), Vector2.zero);
    }

    public static Image Line(Transform parent, Color color, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
    {
        Image img = Image("Line", parent, color);
        RectTransform r = img.rectTransform;
        r.anchorMin = aMin;
        r.anchorMax = aMax;
        r.offsetMin = oMin;
        r.offsetMax = oMax;
        img.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        return img;
    }

    public static TextMeshProUGUI Text(string name, Transform parent, string text, float size, Color color, FontStyles style = FontStyles.Normal)
    {
        RectTransform r = Rect(name, parent);
        TextMeshProUGUI t = r.gameObject.AddComponent<TextMeshProUGUI>();
        if (TMP_Settings.defaultFontAsset != null) t.font = TMP_Settings.defaultFontAsset;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.fontStyle = style;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }

    /// <summary>동그란 키 (글자가 길면 알약 모양).</summary>
    public static RectTransform KeyCap(Transform parent, string key, float size)
    {
        Image ring = Image("Key " + key, parent, KeyRing, Ring);
        ring.type = UnityEngine.UI.Image.Type.Sliced;
        bool wide = key.Length > 1 && !IsArrow(key);
        var le = ring.gameObject.AddComponent<LayoutElement>();
        le.preferredHeight = size;
        le.preferredWidth = wide ? size * 0.42f * key.Length + size * 0.6f : size;
        TextMeshProUGUI t = Text("Label", ring.transform, key, size * (IsArrow(key) ? 0.5f : 0.44f), Color.white, FontStyles.Bold);
        t.alignment = TextAlignmentOptions.Center;
        Stretch(t.rectTransform);
        return ring.rectTransform;
    }

    private static bool IsArrow(string k) => k == "←" || k == "→" || k == "↑" || k == "↓";
}
