using UnityEngine;

/// <summary>
/// 타격감 수치 (히트스탑·카메라 흔들림). CombatFeedback이 읽는다.
///
/// 에셋이 없으면 아래 기본값을 쓴다. 플레이 중에 손보고 싶으면
/// Assets/Resources/ 에서 Create > 여울잔 > 타격감 수치로 에셋을 만들고 이름을 CombatFeedbackTuning으로 둔다.
/// 플레이 중에 바꾼 값이 그대로 남으니 느낌을 보며 맞추면 된다.
///
/// 기본값은 할로우 나이트 느낌을 기준으로 잡았다.
///   때릴 때: 짧고 또렷하게 (60fps 기준 4~8프레임).
///   맞을 때: 크게 멈췄다가 천천히 풀린다.
/// </summary>
[CreateAssetMenu(fileName = "CombatFeedbackTuning", menuName = "여울잔/타격감 수치")]
public class CombatFeedbackTuning : ScriptableObject
{
    [Header("적을 때릴 때 (초)")]
    public float hitStopNormal = 0.07f;
    public float hitStopCritical = 0.1f;
    public float hitStopKill = 0.13f;
    public float shakeNormal = 0.12f;
    public float shakeCritical = 0.22f;
    public float shakeKill = 0.3f;
    public float kickNormal = 0.07f;

    [Header("연타 박자 (탁 · 쾅)")]
    [Tooltip("콤보 마지막 베기(쾅)의 멈춤 (초)")]
    public float hitStopAccent = 0.11f;
    [Tooltip("쾅 다음 원래 속도로 풀리는 시간 (초). 묵직함")]
    public float accentRampUp = 0.07f;
    [Tooltip("처치할 때 풀리는 시간 (초)")]
    public float killRampUp = 0.12f;
    [Tooltip("다단히트·추가타의 아주 짧은 멈춤 (초)")]
    public float hitStopMicro = 0.028f;
    [Tooltip("연타를 오래 이을수록 멈춤을 이만큼까지 늘린다 (0.25 = 25%)")]
    public float heatStopBonus = 0.25f;
    public float shakeAccent = 0.26f;
    public float kickAccent = 0.15f;
    [Tooltip("탁: 위아래로 번갈아 살짝 튀는 거리 → 박자감")]
    public float kickBeatLift = 0.035f;
    [Tooltip("쾅에서 화면이 순간 당겨지는 양 (0.04 = 4%)")]
    public float zoomPunchAccent = 0.035f;
    public float zoomPunchKill = 0.055f;
    public float zoomPunchBoss = 0.03f;

    [Header("보스를 때릴 때 (위 값 대신)")]
    public float hitStopBoss = 0.08f;
    public float hitStopBossCritical = 0.14f;
    public float shakeBoss = 0.2f;
    public float shakeBossCritical = 0.32f;
    public float kickBoss = 0.1f;

    [Header("플레이어가 맞을 때")]
    [Tooltip("거의 멈춰 있는 시간 (초)")]
    public float hitStopHurt = 0.22f;
    [Tooltip("멈춘 뒤 원래 속도로 돌아오는 시간 (초)")]
    public float hurtRampUp = 0.15f;
    public float shakeHurt = 0.45f;

    /// <summary>Resources/CombatFeedbackTuning 에셋이 있으면 그걸, 없으면 기본값을 쓴다.</summary>
    public static CombatFeedbackTuning Load()
    {
        CombatFeedbackTuning t = Resources.Load<CombatFeedbackTuning>("CombatFeedbackTuning");
        return t != null ? t : CreateInstance<CombatFeedbackTuning>();
    }
}
