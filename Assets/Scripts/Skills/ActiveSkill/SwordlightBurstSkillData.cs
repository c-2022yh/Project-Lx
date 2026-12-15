using System.Collections;
using System.Collections.Generic;
using ProjectLx.PlayerRuntime;
using UnityEngine;

[CreateAssetMenu(fileName = "Mirage_SwordlightBurst", menuName = "Skills/Swordlight Burst")]
public sealed class SwordlightBurstSkillData : AttackSkillData
{
    [Header("Burst")]
    [SerializeField, Min(0.01f)] private float radius = 2f;
    [Tooltip("Optional visual-only effect. Damage is applied by the burst query.")]
    [SerializeField] private GameObject burstVisual;
    [SerializeField, Min(0f)] private float visualLifetime = 0.5f;

    public override IEnumerator ProcessSkill(PlayerActor player)
    {
        if (player == null) yield break;

        Vector2 center = player.transform.position;
        float facing = player.isFacingRight ? 1f : -1f;
        DamageInfo damage = CreateDamageInfo(player);
        PlayReleaseSound(player, center);
        if (burstVisual != null)
        {
            GameObject visual = Instantiate(burstVisual, player.transform.position, Quaternion.identity);
            Destroy(visual, visualLifetime);
        }

        var hitEnemies = new HashSet<Enemy>();
        foreach (Collider2D collider in Physics2D.OverlapCircleAll(center, radius, enemyLayer))
        {
            float offset = collider.bounds.center.x - center.x;
            float direction = Mathf.Approximately(offset, 0f) ? facing : Mathf.Sign(offset);
            TryDamageEnemy(collider, hitEnemies, direction, damage);
        }

        if (activeTime > 0f) yield return new WaitForSeconds(activeTime);
    }
}
