using System.Collections;
using UnityEngine;

[CreateAssetMenu(fileName = "SKL_VitalConversion", menuName = "Skills/Utility/Vital Conversion")]

//회복
//기력을 소모하여 체력을 회복한다.
public class VitalConversionSkillData : UtilitySkillData
{
    [Header("Vital Conversion Settings")]
    [SerializeField, Min(0f)]
    private float healAmount = 2f;

    [Header("Healing Effect")]
    [SerializeField] private VitalConversionVisual healingEffectPrefab;

    [Header("Chest Energy Gather")]
    [SerializeField] private bool gatherAtChest = true;
    [SerializeField, ColorUsage(true, true)] private Color gatherColor = new(0.9f, 1.9f, 0.48f, 1f);
    [SerializeField, ColorUsage(true, true)] private Color gatherFlashColor = new(2.1f, 2.2f, 1.35f, 1f);
    [SerializeField, Min(0.01f)] private float gatherWidth = 0.23f;
    [SerializeField, Min(0.05f)] private float gatherRadius = 1.0f;

    [Header("Radial Gather Particles")]
    [SerializeField, ColorUsage(true, true)] private Color radialParticleColor = new(0.70f, 2.2f, 0.26f, 1f);
    [SerializeField, Range(0, 96)] private int radialParticleCount = 40;
    [SerializeField, Min(0.05f)] private float radialParticleRadius = 1.45f;
    [SerializeField, Min(0.01f)] private float radialParticleSize = 0.23f;
    [SerializeField, Range(0f, 0.95f)] private float radialGatherStart = 0.18f;

    internal bool GatherAtChest => gatherAtChest;
    internal Color GatherColor => gatherColor;
    internal Color GatherFlashColor => gatherFlashColor;
    internal float GatherWidth => gatherWidth;
    internal float GatherRadius => gatherRadius;
    internal Color RadialParticleColor => radialParticleColor;
    internal int RadialParticleCount => radialParticleCount;
    internal float RadialParticleRadius => radialParticleRadius;
    internal float RadialParticleSize => radialParticleSize;
    internal float RadialGatherStart => radialGatherStart;

    internal static VitalConversionSkillData ResolveDefaultRecoverySkill(VitalConversionSkillData configuredSkill)
        => configuredSkill != null ? configuredSkill : Resources.Load<VitalConversionSkillData>("Skills/VitalConversion");

    protected override IEnumerator WaitForWindup(global::ProjectLx.PlayerRuntime.PlayerActor p)
    {
        if (p != null && healingEffectPrefab != null)
        {
            var effect = Instantiate(healingEffectPrefab, p.transform.position, Quaternion.identity);
            effect.Begin(p, this);
        }
        yield return base.WaitForWindup(p);
    }

    private VitalConversionVisual FindPreparingEffect(global::ProjectLx.PlayerRuntime.PlayerActor p)
    {
        if (p == null) return null;
        foreach (var effect in p.GetComponentsInChildren<VitalConversionVisual>())
            if (effect.Skill == this && !effect.IsFinishing) return effect;
        return null;
    }

    public override void OnCastCancelled(global::ProjectLx.PlayerRuntime.PlayerActor p)
    {
        base.OnCastCancelled(p);
        FindPreparingEffect(p)?.Cancel();
    }


    //스킬 사용 가능 여부
    public override bool CanUse(global::ProjectLx.PlayerRuntime.PlayerActor p)
    {
        if (!base.CanUse(p)) return false;

        global::ProjectLx.PlayerRuntime.IPlayerHealth playerHealth = p.GetPlayerService<global::ProjectLx.PlayerRuntime.IPlayerHealth>();

        if (!global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(playerHealth))
        {
            return false;
        }

        //사망 상태에서는 사용 불가능
        if (playerHealth.CurrentHealth <= 0f)
        {
            return false;
        }

        //체력이 가득 차 있으면 사용 불가능
        if (playerHealth.CurrentHealth >=
            playerHealth.MaxHealth)
        {
            return false;
        }

        return true;
    }


    public override IEnumerator ProcessSkill(global::ProjectLx.PlayerRuntime.PlayerActor p)
    {
        if (p == null) yield break;


        global::ProjectLx.PlayerRuntime.IPlayerHealth playerHealth = p.GetPlayerService<global::ProjectLx.PlayerRuntime.IPlayerHealth>();

        if (!global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(playerHealth))
        {
            yield break;
        }
        BeginEffectAudio(p);


        //스킬 시전 시작
        //PlayerSkill에서 이미 EnterSkill() 상태로 진입했으므로
        //이 시간 동안 이동, 공격, 다른 스킬 사용이 제한된다.
        Debug.Log(
            $"[VitalConversion] 회복 시전 시작 - " +
            $"선딜 {activeTime}초"
        );

        //현재 수평 이동을 멈춰 무방비 상태를 명확하게 표현
        if (p.rb != null)
        {
            p.rb.linearVelocity = new Vector2(0f, p.rb.linearVelocity.y);
        }


        //선딜
        if (activeTime > 0f)
        {
            yield return new WaitForSeconds(activeTime);
        }


        //선딜 도중 사망했다면 회복하지 않음
        if (playerHealth.CurrentHealth <= 0f)
        {
            FindPreparingEffect(p)?.Cancel();
            yield break;
        }



        //체력 회복
        float previousHealth = playerHealth.CurrentHealth;
        playerHealth.Heal(healAmount);
        VitalConversionVisual effect = FindPreparingEffect(p);
        if (playerHealth.CurrentHealth > previousHealth) effect?.Complete();
        else effect?.Cancel();
        PlayReleaseSound(p, p.transform.position);

    }
}