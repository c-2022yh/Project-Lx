using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// 인트로 컷씬 재생기 (12.10 스토리보드, 5막 14컷, 약 1분 30초). Intro 씬에서 IntroCutscene이 부른다.
///
/// 인트로는 "세상 사람들이 믿는 이야기"다. 내레이션·자막에서 수장의 이름은 부르지 않는다 (깨어나는 건 분신 '나').
///
/// 파일: Resources/Story/Prologue/ 에 아래 Shots 표의 파일 이름 그대로 넣는다.
///   영상(.mp4)이 있으면 영상, 없으면 같은 이름의 그림(.png)을 천천히 당기거나 옆으로 훑는다.
///   둘 다 없으면 임시 화면(검은 화면 + 컷 번호와 설명)을 보여 준다. 파일을 넣으면 바로 바뀐다.
///   C11은 맵3 광장 선전 벽화(Obj_Feast_PropagandaMural_A)와 같은 그림을 Intro_C11_Guardians 이름으로 넣는다.
/// 내레이션: 컷마다 자막으로 뜬다. 목소리는 Resources/Story/Prologue/Voice/ 에 컷 파일 이름 그대로 넣으면
///   그 컷이 시작할 때 같이 재생된다 (예: Voice/Intro_C01_Yeoul.wav). 없으면 자막만.
/// C10 지도: 지도 그림 위에 오방색이 가운데서 물감처럼 번져 나가는 게임 안 효과(MapBleed)를 얹는다.
///   그림이 없어도 임시 화면 위에서 효과는 돈다.
/// 3막(C06~C09): 배경은 색이 강한 단색, 인물은 새까만 실루엣만 (그림체 규칙).
/// 5막(C12~C14, 노트 스케치): 떨어지는 전신(머리카락·옷만 출렁 → PrologueFlutter, _Mask 그림) →
///   얼굴 클로즈업에서 눈 찌푸림 → 눈 뜸(_Half 그림이 있으면 반쯤 뜬 눈을 잠깐 거친다).
///   5막은 회색 허공에 빛나는 흰 선. C14의 _Glow 그림(눈동자만 흰색, 나머지 투명)은 파랗게 물들여 뜨는 순간 빛나게 한다.
/// 시간은 컷마다 seconds초 (들어오는 시간 포함). 영상이 그보다 짧으면 마지막 장면에서 멈춰 있는다.
/// 12.15: C08은 그림·영상 대신 게임 안 베기 연출(SlashFlash)로 보여 준다 (slash 표시가 붙은 컷).
///   앞 컷 위로 검은 화면이 덮이고 붉은 베기 → 검은 화면에서 자막이 이어진 뒤 C09로. 자막은 베기 위에 뜬다.
///   설정: Resources/Story/Fx/SlashFlashSettings_Intro (없으면 기본 SlashFlashSettings). 그림: Resources/Story/Fx/FX_RedSlash.
/// </summary>
public class PrologueFilm : MonoBehaviour
{
    public const string Folder = "Story/Prologue/";
    public const string VoiceFolder = "Story/Prologue/Voice/";

    /// <summary>컷이 들어오는 방식</summary>
    public enum Enter
    {
        Cut,        // 바로 바뀐다
        Fade,       // 앞 컷과 겹쳐 바뀐다
        FromBlack,  // 검은 화면에서 밝아진다
        FromWhite,  // 흰 빛에서 밝아진다
    }

    /// <summary>그림 컷의 움직임 (영상·임시 화면은 움직이지 않는다)</summary>
    public enum Move
    {
        Zoom,   // 천천히 당긴다
        Pan,    // 천천히 옆으로 훑는다
        Still,  // 그대로
        Flutter, // C12 떨어지는 느낌: 그림 전체가 아주 살짝 떠 흔들리고, 마스크(_Mask)의 흰 곳(머리카락·옷)만 위아래로 출렁인다
        Squint,  // C13 눈 찌푸리기: 천천히 당기다가 끝으로 갈수록 힘주듯 잘게 떨린다
        EyeOpen, // C14 눈 뜨기: (_Half 그림이 있으면 잠깐 반쯤 뜬 눈) → 뜬 눈. 뜨는 순간 툭 흔들리고 살짝 물러난다
    }

    /// <summary>자막을 말하는 사람</summary>
    public enum Speaker
    {
        Narrator,   // 내레이션
        Orb,        // 보주 목소리 (따뜻한 색, 기울인 글씨)
    }

    private sealed class Shot
    {
        public readonly string id, file, note, line;
        public readonly float seconds;
        public readonly Enter enter;
        public readonly Move move;
        public readonly Speaker speaker;
        public readonly bool mapBleed;
        public readonly bool darkCaption;   // 밝은 종이 배경 컷: 자막을 어두운 먹색으로, 화면 옆 빈자리(captionX)에 띄운다
        public readonly float captionX;
        public readonly float blackAfter;   // 0보다 크면 이 초가 지난 뒤 바로 암전 (자막은 그대로 이어진다)
        public readonly bool slash;         // 그림·영상 대신 베기 연출(SlashFlash)을 튼다

        public Shot(string id, string file, float seconds, Enter enter, Move move, string note,
                    string line = "", Speaker speaker = Speaker.Narrator, bool mapBleed = false, float blackAfter = 0f, bool darkCaption = false, float captionX = 0f, bool slash = false)
        {
            this.id = id;
            this.file = file;
            this.seconds = seconds;
            this.enter = enter;
            this.move = move;
            this.note = note;
            this.line = line;
            this.speaker = speaker;
            this.mapBleed = mapBleed;
            this.blackAfter = blackAfter;
            this.darkCaption = darkCaption;
            this.captionX = captionX;
            this.slash = slash;
        }
    }

    // ── 컷 목록 (12.10 인트로 스토리보드) ──
    // 12.15: 컷 길이를 줄였다 (원래 합계 93초 → 56초). 원래 값: C01 10, C02 8, C03 8, C04 10, C05 7, C06 4, C07 2.5, C07b 2.5,
    //        C08 5 (암전 1.1), C09 3, C10 10, C11 8, C12 6, C13 5, C14 4
    private static readonly Shot[] Shots =
    {
        // 1막 · 여우족 전설
        new Shot("C01", "Intro_C01_Yeoul", 6f, Enter.FromBlack, Move.Pan,
            "1막 · 벽화. 여울을 따라 작은 넋 불빛들이 흘러가고, 물가의 여우들이 불빛을 띄워 보낸다",
            "사람이 죽으면 저승사자가 넋을 거두고, 여우족이 그 넋을 여울에 띄워 황천으로 흘려보냈다."),
        new Shot("C02", "Intro_C02_Chief", 5.5f, Enter.Fade, Move.Zoom,
            "1막 · 벽화. 여울 위에 선 아홉 꼬리 수장의 실루엣. 먼 곳에 서천꽃밭이 희미하게 빛남",
            "여우족의 수장은 아홉 꼬리로 여울을 지켰고, 삼신은 서천꽃밭에서 그 넋을 다시 꽃으로 피웠다."),

        // 2막 · 기근과 그을음
        new Shot("C03", "Intro_C03_Famine", 4f, Enter.Fade, Move.Zoom,
            "2막 · 벽화, 색이 빠짐. 갈라진 논, 마른 우물, 쓰러진 사람들",
            "경신년, 큰 기근이 조선을 덮었다."),
        new Shot("C04", "Intro_C04_Stagnant", 5.5f, Enter.Fade, Move.Zoom,
            "2막 · 여울이 막혀 멈추고, 고인 물 속 넋 불빛이 검게 썩어 그을음이 먹물처럼 번진다",
            "그해 여울이 멈추었다. 고인 넋은 썩어 그을음이 되었다."),
        new Shot("C05", "Intro_C05_Eodukssini", 4f, Enter.Cut, Move.Zoom,
            "2막 · 그을음에 닿은 사람들이 검은 형체(어둑시니)로 변해 간다",
            "그을음에 닿은 이들은 어둑시니가 되었다."),

        // 3막 · 수장의 실종 (그림자 실루엣)
        // 배경은 색이 강한 단색(붉은 하늘·달), 인물은 그림자처럼 새까만 실루엣만
        new Shot("C06", "Intro_C06_Standoff", 2.5f, Enter.FromBlack, Move.Zoom,
            "3막 · 진한 붉은 단색 하늘과 큰 달. 여울가에 검은 검사와 구미호 수장의 검은 실루엣이 마주 선다",
            "그리고 그 밤,"),
        new Shot("C07", "Intro_C07_Clash", 1.5f, Enter.Cut, Move.Still,
            "3막 · 단색 배경 위 검은 실루엣이 맞부딪힘 (칼과 손바닥이 맞닿는 순간)"),
        new Shot("C07b", "Intro_C07b_Lowered", 1.5f, Enter.Cut, Move.Still,
            "3막 · 같은 자리, 수장이 팔을 내린다 (다시 볼 때 보이는 단서)"),
        // 12.15: 그림 대신 베기 연출(SlashFlash). 예전 값: Enter.FromWhite, blackAfter 0.8 (그림 Intro_C08_Cut)
        new Shot("C08", "Intro_C08_Cut", 3.5f, Enter.FromWhite, Move.Still,
            "3막 · 칼이 지나가는 흰 섬광. 수장의 실루엣이 흩어지고 빛 한 점(보주)이 떨어져 나간다 (단서)",
            "수장은 검은 검사의 칼 아래 사라졌다.", slash: true),
        new Shot("C09", "Intro_C09_Alone", 2f, Enter.FromBlack, Move.Zoom,
            "3막 · 단색 배경 위, 검은 검사 실루엣 홀로 남아 칼을 내린다"),

        // 4막 · 다섯 수호자
        new Shot("C10", "Intro_C10_Map", 6.5f, Enter.FromBlack, Move.Zoom,
            "4막 · 한지 조선 지도. 가운데서부터 오방색이 번진다 (동 청 · 남 적 · 중앙 황 · 서 백 · 북 흑)",
            "다섯 수호자가 나타나 그을음을 씻고, 조선을 다섯으로 나누어 다스렸다.", mapBleed: true, darkCaption: true, captionX: -400f),
        new Shot("C11", "Intro_C11_Guardians", 4f, Enter.Fade, Move.Zoom,
            "4막 · 다섯 보스가 영웅처럼 그려진 벽화 (맵3 선전 벽화 Obj_Feast_PropagandaMural_A와 같은 그림)",
            "사람들은 그들을 받들었다."),

        // 5막 · 깨어남
        // 노트 스케치(12.10): 떨어지는 전신 → 얼굴 클로즈업, 눈 찌푸림 → 눈 뜸
        new Shot("C12", "Intro_C12_Underwater", 3.5f, Enter.FromBlack, Move.Flutter,
            "5막 · 회색 허공, 빛나는 흰 선. 눈 감고 떨어지는 여우 소녀 전신. 머리카락·옷만 위아래로 살짝 출렁임 (마스크 Intro_C12_Underwater_Mask.png)"),
        new Shot("C13", "Intro_C13_Call", 3f, Enter.Fade, Move.Squint,
            "5막 · 회색 허공, 빛나는 흰 선. 얼굴 클로즈업, 머리카락이 얼굴에 흐트러짐. 부르는 목소리에 눈을 찌푸린다",
            "…일어나.", Speaker.Orb),
        new Shot("C14", "Intro_C14_Eye", 3f, Enter.Cut, Move.EyeOpen,
            "5막 · 같은 구도에서 눈을 뜬다. 눈동자만 파랗게 빛남 (Intro_C14_Eye_Glow) · 있으면 Intro_C14_Eye_Half → 뜬 눈 → 암전"),
    };

    // ── 시간 (초) ──
    private const float FadeTime = 0.5f;     // Fade 겹치기 · 12.15 줄임 (원래 0.9)
    private const float VeilTime = 0.5f;     // 검은/흰 화면에서 밝아지기 · 12.15 줄임 (원래 0.9)
    private const float EndTime = 0.6f;      // 마지막 컷 뒤 암전 · 12.15 줄임 (원래 1.2)
    private const float PrepareLimit = 4f;   // 영상 준비를 이만큼 기다려도 안 되면 그림·임시 화면으로
    private const float StillZoom = 1.06f;   // 그림 컷은 이만큼 천천히 당긴다
    private const float PanScale = 1.1f;     // 옆으로 훑을 때 그림 크기
    private const float PanReach = 80f;      // 옆으로 훑는 거리 (한쪽, 1920 기준)
    private const float FlutterBob = 10f;    // C12 그림 전체가 오르내리는 높이
    private const float FlutterTilt = 0.5f;  // C12 그림 전체가 기우는 각도 (도)
    private const float SquintShake = 3f;    // C13 눈 찌푸릴 때 떨림 크기
    private const float HalfEyeTime = 0.18f; // C14 반쯤 뜬 눈을 보여 주는 시간
    private const float EyeKick = 14f;       // C14 눈 뜨는 순간 흔들림 크기
    private static readonly Color EyeGlowColor = new Color(0.45f, 0.78f, 1f, 1f);   // C14 눈동자 빛 (파랑)

    // ── 자막 ──
    private const float SubtitleY = -400f;
    private const float SubtitleDelay = 0.1f, SubtitleIn = 0.3f, SubtitleOut = 0.3f;   // 12.15 줄임 (원래 0.25 / 0.5 / 0.5)
    private static readonly Color NarratorColor = new Color(0.91f, 0.92f, 0.94f, 1f);
    private static readonly Color OrbColor = new Color(1f, 0.86f, 0.62f, 1f);

    // ── C10 오방색 번짐 ──
    private const int BleedW = 192, BleedH = 108;
    private const float BleedAlpha = 0.55f;   // 지도 선이 비쳐 보이게
    private const float BleedEdge = 0.12f;    // 번지는 가장자리 폭
    private static readonly Color32 Blue = new Color32(40, 110, 130, 255);    // 동 · 청 (신목)
    private static readonly Color32 Red = new Color32(180, 45, 35, 255);      // 남 · 적 (각시여우)
    private static readonly Color32 Yellow = new Color32(215, 165, 50, 255);  // 중앙 · 황 (업두꺼비)
    private static readonly Color32 White = new Color32(240, 235, 220, 255);  // 서 · 백 (저승차사)
    private static readonly Color32 Black = new Color32(25, 22, 26, 255);     // 북 · 흑 (이무기)

    private Layer[] layers;
    private Image veil;
    private Image subtitleBand;
    private TextMeshProUGUI subtitle;
    private AudioSource voice;
    private int front = -1;
    private int subtitleToken;
    private float bandScale = 0.45f;

    private Texture2D bleedTex;
    private Color32[] bleedColor;
    private Color32[] bleedPixels;
    private float[] bleedThreshold;

    private static Texture2D blackTex;
    private RectTransform stage;   // 이 재생 화면의 뿌리 (베기 연출을 자막 아래에 끼워 넣을 때 쓴다)

    /// <summary>화면 한 장. 영상이나 그림이나 임시 화면 하나를 보여 준다.</summary>
    private class Layer
    {
        public RectTransform root;
        public CanvasGroup group;
        public RawImage image;
        public VideoPlayer player;
        public RenderTexture target;
        public AspectRatioFitter fitter;
        public GameObject placeholder;
        public TextMeshProUGUI phTitle, phNote;
        public RawImage bleed;
        public PrologueFlutter flutter;
        public Texture2D still, half;   // EyeOpen: 뜬 눈 / 반쯤 뜬 눈
        public RawImage glow;           // EyeOpen: 눈동자 빛 (_Glow 그림)
        public bool isStill;
        public bool loading;
    }

    // ── 만들기 ───────────────────────────────

    /// <summary>parent를 꽉 채우는 재생 화면을 만든다. parent는 1920×1080 무대.</summary>
    public static PrologueFilm Create(RectTransform parent)
    {
        GameObject go = new GameObject("[PrologueFilm]", typeof(RectTransform));
        RectTransform root = (RectTransform)go.transform;
        root.SetParent(parent, false);
        Stretch(root);

        PrologueFilm film = go.AddComponent<PrologueFilm>();
        film.stage = root;
        film.Build(root);
        return film;
    }

    private void Build(RectTransform root)
    {
        TMP_FontAsset font = TMP_Settings.defaultFontAsset;
        BuildBleed();

        layers = new Layer[2];
        for (int i = 0; i < layers.Length; i++)
        {
            GameObject go = new GameObject("Layer" + i, typeof(RectTransform));
            RectTransform r = (RectTransform)go.transform;
            r.SetParent(root, false);
            Stretch(r);

            Layer l = new Layer();
            l.root = r;
            l.group = go.AddComponent<CanvasGroup>();
            l.group.alpha = 0f;
            l.group.blocksRaycasts = false;
            l.group.interactable = false;

            l.image = go.AddComponent<RawImage>();
            l.image.raycastTarget = false;
            l.image.enabled = false;

            // 미드저니 그림·영상은 16:9에 가깝지만 딱 맞지 않을 수 있어서, 비율을 지키며 화면을 꽉 채운다
            l.fitter = go.AddComponent<AspectRatioFitter>();
            l.fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            l.fitter.aspectRatio = 16f / 9f;

            l.player = go.AddComponent<VideoPlayer>();
            l.player.playOnAwake = false;
            l.player.isLooping = false;
            l.player.waitForFirstFrame = true;
            l.player.skipOnDrop = true;
            l.player.renderMode = VideoRenderMode.RenderTexture;
            l.player.audioOutputMode = VideoAudioOutputMode.None;

            // C14 눈동자 빛: _Glow 그림(눈동자만 흰색, 나머지 투명)을 파랗게 물들여 뜨는 순간 켠다
            GameObject glowGo = new GameObject("EyeGlow", typeof(RectTransform));
            RectTransform gr = (RectTransform)glowGo.transform;
            gr.SetParent(r, false);
            Stretch(gr);
            l.glow = glowGo.AddComponent<RawImage>();
            l.glow.raycastTarget = false;
            l.glow.color = new Color(EyeGlowColor.r, EyeGlowColor.g, EyeGlowColor.b, 0f);
            l.glow.enabled = false;

            // C12 머리카락·옷 출렁임 (마스크가 있을 때만 켜진다)
            l.flutter = go.AddComponent<PrologueFlutter>();

            // C10 오방색 번짐 (지도 그림 위)
            GameObject bleedGo = new GameObject("MapBleed", typeof(RectTransform));
            RectTransform br = (RectTransform)bleedGo.transform;
            br.SetParent(r, false);
            Stretch(br);
            l.bleed = bleedGo.AddComponent<RawImage>();
            l.bleed.raycastTarget = false;
            l.bleed.texture = bleedTex;
            l.bleed.enabled = false;

            // 임시 화면 글씨 (파일이 없을 때)
            GameObject ph = new GameObject("Placeholder", typeof(RectTransform));
            RectTransform pr = (RectTransform)ph.transform;
            pr.SetParent(r, false);
            Stretch(pr);
            l.placeholder = ph;
            l.phTitle = NewText("Title", pr, font, 64f, new Color(0.85f, 0.85f, 0.88f, 0.9f));
            l.phTitle.rectTransform.anchoredPosition = new Vector2(0f, 170f);
            l.phTitle.rectTransform.sizeDelta = new Vector2(1600f, 90f);
            l.phTitle.fontStyle = FontStyles.Bold;
            l.phNote = NewText("Note", pr, font, 30f, new Color(0.7f, 0.7f, 0.74f, 0.85f));
            l.phNote.rectTransform.anchoredPosition = new Vector2(0f, 40f);
            l.phNote.rectTransform.sizeDelta = new Vector2(1400f, 160f);
            l.phNote.textWrappingMode = TextWrappingModes.Normal;
            ph.SetActive(false);

            layers[i] = l;
        }

        GameObject veilGo = new GameObject("Veil", typeof(RectTransform));
        RectTransform vr = (RectTransform)veilGo.transform;
        vr.SetParent(root, false);
        Stretch(vr);
        vr.offsetMin = new Vector2(-400f, -400f);
        vr.offsetMax = new Vector2(400f, 400f);
        veil = veilGo.AddComponent<Image>();
        veil.raycastTarget = false;
        veil.color = new Color(0f, 0f, 0f, 0f);
        veil.enabled = false;

        // 자막: 검은/흰 막 위. 글 뒤에 옅은 어두운 띠를 깔아 그림 위에서도 읽히게.
        GameObject bandGo = new GameObject("SubtitleBand", typeof(RectTransform));
        RectTransform band = (RectTransform)bandGo.transform;
        band.SetParent(root, false);
        band.sizeDelta = new Vector2(2600f, 190f);
        band.anchoredPosition = new Vector2(0f, SubtitleY);
        subtitleBand = bandGo.AddComponent<Image>();
        subtitleBand.raycastTarget = false;
        subtitleBand.color = new Color(0f, 0f, 0f, 0f);
        subtitleBand.enabled = false;

        subtitle = NewText("Subtitle", root, font, 38f, NarratorColor);
        subtitle.rectTransform.sizeDelta = new Vector2(1500f, 170f);
        subtitle.rectTransform.anchoredPosition = new Vector2(0f, SubtitleY);
        subtitle.characterSpacing = 6f;
        subtitle.lineSpacing = 10f;
        subtitle.textWrappingMode = TextWrappingModes.Normal;
        subtitle.alpha = 0f;

        voice = gameObject.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.spatialBlend = 0f;
    }

    private void OnDestroy()
    {
        if (layers != null)
            foreach (Layer l in layers)
                ReleaseTarget(l);
        if (bleedTex != null) Destroy(bleedTex);
    }

    // ── 재생 ─────────────────────────────────

    /// <summary>
    /// 14컷을 차례로 틀고 마지막에 검게 암전한다. skip()이 true가 되면 바로 멈춘다.
    /// 끝나면 화면은 검은 막(veil)으로 덮여 있다.
    /// </summary>
    public IEnumerator Play(Func<bool> skip)
    {
        LogMissing();

        int back = 0;
        StartCoroutine(Prepare(layers[back], 0));

        for (int i = 0; i < Shots.Length && !skip(); i++)
        {
            Shot s = Shots[i];
            Layer incoming = layers[back];
            while (incoming.loading && !skip()) yield return null;
            if (skip()) break;

            // 베기 연출 컷: 준비해 둔 그림은 안 쓰고, 그 자리에 다음 컷을 준비한다
            if (s.slash)
            {
                if (i + 1 < Shots.Length) StartCoroutine(Prepare(layers[back], i + 1));
                yield return SlashShot(s, skip);
                continue;
            }

            // 들어오기
            float shotStart = Time.unscaledTime;
            if (incoming.player.clip != null)
            {
                // 12.15: 영상이 컷보다 길면 컷 길이 안에 끝까지 보이게 빨리 튼다 (C10 지도 10초 → 6.5초)
                float len = (float)incoming.player.clip.length;
                incoming.player.playbackSpeed = len > s.seconds ? Mathf.Min(2f, len / s.seconds) : 1f;
                incoming.player.Play();
            }
            yield return EnterShot(incoming, s.enter, skip);
            if (skip()) break;

            // 앞 컷 정리 → 비운 쪽에 다음 컷 준비를 걸어 둔다
            int previous = front;
            front = back;
            if (previous >= 0 && previous != front) Clear(layers[previous]);
            back = 1 - front;
            if (i + 1 < Shots.Length) StartCoroutine(Prepare(layers[back], i + 1));

            // 보여 주기 (들어오는 데 쓴 시간을 빼서 컷 길이를 스토리보드에 맞춘다)
            float hold = Mathf.Max(0.5f, s.seconds - (Time.unscaledTime - shotStart));
            PlayVoice(s);
            if (!string.IsNullOrEmpty(s.line)) StartCoroutine(Subtitle(s, hold, skip, ++subtitleToken));
            // 지도 영상(.mp4)이 있으면 번짐이 영상 안에 구워져 있으니 게임 안 번짐 효과는 끈다
            bool bleedOn = s.mapBleed && incoming.player.clip == null;
            if (bleedOn) { incoming.bleed.enabled = true; PaintBleed(0f); }

            bool blacked = false;
            for (float t = 0f; t < hold && !skip(); t += Time.unscaledDeltaTime)
            {
                // 흰 베기 선이 나오고 바로 암전 (자막은 검은 화면 위에서 이어진다)
                if (!blacked && s.blackAfter > 0f && t >= s.blackAfter)
                {
                    blacked = true;
                    StartCoroutine(VeilTo(Color.black, 1f, 0.12f));
                }
                if (incoming.isStill) ApplyMove(incoming, s.move, t, hold);
                if (bleedOn) PaintBleed(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / (hold * 0.85f))));
                yield return null;
            }
        }

        // 암전
        subtitleToken++;
        voice.Stop();
        StartCoroutine(FadeSubtitle(subtitle.alpha, 0f, 0.2f));
        yield return VeilTo(Color.black, 1f, skip() ? 0.15f : EndTime);
        StopAllCoroutines();
        subtitle.alpha = 0f;
        subtitleBand.enabled = false;
        foreach (Layer l in layers) Clear(l);
    }

    /// <summary>
    /// 베기 연출 컷. 앞 컷 위로 검은 화면이 덮이고 베기가 지나간 뒤, 검은 막(veil)을 올린 채 자막 시간까지 머문다.
    /// 자막·목소리는 평소처럼 컷 시작에 나온다. 다음 컷은 FromBlack/FromWhite로 들어오면 자연스럽다.
    /// </summary>
    private IEnumerator SlashShot(Shot s, Func<bool> skip)
    {
        float shotStart = Time.unscaledTime;
        PlayVoice(s);
        if (!string.IsNullOrEmpty(s.line)) StartCoroutine(Subtitle(s, s.seconds, skip, ++subtitleToken));

        // 검은 막 바로 위, 자막 띠 아래에 끼운다
        GameObject hostGo = new GameObject("SlashHost", typeof(RectTransform));
        RectTransform host = (RectTransform)hostGo.transform;
        host.SetParent(stage, false);
        Stretch(host);
        host.SetSiblingIndex(veil.transform.GetSiblingIndex() + 1);

        SlashFlashSettings settings = Resources.Load<SlashFlashSettings>(SlashSettingsPath);   // 없으면 SlashFlash가 기본 설정을 쓴다
        bool running = true;
        Coroutine run = StartCoroutine(RunSlash(settings, host, () => running = false));
        while (running && !skip()) yield return null;
        if (running && run != null) StopCoroutine(run);

        // 베기가 끝나면 검은 화면을 막(veil)이 이어받는다
        veil.enabled = true;
        veil.color = Color.black;
        Destroy(hostGo);

        float rest = s.seconds - (Time.unscaledTime - shotStart);
        for (float t = 0f; t < rest && !skip(); t += Time.unscaledDeltaTime) yield return null;
    }

    private const string SlashSettingsPath = "Story/Fx/SlashFlashSettings_Intro";

    private static IEnumerator RunSlash(SlashFlashSettings settings, RectTransform host, Action done)
    {
        yield return SlashFlash.Play(settings, host, keepBlack: true);
        done();
    }

    /// <summary>그림 컷 움직임. t: 보여 준 지 몇 초, hold: 보여 줄 시간.</summary>
    private static void ApplyMove(Layer l, Move move, float t, float hold)
    {
        RectTransform r = l.root;
        float u = Mathf.Clamp01(t / hold);
        switch (move)
        {
            case Move.Zoom:
                r.localScale = Vector3.one * Mathf.Lerp(1f, StillZoom, u);
                break;

            case Move.Pan:
                r.localScale = Vector3.one * PanScale;
                r.anchoredPosition = new Vector2(Mathf.Lerp(PanReach, -PanReach, Mathf.SmoothStep(0f, 1f, u)), 0f);
                break;

            case Move.Flutter:
                // 떠 있는 듯 아주 살짝 오르내리고 기울어진다. 머리카락·옷 출렁임은 PrologueFlutter가 따로.
                r.localScale = Vector3.one * Mathf.Lerp(1.04f, 1.07f, u);
                r.anchoredPosition = new Vector2(0f, Mathf.Sin(t * 1.3f) * FlutterBob);
                r.localEulerAngles = new Vector3(0f, 0f, Mathf.Sin(t * 0.8f + 0.6f) * FlutterTilt);
                break;

            case Move.Squint:
                // 천천히 당기다가, 뒤로 갈수록 눈에 힘을 주듯 잘게 떨린다
                r.localScale = Vector3.one * Mathf.Lerp(1f, 1.05f, Mathf.SmoothStep(0f, 1f, u));
                float strain = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1f, u)) * SquintShake;
                r.anchoredPosition = new Vector2(
                    (Mathf.PerlinNoise(t * 18f, 0.3f) - 0.5f) * 2f * strain,
                    (Mathf.PerlinNoise(0.7f, t * 18f) - 0.5f) * 2f * strain);
                break;

            case Move.EyeOpen:
                // 반쯤 뜬 눈(있으면) → 뜬 눈. 뜨는 순간 툭 흔들리고 살짝 물러난다
                bool halfOpen = l.half != null && t < HalfEyeTime;
                Texture want = halfOpen ? (Texture)l.half : l.still;
                if (want != null && l.image.texture != want) l.image.texture = want;
                float since = l.half != null ? t - HalfEyeTime : t;
                float kick = since >= 0f ? Mathf.Exp(-since * 9f) : 0f;
                r.localScale = Vector3.one * (1.02f + 0.04f * kick - 0.02f * Mathf.SmoothStep(0f, 1f, u));
                r.anchoredPosition = new Vector2(0f, Mathf.Sin(since * 45f) * EyeKick * kick);
                if (l.glow.enabled)
                {
                    // 뜨는 순간 확 밝아졌다가 은은하게 숨 쉬듯
                    float on = since >= 0f ? Mathf.SmoothStep(0f, 1f, since / 0.35f) : 0f;
                    float breathe = 0.85f + 0.15f * Mathf.Sin(t * 3f);
                    SetAlpha(l.glow, Mathf.Min(1f, on * breathe + kick * 0.3f));
                }
                break;
        }
    }

    /// <summary>덮개 색을 바꾸며 alpha까지 서서히.</summary>
    public IEnumerator VeilTo(Color color, float alpha, float time)
    {
        veil.enabled = true;
        float from = veil.color.a;
        Color c = color;
        for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
        {
            c.a = Mathf.Lerp(from, alpha, Mathf.SmoothStep(0f, 1f, t / time));
            veil.color = c;
            yield return null;
        }
        c.a = alpha;
        veil.color = c;
        if (alpha <= 0f) veil.enabled = false;
    }

    private bool VeilIsUp(Color color)
    {
        return veil.enabled && veil.color.a > 0.5f &&
               Mathf.Approximately(veil.color.r, color.r) && Mathf.Approximately(veil.color.g, color.g);
    }

    private IEnumerator EnterShot(Layer incoming, Enter enter, Func<bool> skip)
    {
        incoming.root.SetAsLastSibling();
        veil.transform.SetAsLastSibling();
        subtitleBand.transform.SetAsLastSibling();
        subtitle.transform.SetAsLastSibling();
        Layer outgoing = front >= 0 ? layers[front] : null;

        switch (enter)
        {
            case Enter.Cut:
                incoming.group.alpha = 1f;
                if (veil.enabled) yield return VeilTo(veil.color, 0f, 0.2f);
                break;

            case Enter.Fade:
                for (float t = 0f; t < FadeTime && !skip(); t += Time.unscaledDeltaTime)
                {
                    incoming.group.alpha = Mathf.SmoothStep(0f, 1f, t / FadeTime);
                    yield return null;
                }
                incoming.group.alpha = 1f;
                if (veil.enabled) yield return VeilTo(veil.color, 0f, 0.3f);
                break;

            case Enter.FromBlack:
            case Enter.FromWhite:
                Color c = enter == Enter.FromBlack ? Color.black : Color.white;
                if (!VeilIsUp(c)) yield return VeilTo(c, 1f, VeilTime * 0.6f);
                if (outgoing != null) Clear(outgoing);
                incoming.group.alpha = 1f;
                yield return VeilTo(c, 0f, VeilTime);
                break;
        }
    }

    // ── 자막·목소리 ─────────────────────────

    private IEnumerator Subtitle(Shot s, float hold, Func<bool> skip, int token)
    {
        for (float t = 0f; t < SubtitleDelay && !skip(); t += Time.unscaledDeltaTime) yield return null;
        if (skip() || token != subtitleToken) yield break;

        bool orb = s.speaker == Speaker.Orb;
        subtitle.text = s.line;
        subtitle.color = orb ? OrbColor : NarratorColor;
        subtitle.fontStyle = orb ? FontStyles.Italic : FontStyles.Normal;
        if (s.darkCaption)
        {
            subtitle.color = new Color(0.16f, 0.11f, 0.10f, 1f);
            subtitle.rectTransform.sizeDelta = new Vector2(640f, 320f);
            subtitle.rectTransform.anchoredPosition = new Vector2(s.captionX, 0f);
            bandScale = 0f;
        }
        else
        {
            subtitle.rectTransform.sizeDelta = new Vector2(1500f, 170f);
            subtitle.rectTransform.anchoredPosition = new Vector2(0f, SubtitleY);
            bandScale = 0.45f;
        }
        subtitle.alpha = 0f;

        yield return FadeSubtitle(0f, 1f, SubtitleIn);
        float stay = hold - SubtitleDelay - SubtitleIn - SubtitleOut;
        for (float t = 0f; t < stay && !skip() && token == subtitleToken; t += Time.unscaledDeltaTime) yield return null;
        if (token != subtitleToken) yield break;
        yield return FadeSubtitle(subtitle.alpha, 0f, skip() ? 0.15f : SubtitleOut);
    }

    private IEnumerator FadeSubtitle(float from, float to, float time)
    {
        subtitleBand.enabled = true;
        for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
        {
            float a = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / time));
            subtitle.alpha = a;
            SetAlpha(subtitleBand, a * bandScale);
            yield return null;
        }
        subtitle.alpha = to;
        SetAlpha(subtitleBand, to * bandScale);
        if (to <= 0f) subtitleBand.enabled = false;
    }

    private void PlayVoice(Shot s)
    {
        voice.Stop();
        AudioClip clip = Resources.Load<AudioClip>(VoiceFolder + s.file);
        if (clip == null) return;
        voice.clip = clip;
        voice.Play();
    }

    // ── 컷 불러오기 ─────────────────────────

    /// <summary>layer에 컷을 올린다. 영상 → 그림 → 임시 화면 순서로 찾는다.</summary>
    private IEnumerator Prepare(Layer l, int shot)
    {
        Shot s = Shots[shot];
        Clear(l);
        l.loading = true;
        string path = Folder + s.file;

        VideoClip clip = Resources.Load<VideoClip>(path);
        if (clip != null)
        {
            l.isStill = false;
            l.player.clip = clip;
            int w = clip.width > 0 ? (int)clip.width : 1920;
            int h = clip.height > 0 ? (int)clip.height : 1080;
            l.target = new RenderTexture(w, h, 0);
            l.target.name = s.file;
            l.player.targetTexture = l.target;
            l.player.Prepare();
            for (float t = 0f; t < PrepareLimit && !l.player.isPrepared; t += Time.unscaledDeltaTime)
                yield return null;
            if (l.player.isPrepared)
            {
                l.fitter.aspectRatio = (float)w / h;
                l.image.texture = l.target;
                l.image.enabled = true;
                l.loading = false;
                yield break;
            }
            Debug.LogWarning("[PrologueFilm] 영상을 준비하지 못해 그림/임시 화면으로 바꿉니다: Resources/" + path);
            if (l.player.isPlaying || l.player.isPrepared) l.player.Stop();
            l.player.clip = null;
            l.player.targetTexture = null;
            ReleaseTarget(l);
        }

        Texture2D still = Resources.Load<Texture2D>(path);
        if (still != null)
        {
            l.isStill = true;
            l.fitter.aspectRatio = (float)still.width / still.height;
            l.image.texture = still;
            l.image.enabled = true;
            l.still = still;
            if (s.move == Move.EyeOpen)
            {
                l.half = Resources.Load<Texture2D>(path + "_Half");
                Texture2D glowTex = Resources.Load<Texture2D>(path + "_Glow");
                if (glowTex != null)
                {
                    l.glow.texture = glowTex;
                    l.glow.enabled = true;
                    SetAlpha(l.glow, 0f);
                }
            }
            if (s.move == Move.Flutter) l.flutter.SetMask(Resources.Load<Texture2D>(path + "_Mask"));
        }
        else
        {
            // 임시 화면: 검은 바탕 + 컷 번호와 설명
            l.isStill = false;
            l.fitter.aspectRatio = 16f / 9f;
            l.image.texture = BlackTexture();
            l.image.enabled = true;
            l.phTitle.text = s.id + "   " + s.file;
            l.phNote.text = s.note + "\n<size=22><color=#8a8a90>Resources/" + Folder + s.file + " (.png 또는 .mp4)</color></size>";
            l.placeholder.SetActive(true);
        }
        l.loading = false;
    }

    private void Clear(Layer l)
    {
        if (l.player.isPlaying || l.player.isPrepared) l.player.Stop();
        l.player.clip = null;
        l.player.targetTexture = null;
        ReleaseTarget(l);
        l.image.texture = null;
        l.image.enabled = false;
        l.root.localScale = Vector3.one;
        l.root.anchoredPosition = Vector2.zero;
        l.root.localEulerAngles = Vector3.zero;
        if (l.flutter.HasMask) l.flutter.SetMask(null);
        l.still = null;
        l.half = null;
        l.glow.texture = null;
        l.glow.enabled = false;
        l.group.alpha = 0f;
        l.placeholder.SetActive(false);
        l.bleed.enabled = false;
        l.isStill = false;
        l.loading = false;
    }

    private static void ReleaseTarget(Layer l)
    {
        if (l.target == null) return;
        l.target.Release();
        Destroy(l.target);
        l.target = null;
    }

    private static void LogMissing()
    {
        List<string> missing = new List<string>();
        foreach (Shot s in Shots)
        {
            if (s.slash) continue;   // 베기 연출 컷은 파일을 쓰지 않는다
            string path = Folder + s.file;
            if (Resources.Load<VideoClip>(path) == null && Resources.Load<Texture2D>(path) == null) missing.Add(s.id);
        }
        if (missing.Count > 0)
            Debug.Log("[PrologueFilm] 파일이 없어 임시 화면으로 보여 주는 컷: " + string.Join(", ", missing));
    }

    // ── C10 오방색 번짐 ───────────────────────

    /// <summary>
    /// 지도 위 오방색 번짐 텍스처를 미리 계산한다. 칸마다 색(방향)과 "언제 물드는지"(가운데에서 먼 정도 + 얼룩)를 정해 두고,
    /// PaintBleed가 반지름을 키워 가며 그 칸을 물들인다. 가운데(황)부터 바깥(동 청 · 남 적 · 서 백 · 북 흑)으로 번진다.
    /// </summary>
    private void BuildBleed()
    {
        int n = BleedW * BleedH;
        bleedColor = new Color32[n];
        bleedPixels = new Color32[n];
        bleedThreshold = new float[n];
        bleedTex = new Texture2D(BleedW, BleedH, TextureFormat.RGBA32, false)
        {
            name = "MapBleed",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
        };

        const float seed = 17.3f;
        for (int y = 0; y < BleedH; y++)
        for (int x = 0; x < BleedW; x++)
        {
            int i = y * BleedW + x;
            float u = x / (BleedW - 1f), v = y / (BleedH - 1f);
            float dx = (u - 0.5f) * (16f / 9f), dy = v - 0.5f;   // y가 위로 갈수록 커진다 (위 = 북)
            float d = Mathf.Sqrt(dx * dx + dy * dy) / 1.02f;      // 모서리가 1쯤
            float n1 = Mathf.PerlinNoise(u * 5f + seed, v * 5f + seed);
            float n2 = Mathf.PerlinNoise(u * 11f + seed * 2f, v * 11f + seed);

            Color32 c;
            if (d + (n1 - 0.5f) * 0.08f < 0.15f) c = Yellow;
            else
            {
                float a = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg + (n2 - 0.5f) * 40f;   // 0 = 동, 90 = 북
                if (a < 0f) a += 360f;
                c = a < 45f || a >= 315f ? Blue : a < 135f ? Black : a < 225f ? White : Red;
            }
            bleedColor[i] = c;
            bleedThreshold[i] = d + (n1 - 0.5f) * 0.22f + (n2 - 0.5f) * 0.06f;
        }
        PaintBleed(0f);
    }

    /// <summary>progress 0이면 아무 색도 없고, 1이면 지도 전체가 물든다.</summary>
    private void PaintBleed(float progress)
    {
        float r = Mathf.Lerp(-0.1f, 1.25f, progress);
        for (int i = 0; i < bleedPixels.Length; i++)
        {
            float a = Mathf.Clamp01((r - bleedThreshold[i]) / BleedEdge) * BleedAlpha;
            Color32 c = bleedColor[i];
            c.a = (byte)(a * 255f);
            bleedPixels[i] = c;
        }
        bleedTex.SetPixels32(bleedPixels);
        bleedTex.Apply(false);
    }

    // ── 도우미 ───────────────────────────────

    private static Texture2D BlackTexture()
    {
        if (blackTex != null) return blackTex;
        blackTex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "PrologueBlack" };
        Color32[] px = { new Color32(0, 0, 0, 255), new Color32(0, 0, 0, 255), new Color32(0, 0, 0, 255), new Color32(0, 0, 0, 255) };
        blackTex.SetPixels32(px);
        blackTex.Apply(false);
        return blackTex;
    }

    private static TextMeshProUGUI NewText(string name, Transform parent, TMP_FontAsset font, float size, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.fontSize = size;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.raycastTarget = false;
        return t;
    }

    private static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
    }

    private static void SetAlpha(Graphic g, float a)
    {
        Color c = g.color;
        c.a = a;
        g.color = c;
    }
}
