using UnityEngine;

/// <summary>
/// 켜져 있는 동안 닿은 플레이어에게 피해를 준다 (가시와 같은 방식: 무적 시간은 플레이어 체력 쪽이 맡는다).
/// 뱀 머리의 몸통 공격 칸처럼, 다른 부품이 Collider를 켜고 끄며 쓴다.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class HazardTouch : MonoBehaviour
{
    [Min(0)] public int damage = 20;   // 가시(ThornBush)와 같은 값
    public SoundCue hitSound = new SoundCue();

    private void Reset() => GetComponent<Collider2D>().isTrigger = true;

    private void OnTriggerEnter2D(Collider2D other) => Hit(other);
    private void OnTriggerStay2D(Collider2D other) => Hit(other);

    private void Hit(Collider2D other)
    {
        if (!isActiveAndEnabled) return;
        HurtPlayer(other, damage, transform.position, hitSound);
    }

    /// <summary>플레이어면 피해를 주고, 실제로 체력이 줄었으면 true.</summary>
    public static bool HurtPlayer(Collider2D other, int damage, Vector2 from, SoundCue sound)
    {
        var actor = StoryPlayer.Of(other);
        var hp = actor != null ? actor.Health : null;
        if (hp == null || hp.IsDead || damage <= 0) return false;
        float before = hp.CurrentHealth;
        hp.TakeDamage(damage, from);
        bool hurt = hp.CurrentHealth < before;
        if (hurt && sound != null) GameAudio.Play(sound, actor.transform.position);
        return hurt;
    }
}
