using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 플레이어 몸에 붙은 빛(Player 프리팹의 "PlayerLight")을 실행 중에만 바꾼다. Player 프리팹은 건드리지 않는다.
///   - 세기를 낮춰 캐릭터가 하얗게 번지지 않게 한다 (원래 0.7 → 구역 빛과 더해져 1을 넘었음)
///   - 그림자를 끈다 (반경 11칸 지형 그림자를 매 프레임 계산해서 무거웠음)
///   - 색을 구역 빛(Global Light) 색에 조금 맞춘다 (흰 빛이 구역 색을 씻어내지 않게)
/// 테스트 씬에 빈 물체 하나 만들어 붙인다. 플레이어가 다시 생기면 다시 찾는다.
/// </summary>
public class PlayerLightTuner : MonoBehaviour
{
    public string lightName = "PlayerLight";
    [Min(0f)] public float intensity = 0.3f;
    public bool shadows = false;
    [Tooltip("구역 빛 색을 얼마나 따를지 (0 = 원래 흰색)")]
    [Range(0f, 1f)] public float tintToMood = 0.5f;

    private Light2D target, global;
    private Color baseColor = Color.white;
    private float nextSearch;

    private void LateUpdate()
    {
        if (target == null)
        {
            if (Time.unscaledTime < nextSearch) return;
            nextSearch = Time.unscaledTime + 0.5f;
            target = FindPlayerLight();
            if (target == null) return;
            baseColor = target.color;
            target.intensity = intensity;
            target.shadowsEnabled = shadows;
        }

        if (tintToMood <= 0f) return;
        if (global == null) global = FindGlobal();
        if (global == null) return;
        Color c = Color.Lerp(baseColor, global.color, tintToMood);
        c.a = baseColor.a;   // 구역 빛의 알파는 섞지 않는다
        target.color = c;
    }

    private Light2D FindPlayerLight()
    {
        foreach (var actor in FindObjectsByType<global::ProjectLx.PlayerRuntime.PlayerActor>(FindObjectsSortMode.None))
            foreach (Light2D l in actor.GetComponentsInChildren<Light2D>(true))
                if (l.name == lightName) return l;
        return null;
    }

    private static Light2D FindGlobal()
    {
        foreach (Light2D l in FindObjectsByType<Light2D>(FindObjectsSortMode.None))
            if (l.lightType == Light2D.LightType.Global && l.isActiveAndEnabled) return l;
        return null;
    }
}
