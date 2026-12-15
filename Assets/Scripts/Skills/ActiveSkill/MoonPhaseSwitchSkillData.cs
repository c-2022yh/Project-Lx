using System.Collections;
using ProjectLx.PlayerRuntime;
using UnityEngine;

[CreateAssetMenu(fileName = "MoonPhaseSwitch", menuName = "Skills/Moon Phase Switch")]
public sealed class MoonPhaseSwitchSkillData : SkillData
{
    [Header("Destination Icons")]
    [SerializeField] private Sprite fullMoonIcon;
    [SerializeField] private Sprite darkMoonIcon;

    public override Sprite GetIcon(PlayerActor player = null)
    {
        var moonSword = player != null ? player.ClassSkills.MoonSword : null;
        Sprite destinationIcon = moonSword?.CanSwitch(this) == true && moonSword.IsDarkMoon
            ? fullMoonIcon : darkMoonIcon;
        return destinationIcon != null ? destinationIcon : base.GetIcon(player);
    }

    public override bool CanUse(PlayerActor player) => base.CanUse(player)
        && player.ClassSkills.MoonSword?.CanSwitch(this) == true;

    public override IEnumerator ProcessSkill(PlayerActor player)
    {
        var moonSword = player != null ? player.ClassSkills.MoonSword : null;
        if (moonSword?.CanSwitch(this) == true)
        {
            moonSword.SwitchPhase();
            PlayPhaseBurst(player, moonSword.OrbColor);
            PlayReleaseSound(player, player.transform.position);
        }
        yield break;
    }

    private static void PlayPhaseBurst(PlayerActor player, Color phaseColor)
    {
        Material material = SlashSparkBurst.GetSparkMaterial();
        if (material == null) return;

        const int sparkCount = 24;
        const float maxLifetime = 0.4f;
        SpriteRenderer playerSprite = player.sr;
        var burst = new GameObject("Moon Phase Burst") { layer = player.gameObject.layer };
        burst.transform.position = playerSprite != null ? playerSprite.bounds.center : player.transform.position;

        ParticleSystem sparks = burst.AddComponent<ParticleSystem>();
        sparks.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = sparks.main;
        main.playOnAwake = false;
        main.loop = false;
        main.maxParticles = sparkCount;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;

        var emission = sparks.emission;
        emission.enabled = false;
        var shape = sparks.shape;
        shape.enabled = false;
        var fadeGradient = new Gradient();
        fadeGradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        var fade = sparks.colorOverLifetime;
        fade.enabled = true;
        fade.color = fadeGradient;

        var renderer = burst.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        if (playerSprite != null)
        {
            renderer.sortingLayerID = playerSprite.sortingLayerID;
            renderer.sortingOrder = playerSprite.sortingOrder + 1;
        }

        sparks.Play(false);
        for (int i = 0; i < sparkCount; i++)
        {
            float angle = i * (2f * Mathf.PI / sparkCount);
            Vector3 direction = new(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
            bool outerSpark = i % 2 == 0;
            sparks.Emit(new ParticleSystem.EmitParams
            {
                position = direction * 0.18f,
                velocity = direction * (outerSpark ? 4.6f : 3.2f),
                startLifetime = outerSpark ? maxLifetime : 0.28f,
                startSize = outerSpark ? 0.19f : 0.13f,
                startColor = phaseColor,
                rotation = angle * Mathf.Rad2Deg
            }, 1);
        }
        Destroy(burst, maxLifetime + 0.05f);
    }
}
