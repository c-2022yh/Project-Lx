using UnityEngine;

/// <summary>
/// 붙은 SpriteRenderer 위에 같은 그림을 빛(더하기)으로 한 겹 더 그려 하얗게 번쩍이게 한다.
/// 원래 그림·재질은 건드리지 않는다. 시간은 히트스탑과 상관없이(unscaled) 흐른다.
/// </summary>
[DisallowMultipleComponent]
public class SpriteFlashOverlay : MonoBehaviour
{
    private SpriteRenderer source;
    private SpriteRenderer overlay;
    private Color color;
    private float duration;
    private float endTime;

    public void Flash(float seconds, Color flashColor, Material material)
    {
        if (source == null) source = GetComponent<SpriteRenderer>();
        if (source == null) return;
        if (overlay == null)
        {
            var go = new GameObject("번쩍");
            go.layer = gameObject.layer;
            go.AddComponent<FxOverlayMarker>();
            go.transform.SetParent(transform, false);
            overlay = go.AddComponent<SpriteRenderer>();
        }
        if (material != null) overlay.sharedMaterial = material;
        color = flashColor;
        duration = Mathf.Max(0.01f, seconds);
        endTime = Time.unscaledTime + duration;
        overlay.enabled = true;
        Sync(1f);
    }

    private void LateUpdate()
    {
        if (overlay == null || !overlay.enabled) return;
        float left = endTime - Time.unscaledTime;
        if (left <= 0f || source == null) { overlay.enabled = false; return; }
        Sync(left / duration);
    }

    private void Sync(float t)
    {
        overlay.sprite = source.sprite;
        overlay.flipX = source.flipX;
        overlay.flipY = source.flipY;
        overlay.sortingLayerID = source.sortingLayerID;
        overlay.sortingOrder = source.sortingOrder + 1;
        Color c = color;
        c.a *= t * t;
        overlay.color = c;
    }

    private void OnDisable()
    {
        if (overlay != null) overlay.enabled = false;
    }
}
