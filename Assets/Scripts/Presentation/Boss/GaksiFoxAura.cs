using UnityEngine;

internal sealed class GaksiFoxAura
{
    private readonly ParticleSystem mist;
    private readonly ParticleSystem embers;
    private readonly ParticleSystemRenderer mistRenderer;
    private readonly ParticleSystemRenderer emberRenderer;
    private readonly ParticleSystem leftMist;
    private readonly ParticleSystem rightMist;
    private readonly ParticleSystemRenderer leftMistRenderer;
    private readonly ParticleSystemRenderer rightMistRenderer;
    private readonly ParticleSystem foregroundMist;
    private readonly ParticleSystemRenderer foregroundMistRenderer;
    private float foregroundOpacity = -1f;

    public GaksiFoxAura(SpriteRenderer boss)
    {
        var root = new GameObject("Aura") { layer = boss.gameObject.layer };
        root.transform.SetParent(boss.transform, false);
        mist = CreateLayer(root.transform, "Mist", BossFxArt.SoftRect, true, out mistRenderer);
        var baseMist = mist.main;
        baseMist.startSize = new ParticleSystem.MinMaxCurve(1.15f, 2.45f);
        var baseEmission = mist.emission;
        baseEmission.rateOverTime = 19f;
        leftMist = CreateMistRibbon(root.transform, -1, out leftMistRenderer);
        rightMist = CreateMistRibbon(root.transform, 1, out rightMistRenderer);
        foregroundMist = CreateLayer(root.transform, "Foreground Mist", BossFxArt.MistRibbon, true, out foregroundMistRenderer);
        var front = foregroundMist.main;
        front.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.35f);
        front.startSize = new ParticleSystem.MinMaxCurve(0.65f, 1.35f);
        var shape = foregroundMist.shape;
        shape.position = new Vector3(0f, 0.13f);
        shape.scale = new Vector3(3.1f, 0.2f, 0.01f);
        var drift = foregroundMist.velocityOverLifetime;
        drift.x = 0.18f;
        drift.y = 0.16f;
        var emission = foregroundMist.emission;
        emission.rateOverTime = 9f;
        embers = CreateLayer(root.transform, "Embers", BossFxArt.SoftDot, false, out emberRenderer);
        SyncSorting(boss);
    }

    public void SyncSorting(SpriteRenderer boss)
    {
        mistRenderer.sortingLayerID = emberRenderer.sortingLayerID = boss.sortingLayerID;
        leftMistRenderer.sortingLayerID = rightMistRenderer.sortingLayerID = boss.sortingLayerID;
        foregroundMistRenderer.sortingLayerID = boss.sortingLayerID;
        mistRenderer.sortingOrder = boss.sortingOrder - 3;
        leftMistRenderer.sortingOrder = rightMistRenderer.sortingOrder = boss.sortingOrder - 2;
        emberRenderer.sortingOrder = boss.sortingOrder - 1;
        foregroundMistRenderer.sortingOrder = boss.sortingOrder + 1;
    }

    public void SetForegroundOpacity(float opacity)
    {
        if (Mathf.Approximately(foregroundOpacity, opacity)) return;
        foregroundOpacity = opacity;
        var front = foregroundMist.main;
        front.startColor = new ParticleSystem.MinMaxGradient(new Color(0.15f, 0.29f, 0.52f, opacity * 0.7f),
            new Color(0.5f, 0.72f, 0.92f, opacity));
        foregroundMistRenderer.enabled = opacity > 0f;
    }

    public void Play()
    {
        if (!mist.isPlaying) mist.Play(false);
        if (!leftMist.isPlaying) leftMist.Play(false);
        if (!rightMist.isPlaying) rightMist.Play(false);
        if (!foregroundMist.isPlaying) foregroundMist.Play(false);
        if (!embers.isPlaying) embers.Play(false);
    }

    public void Stop(bool clear)
    {
        var behavior = clear ? ParticleSystemStopBehavior.StopEmittingAndClear : ParticleSystemStopBehavior.StopEmitting;
        mist.Stop(false, behavior);
        leftMist.Stop(false, behavior);
        rightMist.Stop(false, behavior);
        foregroundMist.Stop(false, behavior);
        embers.Stop(false, behavior);
    }

    public void RingBell(int facing) => EmitBurst(new Vector3(facing * 0.75f, 2.6f), 24, 2.8f);

    public void BurstBody(Color tint, float strength)
    {
        const int count = 24;
        for (int i = 0; i < count; i++)
        {
            float angle = (i + Random.value) * (2f * Mathf.PI / count);
            var direction = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle));
            Color color = Color.Lerp(tint, Color.white, Random.Range(0.15f, 0.68f));
            color.a = Mathf.Clamp01(strength * 1.35f);
            embers.Emit(new ParticleSystem.EmitParams
            {
                position = new Vector3(direction.x * 1.4f, 2.3f + direction.y * 1.85f),
                velocity = direction * Random.Range(2.1f, 4.6f) + Vector3.down * 0.7f,
                startLifetime = Random.Range(0.18f, 0.36f),
                startSize = Random.Range(0.22f, 0.46f),
                startColor = color
            }, 1);
        }
    }

    public void GatherBellSparks(int facing, float duration)
    {
        var bell = new Vector3(-facing * 0.7f, 1.8f);
        for (int i = 0; i < 22; i++)
        {
            float angle = i * (2f * Mathf.PI / 22);
            var offset = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)) * Random.Range(0.8f, 2.5f);
            float life = duration * Random.Range(0.7f, 1f);
            embers.Emit(new ParticleSystem.EmitParams
            {
                position = bell + offset,
                velocity = -offset / life - Vector3.up * 1.45f,
                startLifetime = life,
                startSize = Random.Range(0.18f, 0.32f),
                startColor = new Color(0.56f, 0.84f, 1f)
            }, 1);
        }
    }

    public void Reappear()
    {
        Play();
        EmitBurst(new Vector3(0f, 1f), 18, 2.1f);
        mist.Emit(9);
        leftMist.Emit(5);
        rightMist.Emit(5);
    }

    private static ParticleSystem CreateMistRibbon(Transform parent, int direction, out ParticleSystemRenderer renderer)
    {
        string name = direction < 0 ? "Left Mist Ribbons" : "Right Mist Ribbons";
        var particles = CreateLayer(parent, name, BossFxArt.MistRibbon, true, out renderer);
        var main = particles.main;
        main.maxParticles = 28;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.45f, 2.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(1.2f, 2.25f);
        main.startRotation = direction * Mathf.Deg2Rad * 36f;
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.22f, 0.42f, 0.73f, 0.57f), new Color(0.62f, 0.82f, 1f, 0.67f));

        var shape = particles.shape;
        shape.position = new Vector3(direction * 1.9f, 0.35f);
        shape.scale = new Vector3(0.6f, 0.35f, 0.01f);
        var emission = particles.emission;
        emission.rateOverTime = 7f;

        var flow = particles.velocityOverLifetime;
        flow.x = direction * 0.35f;
        flow.y = 1.35f;
        var rotation = particles.rotationOverLifetime;
        rotation.enabled = true;
        rotation.z = direction * Mathf.Deg2Rad * 32f;
        return particles;
    }

    public static ParticleSystem CreateFanSparks(Transform parent, SpriteRenderer slash)
    {
        var sparks = CreateLayer(parent, "Fan Sparks", BossFxArt.SoftDot, false, out var sparkRenderer);
        var emission = sparks.emission;
        emission.enabled = false;
        var rise = sparks.velocityOverLifetime;
        rise.enabled = false;
        var noise = sparks.noise;
        noise.enabled = false;
        sparkRenderer.sortingLayerID = slash.sortingLayerID;
        sparkRenderer.sortingOrder = slash.sortingOrder + 1;
        return sparks;
    }

    private void EmitBurst(Vector3 position, int count, float speed)
    {
        for (int i = 0; i < count; i++)
        {
            float angle = i * (2f * Mathf.PI / count);
            var direction = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle));
            var particle = new ParticleSystem.EmitParams
            {
                position = position + direction * 0.15f,
                velocity = direction * Random.Range(speed * 0.45f, speed),
                startLifetime = Random.Range(0.35f, 0.7f),
                startSize = Random.Range(0.20f, 0.45f),
                startColor = new Color(0.72f, 0.91f, 1f, 1f)
            };
            embers.Emit(particle, 1);
        }
    }

    internal static ParticleSystem CreateLayer(Transform parent, string name, Sprite softShape, bool isMist,
        out ParticleSystemRenderer renderer)
    {
        var layer = new GameObject(name) { layer = parent.gameObject.layer };
        layer.SetActive(false);
        layer.transform.SetParent(parent, false);
        var particles = layer.AddComponent<ParticleSystem>();
        var main = particles.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.maxParticles = isMist ? 64 : 96;
        main.startLifetime = isMist ? new ParticleSystem.MinMaxCurve(1.25f, 2.2f) : new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
        main.startSize = isMist ? new ParticleSystem.MinMaxCurve(0.9f, 2f) : new ParticleSystem.MinMaxCurve(0.12f, 0.32f);
        main.startSpeed = 0f;
        main.startColor = isMist
            ? new ParticleSystem.MinMaxGradient(new Color(0.04f, 0.06f, 0.16f, 0.7f), new Color(0.22f, 0.37f, 0.68f, 0.52f))
            : new ParticleSystem.MinMaxGradient(new Color(0.34f, 0.61f, 0.91f, 0.75f), new Color(0.84f, 0.94f, 1f));

        var shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.position = new Vector3(-0.15f, isMist ? 0.18f : 0.42f);
        shape.scale = new Vector3(isMist ? 4.0f : 3.2f, isMist ? 0.3f : 0.8f, 0.01f);

        var emission = particles.emission;
        emission.rateOverTime = isMist ? 14f : 11f;

        var rise = particles.velocityOverLifetime;
        rise.enabled = true;
        rise.space = ParticleSystemSimulationSpace.Local;
        rise.y = isMist ? 0.65f : 1.45f;

        var noise = particles.noise;
        noise.enabled = true;
        noise.strength = isMist ? 0.45f : 0.23f;
        noise.frequency = isMist ? 0.65f : 1.15f;
        noise.scrollSpeed = 0.35f;

        var fade = particles.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f),
                new GradientAlphaKey(0.7f, 0.55f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;

        var size = particles.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, isMist
            ? AnimationCurve.EaseInOut(0f, 0.65f, 1f, 1.5f)
            : AnimationCurve.EaseInOut(0f, 1f, 1f, 0.2f));

        renderer = layer.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = BossFxArt.Unlit;
        var properties = new MaterialPropertyBlock();
        properties.SetTexture("_MainTex", softShape.texture);
        renderer.SetPropertyBlock(properties);
        layer.SetActive(true);
        return particles;
    }
}
