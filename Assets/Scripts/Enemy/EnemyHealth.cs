using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

//적의 체력, 피격, 넉백, 사망 처리를 담당하는 스크립트
public class EnemyHealth : MonoBehaviour
{
    //인스펙터에서 변수 설정
    [Header("Health")]
    [SerializeField] private float maxHp = 10f;

    private float currentHp;

    [Header("Health UI")]
    [SerializeField] private EnemyHealthBar healthBar;

    [Header("Damage Popup")]
    [SerializeField] private DamagePopup damagePopupPrefab;

    [SerializeField]
    private Vector3 damagePopupOffset = new Vector3(0f, 2f, 0f);

    [SerializeField]
    private float damagePopupSpacing = 0.6f;

    // Retained for existing serialized data; popup lifetime now controls slot reuse.
    [SerializeField, HideInInspector]
    private float damagePopupResetTime = 0.15f;

    private readonly List<DamagePopup> activeDamagePopups = new List<DamagePopup>();

    [Header("Hit Blink")]

    [SerializeField, Min(0)]
    private int hitBlinkCount = 2;

    [SerializeField, Min(0.01f)]
    private float hitBlinkInterval = 0.03f;

    [Header("Reward")]
    [UnityEngine.Serialization.FormerlySerializedAs("playerEnergy")]
    [SerializeField] private global::ProjectLx.PlayerRuntime.PlayerEnergyComponent legacyPlayerEnergy;
    private global::ProjectLx.PlayerRuntime.IPlayerEnergy playerEnergy;
    [SerializeField] private float energyReward = 20f;
    [SerializeField] private bool logEnergyReward = false;

    [Header("Audio")]
    [SerializeField] private SoundCue hurtSound = new SoundCue();
    [SerializeField] private SoundCue deathSound = new SoundCue();

    private EnemyStats enemyStats;
    private EnemyAI ai;
    private EnemyAnimation enemyAnimation;
    private EnemyKnockback knockback;

    private Rigidbody2D rb;
    private SpriteRenderer sr;

    private Collider2D[] enemyColliders;
    private bool[] defaultColliderStates;

    private bool isDead;

    private Coroutine hitFeedbackCoroutine;

    public bool IsDead => isDead;
    public bool IsDamageSuppressed { get; set; }
    public bool SuppressHitReaction { get; set; }

    public float CurrentHp => currentHp;
    public float MaxHp => maxHp;
    public float EnergyReward => energyReward;

    public event Action Damaged;
    public event Action<Action> DeathPresentationRequested;
    internal Func<DamageInfo, bool> BlockIncomingDamage { get; set; }
    internal bool LastDamageWasBlocked { get; private set; }

    // Spawn configuration only: call before activating an instantiated enemy.
    public void ConfigureSpawnHealth(float spawnHp, float spawnReward)
    {
        if (gameObject.activeInHierarchy)
            throw new InvalidOperationException("ConfigureSpawnHealth requires an inactive enemy.");
        maxHp = Mathf.Max(1f, spawnHp);
        currentHp = maxHp;
        energyReward = Mathf.Max(0f, spawnReward);
    }


    private void Awake()
    {
        //컴포넌트 연결
        enemyStats = GetComponent<EnemyStats>();
        ai = GetComponent<EnemyAI>();
        enemyAnimation = GetComponent<EnemyAnimation>();
        knockback = GetComponent<EnemyKnockback>();

        rb = GetComponent<Rigidbody2D>();
        sr = GetComponent<SpriteRenderer>();

        enemyColliders = GetComponentsInChildren<Collider2D>(true);

        defaultColliderStates = new bool[enemyColliders.Length];

        for (int i = 0; i < enemyColliders.Length; i++)
        {
            defaultColliderStates[i] = enemyColliders[i].enabled;
        }


    }

    private void OnEnable()
    {
        ResetHealth();
    }

    private void OnDisable()
    {
        hitFeedbackCoroutine = null;
    }

    //체력 초기화, 리젠 등에서 사용
    private void ResetHealth()
    {
        isDead = false;
        IsDamageSuppressed = false;

        currentHp = maxHp;

        if (sr != null)
        {
            sr.enabled = true;
            sr.color = Color.white;
        }

        if (rb != null)
        {
            rb.simulated = true;
            rb.linearVelocity = Vector2.zero;
        }

        RestoreColliders();

        if (!global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(playerEnergy))
        {
            playerEnergy = legacyPlayerEnergy != null ? legacyPlayerEnergy : global::ProjectLx.PlayerRuntime.PlayerServices.Find<global::ProjectLx.PlayerRuntime.IPlayerEnergy>();
        }

        if (healthBar != null)
        {
            healthBar.Initialize(currentHp, maxHp);
        }
    }

    //적이 피해를 입음
    public void TakeDamage(DamageInfo damageInfo,Vector2 hitDirection)
    {
        LastDamageWasBlocked = false;
        if (isDead || IsDamageSuppressed) return;
        if (BlockIncomingDamage?.Invoke(damageInfo) == true)
        {
            LastDamageWasBlocked = true;
            return;
        }

        //피해 타입에 맞는 방어스탯 계산
        float defense = 
            damageInfo.damageType switch
            {
                DamageType.Physical => enemyStats.Defense.physicalDefense,
                DamageType.Magical => enemyStats.Defense.magicalDefense,
                _ => 0f
            };

        float finalDamage =
            DamageCalculator.Calculate(
                damageInfo,
                defense,
                enemyStats.Defense.durability
            );

        float healthBeforeHit = currentHp;
        currentHp = Mathf.Max(0f, currentHp - finalDamage);
        if (currentHp < healthBeforeHit) damageInfo.hitContext?.ConfirmDamageApplied();


        if (finalDamage > 0f) damageInfo.impactAudio?.OnDamageApplied(transform, isLethal: currentHp <= 0f);
        ShowDamageFeedback(finalDamage, damageInfo.damageType, damageInfo.isCritical);

        if (currentHp <= 0f)
        {
            Die(damageInfo);
            return;
        }

        if (SuppressHitReaction) return;

        if (finalDamage > 0f)
        {
            GameAudio.Play(hurtSound, transform.position, transform);
            Damaged?.Invoke();
        }

        if (hitFeedbackCoroutine != null)
        {
            StopCoroutine(hitFeedbackCoroutine);
        }

        hitFeedbackCoroutine = StartCoroutine(HitFeedbackRoutine());

        if (!damageInfo.suppressKnockback)
        {
            knockback?.ApplyKnockback(hitDirection);
        }
    }

    //피격에 따른 hp감소 체력바 보여주기
    private void ShowDamageFeedback(float finalDamage, DamageType damageType, bool isCritical)
    {
        if (healthBar != null)
        {
            healthBar.ShowHealth(currentHp, maxHp);
        }

        if (damagePopupPrefab != null)
        {
            // Reuse the lowest slot whose popup has finished its lifetime.
            int damagePopupIndex = activeDamagePopups.FindIndex(activePopup => activePopup == null);
            if (damagePopupIndex < 0)
            {
                damagePopupIndex = activeDamagePopups.Count;
            }

            float yOffset = damagePopupSpacing * damagePopupIndex;

            Vector3 popupPosition =
                transform.position +
                damagePopupOffset +
                new Vector3(0f, yOffset, 0f);

            DamagePopup popup = Instantiate(
                damagePopupPrefab,
                popupPosition,
                Quaternion.identity
            );

            popup.Show(finalDamage, damageType, isCritical);
            if (damagePopupIndex == activeDamagePopups.Count)
            {
                activeDamagePopups.Add(popup);
            }
            else
            {
                activeDamagePopups[damagePopupIndex] = popup;
            }
        }

    }

    //깜빡임 연출
    private IEnumerator HitFeedbackRoutine()
    {
        for (int i = 0; i < hitBlinkCount; i++)
        {
            if (sr == null) break;

            sr.enabled = false;

            yield return new WaitForSeconds(hitBlinkInterval);

            sr.enabled = true;

            yield return new WaitForSeconds(hitBlinkInterval);
        }

        if (sr != null) sr.enabled = true;

        hitFeedbackCoroutine = null;
    }

    //현재 체력이 처형 기준 이하인지 확인
    public bool CanExecute(float healthRatio)
    {
        if (isDead || IsDamageSuppressed) return false;

        float currentHealthRatio = currentHp / maxHp;

        return currentHealthRatio <= healthRatio;
    }

    //처형
    public void Execute(DamageInfo damageInfo)
    {
        if (isDead || IsDamageSuppressed) return;

        currentHp = 0f;
        damageInfo.impactAudio?.OnDamageApplied(transform, isLethal: true);

        Die(damageInfo);
    }

    //적이 사망 처리
    private void Die(DamageInfo lastDamageInfo)
    {
        if (isDead || IsDamageSuppressed) return;

        isDead = true;
        GameAudio.StopOwnedSounds(transform);
        GameAudio.Play(deathSound, transform.position, transform);

        NotifyKill(lastDamageInfo);
        GiveReward(lastDamageInfo);

        ai?.StopAI();

        if (sr != null)
        {
            sr.enabled = true;
        }

        if (healthBar != null)
        {
            healthBar.Initialize(0f, maxHp);
        }

        DisablePhysicalPresence();

        if (DeathPresentationRequested != null)
        {
            DeathPresentationRequested.Invoke(FinishDeath);
        }
        else if (enemyAnimation != null)
        {
            enemyAnimation.PlayDeath(FinishDeath);
        }
        else
        {
            FinishDeath();
        }
    }

    //적이 처치되었다고 알려줌
    private void NotifyKill(DamageInfo lastDamageInfo)
    {
        if (lastDamageInfo.attacker == null) return;

        global::ProjectLx.PlayerRuntime.IPlayerKillTracker killTracker =
            lastDamageInfo.attacker.GetPlayerServiceInParent<global::ProjectLx.PlayerRuntime.IPlayerKillTracker>();

        if (global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(killTracker))
        {
            killTracker.NotifyEnemyKilled(gameObject);
        }
    }

    //보상 제공 -> 플레이어 기력 수급
    private void GiveReward(DamageInfo lastDamageInfo)
    {
        // Prefer the actual attacker, including attacks originating from a player child.
        global::ProjectLx.PlayerRuntime.IPlayerEnergy attackerEnergy = lastDamageInfo.attacker != null
            ? lastDamageInfo.attacker.GetPlayerServiceInParent<global::ProjectLx.PlayerRuntime.IPlayerEnergy>()
            : null;
        if (global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(attackerEnergy) && attackerEnergy.isActiveAndEnabled)
        {
            playerEnergy = attackerEnergy;
        }

        // The player may have spawned after this enemy was enabled, or been replaced.
        if (!global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(playerEnergy) || !playerEnergy.isActiveAndEnabled)
        {
            playerEnergy = legacyPlayerEnergy != null ? legacyPlayerEnergy : global::ProjectLx.PlayerRuntime.PlayerServices.Find<global::ProjectLx.PlayerRuntime.IPlayerEnergy>();
        }

        if (!global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(playerEnergy) || !playerEnergy.isActiveAndEnabled)
        {
            Debug.LogWarning("[EnemyHealth] Energy reward skipped: no active PlayerEnergy found.", this);
            return;
        }

        float before = playerEnergy.CurrentEnergy;
        playerEnergy.GainEnergy(energyReward);

        if (logEnergyReward)
        {
            Debug.Log($"[EnemyHealth] {name}: reward={energyReward}, " +
                $"energy={before}->{playerEnergy.CurrentEnergy}/{playerEnergy.MaxEnergy}, " +
                $"hasOrb={playerEnergy.HasOrb}, blocked={playerEnergy.IsEnergyGainBlocked}", this);
        }
    }

    //실제 사망한 시점에서 실행
    private void FinishDeath()
    {
        gameObject.SetActive(false);
    }

    //사망 모션 중에서 물리계산 제외
    private void DisablePhysicalPresence()
    {
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.simulated = false;
        }

        if (enemyColliders == null) return;

        foreach (Collider2D enemyCollider in enemyColliders)
        {
            if (enemyCollider != null)
            {
                enemyCollider.enabled = false;
            }
        }
    }

    //콜라이더 복귀
    private void RestoreColliders()
    {
        if (enemyColliders == null ||
            defaultColliderStates == null)
        {
            return;
        }

        for (int i = 0; i < enemyColliders.Length; i++)
        {
            if (enemyColliders[i] != null)
            {
                enemyColliders[i].enabled = defaultColliderStates[i];
            }
        }
    }
}