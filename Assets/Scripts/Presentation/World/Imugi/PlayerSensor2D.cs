using System;
using UnityEngine;

/// <summary>
/// 플레이어가 트리거 안에 들어왔는지 알려 주는 감지 칸. 뱀 머리·뱀 머리 묶음이 가져다 쓴다.
/// 필요한 것: 트리거 Collider2D (BoxCollider2D 권장).
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class PlayerSensor2D : MonoBehaviour
{
    /// <summary>플레이어가 처음 들어왔을 때 (플레이어 Transform).</summary>
    public event Action<Transform> Entered;

    public bool HasPlayer => inside > 0;
    public Transform Player { get; private set; }

    private int inside;

    private void Reset() => GetComponent<Collider2D>().isTrigger = true;

    private void OnDisable() { inside = 0; Player = null; }

    private void OnTriggerEnter2D(Collider2D other)
    {
        Transform p = PlayerOf(other);
        if (p == null) return;
        inside++;
        if (inside == 1) { Player = p; Entered?.Invoke(p); }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (PlayerOf(other) == null) return;
        inside = Mathf.Max(0, inside - 1);
        if (inside == 0) Player = null;
    }

    public static Transform PlayerOf(Collider2D c)
    {
        var h = c.GetComponentInParent<ProjectLx.PlayerRuntime.PlayerHealthComponent>();
        return h != null ? h.transform : null;
    }
}
