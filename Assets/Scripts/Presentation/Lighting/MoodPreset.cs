using System;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 구역 하나의 분위기 값 묶음. (동굴, 숲, 추운 곳, 쉼터 …)
/// MoodZone이 이 프리셋을 가리키고, MoodDirector가 카메라가 있는 구역의 값으로 부드럽게 바꿔 준다.
///   - 전체 빛(Global Light 2D) 색과 세기
///   - 하늘색(카메라 바탕색)
///   - 깊이 안개: 배경과 땅 사이에 까는 반투명 색 (멀리 있는 것일수록 흐려 보이게)
///   - 화면 효과(Volume): 번짐(Bloom), 색 나누기, 비네트
///   - 떠다니는 입자: 포자, 꽃가루, 눈, 그을음, 불티
/// 값은 인스펙터에서 바로 바꾸면 플레이 중에도 반영된다.
/// </summary>
[CreateAssetMenu(menuName = "여울잔/분위기 프리셋", fileName = "Mood_")]
public class MoodPreset : ScriptableObject
{
    [Header("전체 빛")]
    public Color ambientColor = Color.white;
    [Range(0f, 2f)] public float ambientIntensity = 0.8f;

    [Header("하늘 (카메라 바탕색)")]
    public Color skyColor = new Color(0.2f, 0.3f, 0.45f);
    [Tooltip("1이면 먼 배경 그림(하늘·산)을 하늘색으로 가린다. 동굴·갱도처럼 하늘이 안 보여야 하는 곳.")]
    [Range(0f, 1f)] public float backdropOpacity = 0f;

    [Header("깊이 안개 (배경 앞, 땅 뒤)")]
    public Color hazeColor = new Color(0.7f, 0.8f, 0.8f, 1f);
    [Range(0f, 1f)] public float hazeStrength = 0.3f;

    [Header("화면 효과")]
    public VolumeProfile profile;

    [Header("떠다니는 입자")]
    public MoodParticleSettings particles = new MoodParticleSettings();
}

[Serializable]
public class MoodParticleSettings
{
    public bool enabled = true;
    [Tooltip("켜면 빛처럼 더해지고(포자·불티), 끄면 덮어 그린다(그을음처럼 어두운 입자).")]
    public bool additive = true;
    public Color color = new Color(1f, 1f, 1f, 0.5f);
    [Min(0f)] public float rate = 15f;
    [Min(0.1f)] public float lifetime = 6f;
    public Vector2 size = new Vector2(0.08f, 0.18f);
    [Tooltip("초당 움직임 (x 오른쪽, y 위)")]
    public Vector2 velocity = new Vector2(0f, 0.2f);
    [Min(0f)] public float wobble = 0.3f;
}
