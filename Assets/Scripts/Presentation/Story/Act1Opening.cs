using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// 1막 시작 연출. Tutorial 씬에 처음 왔을 때 한 번 돈다 (스토리 플롯 문서의 "1막: 깨어남").
///
///   1. 목소리    까만 화면에 "가야 해… 찾아야 해." (희나리가 심어 둔 무의식)
///   2. 봉오리 안 꽃잎 너머로 해치의 불빛이 기웃거리다 봉오리를 톡톡 찌른다.
///   3. 깨어남    봉오리가 터지고 주인공이 물웅덩이로 떨어진다. 해치가 놀랐다가 다가와 말을 건다.
///   4. 검은 검사 동굴이 울리고, 그을음이 뭉쳐 가람이 나타난다. "뛰어!"
///   5. 추격      조작이 풀린다. 해치가 앞에서 길을 비추고 가람이 뒤쫓는다.
///                잡히면 화면이 잠깐 어두워졌다가 조금 앞에서 다시 시작한다 (죽지 않는다).
///   6. 막다른 곳 더블 점프 벽(x 78) 앞. 가람이 칼을 들고, 흐릿하던 보주가 빛을 터뜨려 밀어낸다.
///   7. 보주      보주가 처음 말을 하고 진짜 보주를 받는다. 지역 이름 카드. 해치가 상자 쪽을 알려 준다.
/// 끝나면 해치는 이 씬에 있는 동안 플레이어를 따라다니며 동굴을 비춘다.
///
/// 대사: Resources/Story/Act1/Dialogue_Act1_*.asset (인스펙터에서 바꾼다)
/// 그림: Resources/Story/Act1/ 에 정해진 이름으로 넣으면 바로 쓴다. 없으면 임시 도형으로 그린다 (Act1Art).
/// 자리: TutorialMapBuilder의 지형 기준 (시작 바닥 높이 1, 더블 점프 벽 x 78). 지형을 바꾸면 Act1Art.GroundAt도 같이 고친다.
/// 플레이어 코드는 고치지 않는다. "Player" 액션맵을 끄고 켜고, 공개된 것만 쓴다.
/// 예전 시작 연출(Intro 씬의 깨어남)로 이미 보주를 받은 세이브에서는 돌지 않는다.
/// </summary>
public class Act1Opening : MonoBehaviour
{
    public const string SceneName = "Tutorial";
    public const string Flag = "story.act1Opening";
    private const string LegacyArrivedFlag = "story.introArrived";

    // ── 자리 (월드 좌표) ──
    private const float BudX = 6f;
    private const float StartFloor = 1f;     // 시작 동굴 바닥(서 있는 높이)
    private const float DeadEndX = 72.5f;    // 이 앞까지 오면 막다른 곳 장면 (더블 점프 벽 x 78)
    private const float GaramStartX = 2.6f;
    private const float BudHeight = 3.4f;

    /// <summary>연출이 도는 중인지 (추격 포함).</summary>
    public static bool IsRunning { get; private set; }

    /// <summary>추격 중인지. 이때는 조작이 풀려 있다.</summary>
    public static bool IsChasing => IsRunning && chasing;

    /// <summary>움직일 수 없는 연출 장면인지. 튜토리얼 안내를 이때는 숨긴다.</summary>
    public static bool BlocksTutorial => IsRunning && !chasing;

    private static bool chasing;

    private Player player;
    private PlayerEnergy energy;
    private InputActionMap playerMap;
    private bool locked;
    private int sortingLayer;
    private int baseOrder;
    private readonly List<SpriteRenderer> hiddenRenderers = new List<SpriteRenderer>();

    private SpriteRenderer bud;
    private Act1Guide guide;
    private Act1Garam garam;
    private Act1DimOrb dimOrb;

    private Image black, pov, povGlow, flash;

    // ── 시작 ───────────────────────────────

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        IsRunning = false;
        chasing = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        TryBegin(SceneManager.GetActiveScene());
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single) TryBegin(scene);
    }

    private static void TryBegin(Scene scene)
    {
        if (scene.name != SceneName || IsDisabledInEditor) return;
        if (RunState.Current.HasFlag(Flag) || RunState.Current.HasFlag(LegacyArrivedFlag)) return;
        if (FindAnyObjectByType<Act1Opening>() != null) return;

        new GameObject("[Act1Opening]").AddComponent<Act1Opening>();
    }

    private void Awake()
    {
        IsRunning = true;
        chasing = false;
        BuildOverlay();   // 첫 프레임부터 까맣게
    }

    private void OnDestroy()
    {
        if (locked) SetLocked(false);
        IsRunning = false;
        chasing = false;
    }

    private IEnumerator Start()
    {
        // 플레이어가 스폰 위치에 놓이고 세이브가 반영될 때까지
        yield return null;
        yield return null;

        player = FindAnyObjectByType<Player>();
        energy = player != null ? player.GetComponent<PlayerEnergy>() : null;
        if (player == null || (energy != null && energy.HasOrb))
        {
            // 플레이어가 없거나 이미 보주가 있으면 연출 없이 끝
            if (player != null) RunState.Current.SetFlag(Flag);
            IsRunning = false;
            Destroy(gameObject);
            yield break;
        }

        PlayerInput input = player.GetComponent<PlayerInput>();
        playerMap = input != null && input.actions != null ? input.actions.FindActionMap("Player", false) : null;
        SpriteRenderer psr = player.sr;
        sortingLayer = psr != null ? psr.sortingLayerID : 0;
        baseOrder = psr != null ? psr.sortingOrder : 0;

        RemoveOrbPickups();
        SetLocked(true);
        Prepare();

        yield return Voice();
        yield return BudView();
        yield return Wake();
        yield return GaramArrives();
        yield return Chase();
        yield return DeadEnd();
        yield return OrbAwakens();

        Finish();
    }

    /// <summary>조작이 막혀 있는 동안 다른 곳(창 닫기 등)에서 액션맵을 다시 켜도 도로 끈다.</summary>
    private void LateUpdate()
    {
        if (!locked) return;
        if (playerMap != null && playerMap.enabled) playerMap.Disable();
        if (player != null) player.moveInput = Vector2.zero;
    }

    // ── 장면 ───────────────────────────────

    private void Prepare()
    {
        Vector2 feet = new Vector2(BudX, StartFloor);

        SpriteRenderer puddle = Act1Art.NewSprite("Puddle", transform, Act1Art.Puddle, 0.45f, sortingLayer, baseOrder - 2);
        puddle.transform.position = new Vector3(feet.x, feet.y + 0.05f, 0f);

        bud = Act1Art.NewSprite("Bud", null, Act1Art.BudClosed, BudHeight, sortingLayer, baseOrder + 20);
        GameObject budRoot = new GameObject("BudRoot");
        budRoot.transform.SetParent(transform, false);
        budRoot.transform.position = feet;
        bud.transform.SetParent(budRoot.transform, false);
        Act1Art.AnchorFeet(bud);

        // 플레이어는 봉오리 안에 숨겨서 띄워 둔다
        HidePlayer(true);
        player.SetPhysicsFreeze(true);
        Vector2 inBud = feet + new Vector2(0f, 1.9f);
        player.transform.position = inBud;
        player.rb.position = inBud;

        guide = Act1Guide.Create(transform, player, sortingLayer, baseOrder + 25, new Vector2(BudX + 3.4f, StartFloor + 2.9f));
        dimOrb = Act1DimOrb.Create(transform, player, sortingLayer, baseOrder + 24);
        dimOrb.SetVisible(false, true);
    }

    private IEnumerator Voice()
    {
        while (SceneFader.IsTransitioning) yield return null;
        yield return WaitReal(0.7f);
        yield return Say("Dialogue_Act1_Voice");
        yield return WaitReal(0.4f);
    }

    /// <summary>봉오리 안에서 본 화면. 꽃잎 너머로 불빛이 다가와 톡톡 두드린다.</summary>
    private IEnumerator BudView()
    {
        pov.enabled = true;
        povGlow.enabled = true;
        SetAlpha(povGlow, 0f);
        yield return FadeReal(pov, 0f, 1f, 1.2f);

        RectTransform g = povGlow.rectTransform;
        Vector2 from = new Vector2(-760f, -160f), to = new Vector2(-90f, 40f);
        for (float t = 0f; t < 2.4f; t += Time.unscaledDeltaTime)
        {
            float u = Mathf.SmoothStep(0f, 1f, t / 2.4f);
            g.anchoredPosition = Vector2.Lerp(from, to, u) + new Vector2(0f, Mathf.Sin(t * 5f) * 18f);
            SetAlpha(povGlow, Mathf.Lerp(0f, 0.85f, Mathf.Clamp01(t / 1.2f)));
            yield return null;
        }

        yield return WaitReal(0.35f);
        for (int i = 0; i < 2; i++)
        {
            yield return Tap();
            yield return WaitReal(0.3f);
        }
        yield return WaitReal(0.4f);

        // 화면이 열리면 바깥(실제 동굴)이 보인다
        StartCoroutine(FadeReal(black, 1f, 0f, 1.0f));
        StartCoroutine(FadeReal(povGlow, povGlow.color.a, 0f, 0.8f));
        yield return FadeReal(pov, 1f, 0f, 1.0f);
        pov.enabled = false;
        povGlow.enabled = false;
        g.anchoredPosition = Vector2.zero;
    }

    private IEnumerator Tap()
    {
        RectTransform p = pov.rectTransform;
        RectTransform g = povGlow.rectTransform;
        Vector2 gHome = g.anchoredPosition;
        float[] shake = { 14f, -10f, 6f, -3f, 0f };
        for (int i = 0; i < shake.Length; i++)
        {
            p.anchoredPosition = new Vector2(shake[i], shake[i] * 0.4f);
            g.anchoredPosition = gHome + new Vector2(i == 0 ? 40f : 0f, 0f);
            float s = i == 0 ? 1.25f : 1f;
            g.localScale = new Vector3(s, s, 1f);
            yield return WaitReal(0.04f);
        }
        p.anchoredPosition = Vector2.zero;
        g.anchoredPosition = gHome;
    }

    private IEnumerator Wake()
    {
        Vector2 feet = new Vector2(BudX, StartFloor);

        // 해치가 봉오리를 톡톡 찌른다
        yield return guide.MoveTo(new Vector2(BudX + 1.7f, StartFloor + 2.5f), 0.6f);
        for (int i = 0; i < 2; i++)
        {
            yield return guide.Poke(Vector2.left);
            yield return Act1Art.Shake(bud.transform, 0.18f, 0.06f);
            yield return Wait(0.25f);
        }
        yield return Wait(0.35f);
        yield return Act1Art.Shake(bud.transform, 0.45f, 0.1f);

        // 봉오리가 터진다
        Act1Art.SetSprite(bud, Act1Art.BudOpen, BudHeight);
        Act1Art.AnchorFeet(bud);
        Act1Puff.Burst(feet + new Vector2(0f, 2f), Act1Art.Petal, new Color(1f, 0.86f, 0.93f), 16, 5f, -6f, 1.4f, 0.35f, sortingLayer, baseOrder + 26);
        StartCoroutine(FadeReal(flash, 0.4f, 0f, 0.45f));
        CameraShake.Shake(CameraShake.Light);
        StartCoroutine(guide.MoveTo(new Vector2(BudX + 3.8f, StartFloor + 3.3f), 0.25f));

        HidePlayer(false);
        player.SetPhysicsFreeze(false);
        dimOrb.SetVisible(true, false);

        // 물웅덩이에 떨어질 때까지
        for (float t = 0f; t < 1.5f && !player.isGrounded; t += Time.deltaTime) yield return null;
        Act1Puff.Burst(feet + new Vector2(0f, 0.15f), Act1Art.Soft, new Color(0.7f, 0.85f, 1f, 0.8f), 10, 3.5f, -9f, 0.6f, 0.25f, sortingLayer, baseOrder + 3);
        CameraShake.Shake(0.08f);
        yield return Wait(0.7f);

        yield return Say("Dialogue_Act1_Wake1");

        // 다가와서 킁킁
        Vector2 p = player.transform.position;
        yield return guide.MoveTo(p + new Vector2(1.5f, 1.3f), 0.8f);
        yield return guide.Sniff();
        yield return Say("Dialogue_Act1_Wake2");
        guide.SetGlow(1.6f);   // 배가 따끈따끈해진다
        yield return Wait(0.6f);

        // 흐릿한 보주 쪽으로 가서 킁킁
        yield return guide.MoveTo(dimOrb.Position + new Vector2(0.9f, 0.2f), 0.6f);
        yield return guide.Sniff();
        yield return Say("Dialogue_Act1_Wake3");
        yield return guide.MoveTo((Vector2)player.transform.position + new Vector2(1.5f, 1.6f), 0.5f);
    }

    private IEnumerator GaramArrives()
    {
        // 동굴이 울린다
        guide.Trembling = true;
        for (int i = 0; i < 3; i++)
        {
            CameraShake.Shake(0.12f);
            Act1Puff.Burst(new Vector2(GaramStartX + Random.Range(-0.4f, 0.8f), StartFloor + Random.Range(0.5f, 3f)),
                Act1Art.Soft, new Color(0.05f, 0.05f, 0.07f, 0.9f), 4, 0.8f, 0.5f, 1.4f, 0.6f, sortingLayer, baseOrder + 17);
            yield return Wait(0.4f);
        }
        yield return Say("Dialogue_Act1_Rumble");

        garam = Act1Garam.Create(transform, player, sortingLayer, baseOrder + 18, new Vector2(GaramStartX, StartFloor));
        yield return garam.Materialize(1.5f);
        yield return Wait(0.25f);
        yield return garam.WalkTo(GaramStartX + 0.8f, 0.7f);
        yield return Say("Dialogue_Act1_Run");
        guide.Trembling = false;
    }

    private IEnumerator Chase()
    {
        chasing = true;
        guide.Mode = Act1Guide.GuideMode.Lead;
        garam.Chasing = true;
        SetLocked(false);

        while (true)
        {
            float px = player.transform.position.x;
            if (px >= DeadEndX && player.isGrounded) break;
            if (garam.X > px - 1.1f) yield return Caught();
            yield return null;
        }

        garam.Chasing = false;
        SetLocked(true);
        chasing = false;
    }

    /// <summary>잡혔다: 화면이 잠깐 어두워지고 조금 앞에서 다시 달린다.</summary>
    private IEnumerator Caught()
    {
        SetLocked(true);
        garam.Chasing = false;
        garam.Raise();
        CameraShake.Shake(CameraShake.Medium);
        yield return FadeReal(black, 0f, 1f, 0.25f);

        float x = Mathf.Min(garam.X + 7f, DeadEndX - 1.5f);
        Vector2 pos = new Vector2(x, Act1Art.GroundAt(x) + 1.6f);
        player.transform.position = pos;
        player.rb.position = pos;
        player.rb.linearVelocity = Vector2.zero;
        garam.Lower();
        yield return WaitReal(0.25f);
        yield return FadeReal(black, 1f, 0f, 0.35f);

        garam.Chasing = true;
        SetLocked(false);
    }

    private IEnumerator DeadEnd()
    {
        Vector2 p = player.transform.position;
        guide.Mode = Act1Guide.GuideMode.Manual;
        StartCoroutine(guide.MoveTo(p + new Vector2(1.2f, 2.1f), 0.35f));
        guide.Trembling = true;

        // 가람이 다가와 칼을 든다
        yield return garam.WalkTo(p.x - 2.6f, 1.0f);
        garam.Raise();
        CameraShake.Shake(0.1f);
        yield return Wait(0.6f);

        // 보주가 빛을 터뜨린다
        dimOrb.Flare();
        StartCoroutine(FadeReal(flash, 0.9f, 0f, 0.7f));
        Act1Puff.Ring(dimOrb.Position, sortingLayer, baseOrder + 27);
        CameraShake.Shake(CameraShake.Heavy);
        StartCoroutine(garam.KnockBack(6f, 0.6f));
        yield return Wait(1.0f);

        garam.Lower();
        yield return Say("Dialogue_Act1_Garam");
        yield return garam.Dissolve(1.3f, 3f);
        guide.Trembling = false;
        yield return Wait(0.4f);
    }

    private IEnumerator OrbAwakens()
    {
        Vector2 p = player.transform.position;
        yield return dimOrb.HoverTo(p + new Vector2(1.1f, 1.7f), 0.8f);
        yield return Say("Dialogue_Act1_OrbFirst");

        // 진짜 보주를 받는다
        Sprite icon = Resources.Load<Sprite>("Story/Intro_Orb");
        AcquirePopup.Show(icon, StoryDialogues.IntroOrbName, StoryDialogues.IntroOrbDescription);
        float waitOpen = 0f;
        while (!AcquirePopup.IsOpen && waitOpen < 1f) { waitOpen += Time.unscaledDeltaTime; yield return null; }
        while (AcquirePopup.IsOpen) yield return null;

        if (energy != null) energy.AcquireOrb();
        yield return dimOrb.Vanish(0.5f);

        yield return IntroCutscene.AreaTitle(this, StoryDialogues.IntroAreaName, StoryDialogues.IntroAreaSubtitle);
        yield return Say("Dialogue_Act1_Hint");
    }

    private void Finish()
    {
        RunState.Current.SetFlag(Flag);
        if (guide != null) guide.Mode = Act1Guide.GuideMode.Follow;
        if (black != null) black.enabled = false;
        SetLocked(false);
        chasing = false;
        IsRunning = false;
        // 이 오브젝트는 남겨 둔다. 해치가 이 씬에 있는 동안 따라다닌다.
    }

    // ── 플레이어 ────────────────────────────

    private void SetLocked(bool value)
    {
        locked = value;
        if (player != null)
        {
            player.moveInput = Vector2.zero;
            player.ClearBufferedActionInputs();
            if (player.rb != null) player.rb.linearVelocity = new Vector2(0f, player.rb.linearVelocity.y);
        }
        if (playerMap == null) return;

        if (value) playerMap.Disable();
        else if (UIManager.Instance != null) UIManager.Instance.RefreshInputBlock();   // 창이 떠 있으면 계속 막힌다
        else playerMap.Enable();
    }

    private void HidePlayer(bool hide)
    {
        if (hide)
        {
            hiddenRenderers.Clear();
            foreach (SpriteRenderer r in player.GetComponentsInChildren<SpriteRenderer>())
            {
                if (!r.enabled) continue;
                r.enabled = false;
                hiddenRenderers.Add(r);
            }
            return;
        }

        foreach (SpriteRenderer r in hiddenRenderers)
            if (r != null) r.enabled = true;
        hiddenRenderers.Clear();
    }

    private static void RemoveOrbPickups()
    {
        foreach (OrbPickup pickup in FindObjectsByType<OrbPickup>())
        {
            FieldObjectState.MarkDone(pickup);
            Destroy(pickup.gameObject);
        }
    }

    // ── 도우미 ─────────────────────────────

    private static IEnumerator Say(string assetName)
    {
        DialogueData d = Resources.Load<DialogueData>(Act1Art.Folder + assetName);
        if (d == null || d.IsEmpty)
        {
            Debug.LogWarning("[Act1Opening] 대사가 없습니다: Resources/" + Act1Art.Folder + assetName);
            yield break;
        }

        DialogueData shown = WithPortraits(d);
        DialogueBox.Play(shown);
        yield return null;
        while (DialogueBox.IsBusy) yield return null;
        if (shown != d) Destroy(shown);
    }

    // 대사 에셋의 화자 이름. 초상화 그림(Act1_GuidePortrait, Act1_GaramPortrait)을 이 이름으로 붙인다.
    private const string GuideSpeaker = "해치";
    private const string GaramSpeaker = "검은 검사";

    /// <summary>초상화가 빈 줄에 화자별 초상화를 넣은 복사본. 그림이 없으면 원본 그대로.</summary>
    private static DialogueData WithPortraits(DialogueData d)
    {
        Sprite guidePortrait = Act1Art.Load("Act1_GuidePortrait");
        Sprite garamPortrait = Act1Art.Load("Act1_GaramPortrait");
        if (guidePortrait == null && garamPortrait == null) return d;

        DialogueData copy = Instantiate(d);
        foreach (DialogueData.Line line in copy.lines)
        {
            if (line == null || line.portrait != null) continue;
            if (line.speaker == GuideSpeaker) line.portrait = guidePortrait;
            else if (line.speaker == GaramSpeaker) line.portrait = garamPortrait;
        }
        return copy;
    }

    /// <summary>게임 시간으로 기다린다 (대화창이 떠 있으면 멈춘다).</summary>
    private static IEnumerator Wait(float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime) yield return null;
    }

    private static IEnumerator WaitReal(float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) yield return null;
    }

    private static IEnumerator FadeReal(Image img, float from, float to, float time)
    {
        img.enabled = true;
        for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
        {
            SetAlpha(img, Mathf.Lerp(from, to, t / time));
            yield return null;
        }
        SetAlpha(img, to);
        if (to <= 0f && img != null) img.enabled = false;
    }

    private static void SetAlpha(Graphic g, float a)
    {
        Color c = g.color;
        c.a = a;
        g.color = c;
    }

    private void BuildOverlay()
    {
        GameObject root = new GameObject("Act1_Overlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        root.transform.SetParent(transform, false);
        Canvas c = root.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 480;   // 획득 알림(500)·대화창(505) 아래
        CanvasScaler sc = root.GetComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920f, 1080f);
        sc.matchWidthOrHeight = 0.5f;

        black = NewImage("Black", root.transform, Color.black, null, true);
        povGlow = NewImage("PovGlow", root.transform, new Color(1f, 0.75f, 0.45f, 0f), Act1Art.Soft, false);
        povGlow.rectTransform.sizeDelta = new Vector2(520f, 520f);
        pov = NewImage("Pov", root.transform, new Color(1f, 1f, 1f, 0f), Act1Art.BudPov, true);
        flash = NewImage("Flash", root.transform, new Color(1f, 1f, 1f, 0f), null, true);

        pov.enabled = false;
        povGlow.enabled = false;
        flash.enabled = false;
    }

    private static Image NewImage(string name, Transform parent, Color color, Sprite sprite, bool stretch)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        RectTransform r = img.rectTransform;
        if (stretch)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(-60f, -60f);
            r.offsetMax = new Vector2(60f, 60f);
        }
        return img;
    }

    // ── 에디터 테스트용 ───────────────────────

#if UNITY_EDITOR
    private const string DisableKey = "Ludens.Story.DisableAct1Opening";
    private const string DisableMenu = "Project Lx/Story/1막 시작 연출 끄기 (테스트용)";

    private static bool IsDisabledInEditor => EditorPrefs.GetBool(DisableKey, false);

    [MenuItem(DisableMenu)]
    private static void ToggleDisabled()
    {
        bool next = !IsDisabledInEditor;
        EditorPrefs.SetBool(DisableKey, next);
        Debug.Log(next ? "[Act1Opening] 1막 시작 연출: 끔" : "[Act1Opening] 1막 시작 연출: 켬");
    }

    [MenuItem(DisableMenu, true)]
    private static bool ToggleDisabledValidate()
    {
        Menu.SetChecked(DisableMenu, IsDisabledInEditor);
        return true;
    }
#else
    private static bool IsDisabledInEditor => false;
#endif
}
