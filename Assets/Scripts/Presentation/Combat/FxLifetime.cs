using UnityEngine;

/// <summary>정해진 시간(히트스탑과 상관없이) 뒤에 이 물체를 지운다. 이펙트 프리팹 맨 위에 붙인다.</summary>
public class FxLifetime : MonoBehaviour
{
    [Min(0.01f)] public float seconds = 1f;
    private float endTime;

    private void OnEnable() => endTime = Time.unscaledTime + seconds;

    private void Update()
    {
        if (Time.unscaledTime >= endTime) Destroy(gameObject);
    }
}
