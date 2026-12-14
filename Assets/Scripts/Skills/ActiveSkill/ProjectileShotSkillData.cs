using UnityEngine;
using System.Collections;

[CreateAssetMenu(fileName = "Skills/ProjectileShot", menuName = "Skills/ProjectileShot")]

//투사체 날리는 스킬 기본형
public class ProjectileShotSkillData : AttackSkillData
{
    [Header("Projectile")]
    public GameObject projectilePrefab;
    [SerializeField, Min(1)] private int shotCount = 1;
    [SerializeField, Min(0f), Tooltip("Seconds between shots in the same cast. Zero fires all shots together.")]
    private float shotInterval = 0.07f;

    //기본 설정
    public Vector2 spawnOffset = new Vector2(0.8f, 0f);
    public float projectileSpeed = 10f;
    public float maxDistance = 6f;
    public float rotationSpeed = 0f;
    public bool destroyOnEnemyHit = true;
    [Header("Projectile Audio")]
    public SoundCue flightLoop = new SoundCue();
    public SoundCue terrainImpactSound = new SoundCue();
    public SoundCue expireSound = new SoundCue();
    [Tooltip("Optional solid terrain that consumes the projectile. Leave empty to preserve terrain pass-through.")]
    public LayerMask terrainLayers;


    public override IEnumerator ProcessSkill(global::ProjectLx.PlayerRuntime.PlayerActor p)
    {
        if (p == null || projectilePrefab == null) yield break;

        float dir = p.isFacingRight ? 1f : -1f;
        int count = Mathf.Max(1, shotCount);
        WaitForSeconds shotDelay = count > 1 && shotInterval > 0f ? new WaitForSeconds(shotInterval) : null;

        for (int shot = 0; shot < count; shot++)
        {
            if (shot > 0 && shotDelay != null) yield return shotDelay;
            if (p == null || !FireProjectile(p, dir)) yield break;
        }

        yield return null;
    }

    private bool FireProjectile(global::ProjectLx.PlayerRuntime.PlayerActor p, float dir)
    {
        DamageInfo damageInfo = CreateDamageInfo(p);
        Vector2 spawnPos = (Vector2)p.transform.position + new Vector2(spawnOffset.x * dir, spawnOffset.y);
        GameObject projectileObj = Instantiate(projectilePrefab, spawnPos, Quaternion.identity);
        ProjectileHitbox projectile = projectileObj.GetComponent<ProjectileHitbox>();

        if (projectile == null)
        {
            Destroy(projectileObj);
            return false;
        }

        projectile.Init(dir, projectileSpeed, maxDistance, rotationSpeed, damageInfo, enemyLayer,
            destroyOnEnemyHit, flightLoop, terrainImpactSound, expireSound, terrainLayers);
        PlayReleaseSound(p, spawnPos);
        return true;
    }
}
