using UnityEngine;
using UnityEngine.UI;

/// <summary>Stencil silhouette inside Skill_Frame_KeyTab, excluding its key tab and corners.</summary>
[AddComponentMenu("UI/Skill Icon Mask Graphic")]
[DisallowMultipleComponent]
[RequireComponent(typeof(CanvasRenderer), typeof(Mask))]
public sealed class SkillIconMaskGraphic : MaskableGraphic
{
    // Normalized slot coordinates. The frame and key text render outside this mask.
    private static readonly Vector2[] Outline =
    {
        new(0.145f, 0.10f),
        new(0.885f, 0.10f),
        new(0.91f, 0.125f),
        new(0.91f, 0.875f),
        new(0.885f, 0.90f),
        // Tuck the notch edges under the key tab rim to cover the gaps beside it.
        new(0.242f, 0.90f),
        new(0.242f, 0.796f),
        new(0.207f, 0.762f),
        new(0.12f, 0.762f),
        new(0.12f, 0.125f)
    };

    protected override void OnPopulateMesh(VertexHelper vertices)
    {
        vertices.Clear();
        Rect rect = GetPixelAdjustedRect();
        Color32 tint = color;
        vertices.AddVert(rect.center, tint, new Vector2(0.5f, 0.5f));
        foreach (Vector2 point in Outline)
        {
            Vector2 position = rect.min + Vector2.Scale(point, rect.size);
            vertices.AddVert(position, tint, point);
        }

        // This outline is star-shaped around the slot center, including the tab notch.
        for (int i = 0; i < Outline.Length; i++)
            vertices.AddTriangle(0, 1 + (i + 1) % Outline.Length, 1 + i);
    }
}
