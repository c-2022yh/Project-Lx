using UnityEngine;

public sealed class SeorinDashFx : MonoBehaviour
{
    private static readonly Color Blue = new(0.28f, 0.62f, 1f);
    private static readonly Color Ice = new(0.76f, 0.95f, 1f);

    private Vector3 start;
    private Vector3 end;

    public static SeorinDashFx Trace(Vector3 start, Vector3 end, GameObject prefab, SpriteRenderer boss)
    {
        float length = Vector3.Distance(start, end);
        if (length < 0.05f) return null;

        var trace = new GameObject("Seorin Dash Trace").AddComponent<SeorinDashFx>();
        SeorinAttackVfx.SortInFront(trace.gameObject, boss);
        trace.start = start;
        trace.end = end;
        Vector3 middle = (start + end) * 0.5f;

        if (prefab != null)
        {
            int facing = end.x < start.x ? -1 : 1;
            SeorinAttackVfx.Play(prefab, middle, length, facing, boss, trace.transform);
        }
        else
        {
            trace.AddStreak("Afterglow", middle, length, 0.64f, Blue, 0.42f, 0.05f, 0.48f);
            trace.AddStreak("Cut", middle, length, 0.43f, Ice, 1f, 0f, 0.27f);
            trace.AddStreak("Echo", middle + Vector3.down * 0.1f, length * 0.88f, 0.24f, Blue, 0.72f, 0.035f, 0.38f);
        }
        Destroy(trace.gameObject, 0.6f);
        return trace;
    }

    private void AddStreak(string label, Vector3 position, float length, float height, Color color,
        float opacity, float delay, float life)
    {
        Sprite sprite = BossFxArt.StraightCut;
        BossFxSprite streak = BossFxSprite.Create(label, sprite, position, BossFx.Layer, 26);
        streak.transform.SetParent(transform, true);
        streak.scaleFrom = SpriteScale(sprite, length, height);
        streak.scaleTo = SpriteScale(sprite, length, height * 0.72f);
        streak.color = color;
        streak.alphaFrom = opacity;
        streak.delay = delay;
        streak.life = life;
    }

    public void Shatter(Vector3 contact, SpriteRenderer boss)
    {
        // Hide the whole cut before creating detached fragments at world positions.
        gameObject.SetActive(false);
        Destroy(gameObject);

        Vector3 flashAt = new(Mathf.Clamp(contact.x, Mathf.Min(start.x, end.x), Mathf.Max(start.x, end.x)),
            start.y, start.z);
        var fragments = new GameObject("Seorin Cut Fragments");
        fragments.transform.position = flashAt;
        SeorinAttackVfx.SortInFront(fragments, boss);
        Destroy(fragments, 0.4f);
        Sprite rays = BossFxArt.Rays;
        BossFxSprite flash = BossFxSprite.Create("Seorin Parry Flash", rays, flashAt, BossFx.Layer, 30);
        flash.transform.SetParent(fragments.transform, true);
        flash.color = Ice;
        flash.scaleFrom = SpriteScale(rays, 0.55f, 0.55f);
        flash.scaleTo = SpriteScale(rays, 1.15f, 1.15f);
        flash.life = 0.19f;

        const int count = 14;
        Sprite diamond = BossFxArt.Diamond;
        for (int i = 0; i < count; i++)
        {
            float t = (i + 0.5f) / count;
            Vector3 position = Vector3.Lerp(start, end, t);
            float side = i % 2 == 0 ? 1f : -1f;
            float variation = (i % 4 + 1) * 0.25f;
            float direction = Mathf.Sign(position.x - flashAt.x);
            float speed = Mathf.Lerp(1.3f, 3.9f, variation);
            float length = Mathf.Lerp(0.14f, 0.4f, variation);

            BossFxSprite shard = BossFxSprite.Create("Seorin Cut Shard", diamond, position, BossFx.Layer, 29);
            shard.transform.SetParent(fragments.transform, true);
            shard.transform.rotation = Quaternion.Euler(0f, 0f, side * (24f + 38f * variation));
            shard.color = Color.Lerp(Blue, Ice, variation);
            shard.scaleFrom = SpriteScale(diamond, length, 0.055f);
            shard.scaleTo = SpriteScale(diamond, length * 0.4f, 0.025f);
            shard.velocity = new Vector2(direction * speed, side * (0.6f + variation));
            shard.spin = side * 190f;
            shard.drag = 2.2f;
            shard.life = 0.22f + 0.16f * variation;
        }
    }

    private static Vector3 SpriteScale(Sprite sprite, float width, float height)
    {
        Vector3 size = sprite.bounds.size;
        return new Vector3(width / size.x, height / size.y, 1f);
    }
}
