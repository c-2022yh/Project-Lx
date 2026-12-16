using System.Collections.Generic;
using UnityEngine;

// One frozen world-space rectangle is shared by the warning and damage query.
// Committed attacks finish independently; only uncommitted warnings are cancelled.
public class GolemBossArea : MonoBehaviour
{
    public static readonly Color DefaultAttackWarningColor = new(1f, 0.08f, 0.04f, 0.3f);
    private static readonly Color ParryWarningColor = new(1f, 0.82f, 0.05f, 0.3f);
    private static Sprite circleSprite;

    public static Color AttackWarningColor(AttackDamageSpec attack, Color nonParryableColor) =>
        attack.canBeParried ? ParryWarningColor : nonParryableColor;

    public Vector2 Center { get; private set; }
    public Vector2 Size { get; private set; }
    public bool IsCommitted { get; private set; }
    public bool HasRootImpact => rootSprite != null;
    private Sprite rootSprite;
    private ShinmokRootBurst rootEffect;
    private float rootCommittedAt;

    public void SetRootImpact(Sprite sprite) => rootSprite = sprite;
    private SpriteRenderer fill;
    private readonly List<SpriteRenderer> borders = new List<SpriteRenderer>();
    private readonly List<Collider2D> overlaps = new List<Collider2D>();
    private readonly HashSet<global::ProjectLx.PlayerRuntime.IPlayerHealth> victims = new HashSet<global::ProjectLx.PlayerRuntime.IPlayerHealth>();
    private Color warningColor;
    private DamageInfo damage;
    private LayerMask targets;
    private float elapsed, lifetime;
    private GameObject impactPrefab;
    private SpriteRenderer fallingRock;
    private float dropHeight;
    private bool circular;
    private bool unlitWarning;

    public static GolemBossArea CreateCircle(Vector2 center, float radius, Color color)
    {
        var obj = new GameObject("Boss Circular Warning");
        obj.transform.position = center;
        var area = obj.AddComponent<GolemBossArea>();
        area.Center = center;
        area.Size = Vector2.one * (Mathf.Max(0.025f, radius) * 2f);
        area.circular = true;
        area.warningColor = color;
        area.fill = GolemBossVisual.MakeRectangle("Area", obj.transform, color, 20);
        area.SetRectangle(area.fill, Vector2.zero, area.Size, GetCircleSprite());
        area.SetProgress(0f);
        return area;
    }

    private static Sprite GetCircleSprite()
    {
        if (circleSprite != null) return circleSprite;
        const int size = 128;
        float radius = (size - 1) * 0.5f;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "Boss Warning Circle",
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float edge = radius - new Vector2(x - radius, y - radius).magnitude;
            float alpha = Mathf.Clamp01(edge + 0.5f) * Mathf.Lerp(1f, 0.38f, Mathf.Clamp01(edge - 4f));
            pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        circleSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f),
            size, 0, SpriteMeshType.FullRect);
        return circleSprite;
    }

    public void SetFallingRock(Sprite sprite, float height)
    {
        fallingRock = GolemBossVisual.MakeRectangle("Falling Rock", transform, Color.gray, 22);
        if (sprite != null) { fallingRock.sprite = sprite; fallingRock.color = Color.white; }
        Vector2 size = fallingRock.sprite.bounds.size;
        // Keep each rock's aspect ratio. This visual never changes Center/Size or adds a collider.
        float scale = 1f / Mathf.Max(0.01f, Mathf.Max(size.x, size.y));
        fallingRock.transform.localScale = new Vector3(scale, scale, 1f);
        dropHeight = Mathf.Max(1f, height);
        fallingRock.enabled = false;
    }

    public static GolemBossArea Create(Vector2 center, Vector2 size, Color color, Sprite fillSprite, Sprite borderSprite)
    {
        var obj = new GameObject("Golem Warning");
        obj.transform.position = center;
        var area = obj.AddComponent<GolemBossArea>();
        area.Center = center;
        area.Size = new Vector2(Mathf.Max(0.05f, size.x), Mathf.Max(0.05f, size.y));
        area.warningColor = color;
        area.fill = GolemBossVisual.MakeRectangle("Area", obj.transform, color, 20);
        area.SetRectangle(area.fill, Vector2.zero, area.Size, fillSprite);
        float edge = Mathf.Min(0.08f, Mathf.Min(area.Size.x, area.Size.y) * 0.15f);
        area.AddEdge(new Vector2(0f, (area.Size.y - edge) / 2f), new Vector2(area.Size.x, edge), borderSprite);
        area.AddEdge(new Vector2(0f, -(area.Size.y - edge) / 2f), new Vector2(area.Size.x, edge), borderSprite);
        area.AddEdge(new Vector2((area.Size.x - edge) / 2f, 0f), new Vector2(edge, area.Size.y), borderSprite);
        area.AddEdge(new Vector2(-(area.Size.x - edge) / 2f, 0f), new Vector2(edge, area.Size.y), borderSprite);
        area.SetProgress(0f);
        return area;
    }

    public void ShowUnlitBehind(SpriteRenderer foreground)
    {
        unlitWarning = true;
        Material material = BossFxArt.Unlit;
        fill.sharedMaterial = material;
        foreach (var border in borders) border.sharedMaterial = material;

        if (foreground == null) return;
        int layer = foreground.sortingLayerID;
        int order = foreground.sortingOrder;
        fill.sortingLayerID = layer;
        fill.sortingOrder = order - 2;
        foreach (var border in borders)
        {
            border.sortingLayerID = layer;
            border.sortingOrder = order - 1;
        }
    }

    public void ShowImpactAbove(SpriteRenderer body)
    {
        int sortingOrder = body != null ? body.sortingOrder + 2 : 27;
        fill.sortingOrder = sortingOrder;
        foreach (var border in borders) border.sortingOrder = sortingOrder + 1;
    }

    private void SetRectangle(SpriteRenderer renderer, Vector2 offset, Vector2 size, Sprite sprite)
    {
        if (sprite != null) renderer.sprite = sprite;
        renderer.transform.localPosition = offset;
        Vector2 bounds = renderer.sprite.bounds.size;
        renderer.transform.localScale = new Vector3(size.x / Mathf.Max(0.001f, bounds.x), size.y / Mathf.Max(0.001f, bounds.y), 1f);
        // Custom sprites must use centered pivots; geometry stays world-axis aligned.
    }

    private void AddEdge(Vector2 offset, Vector2 size, Sprite sprite)
    {
        var border = GolemBossVisual.MakeRectangle("Border", transform, warningColor, 21);
        SetRectangle(border, offset, size, sprite);
        borders.Add(border);
    }

    public void SetProgress(float progress, bool brightenBorder = false, float minimumFillAlpha = 0.18f,
        float remainingWarningTime = float.PositiveInfinity)
    {
        if (IsCommitted || fill == null) return;
        Color color = warningColor;
        float minimumAlpha = unlitWarning ? 0.22f : circular ? 0.55f : minimumFillAlpha;
        float maximumAlpha = unlitWarning ? 0.38f : circular ? 0.95f : 0.55f;
        color.a = Mathf.Lerp(minimumAlpha, maximumAlpha, Mathf.Clamp01(progress));
        fill.color = color;
        color.a = unlitWarning ? 1f
            : brightenBorder ? Mathf.Lerp(0.6f, 1f, Mathf.InverseLerp(0.75f, 1f, progress)) : 0.9f;
        foreach (var border in borders) border.color = color;
        if (HasRootImpact && remainingWarningTime <= ShinmokRootBurst.RiseTime)
        {
            if (rootEffect == null) rootEffect = ShinmokRootBurst.Create(rootSprite, Center, Size);
            rootEffect.SetRiseProgress(1f - remainingWarningTime / ShinmokRootBurst.RiseTime);
        }
        if (fallingRock != null)
        {
            fallingRock.enabled = progress >= 0.65f;
            float height = Mathf.Lerp(dropHeight, 0.5f, Mathf.Clamp01((progress - 0.65f) / 0.35f));
            fallingRock.transform.localPosition = Vector2.up * (height - Size.y * 0.5f);
        }
    }

    public void Commit(DamageInfo info, LayerMask targetLayers, float activeDuration, GameObject impact)
    {
        if (IsCommitted) return;
        IsCommitted = true;
        if (fallingRock != null) fallingRock.enabled = false;
        damage = info;
        targets = targetLayers;
        lifetime = Mathf.Max(0.02f, activeDuration);
        impactPrefab = impact;
        fill.color = unlitWarning
            ? new Color(warningColor.r, warningColor.g, warningColor.b, 0.15f)
            : new Color(1f, 0.65f, 0.15f, 0.65f);
        if (!unlitWarning)
            foreach (var border in borders) border.enabled = false;
        if (HasRootImpact)
        {
            if (rootEffect == null) rootEffect = ShinmokRootBurst.Create(rootSprite, Center, Size);
            rootCommittedAt = Time.time;
            rootEffect.Commit(lifetime);
        }
        if (impactPrefab != null)
        {
            GameObject effect = Instantiate(impactPrefab, Center, Quaternion.identity);
            Destroy(effect, 5f);
        }
        name = circular ? "Boss Circular Impact" : "Golem Impact";
        DealDamage();
    }

    private void FixedUpdate()
    {
        if (!IsCommitted) return;
        if (damage.attacker == null) { Destroy(gameObject); return; }
        // Root visuals and their damage window use the same scaled clock.
        if (HasRootImpact && Time.time - rootCommittedAt >= lifetime)
        {
            Destroy(gameObject);
            return;
        }
        DealDamage();
        if (HasRootImpact) return;
        elapsed += Time.fixedDeltaTime;
        if (elapsed >= lifetime) Destroy(gameObject);
    }

    private void DealDamage()
    {
        var filter = new ContactFilter2D();
        filter.SetLayerMask(targets);
        filter.useTriggers = true;
        if (circular)
            Physics2D.OverlapCircle(Center, Size.x * 0.5f, filter, overlaps);
        else
            Physics2D.OverlapBox(Center, Size, 0f, filter, overlaps);
        foreach (Collider2D other in overlaps)
        {
            global::ProjectLx.PlayerRuntime.IPlayerHealth player = other.GetPlayerServiceInParent<global::ProjectLx.PlayerRuntime.IPlayerHealth>();
            if (!global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(player) || !player.isActiveAndEnabled || player.IsDead || victims.Contains(player)) continue;
            global::ProjectLx.PlayerRuntime.IPlayerHitReaction reaction = player.GetPlayerService<global::ProjectLx.PlayerRuntime.IPlayerHitReaction>();
            if (global::ProjectLx.PlayerRuntime.PlayerServices.IsAlive(reaction) && !reaction.CanTakeDamage()) continue;
            victims.Add(player);
            player.TakeDamage(damage, ((Vector2)player.transform.position - Center).normalized);
        }
    }

    public void CancelWarning()
    {
        if (!IsCommitted) Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (!IsCommitted && rootEffect != null) Destroy(rootEffect.gameObject);
    }
}
