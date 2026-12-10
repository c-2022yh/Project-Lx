using UnityEngine;

/// <summary>
/// 적을 때렸을 때 나오는 타격 이펙트 설정 (시연용). Resources/HitFxSettings 에 둔다.
/// 프리팹은 [Project Lx/Combat/타격 이펙트 프리팹 만들기] 메뉴가 만들어 여기에 넣어 준다.
/// 플레이 중 F8로 켜고 끄며 예전 느낌과 비교할 수 있다.
/// </summary>
[CreateAssetMenu(menuName = "여울잔/타격 이펙트 설정", fileName = "HitFxSettings")]
public class HitFxSettings : ScriptableObject
{
    public bool enabled = true;

    [Header("이펙트 프리팹")]
    public GameObject normal;
    public GameObject critical;
    public GameObject kill;
    public GameObject boss;

    [Header("이펙트 놓는 법")]
    [Tooltip("맞은 자리에서 공격 방향 반대쪽으로 얼마나 당길지 (적 몸 폭 비율)")]
    [Range(0f, 1f)] public float contactOffset = 0.35f;
    [Tooltip("매번 조금씩 기울이는 각도(도)")]
    [Range(0f, 45f)] public float angleJitter = 15f;

    [Header("맞은 적 하얗게 번쩍")]
    [Min(0f)] public float flashTime = 0.07f;
    public Color flashColor = new Color(1f, 1f, 1f, 0.9f);
    public Material flashMaterial;

    [Header("맞은 적 떨림 (히트스탑 동안)")]
    [Min(0f)] public float jitterAmount = 0.08f;

    public GameObject PrefabFor(HitFxKind kind)
    {
        switch (kind)
        {
            case HitFxKind.Critical: return critical != null ? critical : normal;
            case HitFxKind.Kill: return kill != null ? kill : critical != null ? critical : normal;
            case HitFxKind.Boss: return boss != null ? boss : normal;
            default: return normal;
        }
    }
}

public enum HitFxKind { Normal, Critical, Kill, Boss }
