using UnityEngine;

/// <summary>
/// 물레방아 바퀴를 축(이 물체의 기준점)을 중심으로 계속 돌린다. 기둥은 따로 두고 바퀴 그림에만 붙인다.
/// 플레이 중에만 돈다 (씬에 저장되는 각도는 안 바뀐다).
/// </summary>
public class WheelSpin : MonoBehaviour
{
    [Tooltip("초당 도는 각도. 음수면 시계 방향")]
    public float degreesPerSecond = -24f;

    private void Update()
    {
        transform.Rotate(0f, 0f, degreesPerSecond * Time.deltaTime, Space.Self);
    }
}
