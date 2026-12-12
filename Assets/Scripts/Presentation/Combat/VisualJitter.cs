using UnityEngine;

/// <summary>
/// 붙은 물체(그림만 있는 자식)를 잠깐 떨리게 한다. 히트스탑으로 멈춘 동안 "맞았다"는 느낌을 준다.
/// 물리 본체는 흔들지 않도록 HitFx가 자식 그림에만 붙인다. 끝나면 원래 자리로 돌려 놓는다.
/// </summary>
[DisallowMultipleComponent]
public class VisualJitter : MonoBehaviour
{
    private Vector3 home;
    private float amount;
    private float endTime;
    private bool running;

    public void Shake(float seconds, float strength)
    {
        if (!running) home = transform.localPosition;
        amount = strength;
        endTime = Time.unscaledTime + seconds;
        running = true;
    }

    private void LateUpdate()
    {
        if (!running) return;
        if (Time.unscaledTime >= endTime)
        {
            transform.localPosition = home;
            running = false;
            return;
        }
        Vector2 r = Random.insideUnitCircle * amount;
        transform.localPosition = home + new Vector3(r.x, r.y, 0f);
    }

    private void OnDisable()
    {
        if (running) transform.localPosition = home;
        running = false;
    }
}
