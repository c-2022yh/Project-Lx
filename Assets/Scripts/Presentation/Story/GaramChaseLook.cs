using UnityEngine;

/// <summary>
/// 추격 구간 가람(GaramGreybox)의 그림. Resources/Story/GaramChaseLook 에 하나 둔다.
/// 없거나 걷기 그림이 비어 있으면 예전 그레이박스(검은 상자 + 붉은 눈)로 보인다.
/// 그림은 기준점이 발밑이고 왼쪽을 보고 있어야 한다 (facesRight로 바꿀 수 있다).
/// </summary>
[CreateAssetMenu(menuName = "Story/Garam Chase Look", fileName = "GaramChaseLook")]
public class GaramChaseLook : ScriptableObject
{
    public const string ResourcePath = "Story/GaramChaseLook";

    [Tooltip("쫓아올 때 도는 걷기 그림.")]
    public Sprite[] walkFrames;
    [Tooltip("이만큼 움직일 때마다 걷기 그림 한 장을 넘긴다 (칸). 빨리 쫓아오면 발도 빨라진다.")]
    [Min(0.05f)] public float strideLength = 0.45f;

    [Tooltip("잡을 때 한 번 보여 주는 공격 그림 (순서대로, 마지막 장에서 멈춘다).")]
    public Sprite[] strikeFrames;
    [Tooltip("공격 그림 한 장 시간 (초). 히트스탑 중에도 흐르도록 실제 시간으로 잰다.")]
    [Min(0.01f)] public float strikeFrameTime = 0.06f;
    [Tooltip("잡는 순간 몸에 살짝 도는 붉은빛.")]
    public Color strikeTint = new Color(1f, 0.55f, 0.5f, 1f);

    [Tooltip("원본 그림이 오른쪽을 보면 켠다.")]
    public bool facesRight;

    public bool IsValid => walkFrames != null && walkFrames.Length > 0 && walkFrames[0] != null;

    public static GaramChaseLook Load() => Resources.Load<GaramChaseLook>(ResourcePath);
}
