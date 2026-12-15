using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 컷씬·기억 장면의 "베기" 연출 (영상 대신 게임 안에서 움직인다).
///   검은 화면 → 붉은 곡선 베기 그림이 천천히 희미하게 → 순간 강하고 빠르게 번쩍(한쪽에서 끝까지 그어짐) → 사라짐.
/// 시간·세기는 SlashFlashSettings 에셋(Inspector)에서 고친다. 기본: Resources/Story/Fx/SlashFlashSettings.
///
/// 쓰는 법 (코루틴 안에서):  yield return SlashFlash.Play();            // 기본 설정
///                            yield return SlashFlash.Play(mySettings);  // 장면마다 다른 설정
/// 씬 오브젝트에서 부르려면 SlashFlashCue 컴포넌트를 붙이고 Play()를 부른다.
/// 다른 UI 화면 안(예: 인트로 컷씬의 자막 아래)에 그리려면 parent를 넘긴다. 그때는 따로 캔버스를 만들지 않는다.
/// 씬에 미리 놓지 않는다. 부를 때 화면 위에 만들었다가 끝나면 지운다. Time.timeScale과 상관없이 돈다.
/// </summary>
public static class SlashFlash
{
    public const string DefaultSettingsPath = "Story/Fx/SlashFlashSettings";
    public const string DefaultSpritePath = "Story/Fx/FX_RedSlash";
    public const string ShaderName = "Ludens/UI Light Blend";

    private const int SortingOrder = 490;   // MemoryFlash와 같은 층: 추격 암전(480) 위, 획득 알림(500)·대화창(505) 아래

    private static GameObject keptBlack;     // keepBlackAtEnd로 남겨 둔 검은 화면
    private static Sprite placeholder;
    private static readonly Dictionary<(Shader, int, float), Material> materials = new Dictionary<(Shader, int, float), Material>();

    /// <summary>
    /// 베기 연출을 한 번 재생한다. settings가 없으면 기본 설정, 그것도 없으면 코드 기본값.
    /// parent: 이 UI 아래에 그린다 (없으면 화면 맨 위 캔버스를 새로 만든다).
    /// keepBlack: 설정의 keepBlackAtEnd 대신 쓸 값 (null이면 설정대로).
    /// </summary>
    public static IEnumerator Play(SlashFlashSettings settings = null, RectTransform parent = null, bool? keepBlack = null)
    {
        SlashFlashSettings s = settings != null ? settings : Resources.Load<SlashFlashSettings>(DefaultSettingsPath);
        bool tempSettings = s == null;
        if (tempSettings) s = ScriptableObject.CreateInstance<SlashFlashSettings>();

        // 앞서 남겨 둔 검은 화면이 있으면 이어받는다
        if (keptBlack != null) { Object.Destroy(keptBlack); keptBlack = null; }

        // ── 화면 만들기 ──
        bool keep = keepBlack ?? s.keepBlackAtEnd;
        GameObject root;
        if (parent != null)
        {
            root = new GameObject("SlashFlash", typeof(RectTransform));
            root.transform.SetParent(parent, false);
            Stretch((RectTransform)root.transform, 0f);
        }
        else
        {
            root = new GameObject("SlashFlash", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            Canvas canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            CanvasScaler scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
        }

        Image black = NewImage("Black", root.transform, null, new Color(0f, 0f, 0f, 0f), null);
        Stretch(black.rectTransform, 40f);
        black.enabled = s.coverBlack;

        Shader shader = s.lightShader != null ? s.lightShader : Shader.Find(ShaderName);
        if (shader == null) Debug.LogWarning("[SlashFlash] 셰이더 " + ShaderName + " 를 못 찾았습니다. 보통 섞기로 그립니다.");
        Material faintMat = GetMaterial(shader, s.blend, 1f);
        Material brightMat = GetMaterial(shader, s.blend, s.flashBrightness);
        Material screenMat = faintMat;

        Sprite sprite = s.slashSprite != null ? s.slashSprite : Resources.Load<Sprite>(DefaultSpritePath);
        if (sprite == null)
        {
            Texture2D tex = Resources.Load<Texture2D>(DefaultSpritePath);
            sprite = tex != null ? Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f)) : Placeholder();
        }

        // 궤적을 담는 틀 (크기·기울기·툭 커짐을 같이 받는다)
        GameObject holderGo = new GameObject("Slash", typeof(RectTransform));
        holderGo.transform.SetParent(root.transform, false);
        RectTransform holder = (RectTransform)holderGo.transform;
        if (s.width > 0f)
        {
            holder.anchorMin = holder.anchorMax = new Vector2(0.5f, 0.5f);
            float aspect = sprite.rect.height / Mathf.Max(1f, sprite.rect.width);
            holder.sizeDelta = new Vector2(s.width, s.width * aspect);
        }
        else Stretch(holder, 0f);
        holder.localRotation = Quaternion.Euler(0f, 0f, s.angle);

        Color clear = new Color(s.tint.r, s.tint.g, s.tint.b, 0f);
        Image faint = NewImage("Faint", holder, sprite, clear, faintMat);
        Stretch(faint.rectTransform, 0f);
        faint.preserveAspect = true;

        Image bright = NewImage("Bright", holder, sprite, clear, brightMat);
        Stretch(bright.rectTransform, 0f);
        bright.preserveAspect = true;
        bright.type = Image.Type.Filled;
        bright.fillMethod = Image.FillMethod.Horizontal;
        bright.fillOrigin = (int)s.wipeFrom;
        bright.fillAmount = 0f;

        Color sf = s.screenFlashColor;
        Image screen = NewImage("ScreenFlash", root.transform, null, new Color(sf.r, sf.g, sf.b, 0f), screenMat);
        Stretch(screen.rectTransform, 40f);

        // ── 0. 검은 화면이 덮인다 ──
        if (s.coverBlack)
        {
            for (float t = 0f; t < s.blackIn; t += Time.unscaledDeltaTime)
            {
                black.color = new Color(0f, 0f, 0f, t / s.blackIn);
                yield return null;
            }
            black.color = Color.black;
        }

        // ── 1. 천천히 희미하게 나타남 ──
        for (float t = 0f; t < s.slowAppearTime; t += Time.unscaledDeltaTime)
        {
            float k = t / s.slowAppearTime;
            float e = k * k * (3f - 2f * k);   // 부드럽게
            faint.color = WithAlpha(s.tint, s.faintBrightness * e);
            holder.localScale = Vector3.one * Mathf.Lerp(1f, s.faintGrow, k);
            yield return null;
        }
        faint.color = WithAlpha(s.tint, s.faintBrightness);

        // 머묾 (계속 아주 조금씩 커진다)
        float grow = s.faintGrow;
        for (float t = 0f; t < s.faintHold; t += Time.unscaledDeltaTime)
        {
            holder.localScale = Vector3.one * (grow + (grow - 1f) * 0.3f * (t / Mathf.Max(0.01f, s.faintHold)));
            yield return null;
        }
        float baseScale = holder.localScale.x;

        // ── 2. 순간 번쩍: 한쪽에서 끝까지 빠르게 그어진다 ──
        bright.color = WithAlpha(s.tint, 1f);
        bool shook = false;
        for (float t = 0f; t < s.flashTime; t += Time.unscaledDeltaTime)
        {
            float k = t / s.flashTime;
            float e = 1f - (1f - k) * (1f - k);   // 빠르게 시작해서 끝에서 붙는다
            bright.fillAmount = e;
            faint.color = WithAlpha(s.tint, Mathf.Lerp(s.faintBrightness, 1f, e));
            screen.color = new Color(sf.r, sf.g, sf.b, s.screenFlash * e);
            holder.localScale = Vector3.one * baseScale * Mathf.Lerp(1f, s.flashPunch, e);
            if (!shook && k > 0.5f) { Shake(s.cameraShake); shook = true; }
            yield return null;
        }
        bright.fillAmount = 1f;
        faint.color = WithAlpha(s.tint, 1f);
        screen.color = new Color(sf.r, sf.g, sf.b, s.screenFlash);
        holder.localScale = Vector3.one * baseScale * s.flashPunch;
        if (!shook) Shake(s.cameraShake);

        if (s.flashHold > 0f) yield return new WaitForSecondsRealtime(s.flashHold);

        // ── 3. 사라짐: 화면 빛이 먼저 빠지고, 궤적은 가늘어지며 꺼진다 ──
        Vector3 endScale = holder.localScale;
        for (float t = 0f; t < s.fadeOutTime; t += Time.unscaledDeltaTime)
        {
            float k = t / s.fadeOutTime;
            float a = 1f - k;
            a *= a;                                                    // 처음에 빨리 빠진다
            bright.color = WithAlpha(s.tint, a);
            faint.color = WithAlpha(s.tint, a);
            screen.color = new Color(sf.r, sf.g, sf.b, s.screenFlash * Mathf.Clamp01(1f - k * 3f));
            holder.localScale = new Vector3(endScale.x, endScale.y * Mathf.Lerp(1f, s.thinTo, k), 1f);
            yield return null;
        }
        bright.color = faint.color = clear;
        screen.color = new Color(sf.r, sf.g, sf.b, 0f);

        // ── 4. 검은 화면이 걷힌다 ──
        if (s.coverBlack && keep)
        {
            Object.Destroy(holderGo);
            Object.Destroy(screen.gameObject);
            keptBlack = root;
        }
        else
        {
            if (s.coverBlack)
            {
                for (float t = 0f; t < s.blackOut; t += Time.unscaledDeltaTime)
                {
                    black.color = new Color(0f, 0f, 0f, 1f - t / s.blackOut);
                    yield return null;
                }
            }
            Object.Destroy(root);
        }

        if (tempSettings) Object.Destroy(s);
    }

    /// <summary>keepBlackAtEnd로 남겨 둔 검은 화면을 걷는다.</summary>
    public static IEnumerator Hide(float time = 0.45f)
    {
        GameObject root = keptBlack;
        keptBlack = null;
        if (root == null) yield break;
        Image black = root.GetComponentInChildren<Image>();
        for (float t = 0f; t < time && black != null; t += Time.unscaledDeltaTime)
        {
            black.color = new Color(0f, 0f, 0f, 1f - t / time);
            yield return null;
        }
        Object.Destroy(root);
    }

    // ── 도움 ──

    private static void Shake(float amount)
    {
        if (amount > 0f) CameraShake.Shake(amount);
    }

    private static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, c.a * a);

    /// <summary>섞기 방식·세기마다 재료 하나를 만들어 두고 같이 쓴다 (중간에 끊겨도 새지 않게)</summary>
    private static Material GetMaterial(Shader shader, SlashFlashSettings.LightBlend blend, float intensity)
    {
        if (shader == null) return null;
        var key = (shader, (int)blend, intensity);
        if (materials.TryGetValue(key, out Material cached) && cached != null) return cached;
        Material m = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        bool screen = blend == SlashFlashSettings.LightBlend.Screen;
        m.SetFloat("_SrcBlend", (float)(screen ? UnityEngine.Rendering.BlendMode.OneMinusDstColor : UnityEngine.Rendering.BlendMode.One));
        m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
        m.SetFloat("_Intensity", intensity);
        materials[key] = m;
        return m;
    }

    private static Image NewImage(string name, Transform parent, Sprite sprite, Color color, Material mat)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        if (mat != null) img.material = mat;
        return img;
    }

    private static void Stretch(RectTransform r, float pad)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = new Vector2(-pad, -pad);
        r.offsetMax = new Vector2(pad, pad);
    }

    /// <summary>그림이 없을 때 쓰는 임시 곡선 (검은 배경 위 흰 심 + 붉은 빛)</summary>
    private static Sprite Placeholder()
    {
        if (placeholder != null) return placeholder;
        const int W = 512, H = 256;
        Texture2D tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        Color32[] px = new Color32[W * H];
        for (int y = 0; y < H; y++)
        for (int x = 0; x < W; x++)
        {
            float u = x / (float)(W - 1);
            float cy = 0.18f + 0.62f * Mathf.Sin(u * Mathf.PI * 0.9f + 0.15f);   // 위로 휜 곡선
            float taper = Mathf.Sin(u * Mathf.PI);                                // 양 끝이 가늘다
            float d = Mathf.Abs(y / (float)(H - 1) - cy) / Mathf.Max(0.002f, taper);
            float core = Mathf.Exp(-d * d * 9000f);
            float glow = Mathf.Exp(-d * d * 260f) * 0.9f;
            float r = Mathf.Clamp01(core + glow);
            float g = Mathf.Clamp01(core + glow * 0.18f);
            float b = Mathf.Clamp01(core + glow * 0.12f);
            px[y * W + x] = new Color(r, g, b, 1f);
        }
        tex.SetPixels32(px);
        tex.Apply();
        placeholder = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f));
        placeholder.hideFlags = HideFlags.HideAndDontSave;
        return placeholder;
    }
}
