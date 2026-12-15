using UnityEngine;

/// <summary>
/// 테스트 씬 전용: 맵이 전제로 하는 능력 유물(예: 깃털구름)을 실행할 때 갖고 끼워 준다.
/// 씬을 바로 실행하면 앞 맵에서 얻었어야 할 유물이 없어서, 높이가 그 유물에 맞춰진 발판에 못 오르는 것을 막는다.
///   - 이미 갖고 있거나 끼워져 있으면 아무것도 안 한다 (앞 맵에서 넘어온 경우).
///   - 플레이어 프리팹·유물 코드는 고치지 않고 공개 함수(AcquireRelic / EquipRelic)만 부른다.
///   - 플레이어는 SceneSpawnManager.Awake에서 생기므로 Start에서 바로 끼운다.
///     첫 Update 전에 끝나야 획득 알림창이 "시작 유물"로 여겨 창을 띄우지 않는다 (창이 뜨면 게임이 멈춘다).
///   - 앞 맵에서 넘어오며 진행도에 장착 기록이 있으면, 진행도 연결(RelicRuntimeBridge)이 그 기록대로 다시 맞춘다.
/// </summary>
public class TestStartRelics : MonoBehaviour
{
    [Tooltip("시작할 때 갖고 끼울 유물")]
    public RelicData[] relics;

    private void Start()
    {
        PlayerRelicManager manager = FindAnyObjectByType<PlayerRelicManager>();
        if (manager == null)
        {
            Debug.LogWarning("[TestStartRelics] 시작할 때 플레이어 유물 관리자가 없어 유물을 끼우지 못했어요.", this);
            return;
        }

        foreach (RelicData relic in relics)
        {
            if (relic == null || manager.IsRelicEquipped(relic)) continue;
            if (!manager.HasRelic(relic)) manager.AcquireRelic(relic);
            if (!manager.EquipRelic(relic))
                Debug.LogWarning($"[TestStartRelics] {relic.name}을(를) 끼우지 못했어요.", this);
        }
    }
}
