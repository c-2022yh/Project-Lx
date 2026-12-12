using UnityEngine;

/// <summary>
/// 아직 안 살핀 단서 위에서 작게 반짝인다. 같은 물체의 ClueSpot을 한 번 살피면 꺼진다.
/// </summary>
public class ClueGlint : MonoBehaviour
{
    public SpriteRenderer glint;
    public float speed = 2.2f;
    [Range(0f, 1f)] public float maxAlpha = 0.8f;

    private ClueSpot clue;

    private void Awake() => clue = GetComponent<ClueSpot>();

    private void Update()
    {
        if (glint == null) return;
        bool show = clue == null || !clue.Seen;
        glint.enabled = show;
        if (!show) return;
        float t = 0.5f + 0.5f * Mathf.Sin(Time.time * speed);
        Color c = glint.color;
        c.a = Mathf.Lerp(0.15f, maxAlpha, t * t);
        glint.color = c;
        glint.transform.localScale = Vector3.one * Mathf.Lerp(0.35f, 0.5f, t);
    }
}
