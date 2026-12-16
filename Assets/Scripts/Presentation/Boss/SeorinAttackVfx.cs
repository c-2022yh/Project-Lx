using UnityEngine;
using UnityEngine.Rendering;

internal static class SeorinAttackVfx
{
    public static void Play(GameObject prefab, Vector3 center, float width, int facing, SpriteRenderer boss,
        Transform parent = null)
    {
        if (prefab == null) return;

        var visual = new GameObject("Seorin " + prefab.name);
        visual.SetActive(false);
        visual.transform.SetParent(parent, false);
        visual.transform.position = center;
        if (parent == null) SortInFront(visual, boss);
        GameObject effect = Object.Instantiate(prefab, visual.transform, false);
        effect.transform.localPosition = Vector3.zero;

        // Player effects can carry attack triggers. Disable them before enabling the visual.
        foreach (var hitbox in effect.GetComponentsInChildren<AttackEffectHitbox>(true))
            hitbox.enabled = false;
        foreach (var collider in effect.GetComponentsInChildren<Collider2D>(true))
            collider.enabled = false;
        foreach (var body in effect.GetComponentsInChildren<Rigidbody2D>(true))
            body.simulated = false;
        foreach (var spriteRenderer in effect.GetComponentsInChildren<SpriteRenderer>(true))
        {
            Material material = spriteRenderer.sharedMaterial;
            if (material == null || material.shader.name == "Universal Render Pipeline/2D/Sprite-Lit-Default")
                spriteRenderer.sharedMaterial = BossFxArt.Unlit;
        }

        float widthScale = 1f;
        var renderer = effect.GetComponentInChildren<SpriteRenderer>(true);
        if (renderer != null && renderer.sprite != null)
        {
            float spriteWidth = renderer.sprite.bounds.size.x * Mathf.Abs(renderer.transform.lossyScale.x);
            if (spriteWidth > 0.001f) widthScale = width / spriteWidth;
        }
        visual.transform.localScale = new Vector3(widthScale * facing, 1f, 1f);
        visual.SetActive(true);
        Object.Destroy(visual, 0.6f);
    }

    public static void SortInFront(GameObject visual, SpriteRenderer boss)
    {
        var sorting = visual.AddComponent<SortingGroup>();
        sorting.sortingLayerID = boss != null ? boss.sortingLayerID : SortingLayer.NameToID(BossFx.Layer);
        sorting.sortingOrder = boss != null ? boss.sortingOrder + 1 : 26;
    }
}
