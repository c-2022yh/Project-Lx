using UnityEngine;
using System.Collections;

[CreateAssetMenu(fileName = "Slash", menuName = "Skills/Slash")]

// Shared slash execution for single hits and configurable sequences.
public class SlashSkillData : AttackSkillData
{
    [Header("Slash Effect")] //공격 이펙트
    public GameObject slashEffectPrefab;
    public Vector2 effectOffset = new Vector2(0.9f, 0f);
    public Vector3 effectScale = Vector3.one;
    public float effectLifeTime = 0.12f;

    [Header("Multi Slash")] //이펙트 출력 관련
    public float[] slashRotations = new float[] { 0f };
    [Min(0f)] public float slashInterval;

    [Header("Starlight Presentation")]
    public SlashSkillVisual starlightPrefab;
    protected virtual bool ShowOriginalSlashEffects => true;
    protected virtual bool ShowStarlightPreparation => ShowOriginalSlashEffects;

    public override bool CanUse(global::ProjectLx.PlayerRuntime.PlayerActor p)
    {
        return base.CanUse(p) && slashRotations != null && slashRotations.Length > 0
            && slashEffectPrefab != null
            && slashEffectPrefab.GetComponentInChildren<AttackEffectHitbox>(true) != null;
    }

    protected override IEnumerator WaitForWindup(global::ProjectLx.PlayerRuntime.PlayerActor p)
    {
        BeginStarlightPreparation(p);
        yield return base.WaitForWindup(p);
    }

    protected void BeginStarlightPreparation(global::ProjectLx.PlayerRuntime.PlayerActor p)
    {
        if (p != null && ShowStarlightPreparation && starlightPrefab != null && starlightPrefab.IsConfigured)
            Instantiate(starlightPrefab).BeginPreparation(p, this);
    }

    public override void OnCastCancelled(global::ProjectLx.PlayerRuntime.PlayerActor p)
    {
        base.OnCastCancelled(p);
        if (p == null) return;
        foreach (var visual in p.GetComponentsInChildren<SlashSkillVisual>())
            if (visual.PreparingSkill == this) visual.CancelPreparation();
    }


    public override IEnumerator ProcessSkill(global::ProjectLx.PlayerRuntime.PlayerActor p)
    {
        if (p == null) yield break;

        float dir = p.isFacingRight ? 1f : -1f;

        p.SetPhysicsFreeze(true);
        try
        {
            float interval = Mathf.Max(0f, slashInterval);
            for (int i = 0; i < slashRotations.Length; i++)
            {
                DamageInfo damageInfo = CreateDamageInfo(p);
                SpawnSlashEffect(p, dir, slashRotations[i], damageInfo, i == slashRotations.Length - 1);
                if (interval > 0f) yield return new WaitForSeconds(interval);
            }

            float remainTime = activeTime - (slashRotations.Length * interval);
            if (remainTime > 0f) yield return new WaitForSeconds(remainTime);
        }
        finally
        {
            if (p != null) p.SetPhysicsFreeze(false);
        }

    }

    //베기 이펙트 소환하기
    private void SpawnSlashEffect(global::ProjectLx.PlayerRuntime.PlayerActor p, float dir, float rotationZ, DamageInfo damageInfo, bool isFinisher)
    {
        if (slashEffectPrefab == null) return;

        Vector3 spawnPos = p.transform.position + new Vector3(effectOffset.x * dir, effectOffset.y, 0f);

        Quaternion rotation = Quaternion.Euler(0f, 0f, rotationZ * dir);

        GameObject effectObj = Instantiate(slashEffectPrefab, spawnPos, rotation);
        PlayReleaseSound(p, spawnPos);

        effectObj.transform.localScale = effectScale;
        bool showOriginal = ShowOriginalSlashEffects;
        if (showOriginal)
        {
            SlashSparkBurst sparkBurst = effectObj.GetComponentInChildren<SlashSparkBurst>();
            if (sparkBurst != null) sparkBurst.Play(effectObj.transform, dir, isFinisher);

            FinishingSlashVisual finishingVisual = effectObj.GetComponentInChildren<FinishingSlashVisual>();
            if (finishingVisual != null)
                finishingVisual.Play(effectObj.transform, dir, windupTime, this as FinishingSlashSkillData, p);
        }
        else
        {
            foreach (Renderer renderer in effectObj.GetComponentsInChildren<Renderer>(true))
                renderer.forceRenderingOff = true;
            foreach (var light in effectObj.GetComponentsInChildren<UnityEngine.Rendering.Universal.Light2D>(true))
                light.enabled = false;
        }
        //플레이어가 바라보는 방향으로
        SpriteRenderer sr = effectObj.GetComponentInChildren<SpriteRenderer>();
        if (sr != null) sr.flipX = dir < 0f;
        if (showOriginal && starlightPrefab != null && starlightPrefab.IsConfigured)
        {
            Instantiate(starlightPrefab).PlaySlash(spawnPos, rotation, effectScale, dir, isFinisher, sr);
            Instantiate(starlightPrefab).PlayPlayerPulse(p, isFinisher);
        }


        //히트박스 생성하면서 공격 적중 정보 전달
        AttackEffectHitbox hitbox = effectObj.GetComponentInChildren<AttackEffectHitbox>(true);

        if (hitbox != null)
        {
            global::ProjectLx.PlayerRuntime.IPlayerAttack playerAttack = p.GetPlayerService<global::ProjectLx.PlayerRuntime.IPlayerAttack>();
            hitbox.SetAttackInfo(damageInfo, dir, (target, info) =>
            {
                playerAttack?.NotifyAttackHit(target, info);
                if (!showOriginal || starlightPrefab == null || !starlightPrefab.IsConfigured) return;
                Vector3 impactPosition = spawnPos;
                Component component = target as Component;
                if (component != null)
                {
                    Collider2D targetCollider = component.GetComponentInChildren<Collider2D>();
                    impactPosition = targetCollider != null ? (Vector3)targetCollider.ClosestPoint(spawnPos) : component.transform.position;
                }
                Instantiate(starlightPrefab).PlayImpact(impactPosition, isFinisher);
            });
            
        }

        //이펙트 삭제
        Destroy(effectObj, effectLifeTime);
    }

}
