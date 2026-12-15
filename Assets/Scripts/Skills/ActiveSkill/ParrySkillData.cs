using System.Collections;
using ProjectLx.PlayerRuntime;
using UnityEngine;
using UnityEngine.Rendering;

[CreateAssetMenu(fileName = "Parry", menuName = "Skills/Parry")]
public sealed class ParrySkillData : UtilitySkillData
{
    [Header("Parry Effects")]
    [SerializeField, Tooltip("Spawns when the parry window opens and follows the player until it closes.")]
    private GameObject guardEffectPrefab;
    [SerializeField] private Vector2 guardEffectOffset = new(0.55f, 0f);
    [SerializeField, Tooltip("Optional one-shot effect spawned when an attack is successfully parried.")]
    private GameObject successEffectPrefab;
    [SerializeField] private Vector2 successEffectOffset = new(0.55f, 0f);
    [SerializeField, Min(0.01f)] private float successEffectLifetime = 0.25f;

    [Header("Body Barrier")]
    [SerializeField] private bool enableBodyBarrier = true;
    [SerializeField] private Color barrierColor = new(1f, 0.79f, 0.24f, 0.88f);
    [SerializeField, Min(0.01f), Tooltip("Base diameter in world units, independent of the player's sprite.")]
    private float barrierDiameter = 2f;
    [SerializeField, Range(1f, 2f), Tooltip("Multiplier applied to the barrier diameter.")]
    private float barrierSize = 1.25f;
    [SerializeField, Tooltip("Center offset in world units from the player root.")]
    private Vector2 barrierCenterOffset = new(0f, 0.35f);
    [SerializeField, Min(0.01f)] private float barrierBurstDuration = 0.24f;

    [Header("Success Firework")]
    [SerializeField] private bool enableSuccessFirework = true;
    [SerializeField] private Color fireworkColor = new(1f, 0.79f, 0.19f);
    [SerializeField, Range(8, 96)] private int fireworkCount = 56;
    [SerializeField, Min(0.01f)] private float fireworkSize = 0.30f;
    [SerializeField, Min(0.01f)] private float fireworkSpeed = 8.5f;
    [SerializeField, Min(0.01f)] private float fireworkLifetime = 0.42f;

    private static Sprite barrierSprite;

    public override float GetEnergyCost(PlayerActor p) => 0f;

    public void BeginParry(PlayerActor player)
    {
        player.Parry.Begin(activeTime);
        if (!player.Parry.IsWindowOpen) return;

        float facing = player.isFacingRight ? 1f : -1f;
        GameObject guard = guardEffectPrefab != null
            ? SpawnEffect(guardEffectPrefab, player.transform, guardEffectOffset, facing, player.transform)
            : null;
        GameObject barrier = enableBodyBarrier ? SpawnBarrier(player) : null;
        player.Parry.SetFeedback(guard, barrier, () => PlaySuccessFeedback(player, facing));
    }

    private void PlaySuccessFeedback(PlayerActor player, float facing)
    {
        if (player == null) return;
        GameAudio.Play(audio?.impactSound, player.transform.position, player.transform);
        if (successEffectPrefab != null)
        {
            GameObject effect = SpawnEffect(successEffectPrefab, player.transform, successEffectOffset, facing, null);
            Destroy(effect, Mathf.Max(0.01f, successEffectLifetime));
        }
        if (enableBodyBarrier || enableSuccessFirework) PlaySuccessBurst(player);
    }

    private GameObject SpawnBarrier(PlayerActor player)
    {
        SpriteRenderer body = player.sr;
        var root = new GameObject("Parry Body Barrier (Runtime)");
        root.layer = body != null ? body.gameObject.layer : player.gameObject.layer;
        root.transform.position = BarrierCenter(player, body);
        root.transform.localScale = BarrierDimensions();
        root.transform.SetParent(player.transform, true);
        var renderer = root.AddComponent<SpriteRenderer>();
        renderer.sprite = GetBarrierSprite();
        renderer.sharedMaterial = BossFxArt.Unlit;
        renderer.color = barrierColor;
        if (body != null)
        {
            renderer.sortingLayerID = body.sortingLayerID;
            renderer.sortingOrder = Mathf.Min(short.MaxValue, body.sortingOrder + 1);
        }
        return root;
    }

    private void PlaySuccessBurst(PlayerActor player)
    {
        SpriteRenderer body = player.sr;
        Vector3 center = BarrierCenter(player, body);
        Vector3 size = BarrierDimensions();
        SortingGroup group = body != null ? body.GetComponentInParent<SortingGroup>() : null;
        bool grouped = group != null && group.isActiveAndEnabled;
        string layer = grouped ? group.sortingLayerName : body != null ? body.sortingLayerName : "Default";
        int order = grouped ? group.sortingOrder : body != null ? body.sortingOrder : 0;
        int renderLayer = body != null ? body.gameObject.layer : player.gameObject.layer;
        if (enableSuccessFirework)
            PlayFirework(center, layer, Mathf.Min(short.MaxValue, order + 3), renderLayer);
        if (!enableBodyBarrier) return;

        float duration = Mathf.Max(0.01f, barrierBurstDuration);

        var flash = BossFxSprite.Create("Parry Barrier Flash", GetBarrierSprite(), center, layer,
            Mathf.Min(short.MaxValue, order + 1));
        flash.gameObject.layer = renderLayer;
        flash.scaleFrom = size;
        flash.scaleTo = size * 1.25f;
        flash.color = Color.Lerp(barrierColor, Color.white, 0.35f);
        flash.life = duration * 0.65f;

        var wave = BossFxSprite.Create("Parry Barrier Wave", FinisherSprites.Ring, center, layer,
            Mathf.Min(short.MaxValue, order + 2));
        wave.gameObject.layer = renderLayer;
        wave.scaleFrom = size * 0.87f;
        wave.scaleTo = size * 1.55f;
        wave.color = barrierColor;
        wave.life = duration;
    }

    private void PlayFirework(Vector3 center, string sortingLayer, int sortingOrder, int renderLayer)
    {
        Material material = SlashSparkBurst.GetSparkMaterial();
        if (material == null) return;

        int count = Mathf.Clamp(fireworkCount, 8, 96);
        float lifetime = Mathf.Max(0.01f, fireworkLifetime);
        var root = new GameObject("Parry Success Firework") { layer = renderLayer };
        root.SetActive(false);
        root.transform.position = center;
        var particles = root.AddComponent<ParticleSystem>();
        var main = particles.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = lifetime;
        main.startSize3D = true;
        main.maxParticles = count;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 0.25f;
        var emission = particles.emission;
        emission.enabled = false;
        var shape = particles.shape;
        shape.enabled = false;

        var fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.55f, 0.15f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.35f), new GradientAlphaKey(0f, 1f) });
        var colorOverLifetime = particles.colorOverLifetime;
        colorOverLifetime.enabled = true;
        colorOverLifetime.color = fade;

        var renderer = root.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sortingLayerName = sortingLayer;
        renderer.sortingOrder = sortingOrder;

        root.SetActive(true);
        particles.Play(false);
        float phase = Random.Range(0f, 360f);
        float angleStep = 360f / count;
        for (int i = 0; i < count; i++)
        {
            float angle = phase + (i + Random.Range(-0.3f, 0.3f)) * angleStep;
            float radians = angle * Mathf.Deg2Rad;
            var direction = new Vector3(Mathf.Cos(radians), Mathf.Sin(radians), 0f);
            bool brightStreak = i % 2 == 0;
            float size = fireworkSize * (brightStreak ? 1.25f : 0.65f);
            particles.Emit(new ParticleSystem.EmitParams
            {
                position = center + direction * 0.12f,
                velocity = direction * (fireworkSpeed * (brightStreak ? Random.Range(0.82f, 1.15f) : Random.Range(0.35f, 0.72f))),
                rotation = angle,
                startColor = brightStreak ? Color.Lerp(fireworkColor, Color.white, 0.40f) : fireworkColor,
                startSize3D = new Vector3(size, size * (brightStreak ? 0.35f : 0.70f), 1f),
                startLifetime = lifetime * Random.Range(0.65f, 1f)
            }, 1);
        }
        Destroy(root, lifetime + 0.05f);
    }

    private Vector3 BarrierDimensions()
    {
        float diameter = Mathf.Max(0.01f, barrierDiameter * barrierSize);
        return new Vector3(diameter, diameter, 1f);
    }

    private Vector3 BarrierCenter(PlayerActor player, SpriteRenderer body)
    {
        Vector3 center = player.transform.position + (Vector3)barrierCenterOffset;
        if (body != null) center.z = body.transform.position.z;
        return center;
    }

    private static Sprite GetBarrierSprite()
    {
        if (barrierSprite != null) return barrierSprite;
        const int resolution = 96;
        var texture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false)
        {
            name = "Parry Body Barrier",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave
        };
        var pixels = new Color32[resolution * resolution];
        for (int y = 0; y < resolution; y++)
        for (int x = 0; x < resolution; x++)
        {
            Vector2 uv = new((x + 0.5f) * (2f / resolution) - 1f, (y + 0.5f) * (2f / resolution) - 1f);
            float r = uv.magnitude;
            float fill = (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.70f, 0.91f, r))) * 0.12f;
            float rim = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(r - 0.88f) / 0.10f), 1.8f);
            float innerRing = Mathf.Clamp01(1f - Mathf.Abs(r - 0.77f) / 0.035f) * 0.22f;
            float angle = Mathf.Atan2(uv.y, uv.x);
            float highlight = Mathf.Pow(Mathf.Abs(Mathf.Sin(angle + 0.55f)), 8f);
            float alpha = Mathf.Clamp01(fill + innerRing + rim * (0.67f + 0.33f * highlight));
            pixels[y * resolution + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        barrierSprite = Sprite.Create(texture, new Rect(0, 0, resolution, resolution),
            new Vector2(0.5f, 0.5f), resolution, 0, SpriteMeshType.FullRect);
        barrierSprite.name = "Parry Body Barrier";
        barrierSprite.hideFlags = HideFlags.HideAndDontSave;
        return barrierSprite;
    }

    private static GameObject SpawnEffect(GameObject prefab, Transform player, Vector2 offset, float facing, Transform parent)
    {
        Vector3 position = player.position + new Vector3(offset.x * facing, offset.y, 0f);
        GameObject effect = Instantiate(prefab, position, prefab.transform.rotation);
        Vector3 scale = effect.transform.localScale;
        scale.x *= facing;
        effect.transform.localScale = scale;
        if (parent != null) effect.transform.SetParent(parent, true);
        return effect;
    }

    protected override void PlayCastSound(PlayerActor p, SkillAudioSession session)
    {
        GameAudio.Play(audio?.castSound, p.transform.position, p.transform);
    }

    protected override IEnumerator WaitForWindup(PlayerActor p) { yield break; }

    public override IEnumerator ProcessSkill(PlayerActor p)
    {
        if (p == null) yield break;
        BeginEffectAudio(p);
        while (p != null && p.Parry.IsWindowOpen && p.ActionState.isSkillActive)
            yield return null;
        if (p != null) p.Parry.End();
    }

    public override void OnCastCancelled(PlayerActor p)
    {
        if (p != null) p.Parry.End();
        base.OnCastCancelled(p);
    }
}
