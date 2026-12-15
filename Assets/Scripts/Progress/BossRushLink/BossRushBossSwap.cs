using UnityEngine;

/// <summary>
/// 스토리 맵 보스 아레나를 보스러시의 다른 보스가 빌려 쓸 때 쓰는 전환 스위치 (12.15).
/// 보스러시로 rushBoss에게 왔을 때만 storyOnly를 끄고 rushOnly를 켠다. 그 밖에는(스토리 모드 포함) 반대로 둔다.
///   예) 맵10: storyOnly = [이무기], rushOnly = [서린 (보스러시 전용)]
/// 항상 켜져 있는 물체에 붙인다 (끄고 켜는 대상 안에 두지 않는다).
/// 서린 보스가 생기면 rushOnly 물체 아래에 넣으면 된다.
/// </summary>
public sealed class BossRushBossSwap : MonoBehaviour
{
    [Tooltip("보스러시로 이 보스에게 왔을 때만 바꾼다")]
    public BossRushRoute.Boss rushBoss = BossRushRoute.Boss.Serin;
    [Tooltip("스토리 모드(와 다른 보스러시)에서만 켜 둘 것. 예: 이무기")]
    public GameObject[] storyOnly;
    [Tooltip("보스러시로 rushBoss에게 왔을 때만 켤 것. 예: 서린")]
    public GameObject[] rushOnly;
    [Tooltip("보스러시 때 스토리 기록(clearFlag)을 남기지 않게 할 아레나 문")]
    public ArenaGate[] gatesWithoutStoryFlag;

    private void Awake()
    {
        bool rush = BossRushRoute.IsFighting(rushBoss);
        SetAll(storyOnly, !rush);
        SetAll(rushOnly, rush);
        if (!rush || gatesWithoutStoryFlag == null) return;
        foreach (ArenaGate gate in gatesWithoutStoryFlag)
            if (gate != null) gate.clearFlag = "";
    }

    private static void SetAll(GameObject[] targets, bool on)
    {
        if (targets == null) return;
        foreach (GameObject go in targets)
            if (go != null && go.activeSelf != on) go.SetActive(on);
    }
}
