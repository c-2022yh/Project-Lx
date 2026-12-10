using UnityEngine;

/// <summary>
/// 플레이어가 들어오면 진행 중인 가람 추격을 끝내는 구역.
/// 끝 지점(endPoint)과 다른 길로 빠져나갈 때 쓴다 (예: 얼음길 틈으로 떨어져 갱도로 도망친 경우).
/// </summary>
[RequireComponent(typeof(BoxCollider2D))]
public class GaramChaseEndZone : MonoBehaviour
{
    private void Reset() => GetComponent<BoxCollider2D>().isTrigger = true;

    private void Awake() => GetComponent<BoxCollider2D>().isTrigger = true;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.GetComponentInParent<ProjectLx.PlayerRuntime.PlayerActor>() == null) return;
        GaramChaseSection.EndAllRunning();
    }

    private void OnDrawGizmos()
    {
        BoxCollider2D box = GetComponent<BoxCollider2D>();
        if (box == null) return;
        Gizmos.color = new Color(0.3f, 1f, 0.4f, 0.8f);
        Gizmos.DrawWireCube(transform.TransformPoint(box.offset), Vector3.Scale(box.size, transform.lossyScale));
    }
}
