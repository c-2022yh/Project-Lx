using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 적만 막는 보이지 않는 벽. 플레이어는 그대로 지나간다 (플레이어 몸과의 충돌만 끈다).
/// 아레나 정예처럼 돌아다니다 방 밖으로 나가면 안 되는 적을 가둘 때 쓴다. 적 코드는 건드리지 않는다.
/// Ground 레이어에 두면 적의 벽 감지(WallCheck)도 벽으로 알아보고 돌아선다.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class EnemyOnlyWall : MonoBehaviour
{
    private Collider2D wall;
    private readonly List<Collider2D> ignored = new List<Collider2D>();
    private readonly List<Collider2D> found = new List<Collider2D>();
    private ProjectLx.PlayerRuntime.PlayerActor player;
    private float nextCheck;

    private void Awake() => wall = GetComponent<Collider2D>();

    // 플레이어가 다시 만들어지거나 몸 콜라이더가 바뀔 수 있어서 가끔 다시 확인한다
    private void Update()
    {
        if (Time.time < nextCheck) return;
        nextCheck = Time.time + 1f;
        // 플레이어는 없어졌을 때만 다시 찾고, 콜라이더 목록은 같은 리스트에 받아 할당을 줄인다
        if (player == null) player = FindAnyObjectByType<ProjectLx.PlayerRuntime.PlayerActor>();
        if (player == null) return;
        player.GetComponentsInChildren(true, found);
        foreach (Collider2D c in found)
        {
            if (ignored.Contains(c)) continue;
            Physics2D.IgnoreCollision(wall, c, true);
            ignored.Add(c);
        }
    }

    private void OnDrawGizmos()
    {
        Collider2D c = GetComponent<Collider2D>();
        if (c == null) return;
        Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.7f);
        Gizmos.DrawWireCube(c.bounds.center, c.bounds.size);
    }
}
