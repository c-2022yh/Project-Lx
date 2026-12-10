using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 대화창 위에 크게 서는 반신 초상화 (왼쪽·오른쪽 두 자리). DialogueBox가 만들어 쓴다.
///   - 말하는 사람: 옆에서 살짝 밀려 들어오며 또렷하게
///   - 말 안 하는 사람: 회색으로 어둡게, 조금 작게
///   - 같은 자리에서 그림(표정)이 바뀌면 0.12초 겹쳐 넘긴다
///   - 반신이 하나라도 있으면 게임 화면을 살짝 어둡게
/// 그림은 모두 "오른쪽을 보게", 허리띠 조금 아래에서 잘라 그린다. 그 잘린 아랫단이 대화창 윗선에 딱 붙어 선다.
/// 오른쪽 자리에 서면 자동으로 좌우를 뒤집는다.
/// 시간은 대화 중 멈춰 있으므로 실제 시간(unscaled)으로 움직인다.
/// </summary>
public class BustPortraitStage : MonoBehaviour
{
    // 1920×1080 기준
    private const float BustHeight = 600f;
    private const float EdgeInset = 210f;   // 대화창 양 끝(180)보다 조금 안쪽
    private const float SlideDistance = 48f;
    private const float EnterSeconds = 0.22f;
    private const float SwapSeconds = 0.12f;
    private const float DimSeconds = 0.15f;
    private const float DimScale = 0.96f;
    private const float BackdropAlpha = 0.3f;
    private static readonly Color DimColor = new Color(0.42f, 0.42f, 0.48f, 1f);

    private class Slot
    {
        public RectTransform rect;
        public Image image;
        public Image previous;
        public float direction;     // 왼쪽 자리 -1, 오른쪽 +1 (들어오는 방향)
        public bool visible;
        public bool speaking;
        public float enterAt;
        public float swapAt = -99f;
        public float dim;           // 0 = 또렷, 1 = 어둡게
    }

    private Slot left, right;
    private Image backdrop;
    private float backdropAlpha;

    /// <summary>parent(캔버스) 아래에 무대를 만든다. standY = 대화창 윗선 높이 (반신이 이 위에 선다).</summary>
    public static BustPortraitStage Create(Transform parent, float standY)
    {
        var go = new GameObject("BustPortraits", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;

        var stage = go.AddComponent<BustPortraitStage>();
        stage.backdrop = NewImage("Backdrop", rect, new Color(0f, 0f, 0f, 0f));
        var br = stage.backdrop.rectTransform;
        br.anchorMin = Vector2.zero;
        br.anchorMax = Vector2.one;
        br.offsetMin = br.offsetMax = Vector2.zero;

        stage.left = NewSlot("Left", rect, -1f, standY);
        stage.right = NewSlot("Right", rect, 1f, standY);
        stage.Clear();
        return stage;
    }

    /// <summary>한 줄이 시작될 때. bust가 있으면 그 자리 사람이 말하고, 없으면(보주 같은 목소리) 둘 다 어둡게.</summary>
    public void Present(Sprite bust, DialogueData.BustSide side, float now)
    {
        Slot speaker = null;
        if (bust != null)
        {
            speaker = side == DialogueData.BustSide.Right ? right : left;
            Show(speaker, bust, now);
        }

        foreach (Slot s in new[] { left, right })
            s.speaking = s == speaker;
    }

    public void Clear()
    {
        foreach (Slot s in new[] { left, right })
        {
            s.visible = false;
            s.speaking = false;
            s.image.sprite = null;
            s.image.enabled = false;
            s.previous.enabled = false;
            s.dim = 0f;
        }
        backdropAlpha = 0f;
        if (backdrop != null) backdrop.color = new Color(0f, 0f, 0f, 0f);
    }

    public void Tick(float now)
    {
        float dt = Time.unscaledDeltaTime;
        bool any = false;
        foreach (Slot s in new[] { left, right })
        {
            if (!s.visible) continue;
            any = true;
            Animate(s, now, dt);
        }

        backdropAlpha = Mathf.MoveTowards(backdropAlpha, any ? BackdropAlpha : 0f, dt / EnterSeconds * BackdropAlpha);
        backdrop.color = new Color(0f, 0f, 0f, backdropAlpha);
    }

    // ───────────── 내부 ─────────────

    private void Show(Slot s, Sprite bust, float now)
    {
        if (!s.visible)
        {
            s.visible = true;
            s.enterAt = now;
            s.dim = 0f;
            s.previous.enabled = false;
        }
        else if (s.image.sprite != bust)
        {
            s.previous.sprite = s.image.sprite;
            s.previous.enabled = s.previous.sprite != null;
            s.swapAt = now;
        }

        s.image.sprite = bust;
        s.image.enabled = true;
        Fit(s.image.rectTransform, bust);
        if (s.previous.enabled) Fit(s.previous.rectTransform, s.previous.sprite);
    }

    private static void Animate(Slot s, float now, float dt)
    {
        float enter = Mathf.Clamp01((now - s.enterAt) / EnterSeconds);
        float ease = 1f - (1f - enter) * (1f - enter);

        s.dim = Mathf.MoveTowards(s.dim, s.speaking ? 0f : 1f, dt / DimSeconds);
        float scale = Mathf.Lerp(1f, DimScale, s.dim);
        float mirror = s.direction > 0f ? -1f : 1f;   // 오른쪽 자리는 뒤집어서 왼쪽을 보게

        s.rect.anchoredPosition = new Vector2(s.direction * SlideDistance * (1f - ease), 0f);
        s.rect.localScale = new Vector3(scale * mirror, scale, 1f);

        Color tint = Color.Lerp(Color.white, DimColor, s.dim);
        tint.a = ease;

        float swap = Mathf.Clamp01((now - s.swapAt) / SwapSeconds);
        s.image.color = new Color(tint.r, tint.g, tint.b, tint.a * (s.previous.enabled ? swap : 1f));
        if (s.previous.enabled)
        {
            s.previous.color = new Color(tint.r, tint.g, tint.b, tint.a * (1f - swap));
            if (swap >= 1f) s.previous.enabled = false;
        }
    }

    private static void Fit(RectTransform rect, Sprite sprite)
    {
        if (sprite == null) return;
        float aspect = sprite.rect.width / Mathf.Max(1f, sprite.rect.height);
        rect.sizeDelta = new Vector2(BustHeight * aspect, BustHeight);
    }

    private static Slot NewSlot(string name, RectTransform parent, float direction, float standY)
    {
        var holder = new GameObject(name, typeof(RectTransform));
        holder.transform.SetParent(parent, false);
        var rect = (RectTransform)holder.transform;
        bool isLeft = direction < 0f;
        rect.anchorMin = rect.anchorMax = new Vector2(isLeft ? 0f : 1f, 0f);
        rect.pivot = new Vector2(isLeft ? 0f : 1f, 0f);
        rect.sizeDelta = Vector2.zero;
        rect.offsetMin = rect.offsetMax = Vector2.zero;

        var root = new GameObject("Root", typeof(RectTransform));
        root.transform.SetParent(rect, false);
        var rootRect = (RectTransform)root.transform;
        rootRect.anchorMin = rootRect.anchorMax = rootRect.pivot = new Vector2(0.5f, 0f);
        rootRect.sizeDelta = Vector2.zero;

        // 자리 기준점: 화면 가장자리에서 EdgeInset 안쪽 (그림 폭의 절반만큼 더 들어간다)
        var slot = new Slot { rect = rootRect, direction = direction };
        slot.previous = NewImage("Previous", rootRect, Color.white);
        slot.image = NewImage("Current", rootRect, Color.white);
        foreach (Image img in new[] { slot.previous, slot.image })
        {
            var r = img.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0f);
            r.pivot = new Vector2(0.5f, 0f);
            img.preserveAspect = true;
        }

        holder.AddComponent<BustAnchor>().Init(rect, slot.image.rectTransform, isLeft, EdgeInset, standY);
        return slot;
    }

    private static Image NewImage(string name, Transform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }
}

/// <summary>반신 자리를 그림 폭에 맞춰 화면 가장자리에서 일정 거리에 세운다.</summary>
public class BustAnchor : MonoBehaviour
{
    private RectTransform holder, picture;
    private bool isLeft;
    private float inset;
    private float standY;

    public void Init(RectTransform holder, RectTransform picture, bool isLeft, float inset, float standY)
    {
        this.holder = holder;
        this.picture = picture;
        this.isLeft = isLeft;
        this.inset = inset;
        this.standY = standY;
    }

    private void LateUpdate()
    {
        if (holder == null || picture == null) return;
        float half = picture.sizeDelta.x * 0.5f;
        holder.anchoredPosition = new Vector2(isLeft ? inset + half : -(inset + half), standY);
    }
}
