using UnityEngine;

/// <summary>
/// 물폭탄이 플레이어 공격을 받는 칸. 공격 판정이 IDamageable을 찾아 TakeDamage를 부르면 물폭탄을 미리 터뜨린다.
/// (공용 전투 코드는 건드리지 않고, IDamageable만 구현해 받아 쓴다)
/// 구성: 물폭탄 자식, 작은 트리거 Collider2D. 레이어는 플레이어 공격이 닿는 Enemy.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class WaterBombHurtbox : MonoBehaviour, IDamageable
{
    public WaterBomb bomb;

    private void Reset() => GetComponent<Collider2D>().isTrigger = true;

    public void TakeDamage(DamageInfo damageInfo, Vector2 hitDirection)
    {
        if (damageInfo.attacker != null && damageInfo.attacker.GetComponentInParent<ProjectLx.PlayerRuntime.PlayerHealthComponent>() == null) return;
        if (bomb != null) bomb.OnHitByAttack();
    }
}
