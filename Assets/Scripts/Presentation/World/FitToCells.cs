using UnityEngine;

/// <summary>
/// 그림을 정해진 칸 크기로 맞춘다 (주인공 키 = 약 2칸). 그림 파일을 같은 이름의 다른 해상도 그림으로
/// 바꿔 끼워도(임시 그림 → 미드저니 그림) 놓은 크기가 그대로 유지된다.
///   height > 0 이면 높이를, 아니면 width로 너비를 맞춘다. 좌우 뒤집기는 SpriteRenderer.flipX로.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(SpriteRenderer))]
public class FitToCells : MonoBehaviour
{
    [Tooltip("맞출 높이 (칸). 0이면 너비로 맞춘다")]
    [Min(0f)] public float height = 2f;
    [Tooltip("height가 0일 때 맞출 너비 (칸)")]
    [Min(0f)] public float width;

    private SpriteRenderer sr;
    [SerializeField, HideInInspector] private Sprite fitted;
    private float fittedH, fittedW;

    private void OnEnable() { sr = GetComponent<SpriteRenderer>(); if (fitted == null) fitted = sr != null ? sr.sprite : null; }

    private void Update()
    {
        if (sr == null) sr = GetComponent<SpriteRenderer>();
        if (sr.sprite != fitted) Fit();   // 그림을 바꿔 끼웠을 때만 칸 크기로 맞춘다 (손으로 키운 크기는 그대로 둔다)
    }

    private void Fit()
    {
        if (sr == null || sr.sprite == null) return;
        Vector2 size = sr.sprite.bounds.size;
        float k = height > 0f ? height / Mathf.Max(0.001f, size.y) : width / Mathf.Max(0.001f, size.x);
        if (k <= 0f) return;
        Vector3 s = new Vector3(k, k, 1f);
        if (transform.localScale != s) transform.localScale = s;
        fitted = sr.sprite; fittedH = height; fittedW = width;
    }
}
