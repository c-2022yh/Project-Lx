using System;
using System.Collections.Generic;
using System.Collections;
using UnityEngine;

public class AttackEffectHitbox : MonoBehaviour
{
    //히트박스가 전달할 피해 정보
    private DamageInfo damageInfo;
    private DamageInfo followUpDamage;
    private float followUpDelay;
    private MonoBehaviour followUpRunner;
    private bool hasFollowUp;

    //공격 방향
    private float attackDirection = 1f;

    //이 공격 이펙트가 이미 타격한 적들
    private readonly HashSet<IDamageable> hitTargets = new();

    //공격 이펙트의 콜라이더 (실제 피격 판정)
    [SerializeField] private Collider2D hitCollider;

    [Header("Hit Effect")]
    [SerializeField] private GameObject hitEffectPrefab;
    [SerializeField] private GameObject criticalHitEffectPrefab;

    //이 공격이 적중했을 때 실행할 선택적 콜백
    //기본공격이나 포식 X 스킬에서 사용
    private Action<IDamageable, DamageInfo> onHitConfirmed;
    private Action<Vector2, Vector2, bool> onDamageApplied;

    private void Awake()
    {
        //콜라이더 연결
        hitCollider = GetComponent<Collider2D>();
    }

    //공격 정보 설정
    public void SetAttackInfo(DamageInfo damageInfo, float direction, Action<IDamageable, DamageInfo> onHitConfirmed = null,
        Action<Vector2, Vector2, bool> onDamageApplied = null)
    {
        this.damageInfo = damageInfo;
        hitTargets.Clear();
        hasFollowUp = false;
        followUpRunner = null;
        attackDirection = direction >= 0f ? 1f : -1f;
        this.onHitConfirmed = onHitConfirmed;
        this.onDamageApplied = onDamageApplied;
    }

    internal void FitBasicAttackBox(Transform effectRoot, Vector3 playerPosition, float direction)
    {
        if (hitCollider is not BoxCollider2D box)
        {
            Debug.LogWarning("Extend Hitbox To Player requires a Box Collider 2D on AttackEffectHitbox.", this);
            return;
        }

        Transform boxTransform = box.transform;
        Vector3 boxRight = effectRoot.InverseTransformVector(boxTransform.TransformVector(Vector3.right));
        Vector3 boxUp = effectRoot.InverseTransformVector(boxTransform.TransformVector(Vector3.up));
        if (effectRoot.localScale.x <= 0f || boxRight.normalized != Vector3.right || boxUp.normalized != Vector3.up)
        {
            Debug.LogWarning("Extend Hitbox To Player requires the box axes to align with the effect root and a positive Effect Scale X.", this);
            return;
        }

        Vector3 centerInEffect = effectRoot.InverseTransformPoint(boxTransform.TransformPoint(box.offset));
        centerInEffect.x *= direction;
        Vector2 center = boxTransform.InverseTransformPoint(effectRoot.TransformPoint(centerInEffect));

        Vector2 size = box.size;
        float outerEdge = center.x * direction + size.x * 0.5f;
        float innerEdge = center.x * direction - size.x * 0.5f;
        float playerEdge = boxTransform.InverseTransformPoint(playerPosition).x * direction;
        innerEdge = Mathf.Min(innerEdge, playerEdge);

        size.x = outerEdge - innerEdge;
        center.x = (outerEdge + innerEdge) * 0.5f * direction;
        box.size = size;
        box.offset = center;
    }

    public void SetFollowUpHit(DamageInfo damage, float delay, MonoBehaviour runner)
    {
        followUpDamage = damage;
        followUpDelay = Mathf.Max(0f, delay);
        followUpRunner = runner;
        hasFollowUp = runner != null;
    }

    //공격 히트박스 해제
    public void DisableHitbox()
    {
        hitCollider.enabled = false;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {

        //비밀벽 타일 처리
        SecretBreakableWall secretBreakableWall = other.GetComponentInParent<SecretBreakableWall>();
        if (secretBreakableWall != null)
        {
            Vector2 wallHitPoint = other.ClosestPoint(transform.position);
            secretBreakableWall.HitWallAtWorldPosition(wallHitPoint);
            return;
        }

        //파괴 가능한 벽돌 처리
        BreakableBrick breakableBrick = other.GetComponentInParent<BreakableBrick>();

        if (breakableBrick != null)
        {
            breakableBrick.HitBrick();
            return;
        }


        //공통 피격 대상 탐색
        IDamageable target = other.GetPlayerServiceInParent<IDamageable>();

        if (target == null) return;

        //같은 대상은 이 히트박스에 한 번만 피격
        if (!hitTargets.Add(target)) return;

        //피격 위치 계산
        Vector2 hitPoint = other.bounds.center;
        Vector2 visualDirection = transform.right * attackDirection;

        //피해 정보 전달
        ApplyHit(target, damageInfo, attackDirection, hitPoint,
            hitEffectPrefab, criticalHitEffectPrefab, onHitConfirmed, onDamageApplied, visualDirection);

        if (hasFollowUp && followUpRunner != null)
            followUpRunner.StartCoroutine(FollowUpRoutine(target, followUpDamage, attackDirection,
                followUpDelay, hitEffectPrefab, criticalHitEffectPrefab, onHitConfirmed, onDamageApplied, visualDirection));
    }

    // Runs on the attacker so an already-confirmed hit survives the trail's short lifetime.
    private static IEnumerator FollowUpRoutine(IDamageable target, DamageInfo damage, float direction,
        float delay, GameObject normalEffect, GameObject criticalEffect, Action<IDamageable, DamageInfo> callback,
        Action<Vector2, Vector2, bool> damageApplied, Vector2 visualDirection)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);

        Component component = target as Component;
        if (component == null || !component.gameObject.activeInHierarchy) yield break;
        if (target is Enemy enemy && enemy.IsDead) yield break;
        if (target is EnemyHealth health && health.IsDead) yield break;

        ApplyHit(target, damage, direction, component.transform.position,
            normalEffect, criticalEffect, callback, damageApplied, visualDirection);
    }

    private static void ApplyHit(IDamageable target, DamageInfo damage, float direction, Vector2 hitPoint,
        GameObject normalEffect, GameObject criticalEffect, Action<IDamageable, DamageInfo> callback,
        Action<Vector2, Vector2, bool> damageApplied, Vector2 visualDirection)
    {
        EnemyHealth enemyHealth = target is Enemy enemy ? enemy.Health : target as EnemyHealth;
        float previousHp = enemyHealth != null ? enemyHealth.CurrentHp : 0f;
        target.TakeDamage(damage, new Vector2(direction, 0f));
        if (enemyHealth != null && enemyHealth.LastDamageWasBlocked) return;
        if (enemyHealth == null || !enemyHealth.SuppressHitReaction || enemyHealth.IsDead)
        {
            if (enemyHealth != null && enemyHealth.CurrentHp < previousHp)
                damageApplied?.Invoke(hitPoint, visualDirection, damage.isCritical);
            CombatFeedback.OnPlayerHit(target, direction, damage.isCritical);
            GameObject effect = damage.isCritical ? criticalEffect : normalEffect;
            if (effect != null) Instantiate(effect, hitPoint, Quaternion.identity);
        }
        callback?.Invoke(target, damage);
    }
}
