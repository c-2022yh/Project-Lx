using System.Collections;
using ProjectLx.PlayerRuntime;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 테스트 전용: 시작하면 유물(잔월)을 바로 갖고 장착해서 X로 쇄도를 써 볼 수 있게 한다.
/// 프리팹·씬에 넣지 않는다. 플레이 중 메뉴 "Project Lx/Story/쇄도 막타/플레이 중 잔월 테스트 켜기"로 잠깐 붙인다.
///   F8  : 유물 장착 / 해제 (색 비교: 해제하면 X 칸이 비므로 기본 파랑은 쇄도를 직접 넣어 확인)
///   F9  : X 쿨타임 바로 초기화
///   F10 : 플레이어 앞에 연습용 적 하나 불러오기 (enemyPrefab이 있을 때)
///   F11 : 막타(처치) 연출만 바로 미리보기 (적을 안 죽여도 됨)
/// 플레이어·유물 코드는 고치지 않고, 공개 함수만 부른다.
/// </summary>
public class FinisherTestLoadout : MonoBehaviour
{
    [SerializeField] private RelicData relic;
    [SerializeField] private bool equipOnStart = true;

    [Tooltip("F8로 유물을 뺐을 때 X 칸에 대신 넣을 스킬 (기본 파랑 색 확인용). 비우면 안 넣는다.")]
    [SerializeField] private SkillData fallbackSkill;

    [Tooltip("F10으로 불러올 연습용 적 프리팹 (선택)")]
    [SerializeField] private GameObject enemyPrefab;
    [SerializeField] private float enemySpawnDistance = 3.5f;

    private PlayerActor player;
    private PlayerRelicManager relics;
    private PlayerSkillComponent skill;

    /// <summary>메뉴에서 플레이 중에 붙일 때 쓰는 설정.</summary>
    public void Configure(RelicData relicToEquip, SkillData fallback)
    {
        relic = relicToEquip;
        fallbackSkill = fallback;
    }

    private void Awake()
    {
        // 맵을 옮겨도(포탈·리스폰) 테스트 키가 계속 되게 한다. 플레이를 끝내면 사라진다.
        DontDestroyOnLoad(gameObject);
    }

    private IEnumerator Start()
    {
        // 플레이어의 PlayerRelicManager.Start가 먼저 끝나도록 잠깐 기다린다.
        yield return null;
        yield return null;
        Bind();
        if (equipOnStart) Equip();
    }

    private void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return;
        if (kb.f8Key.wasPressedThisFrame) Toggle();
        if (kb.f9Key.wasPressedThisFrame && Bind()) skill.ResetCooldown(PlayerSkillComponent.ExclusiveSlot);
        if (kb.f10Key.wasPressedThisFrame) SpawnEnemy();
        if (kb.f11Key.wasPressedThisFrame)
        {
            Debug.Log("[FinisherTest] F11: 막타 미리보기", this);
            SkillFinisherDirector d = Bind() ? player.GetComponentInChildren<SkillFinisherDirector>() : null;
            if (d == null) d = FindAnyObjectByType<SkillFinisherDirector>();
            if (d != null) d.PreviewKill();
            else Debug.LogWarning("[FinisherTest] 막타 연출(SkillFinisherDirector)을 못 찾았어요.", this);
        }
    }

    private bool Bind()
    {
        if (player != null && relics != null && skill != null) return true;
        player = FindFirstObjectByType<PlayerActor>();
        if (player == null) { Debug.LogWarning("[FinisherTest] 플레이어를 못 찾았어요.", this); return false; }
        relics = player.GetComponent<PlayerRelicManager>();
        skill = player.GetComponent<PlayerSkillComponent>();
        return relics != null && skill != null;
    }

    private void Toggle()
    {
        if (!Bind() || relic == null) return;
        if (relics.IsRelicEquipped(relic))
        {
            bool ok = relics.UnequipRelic(relic);
            if (ok && fallbackSkill != null) skill.SetExclusiveSkill(fallbackSkill, this);
            Debug.Log(ok ? "[FinisherTest] 유물 해제 (기본 색)" : "[FinisherTest] 지금은 유물을 뺄 수 없어요.", this);
        }
        else Equip();
    }

    private void Equip()
    {
        if (!Bind() || relic == null) return;
        skill.ClearExclusiveSkill(this);
        relics.AcquireRelic(relic);
        if (relics.IsRelicEquipped(relic)) return;
        if (relics.CanEquipRelic(relic, out string reason))
        {
            relics.EquipRelic(relic);
            Debug.Log($"[FinisherTest] {relic.name} 장착. X로 쇄도를 써 보세요.", this);
        }
        else Debug.LogWarning($"[FinisherTest] 장착 실패: {reason}", this);
    }

    private void SpawnEnemy()
    {
        if (enemyPrefab == null || !Bind()) return;
        float dir = player.isFacingRight ? 1f : -1f;
        Instantiate(enemyPrefab, player.transform.position + Vector3.right * dir * enemySpawnDistance, Quaternion.identity);
    }
}
