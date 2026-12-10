using UnityEngine;

/// <summary>
/// 거대한 연꽃·연잎 같은 장식이 물결·바람에 천천히 흔들린다.
///   - 그림 아래 가운데(줄기 끝)를 축으로 아주 조금 기운다 (사인 두 개를 섞어 기계적으로 안 보이게)
///   - 꽃은 숨 쉬듯 살짝 커졌다 작아진다
/// 플레이 중에만 움직이고, 꺼지면 원래 자세로 돌아간다 (씬에 저장되는 값은 안 바뀐다).
/// </summary>
public class LotusSway : MonoBehaviour
{
    [Tooltip("최대 기울기(도)")]
    [Range(0f, 6f)] public float angle = 1.4f;
    [Tooltip("흔들리는 빠르기")]
    public float speed = 0.35f;
    [Tooltip("숨 쉬듯 커졌다 작아지는 정도")]
    [Range(0f, 0.05f)] public float breathe = 0.012f;

    private float phase;
    private Quaternion baseRot;
    private Vector3 baseScale;

    private void OnEnable()
    {
        baseRot = transform.localRotation;
        baseScale = transform.localScale;
        phase = Random.value * 10f + transform.position.x * 0.37f;   // 꽃마다 박자가 다르게
    }

    private void OnDisable()
    {
        transform.localRotation = baseRot;
        transform.localScale = baseScale;
    }

    private void Update()
    {
        float t = Time.time * speed + phase;
        float a = (Mathf.Sin(t) * 0.7f + Mathf.Sin(t * 2.3f + 1.3f) * 0.3f) * angle;
        transform.localRotation = baseRot * Quaternion.Euler(0f, 0f, a);
        float s = Mathf.Sin(t * 0.8f + 0.5f) * breathe;
        transform.localScale = new Vector3(baseScale.x * (1f + s), baseScale.y * (1f + s * 0.6f), baseScale.z);
    }
}
