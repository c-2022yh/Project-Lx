using UnityEngine;

/// <summary>
/// 컷씬·기억 장면의 "베기" 연출 설정 (SlashFlash가 읽는다). Inspector에서 시간·세기를 고친다.
/// 기본 설정: Resources/Story/Fx/SlashFlashSettings.asset (부르는 쪽에서 따로 넘기지 않으면 이걸 쓴다).
///
/// 흐름:  검은 화면 ─ (천천히) 희미하게 나타남 ─ 잠깐 머묾 ─ (순간) 강하게 번쩍 ─ 남은 빛 ─ 사라짐 ─ 검은 화면 걷힘
/// 그림: 검은 배경에 흰·붉은 빛 궤적. 검은 부분은 빛 섞기(Additive/Screen)로 사라진다.
/// </summary>
[CreateAssetMenu(menuName = "여울잔/베기 연출 설정", fileName = "SlashFlashSettings")]
public class SlashFlashSettings : ScriptableObject
{
    public enum LightBlend
    {
        Additive,   // 더하기: 가장 밝고 강하다
        Screen,     // 스크린: 밝은 곳이 덜 하얗게 탄다
    }

    [Header("그림")]
    [Tooltip("베기 그림 (검은 배경 + 흰·붉은 빛 궤적). 비우면 Resources/Story/Fx/FX_RedSlash 를 찾고, 그것도 없으면 임시 곡선을 그린다")]
    public Sprite slashSprite;
    [Tooltip("빛 섞는 방식. 검은 배경 그림에서 빛만 보이게 한다")]
    public LightBlend blend = LightBlend.Additive;
    [Tooltip("그림 색에 곱하는 색 (흰색이면 그림 그대로)")]
    public Color tint = Color.white;
    [Tooltip("빛 섞기 셰이더 (Ludens/UI Light Blend). 빌드에 들어가도록 여기서 물고 있는다. 비우면 이름으로 찾는다")]
    public Shader lightShader;
    [Tooltip("그림 크기 (1920×1080 화면 기준 가로 폭). 0이면 비율을 지킨 채 화면 안에 꽉 맞춘다")]
    [Min(0f)] public float width = 0f;
    [Tooltip("그림 기울기 (도)")]
    public float angle = 0f;

    [Header("검은 화면")]
    [Tooltip("화면 전체를 검게 덮는다. 끄면 게임 화면 위에 빛만 얹힌다")]
    public bool coverBlack = true;
    [Tooltip("검은 화면이 덮이는 시간 (초)")]
    [Min(0f)] public float blackIn = 0.3f;
    [Tooltip("다 끝나고 검은 화면이 걷히는 시간 (초)")]
    [Min(0f)] public float blackOut = 0.45f;
    [Tooltip("켜면 끝나도 검은 화면을 걷지 않는다 (바로 다음 장면으로 이어 붙일 때). 부른 쪽이 Hide()로 걷는다")]
    public bool keepBlackAtEnd = false;

    [Header("1. 천천히 희미하게 나타남")]
    [Tooltip("희미하게 나타나는 시간 (초)")]
    [Min(0f)] public float slowAppearTime = 1.2f;
    [Tooltip("희미할 때 밝기 (0~1)")]
    [Range(0f, 1f)] public float faintBrightness = 0.22f;
    [Tooltip("희미하게 나타난 뒤 번쩍이기 전 머무는 시간 (초). 숨 고르는 순간")]
    [Min(0f)] public float faintHold = 0.35f;
    [Tooltip("희미한 동안 아주 살짝 커지는 정도 (1이면 그대로)")]
    [Min(0.5f)] public float faintGrow = 1.02f;

    [Header("2. 순간 강하게 번쩍 (베는 순간)")]
    [Tooltip("궤적이 한쪽에서 끝까지 그어지는 시간 (초). 짧을수록 빠르다")]
    [Min(0.01f)] public float flashTime = 0.07f;
    [Tooltip("번쩍일 때 밝기 (1보다 크면 하얗게 탄다)")]
    [Min(0f)] public float flashBrightness = 2.2f;
    [Tooltip("궤적이 그어지는 방향")]
    public UnityEngine.UI.Image.OriginHorizontal wipeFrom = UnityEngine.UI.Image.OriginHorizontal.Left;
    [Tooltip("번쩍일 때 화면 전체에 번지는 빛 세기 (0이면 없음)")]
    [Range(0f, 1f)] public float screenFlash = 0.35f;
    [Tooltip("화면 빛 색")]
    public Color screenFlashColor = new Color(1f, 0.45f, 0.38f, 1f);
    [Tooltip("번쩍일 때 툭 커지는 정도")]
    [Min(1f)] public float flashPunch = 1.05f;
    [Tooltip("화면 흔들림 세기 (0이면 없음)")]
    [Min(0f)] public float cameraShake = 0.25f;
    [Tooltip("가장 밝은 채로 머무는 시간 (초)")]
    [Min(0f)] public float flashHold = 0.06f;

    [Header("3. 사라짐")]
    [Tooltip("빛이 사라지는 시간 (초)")]
    [Min(0.01f)] public float fadeOutTime = 0.55f;
    [Tooltip("사라지며 궤적이 가늘어지는 정도 (1이면 그대로, 작을수록 가늘어짐)")]
    [Range(0.05f, 1f)] public float thinTo = 0.35f;

    /// <summary>전체 길이 (초)</summary>
    public float TotalTime =>
        (coverBlack ? blackIn : 0f) + slowAppearTime + faintHold + flashTime + flashHold + fadeOutTime
        + (coverBlack && !keepBlackAtEnd ? blackOut : 0f);
}
