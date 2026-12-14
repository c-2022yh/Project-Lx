using ProjectLx.PlayerRuntime;
using UnityEngine;

internal static class MirageProjectileReleaseVfx
{
    private const string EffectsSortingLayer = "Effects";
    private const int ParticleSortingOrder = 8;
    private static readonly Color PaleBlue = new(0.65f, 0.84f, 1f);
    private static readonly Color Cobalt = new(0.16f, 0.39f, 1f);

    // Match the skill asset so standalone casts and alternate projectile skins use the same release effect.
    public static void Play(ProjectileShotSkillData skill, PlayerActor player, Vector2 spawnPosition, float facing, int shotIndex)
    {
        switch (skill.name)
        {
            case "Mirage_TripleShot":
                PlayTripleShot(player, spawnPosition, facing, shotIndex);
                break;
            case "Mirage_MysticShot":
                PlayMysticShot(player, facing);
                break;
            case "Mirage_FoxWave":
                PlayFoxWave(player, facing);
                break;
        }
    }

    private static void PlayTripleShot(PlayerActor player, Vector2 spawnPosition, float facing, int shotIndex)
    {
        bool firstShot = shotIndex == 0;
        Vector3 origin = firstShot ? GetPlayerReleasePosition(player, facing, 0.36f) : WithPlayerDepth(player, spawnPosition);
        PlayFlash(player, origin, BossFxArt.Rays, firstShot ? new Vector2(1.25f, 0.9f) : new Vector2(0.52f, 0.40f),
            firstShot ? PaleBlue : Cobalt, firstShot ? 0.13f : 0.07f);
        EmitFan(player, origin, "Mirage Triple Shot Sparks", facing, firstShot ? 8 : 4, 30f, 3.8f, 0.20f);
    }

    private static void PlayMysticShot(PlayerActor player, float facing)
    {
        Vector3 origin = GetPlayerReleasePosition(player, facing, 0.54f);
        PlayFlash(player, origin, FinisherSprites.Streak, new Vector2(2.35f, 0.58f), PaleBlue, 0.16f);
        EmitFan(player, origin, "Mirage Mystic Shot Sparks", facing, 14, 25f, 7.4f, 0.24f);
    }

    private static void PlayFoxWave(PlayerActor player, float facing)
    {
        Vector3 origin = GetPlayerReleasePosition(player, facing, 0.24f);
        PlayFlash(player, origin, BossFxArt.Rays, new Vector2(1.55f, 1.35f), new Color(0.32f, 0.60f, 1f), 0.17f);
        EmitFan(player, origin, "Mirage Fox Wave Sparks", facing, 18, 68f, 4.8f, 0.28f);
    }

    private static Vector3 GetPlayerReleasePosition(PlayerActor player, float facing, float forwardOffset)
    {
        SpriteRenderer sprite = player.sr;
        Vector3 center = sprite != null && sprite.sprite != null ? sprite.bounds.center : player.transform.position;
        return center + Vector3.right * (facing * forwardOffset);
    }

    private static Vector3 WithPlayerDepth(PlayerActor player, Vector2 position)
    {
        float z = player.sr != null ? player.sr.transform.position.z : player.transform.position.z;
        return new Vector3(position.x, position.y, z);
    }

    private static void PlayFlash(PlayerActor player, Vector3 origin, Sprite sprite, Vector2 size, Color color, float lifetime)
    {
        var flash = BossFxSprite.Create("Mirage Release Flash", sprite, origin, EffectsSortingLayer, ParticleSortingOrder + 1);
        flash.gameObject.layer = GetVisualLayer(player);
        Vector3 spriteSize = sprite.bounds.size;
        flash.scaleFrom = new Vector3(size.x / spriteSize.x, size.y / spriteSize.y, 1f);
        flash.scaleTo = new Vector3(flash.scaleFrom.x * 1.3f, flash.scaleFrom.y * 1.2f, 1f);
        flash.life = lifetime;
        flash.color = color;
    }

    private static int GetVisualLayer(PlayerActor player) =>
        player.sr != null ? player.sr.gameObject.layer : player.gameObject.layer;

    private static ParticleSystem CreateBurst(PlayerActor player, Vector3 position, string name, int capacity)
    {
        Material material = SlashSparkBurst.GetSparkMaterial();
        if (material == null) return null;

        var root = new GameObject(name) { layer = GetVisualLayer(player) };
        root.transform.position = position;

        var burst = root.AddComponent<ParticleSystem>();
        burst.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = burst.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 0.30f;
        main.gravityModifier = 0f;
        main.startSize3D = true;
        main.maxParticles = capacity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;

        var emission = burst.emission;
        emission.enabled = false;
        var shape = burst.shape;
        shape.enabled = false;

        var fade = burst.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.75f, 0.3f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;

        var renderer = root.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sortingLayerName = EffectsSortingLayer;
        renderer.sortingOrder = ParticleSortingOrder;

        burst.Play(false);
        Object.Destroy(root, 0.35f);
        return burst;
    }

    private static void EmitFan(PlayerActor player, Vector3 origin, string name, float facing, int count,
        float halfAngle, float speed, float lifetime)
    {
        ParticleSystem burst = CreateBurst(player, origin, name, count);
        if (burst == null) return;

        for (int i = 0; i < count; i++)
        {
            float angle = Mathf.Lerp(-halfAngle, halfAngle, i / (count - 1f));
            float radians = angle * Mathf.Deg2Rad;
            var direction = new Vector3(Mathf.Cos(radians) * facing, Mathf.Sin(radians), 0f);
            float variation = (i % 3) * 0.15f;
            burst.Emit(new ParticleSystem.EmitParams
            {
                position = origin + direction * (variation * 0.35f),
                velocity = direction * (speed * (0.7f + variation)),
                rotation = angle * facing,
                startLifetime = lifetime * (1f - variation),
                startSize3D = new Vector3(0.42f - variation * 0.35f, 0.21f, 1f),
                startColor = i % 3 == 0 ? PaleBlue : Cobalt
            }, 1);
        }
    }
}
