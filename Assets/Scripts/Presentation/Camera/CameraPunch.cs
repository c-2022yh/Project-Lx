using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 화면이 순간 "훅" 당겨졌다 돌아오는 줌 펀치. 강한 한 방에 쓴다.
///
///   CameraPunch.Zoom(0.04f);   // 4% 당겼다가 용수철처럼 돌아옴
///
/// 카메라 렌즈 값은 바꾸지 않고, CameraPunchExtension이 그릴 때만 살짝 곱한다.
/// (CameraZoomZone·보스방 카메라가 정한 크기와 다투지 않는다.)
/// 설정창 "카메라 흔들림"을 끄면 같이 꺼진다. 실제 시간으로 움직여 히트스탑 중에도 보인다.
/// </summary>
public class CameraPunch : MonoBehaviour
{
    private const float MaxPunch = 0.12f;
    private const float Stiffness = 520f;   // 용수철 세기
    private const float Damping = 30f;      // 출렁임 줄이는 힘

    private static CameraPunch instance;

    private float value;
    private float velocity;

    /// <summary>CameraPunchExtension이 읽어 간다. 0이면 원래 크기, 0.05면 5% 당김.</summary>
    public static float Current { get; private set; }

#if UNITY_EDITOR
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
        Current = 0f;
    }
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        Ensure();
        AttachAll();
    }

    public static void Zoom(float amount)
    {
        if (!GameSettings.CameraShake || amount <= 0f) return;
        CameraPunch p = Ensure();
        // 바로 당기고, 돌아오는 건 용수철에 맡긴다
        p.value = Mathf.Min(MaxPunch, Mathf.Max(p.value, 0f) + amount);
        p.velocity = 0f;
        Current = p.value;
    }

    public static void Attach(CinemachineCamera cam)
    {
        if (cam == null || cam.GetComponent<CameraPunchExtension>() != null) return;
        cam.gameObject.AddComponent<CameraPunchExtension>();
    }

    private static CameraPunch Ensure()
    {
        if (instance != null) return instance;
        GameObject go = new GameObject("[CameraPunch]");
        instance = go.AddComponent<CameraPunch>();
        DontDestroyOnLoad(go);
        return instance;
    }

    private static void AttachAll()
    {
        foreach (CinemachineCamera cam in FindObjectsByType<CinemachineCamera>(FindObjectsInactive.Include))
            Attach(cam);
    }

    private void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (instance != this) return;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        instance = null;
        Current = 0f;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        value = velocity = 0f;
        Current = 0f;
        AttachAll();
    }

    private void Update()
    {
        if (!GameSettings.CameraShake) { value = velocity = 0f; Current = 0f; return; }
        if (value == 0f && velocity == 0f) return;

        // 작은 걸음으로 나눠 계산해서 프레임이 튀어도 출렁임이 커지지 않게
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        int steps = Mathf.Max(1, Mathf.CeilToInt(dt / 0.008f));
        float h = dt / steps;
        for (int i = 0; i < steps; i++)
        {
            float acc = -Stiffness * value - Damping * velocity;
            velocity += acc * h;
            value += velocity * h;
        }
        if (Mathf.Abs(value) < 0.0005f && Mathf.Abs(velocity) < 0.01f) value = velocity = 0f;
        Current = value;
    }
}
