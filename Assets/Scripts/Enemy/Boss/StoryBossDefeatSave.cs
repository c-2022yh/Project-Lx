using UnityEngine;

/// <summary>스토리에 배치한 보스의 처치를 저장하고 재방문 시 숨긴다. 보스러시와 신목 분열 조각은 제외한다.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(EnemyHealth))]
[DefaultExecutionOrder(-100)]
public sealed class StoryBossDefeatSave : MonoBehaviour
{
    [Tooltip("보스별 고유 기록. 예: boss.shinmok, boss.gaksifox. 비우면 최초 배치 위치로 기록을 만든다.")]
    [SerializeField] private string clearFlag = "";

    private EnemyHealth health;
    private GolemBossController golem;
    private string saveKey;
    private bool initialized;
    private bool storyEncounter;
    private bool saved;

    private void Awake()
    {
        health = GetComponent<EnemyHealth>();
        golem = GetComponent<GolemBossController>();
        // 보스가 이동하더라도 동일한 기록을 사용한다.
        saveKey = string.IsNullOrWhiteSpace(clearFlag) ? FieldObjectState.IdOf(this) : clearFlag.Trim();
    }

    private void Start()
    {
        // 씬의 세션 초기화와 저장 데이터 복원 이후 확인한다.
        initialized = true;
        RestoreDefeat();
    }

    private void OnEnable()
    {
        if (initialized) RestoreDefeat();
    }

    private void RestoreDefeat()
    {
        storyEncounter = BossRushSession.Instance == null && !BossRushRoute.IsActive
            && (golem == null || !golem.IsFragment);
        saved = storyEncounter && RunState.Current.HasFlag(saveKey);
        if (saved) gameObject.SetActive(false);
    }

    private void Update() => SaveDefeat();

    private void OnDisable() => SaveDefeat();

    private void SaveDefeat()
    {
        if (!Application.isPlaying || !initialized || !storyEncounter || saved || health == null) return;
        if (BossRushSession.Instance != null || BossRushRoute.IsActive || (golem != null && golem.IsFragment)) return;

        // 분열한 신목은 본체 체력 대신 모든 조각의 격파 완료를 확인한다.
        bool defeated = golem != null
            ? golem.IsDefeated || (!golem.HasSplit && health.IsDead)
            : health.IsDead;
        if (!defeated) return;

        saved = true;
        RunState.Current.SetFlag(saveKey);
        GameSession.SaveProgressNow();
    }
}
