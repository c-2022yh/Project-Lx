using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 화면 오른쪽 위 프레임 표시 (에디터·개발 빌드만). F9로 켜고 끈다.
///   평균 FPS · 평균 ms · 최근 1초 중 가장 느린 프레임(ms) · 지금 프레임 제한
/// "가장 느린 프레임"이 평균보다 훨씬 크면 끊김(스파이크), 평균 FPS가 낮으면 계속 무거운 것.
/// </summary>
public class FpsMeter : MonoBehaviour
{
    private static FpsMeter instance;
    private static bool visible = true;

    private float acc, worst;
    private int frames;
    private string text = "";
    private GUIStyle style;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        if (instance != null) return;
        var go = new GameObject("[FPS 표시]");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<FpsMeter>();
    }
#endif

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.f9Key.wasPressedThisFrame) visible = !visible;

        float dt = Time.unscaledDeltaTime;
        acc += dt;
        frames++;
        if (dt > worst) worst = dt;
        if (acc < 0.5f) return;

        float avgMs = acc / frames * 1000f;
        string cap = QualitySettings.vSyncCount > 0 ? "VSync" : Application.targetFrameRate > 0 ? Application.targetFrameRate + " 제한" : "제한 없음";
        text = $"{frames / acc:0} FPS  {avgMs:0.0}ms  최악 {worst * 1000f:0}ms  ({cap})";
        acc = 0f;
        frames = 0;
        worst = 0f;
    }

    private void OnGUI()
    {
        if (!visible) return;
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.UpperRight };
            style.normal.textColor = Color.white;
        }
        var r = new Rect(Screen.width - 520, 8, 510, 24);
        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), text, style);
        GUI.color = Color.white;
        GUI.Label(r, text, style);
    }
}
