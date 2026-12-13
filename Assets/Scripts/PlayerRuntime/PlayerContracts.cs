using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
namespace ProjectLx.PlayerRuntime
{
public interface IPlayerService
{
    GameObject gameObject { get; }
    Transform transform { get; }
    string name { get; }
    bool enabled { get; set; }
    bool isActiveAndEnabled { get; }
    int GetInstanceID();
    T GetComponent<T>();
    Coroutine StartCoroutine(IEnumerator routine);
    void StopCoroutine(Coroutine routine);
}
public interface IPlayerActionState : IPlayerService
{
    PlayerActionType CurrentState { get; }
    bool isNormal { get; }
    bool isAttacking { get; }
    bool isDashing { get; }
    bool isSkillActive { get; }
    bool isAwakening { get; }
    bool isHitStunned { get; }
    bool isDead { get; }
    bool IsBusy();
    bool CanMove();
    bool CanJump();
    bool CanAttack();
    bool CanDash();
    bool CanSkill();
    bool CanAwakening();
    bool CanTakeHit();
    bool CanDie();
    void SetAttackRecoveryMovement(bool allowed);
    void ChangeState(PlayerActionType newState);
    void EnterNormal();
    void EnterAttack();
    void EnterDash();
    void EnterSkill();
    void EnterSkill(bool allowMovement);
    void EnterAwakening();
    void EnterHitStun();
    void EnterDead();
    void RespawnToNormal();
}
public interface IPlayerAnimation : IPlayerService
{
    void PlayHit();
    void PlayDeath();
    void ResetOnRespawn();
    void PlaySkill(SkillAnimationType animationType);
    void PlayAwakening();
    void PlayDash(float holdTime);
    void PlayAttack(int index);
}
public interface IPlayerAttack : IPlayerService
{
    void ModifyBasicAttackDamageBonus(float bonus);
    event Action<AttackPattern, Vector3, Quaternion, float, AttackAudioContext> AttackEffectCreated;
    event Action<IDamageable, DamageInfo> OnAttackHit;
    void NotifyAttackHit(IDamageable target, DamageInfo damageInfo);
    void ExecuteAttack();
    void CancelCurrentAttack();
    bool AddGroundAttackPattern(AttackPattern pattern);
    bool RemoveGroundAttackPattern(AttackPattern pattern);
}
public interface IPlayerAwakening : IPlayerService
{
    event Action OnAwakeningStarted;
    event Action OnAwakeningEnded;
    bool IsAwakened { get; }
    bool IsAwakening { get; }
    float IntroDuration { get; }
    float IntroElapsed { get; }
    bool IsDrainingEnergy { get; }
    void TryAwaken(global::ProjectLx.PlayerRuntime.PlayerActor p);
    void SetAwakeningBlocked(bool blocked);
    void ModifyAwakeningDuration(float amount);
    void BeginFinisher();
    void EndAwakening();
}
public interface IPlayerEnergy : IPlayerService
{
    event Action OnEnergyChanged;
    float CurrentEnergy { get; }
    float MaxEnergy { get; }
    float EnergyRatio { get; }
    bool IsFull { get; }
    bool HasOrb { get; }
    EnergyOrb CurrentOrb { get; }
    bool IsEnergyGainBlocked { get; }
    void AcquireOrb();
    void FillEnergy();
    void GainEnergy(float amount);
    float GainEnergyCapped(float amount, float cap);
    void ModifyEnergyGainMultiplier(float bonus);
    bool HasEnergy(float requiredEnergy);
    void SetMaxEnergy(float newMaxEnergy);
    void ModifyMaxEnergy(float amount);
    void SetMaxEnergyLimit(object source, float limit);
    void RemoveMaxEnergyLimit(object source);
    void ResetEnergy();
    void SetEnergyGainBlocked(bool blocked);
    bool CanSpendEnergy(float amount);
    bool TrySpendEnergy(float amount);
    bool DrainEnergy(float amount);
}
public interface IPlayerHealth : IPlayerService
{
    event Action<float, float> OnHealthChanged;
    event Action OnDied;
    event Action<float> OnDamaged;
    float CurrentHealth { get; }
    float MaxHealth { get; }
    bool IsDead { get; }
    void TakeDamage(DamageInfo damageInfo, Vector2 hitDirection);
    void TakeDamage(float damage, Vector2 damageSourcePosition);
    void Heal(float amount);
    void FullHeal();
    void RestoreHealthOnRespawn();
    void AddMaxHealth(int amount, bool healAddedAmount = true);
    void RemoveMaxHealth(int amount);
}
public interface IPlayerHitReaction : IPlayerService
{
    bool IsIgnoringEnemyContact { get; }
    bool CanTakeDamage();
    void PlayHitReaction(Vector2 damageSourcePosition);
    void BeginEnemyContactIgnore();
    void EndEnemyContactIgnoreAfterDelay();
    void EndEnemyContactIgnoreAfterDelay(float delay);
    void ResetReaction();
    void StartRespawnInvincible();
}
public interface IPlayerKillTracker : IPlayerService
{
    event Action<GameObject> OnEnemyKilled;
    void NotifyEnemyKilled(GameObject killedEnemy);
}
public interface IPlayerMove : IPlayerService
{
    float moveSpeed { get; set; }
    float jumpForce { get; set; }
    float jumpCooldown { get; set; }
    float coyoteTime { get; set; }
    float bufferTime { get; set; }
    float dashSpeed { get; set; }
    float dashDuration { get; set; }
    float dashCooldown { get; set; }
    float lastDashTime { get; set; }
    bool IsDashUnlocked { get; }
    float airControlMin { get; set; }
    float groundSmooth { get; set; }
    float airSmooth { get; set; }
    void TickMovementAudio();
    void ResetMovementAudio();
    void ApplyApexGravity();
    void ApplyFallSpeedLimit();
    void ExecuteMove(float speedMultiplier = 1f, float accelMultiplier = 1f);
    void ClearJumpRequest();
    void RequestJump();
    void ExecuteJump();
    bool IsIgnoringPlatform(Collider2D platform);
    void UpdateDropCollisions();
    int MaxAirJumps { get; }
    void ModifyMaxAirJumps(int amount);
    void ExecuteDash();
    void SetDashUnlocked(bool unlocked);
}
public interface IPlayerPersistence : IPlayerService
{
}
public interface IPlayerRespawn : IPlayerService
{
    void SetRespawnPoint(Vector2 newRespawnPosition);
}
public interface IPlayerSkill : IPlayerService
{
    void BeginEquipmentChange();
    void EndEquipmentChange();
    void RevokeSource(object source);
    SkillData[] CaptureSlots();
    void RestoreSlots(SkillData[] snapshot);
    SkillData[] equippedSkills { get; set; }
    SkillAudioSession GetAudioSession(SkillData skill);
    IReadOnlyList<SkillData> OwnedSkills { get; }
    IReadOnlyList<SkillData> EquippedSkills { get; }
    SkillData ExclusiveSkill { get; }
    bool IsUsingSkill { get; }
    bool HasAwakeningSkillCharge { get; }
    event Action OnSkillsChanged;
    event Action<SkillData> OnSkillUsed;
    event Action<int, float, float> OnSkillCooldownChanged;
    bool HasSkill(SkillData skill);
    SkillData GetEquippedSkill(int slotIndex);
    int GetEquippedSlot(SkillData skill);
    bool IsSkillEquipped(SkillData skill);
    bool GrantSkill(SkillData skill, object source);
    bool RevokeSkill(SkillData skill, object source);
    bool SetExclusiveSkill(SkillData skill, object source);
    bool ClearExclusiveSkill(object source);
    bool CanEquipSkill(int slotIndex, SkillData skill, out string reason);
    bool EquipSkill(int slotIndex, SkillData skill);
    bool UnequipSkill(int slotIndex);
    bool UnequipSkill(int slotIndex, SkillData expectedSkill);
    float GetCooldownRemaining(SkillData skill);
    float GetCooldownRemaining(int slotIndex);
    float GetCooldownDuration(SkillData skill);
    bool IsOnCooldown(int slotIndex);
    void ResetCooldown(int slotIndex);
    void ReduceCooldown(int slotIndex, float seconds);
    void ExecuteSkillX(global::ProjectLx.PlayerRuntime.PlayerActor p);
    void ExecuteSkillA(global::ProjectLx.PlayerRuntime.PlayerActor p);
    void ExecuteSkillS(global::ProjectLx.PlayerRuntime.PlayerActor p);
    void ExecuteSkillD(global::ProjectLx.PlayerRuntime.PlayerActor p);
    void ExecuteSkillF(global::ProjectLx.PlayerRuntime.PlayerActor p);
    void UseSkill(global::ProjectLx.PlayerRuntime.PlayerActor p, int slotIndex);
    void CancelCurrentSkill();
    bool RegisterAwakeningSkill(ScorchedEarthSkillData skill);
    void UnregisterAwakeningSkill(ScorchedEarthSkillData expectedSkill);
    void SetAwakeningSkillAvailable(bool available);
    bool TryUseAwakeningSkill(global::ProjectLx.PlayerRuntime.PlayerActor p);
}
public interface IPlayerStats : IPlayerService
{
    float RollDamageMultiplier();
    OffensiveStats Offense { get; }
    DefensiveStats Defense { get; }
}
public interface IPlayerWeaponVisualState : IPlayerService
{
    void NotifyCombatAction();
}
}
