using System.Collections;
using UnityEngine;

// 적과 플레이어의 접촉만 감지
public class EnemyContactHitbox : MonoBehaviour
{
    private EnemyContactAttack enemyContactAttack;

    private void Awake()
    {
        enemyContactAttack = GetComponentInParent<EnemyContactAttack>();

        Debug.Log($"ContactAttack: {enemyContactAttack}");
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        TryContactDamage(other);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        TryContactDamage(other);
    }

    private void TryContactDamage(Collider2D other)
    {
        //플레이어 확인
        global::ProjectLx.PlayerRuntime.IPlayerHealth playerHealth = other.GetPlayerService<global::ProjectLx.PlayerRuntime.IPlayerHealth>();

        if (!global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(playerHealth))
        {
            return;
        }

        //대쉬 중 접촉 데미지 무시
        global::ProjectLx.PlayerRuntime.IPlayerHitReaction playerHitReaction = other.GetPlayerService<global::ProjectLx.PlayerRuntime.IPlayerHitReaction>();

        if (global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(playerHitReaction) && playerHitReaction.IsIgnoringEnemyContact)
        {
            return;
        }

        // 데미지를 받을 수 있는 대상
        IDamageable target = other.GetPlayerService<IDamageable>();

        if (target == null) return;

        if (enemyContactAttack == null) return;

        // 적 중심 → 플레이어 방향
        Vector2 hitDirection =
            ((Vector2)other.transform.position -
             (Vector2)transform.root.position).normalized;

        enemyContactAttack.ContactAttack(
            target,
            hitDirection
        );
    }
}