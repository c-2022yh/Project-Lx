using UnityEditor;
using UnityEngine;

/// <summary>
/// 보스 연출 확인용: Play 중에 보스(골렘·갈라진 조각)에게 최대 체력의 35% 피해를 준다.
/// 두 번 누르면 2페이즈(갈라짐), 몇 번 더 누르면 격파 연출까지 빠르게 볼 수 있다.
/// </summary>
public static class BossDamageTestTool
{
    private const string OneHpMenuPath = "Project_Lx/테스트/현재 보스 HP를 1로";

    [MenuItem(OneHpMenuPath)]
    private static void SetBossHealthToOne()
    {
        var healthField = typeof(EnemyHealth).GetField("currentHp",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        if (healthField == null)
        {
            Debug.LogError("[보스 시험] EnemyHealth.currentHp 필드를 찾을 수 없습니다.");
            return;
        }

        int count = 0;
        foreach (EnemyHealth enemy in Object.FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None))
        {
            if (enemy.IsDead || !enemy.isActiveAndEnabled) continue;
            bool isBoss = enemy.GetComponent<BossMarker>() != null
                || enemy.GetComponent<GolemBossController>() != null
                || enemy.GetComponent<GaksiFoxBossController>() != null
                || enemy.GetComponent<MaskedDuelistBossController>() != null;
            if (!isBoss) continue;

            healthField.SetValue(enemy, Mathf.Min(1f, enemy.CurrentHp));
            Debug.Log($"[보스 시험] {enemy.name} HP={enemy.CurrentHp}. 공격해서 처치하면 정상 클리어 흐름이 실행됩니다.", enemy);
            count++;
        }

        if (count == 0)
            Debug.LogWarning("[보스 시험] 활성 보스가 없습니다. 보스 등장 후 실행하세요.");
    }

    [MenuItem(OneHpMenuPath, true)]
    private static bool ValidateOneHp() => EditorApplication.isPlaying && !EditorApplication.isCompiling;

    private const string MenuPath = "Project Lx/Debug/보스에게 큰 피해 (체력 35%)";

    [MenuItem(MenuPath)]
    private static void Hit()
    {
        global::ProjectLx.PlayerRuntime.PlayerActor p = Object.FindAnyObjectByType<global::ProjectLx.PlayerRuntime.PlayerActor>();
        int count = 0;
        foreach (EnemyHealth e in Object.FindObjectsByType<EnemyHealth>())
        {
            if (e == null || e.IsDead || !e.isActiveAndEnabled) continue;
            bool boss = e.GetComponent<GolemBossController>() != null || e.GetComponent<BossMarker>() != null
                        || e.name.Contains("Golem");
            if (!boss) continue;
            DamageInfo info = new DamageInfo(e.MaxHp * 0.35f, DamageType.Physical, 1f, false, 0f, p != null ? p.gameObject : null);
            e.TakeDamage(info, Vector2.right);
            count++;
            Debug.Log($"[보스 시험] {e.name}: 체력 {e.CurrentHp:0}/{e.MaxHp:0}");
        }
        if (count == 0) Debug.LogWarning("[보스 시험] 지금 싸울 수 있는 보스가 없습니다 (보스방에 들어가 보스가 나온 뒤 눌러 주세요).");
    }

    [MenuItem(MenuPath, true)]
    private static bool Validate() => Application.isPlaying;
}
