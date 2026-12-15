using UnityEngine;

internal static class GaksiFoxAttackFx
{
    public static void TeleportDeparture(Vector2 center)
    {
        var root = new GameObject("Gaksi Fox Vanish Cloud");
        root.transform.position = center;
        var fog = CreateBurstLayer(root.transform, "Ink Fog", true, 20);
        var sparks = CreateBurstLayer(root.transform, "Spirit Sparks", false, 22);
        for (int i = 0; i < 26; i++)
        {
            float angle = i * Mathf.PI * 2f / 26f;
            var direction = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle));
            fog.Emit(new ParticleSystem.EmitParams
            {
                position = Vector3.Scale(direction, new Vector3(0.4f, 0.65f, 0f)),
                velocity = direction * Random.Range(0.8f, 2.5f) + Vector3.up * 0.25f,
                startSize = Random.Range(0.65f, 1.35f),
                startLifetime = Random.Range(0.26f, 0.5f),
                startColor = Color.Lerp(new Color(0.08f, 0.10f, 0.23f, 0.9f),
                    new Color(0.46f, 0.63f, 0.83f, 0.72f), Random.value)
            }, 1);
            if (i % 2 != 0) continue;
            sparks.Emit(new ParticleSystem.EmitParams
            {
                position = direction * 0.35f,
                velocity = direction * Random.Range(1.6f, 3f),
                startSize = Random.Range(0.08f, 0.18f),
                startLifetime = Random.Range(0.18f, 0.4f),
                startColor = new Color(0.62f, 0.86f, 1f)
            }, 1);
        }
        Object.Destroy(root, 0.6f);
    }

    public static void BellBurst(Vector2 center, float radius)
    {
        var root = new GameObject("Gaksi Fox Bell Burst");
        root.transform.position = center;
        var ink = CreateBurstLayer(root.transform, "Ink Plumes", true, 20);
        var sparks = CreateBurstLayer(root.transform, "Red Sparks", false, 23);
        for (int i = 0; i < 24; i++)
        {
            float angle = i * (2f * Mathf.PI / 24f);
            var direction = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle));
            sparks.Emit(new ParticleSystem.EmitParams
            {
                position = direction * (radius * 0.83f),
                velocity = direction * Random.Range(0.15f, 0.5f),
                startSize = Random.Range(0.08f, 0.22f),
                startLifetime = Random.Range(0.2f, 0.42f),
                startColor = Color.Lerp(new Color(1f, 0.19f, 0.30f), new Color(1f, 0.85f, 0.67f), Random.value)
            }, 1);
        }

        for (int i = 0; i < 11; i++)
        {
            float x = Mathf.Lerp(-0.68f, 0.68f, i / 10f);
            ink.Emit(new ParticleSystem.EmitParams
            {
                position = new Vector3(x, -Mathf.Sqrt(1f - x * x) * 0.62f) * radius,
                velocity = Vector3.up * Mathf.Min(4f, radius * Random.Range(1.7f, 3f)),
                startSize = radius * Random.Range(0.26f, 0.42f),
                startLifetime = Random.Range(0.28f, 0.58f),
                startColor = Color.Lerp(new Color(0.22f, 0.05f, 0.17f), new Color(0.84f, 0.14f, 0.29f), Random.value)
            }, 1);
        }
        Object.Destroy(root, 0.75f);
    }

    public static ParticleSystem GroundTrail(Transform wave, Vector2 colliderOffset, Vector2 colliderSize)
    {
        var blade = wave.Find("Slash")?.GetComponent<SpriteRenderer>();
        if (blade != null) blade.enabled = false;
        // The sprite points right in local space. The moving hitbox mirrors it when firing left.
        AddGroundBlade(wave, "Wave Silhouette", colliderOffset, colliderSize * new Vector2(1.32f, 1.28f),
            new Color(0.18f, 0.43f, 0.83f, 0.86f), 24);
        AddGroundBlade(wave, "Wave Cutting Edge", colliderOffset + Vector2.right * colliderSize.x * 0.1f,
            colliderSize * new Vector2(1.06f, 0.85f), new Color(0.76f, 0.94f, 1f), 25);

        var trail = GaksiFoxAura.CreateLayer(wave, "Ground Wake", BossFxArt.SoftRect, true, out var renderer);
        trail.transform.localPosition = colliderOffset - new Vector2(colliderSize.x * 0.35f, colliderSize.y * 0.28f);
        var main = trail.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Local;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.26f, 0.45f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.55f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.23f, 0.32f, 0.51f, 0.72f), new Color(0.60f, 0.84f, 1f, 0.85f));
        var shape = trail.shape;
        shape.scale = new Vector3(0.16f, 0.07f, 0.01f);
        shape.position = Vector3.zero;
        var emission = trail.emission;
        emission.rateOverTime = 0f;
        emission.rateOverDistance = 14f;
        renderer.sortingLayerName = "Effects";
        renderer.sortingOrder = 19;
        trail.Play(false);
        return trail;
    }

    private static void AddGroundBlade(Transform wave, string name, Vector2 position, Vector2 size, Color color,
        int sortingOrder)
    {
        var renderer = new GameObject(name).AddComponent<SpriteRenderer>();
        renderer.transform.SetParent(wave, false);
        renderer.transform.localPosition = position;
        renderer.sprite = BossFxArt.LowFanWave;
        Vector2 bounds = renderer.sprite.bounds.size;
        renderer.transform.localScale = new Vector3(size.x / bounds.x, size.y / bounds.y, 1f);
        renderer.sharedMaterial = BossFxArt.Unlit;
        renderer.color = color;
        renderer.sortingLayerName = "Effects";
        renderer.sortingOrder = sortingOrder;
    }

    public static void FinishGroundTrail(ParticleSystem trail)
    {
        if (trail == null) return;
        trail.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        trail.transform.SetParent(null, true);
        Object.Destroy(trail.gameObject, 0.45f);
    }

    internal static ParticleSystem CreateBurstLayer(Transform parent, string name, bool isMist, int sortingOrder)
    {
        var shape = isMist ? BossFxArt.SoftRect : BossFxArt.SoftDot;
        var system = GaksiFoxAura.CreateLayer(parent, name, shape, isMist, out var renderer);
        var main = system.main;
        main.maxParticles = 160;
        var emission = system.emission;
        emission.enabled = false;
        var rise = system.velocityOverLifetime;
        rise.enabled = false;
        var noise = system.noise;
        noise.enabled = false;
        renderer.sortingLayerName = "Effects";
        renderer.sortingOrder = sortingOrder;
        system.Play(false);
        return system;
    }
}
