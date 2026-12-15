using System.Collections;
using ProjectLx.PlayerRuntime;
using UnityEngine;

/// <summary>
/// 실행 중에만 플레이어 그림(Visual)의 높이를 몸 충돌체 바닥에 맞춘다. 프리팹은 고치지 않는다.
/// 몸 충돌체 바닥과 그림 발끝이 다른 플레이어 프리팹이 쓰이면 캐릭터가 바닥에서 떠 보이거나 파묻혀 보이는데, 그것을 막는다.
///   그림 높이 = (몸 충돌체 바닥) - artFeetY. 몇 번 실행해도 같은 값이 된다.
/// </summary>
public class PlayerFeetAlign : MonoBehaviour
{
    [Tooltip("그림이 제자리(0)일 때 몸 중심에서 발끝까지 높이 (칸). 서 있는 그림에서 잰 값")]
    public float artFeetY = -1.35f;
    [Tooltip("플레이어 안의 그림 오브젝트 이름")]
    public string visualName = "Visual";

    private IEnumerator Start()
    {
        for (int i = 0; i < 60; i++)
        {
            if (Apply()) yield break;
            yield return null;
        }
    }

    private bool Apply()
    {
        PlayerActor player = FindAnyObjectByType<PlayerActor>();
        if (player == null) return false;
        CapsuleCollider2D body = player.GetComponent<CapsuleCollider2D>();
        Transform visual = player.transform.Find(visualName);
        if (body == null || visual == null) return true;
        float bodyBottom = body.offset.y - body.size.y * 0.5f;
        Vector3 p = visual.localPosition;
        p.y = bodyBottom - artFeetY;
        visual.localPosition = p;
        return true;
    }
}
