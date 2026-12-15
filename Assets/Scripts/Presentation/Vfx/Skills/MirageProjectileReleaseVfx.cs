using ProjectLx.PlayerRuntime;
using UnityEngine;

internal static class MirageProjectileReleaseVfx
{
    internal const string MysticShotName = "Mirage_MysticShot";
    internal const string TripleShotName = "Mirage_TripleShot";
    private const string MysticChargeName = "Mirage Mystic Shot Charge (Runtime)";
    private const string EffectsSortingLayer = "Effects";
    private const int ParticleSortingOrder = 8;
    private static readonly Color PaleBlue = new(0.65f, 0.84f, 1f);
    private static readonly Color Cobalt = new(0.16f, 0.39f, 1f);
    private static Material glowMaterial;

    // Match the skill asset so standalone casts and alternate projectile skins use the same release effect.
    public static void Play(ProjectileShotSkillData skill, PlayerActor player, Vector2 spawnPosition, float facing, int shotIndex)
    {
        switch (skill.name)
        {
            case TripleShotName:
                PlayTripleShot(player, spawnPosition, facing, shotIndex);
                break;
            case MysticShotName:
                PlayMysticShot(player, spawnPosition, facing);
                break;
            case "Mirage_FoxWave":
                PlayFoxWave(player, facing);
                break;
        }
    }

    private static void PlayTripleShot(PlayerActor player, Vector2 spawnPosition, float facing, int shotIndex)
    {
        bool firstShot = shotIndex == 0;
        if (firstShot) FlashPlayer(player, new Color(0.25f, 0.63f, 1f, 0.7f), 0.18f);
        Vector3 origin = firstShot ? GetPlayerReleasePosition(player, facing, 0.36f) : WithPlayerDepth(player, spawnPosition);
        PlayFlash(player, origin, BossFxArt.Rays, firstShot ? new Vector2(1.25f, 0.9f) : new Vector2(0.52f, 0.40f),
            firstShot ? PaleBlue : Cobalt, firstShot ? 0.13f : 0.07f);
        EmitFan(player, origin, "Mirage Triple Shot Sparks", facing, firstShot ? 8 : 4, 30f, 3.8f, 0.20f);
    }

    internal static GameObject BeginMysticCharge(PlayerActor player, Vector2 offset, float duration)
    {
        CancelMysticCharge(player);
        float facing = player.isFacingRight ? 1f : -1f;
        Vector3 origin = GetMysticChargeCenter(player, facing, offset.x, offset.y);
        var root = new GameObject(MysticChargeName) { layer = GetVisualLayer(player) };
        root.transform.position = origin;
        root.transform.SetParent(player.transform, true);
        Object.Destroy(root, duration + 0.05f);

        var halo = PlayFlash(player, origin, BossFxArt.SoftDot, new Vector2(1.20f, 1.05f), PaleBlue, duration);
        halo.transform.SetParent(root.transform, true);
        halo.scaleTo = Vector3.Scale(halo.scaleFrom, new Vector3(1.55f, 1.40f, 1f));
        halo.alphaFrom = 0.55f;
        halo.alphaTo = 1f;

        var core = PlayFlash(player, origin, BossFxArt.Diamond, new Vector2(0.36f, 0.30f), Color.white, duration);
        core.transform.SetParent(root.transform, true);
        core.sr.sortingOrder += 2;
        core.scaleTo = Vector3.Scale(core.scaleFrom, new Vector3(1.9f, 1.7f, 1f));
        core.alphaFrom = 0.82f;
        core.alphaTo = 1f;

        var ring = PlayFlash(player, origin, BossFxArt.Ring, new Vector2(1.90f, 1.60f), PaleBlue, duration);
        ring.transform.SetParent(root.transform, true);
        ring.scaleTo = Vector3.Scale(ring.scaleFrom, new Vector3(0.28f, 0.30f, 1f));
        ring.alphaFrom = 0.85f;
        ring.alphaTo = 1f;

        const int moteCount = 10;
        for (int i = 0; i < moteCount; i++)
        {
            float angle = (i + 0.5f) * (2f * Mathf.PI / moteCount);
            float radius = i % 2 == 0 ? 1.10f : 0.85f;
            Vector3 offsetFromCore = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle) * 0.78f, 0f) * radius;
            var mote = PlayFlash(player, origin + offsetFromCore, FinisherSprites.Streak,
                new Vector2(0.68f, 0.22f), i % 2 == 0 ? Color.white : PaleBlue, duration);
            mote.transform.SetParent(root.transform, true);
            mote.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(offsetFromCore.y, offsetFromCore.x) * Mathf.Rad2Deg);
            mote.velocity = -(Vector2)offsetFromCore / duration;
            mote.scaleTo = Vector3.Scale(mote.scaleFrom, new Vector3(0.32f, 0.32f, 1f));
            mote.alphaTo = 0.65f;
        }

        return root;
    }

    internal static void CancelMysticCharge(PlayerActor player)
    {
        Transform charge = player.transform.Find(MysticChargeName);
        if (charge != null) HideMysticCharge(charge.gameObject);
    }

    internal static void HideMysticCharge(GameObject charge)
    {
        if (charge == null || !charge.activeSelf) return;
        charge.SetActive(false);
        charge.transform.SetParent(null);
        Object.Destroy(charge);
    }

    private static void PlayMysticShot(PlayerActor player, Vector2 spawnPosition, float facing)
    {
        FlashPlayer(player, new Color(0.55f, 0.8f, 1f, 0.85f), 0.17f);
        Vector3 origin = WithPlayerDepth(player, spawnPosition);
        Vector2 offset = spawnPosition - (Vector2)player.transform.position;
        Vector3 hand = GetMysticChargeCenter(player, facing, offset.x, offset.y);
        PlayFlash(player, hand, BossFxArt.Rays, new Vector2(1.65f, 1.35f), PaleBlue, 0.17f);
        var muzzle = PlayFlash(player, origin, BossFxArt.Ring, new Vector2(0.55f, 1.0f), PaleBlue, 0.20f);
        muzzle.scaleTo = new Vector3(muzzle.scaleFrom.x * 2.1f, muzzle.scaleFrom.y * 1.4f, 1f);
        var edge = PlayFlash(player, origin + Vector3.right * (facing * 1.25f), FinisherSprites.Streak,
            new Vector2(4.5f, 0.78f), new Color(0.33f, 0.70f, 1f), 0.25f);
        edge.scaleTo = new Vector3(edge.scaleFrom.x * 1.4f, edge.scaleFrom.y * 0.36f, 1f);
        edge.velocity = Vector2.right * (facing * 5f);
        var core = PlayFlash(player, origin + Vector3.right * (facing * 0.95f), FinisherSprites.Streak,
            new Vector2(3.6f, 0.36f), Color.white, 0.19f);
        core.sr.sortingOrder += 1;
        core.velocity = Vector2.right * (facing * 7f);
        EmitFan(player, origin, "Mirage Mystic Shot Sparks", facing, 28, 17f, 10f, 0.24f);
    }

    private static Vector3 GetMysticChargeCenter(PlayerActor player, float facing, float shotOffsetX, float shotOffsetY)
    {
        SpriteRenderer body = player.sr;
        if (body == null || body.sprite == null)
            return player.transform.position + new Vector3(Mathf.Abs(shotOffsetX) * facing * 0.72f, shotOffsetY, 0f);

        Bounds bounds = body.bounds;
        float forward = Mathf.Max(Mathf.Abs(shotOffsetX) * 0.72f, bounds.extents.x * 0.9f);
        return bounds.center + new Vector3(facing * forward, -bounds.extents.y * 0.14f, 0f);
    }

    private static void PlayFoxWave(PlayerActor player, float facing)
    {
        FlashPlayer(player, new Color(0.28f, 0.53f, 1f, 0.82f), 0.22f);
        Vector3 origin = GetPlayerReleasePosition(player, facing, 0.24f);
        PlayFlash(player, origin, BossFxArt.Rays, new Vector2(1.55f, 1.35f), new Color(0.32f, 0.60f, 1f), 0.17f);
        EmitFan(player, origin, "Mirage Fox Wave Sparks", facing, 18, 68f, 4.8f, 0.28f);
    }

    private static void FlashPlayer(PlayerActor player, Color color, float duration)
    {
        SpriteRenderer body = player.sr;
        if (body == null) return;

        if (!body.TryGetComponent(out SpriteFlashOverlay flash))
            flash = body.gameObject.AddComponent<SpriteFlashOverlay>();
        flash.Flash(duration, color, GetGlowMaterial());
    }

    internal static Material GetGlowMaterial()
    {
        if (glowMaterial != null) return glowMaterial;

        Shader shader = Resources.Load<Shader>("Presentation/Boss/SpriteSolidFlash");
        if (shader != null && shader.isSupported)
            glowMaterial = new Material(shader) { name = "Mirage Glow", hideFlags = HideFlags.HideAndDontSave };
        return glowMaterial != null ? glowMaterial : BossFxArt.Unlit;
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

    private static BossFxSprite PlayFlash(PlayerActor player, Vector3 origin, Sprite sprite, Vector2 size, Color color, float lifetime)
    {
        var flash = BossFxSprite.Create("Mirage Release Flash", sprite, origin, EffectsSortingLayer, ParticleSortingOrder + 1);
        flash.gameObject.layer = GetVisualLayer(player);
        Vector3 spriteSize = sprite.bounds.size;
        flash.scaleFrom = new Vector3(size.x / spriteSize.x, size.y / spriteSize.y, 1f);
        flash.scaleTo = new Vector3(flash.scaleFrom.x * 1.3f, flash.scaleFrom.y * 1.2f, 1f);
        flash.life = lifetime;
        flash.color = color;
        return flash;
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
