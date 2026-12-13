using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 키 안내 패널 하나: [C] 점프 / [←][→] 이동 / [↓] + [C] 아래로 점프 / [↑] 관찰.
/// 옻칠 바탕 + 자개 테두리, 큰 것은 창살 장식이 붙는다. 나타나고 사라질 때 번쩍 펼침/접힘(PopFold).
/// 월드의 한 점(플레이어 머리 위, 단서 위)을 따라 화면에 뜬다.
/// </summary>
public class HintPanel : MonoBehaviour
{
    private static Canvas sharedCanvas;

    /// <summary>키 옆 설명 글자("이동", "점프" 같은 것)를 보일지. 지금은 끔 (키만 보임).</summary>
    public static bool ShowLabels = false;

    private RectTransform root;
    private RectTransform row;
    private PopFold pop;
    private bool small;
    private HorizontalLayoutGroup layout;
    private readonly List<GameObject> frameParts = new List<GameObject>();   // 바탕·창살·테두리
    private bool keyOnly;
    private string lastKeys, lastLabel;

    /// <summary>따라갈 대상. 비우면 worldPoint를 쓴다.</summary>
    public Transform follow;
    public Vector3 worldOffset;
    public Vector3 worldPoint;

    public bool IsShown => pop != null && pop.IsShown;

    public static HintPanel Create(bool small)
    {
        if (sharedCanvas == null) sharedCanvas = HintStyle.CreateCanvas("[안내 패널]", 460);

        RectTransform r = HintStyle.Rect(small ? "Hint (작게)" : "Hint", sharedCanvas.transform);
        HintPanel h = r.gameObject.AddComponent<HintPanel>();
        h.Build(r, small);
        r.gameObject.SetActive(false);
        return h;
    }

    private void Build(RectTransform r, bool isSmall)
    {
        root = r;
        small = isSmall;
        r.pivot = new Vector2(0.5f, 0f);   // 아래 가운데가 기준 (머리 위에 얹힘)
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);

        HintStyle.Fill("Bg", r, HintStyle.Panel);
        if (small) HintStyle.Border(r, HintStyle.LineDim, 1.5f);
        else
        {
            HintStyle.LatticeOn(r, 80f, 6f, 0.3f, 1);
            HintStyle.PearlBorder(r, 2f);
        }

        var group = r.gameObject.AddComponent<CanvasGroup>();
        group.interactable = false;
        group.blocksRaycasts = false;

        foreach (Transform c in r) frameParts.Add(c.gameObject);   // 여기까지가 틀

        row = HintStyle.Rect("Row", r);
        var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout = h;
        h.childAlignment = TextAnchor.MiddleCenter;
        h.spacing = small ? 12f : 20f;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = h.childForceExpandHeight = false;
        h.padding = small ? new RectOffset(18, 22, 8, 8) : new RectOffset(44, 48, 16, 16);
        var fit = row.gameObject.AddComponent<ContentSizeFitter>();
        fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        row.anchorMin = row.anchorMax = row.pivot = new Vector2(0.5f, 0.5f);
        var rowGroup = row.gameObject.AddComponent<CanvasGroup>();

        Image flash = HintStyle.Fill("Flash", r, HintStyle.Flash);
        pop = r.gameObject.AddComponent<PopFold>();
        pop.flash = flash;
        pop.content = rowGroup;
    }

    /// <summary>"C" / "← →" / "↓ + C" 처럼 띄어 쓴 키와 설명.</summary>
    public void Set(string keys, string label)
    {
        if (keys == lastKeys && label == lastLabel) return;
        lastKeys = keys;
        lastLabel = label;

        for (int i = row.childCount - 1; i >= 0; i--)
        {
            Transform c = row.GetChild(i);
            c.SetParent(null, false);   // 바로 빼야 아래 배치 계산에 안 섞인다
            Destroy(c.gameObject);
        }

        // 12.12 글자 없이 키 하나만이면 틀 없이 키 타원만 크게 (Tab 같은 것)
        bool hasKeys = !string.IsNullOrEmpty(keys);
        bool showLabel = !string.IsNullOrEmpty(label) && (ShowLabels || !hasKeys);
        var tokens = new List<string>(Split(keys));
        keyOnly = !showLabel && tokens.Count == 1;
        foreach (GameObject part in frameParts) if (part != null) part.SetActive(!keyOnly);
        layout.padding = keyOnly ? new RectOffset(0, 0, 0, 0)
            : small ? new RectOffset(18, 22, 8, 8) : new RectOffset(44, 48, 16, 16);

        float keySize = keyOnly ? (small ? 46f : 66f) : (small ? 34f : 50f);
        foreach (string token in tokens)
        {
            if (token == "+")
            {
                TextMeshProUGUI plus = HintStyle.Text("Plus", row, "+", small ? 20f : 28f, HintStyle.TextBody);
                plus.alignment = TextAlignmentOptions.Center;
            }
            else HintStyle.KeyCap(row, token, keySize);
        }
        // 12.12 키만 보여 준다 (설명 글자는 끔). 키가 없는 안내만 글자를 남긴다.
        if (showLabel)
        {
            TextMeshProUGUI t = HintStyle.Text("Text", row, label, small ? 22f : 30f, HintStyle.TextMain);
            t.alignment = TextAlignmentOptions.MidlineLeft;
        }
        LayoutRebuilder.ForceRebuildLayoutImmediate(row);
        root.sizeDelta = row.sizeDelta;
        row.anchoredPosition = Vector2.zero;
    }

    private static IEnumerable<string> Split(string keys)
    {
        if (string.IsNullOrEmpty(keys)) yield break;
        foreach (string part in keys.Replace("+", " + ").Split(' '))
            if (!string.IsNullOrEmpty(part)) yield return part;
    }

    public void Show() => pop.Show();
    public void Hide() => pop.Hide();
    public void HideNow() => pop.HideNow();

    private void LateUpdate()
    {
        root.sizeDelta = row.sizeDelta;
        Camera cam = Camera.main;
        if (cam == null) return;
        Vector3 world = (follow != null ? follow.position : worldPoint) + worldOffset;
        Vector3 screen = cam.WorldToScreenPoint(world);
        RectTransform canvasRect = (RectTransform)root.parent;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out Vector2 local)) return;

        // 화면 밖으로 나가지 않게
        Vector2 half = canvasRect.rect.size * 0.5f;
        float w = root.sizeDelta.x * 0.5f + 60f;
        local.x = Mathf.Clamp(local.x, -half.x + w, half.x - w);
        local.y = Mathf.Clamp(local.y, -half.y + 20f, half.y - root.sizeDelta.y - 30f);
        root.anchoredPosition = local;
    }
}
