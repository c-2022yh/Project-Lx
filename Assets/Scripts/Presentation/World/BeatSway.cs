using UnityEngine;

/// <summary>
/// 박자에 맞춰 흔들리는 그림 (혼례 마당의 악단 · 하객 한 명씩). 그림 하나에 하나씩 붙인다.
///   - 같은 bpm이면 씬 안의 모든 BeatSway가 같은 박자로 움직인다 (씬 시작 시각 기준).
///   - beatOffset으로 사람마다 박자를 조금씩 엇갈리게, style로 흔드는 모양을 고른다.
/// 그림의 기준점이 발밑(아래 가운데)이면 발을 붙인 채 흔들린다. 처음 자리 · 크기 · 각도를 기준으로 움직인다.
/// 충돌 · 게임플레이와는 상관없다.
/// </summary>
public class BeatSway : MonoBehaviour
{
    public enum Style
    {
        [InspectorName("좌우로 갸웃 (하객)")] Sway,
        [InspectorName("위아래로 까딱 (북 · 장구)")] Bob,
        [InspectorName("갸웃 + 까딱 (춤)")] Both
    }

    [Tooltip("1분에 몇 박")]
    [Range(30f, 200f)] public float bpm = 92f;
    [Tooltip("박자를 얼마나 밀지 (박 단위, 0~1). 사람마다 조금씩 다르게")]
    [Range(0f, 1f)] public float beatOffset;
    [Tooltip("몇 박에 한 번 흔들지 (1 = 매 박, 2 = 두 박에 한 번)")]
    [Range(1, 4)] public int beatsPerSwing = 2;
    public Style style = Style.Sway;

    [Header("크기")]
    [Tooltip("좌우로 기우는 각도 (도)")]
    [Range(0f, 15f)] public float swayDegrees = 3f;
    [Tooltip("위아래로 움직이는 높이 (칸)")]
    [Range(0f, 0.5f)] public float bobHeight = 0.08f;
    [Tooltip("까딱할 때 살짝 눌렸다 펴지는 정도 (0이면 안 함)")]
    [Range(0f, 0.1f)] public float squash = 0.03f;

    private Vector3 basePos, baseScale;
    private Quaternion baseRot;
    private bool captured;

    private void OnEnable()
    {
        if (captured) return;
        basePos = transform.localPosition;
        baseScale = transform.localScale;
        baseRot = transform.localRotation;
        captured = true;
    }

    private void OnDisable()
    {
        if (!captured) return;
        transform.localPosition = basePos;
        transform.localScale = baseScale;
        transform.localRotation = baseRot;
    }

    private void Update()
    {
        float beats = Time.timeSinceLevelLoad * bpm / 60f + beatOffset;
        float phase = beats / Mathf.Max(1, beatsPerSwing) * Mathf.PI * 2f;

        // 갸웃: 한 번 왼쪽, 한 번 오른쪽 (부드럽게)
        float sway = style != Style.Bob ? Mathf.Sin(phase) * swayDegrees : 0f;
        // 까딱: 박마다 툭 내려갔다 올라온다 (박자 첫머리에 강하게)
        float hit = 0f;
        if (style != Style.Sway)
        {
            float k = beats - Mathf.Floor(beats);
            hit = Mathf.Exp(-k * 6f);
        }

        transform.localRotation = baseRot * Quaternion.Euler(0f, 0f, sway);
        transform.localPosition = basePos + new Vector3(0f, -hit * bobHeight, 0f);
        float s = hit * squash;
        transform.localScale = new Vector3(baseScale.x * (1f + s), baseScale.y * (1f - s), baseScale.z);
    }
}
