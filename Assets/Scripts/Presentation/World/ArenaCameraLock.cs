using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// 테스트 씬용: 플레이어가 구역(area)에 들어오면 카메라가 구역 가운데로 가서 멈추고,
/// 구역 전체가 한 화면에 들어오게 화면을 넓힌다. 나가면 원래 카메라로 돌아온다 (시네머신 블렌드).
/// 기존 카메라·BossRoom은 건드리지 않고, 우선순위 높은 가상 카메라를 하나 더 켰다 끈다.
/// </summary>
public class ArenaCameraLock : MonoBehaviour
{
    [Tooltip("이 영역(월드) 안에 플레이어가 있으면 카메라를 고정한다")]
    public Rect area = new Rect(141f, -8f, 75f, 38f);
    [Tooltip("카메라가 비출 가운데 (월드)")]
    public Vector2 center = new Vector2(178.5f, 13f);
    [Tooltip("고정 카메라의 Orthographic Size (화면 높이의 절반)")]
    public float orthoSize = 21.1f;
    [Min(0f)] public float blendSeconds = 1.2f;
    [Tooltip("켜면 가운데에 멈추지 않고, 구역 안에서 플레이어를 가로로만 따라간다 (구역 양 끝에서 멈춤). 화면을 크게 줄이지 않을 때")]
    public bool followPlayerX = true;
    [Min(0f)] public float followSmooth = 0.15f;

    private CinemachineCamera lockCam;
    private Transform player;

    public Vector2 ViewSize(float aspect) => new Vector2(orthoSize * 2f * aspect, orthoSize * 2f);

    private void Update()
    {
        if (player == null)
        {
            global::ProjectLx.PlayerRuntime.PlayerActor p = FindAnyObjectByType<global::ProjectLx.PlayerRuntime.PlayerActor>();
            if (p != null) player = p.transform;
            if (player == null) return;
        }
        bool inside = area.Contains(player.position);
        if (inside && lockCam == null) lockCam = Create();
        if (lockCam != null && lockCam.gameObject.activeSelf != inside) lockCam.gameObject.SetActive(inside);
        if (inside && followPlayerX && lockCam != null) FollowX();
    }

    private void FollowX()
    {
        Camera main = Camera.main;
        float halfW = orthoSize * (main != null ? main.aspect : 16f / 9f);
        float min = area.xMin + halfW, max = area.xMax - halfW;
        float target = min > max ? area.center.x : Mathf.Clamp(player.position.x, min, max);
        Vector3 pos = lockCam.transform.position;
        pos.x = Mathf.Lerp(pos.x, target, 1f - Mathf.Exp(-Time.deltaTime / Mathf.Max(0.0001f, followSmooth)));
        lockCam.transform.position = pos;
    }

    private CinemachineCamera Create()
    {
        Camera main = Camera.main;
        CinemachineBrain brain = main != null ? main.GetComponent<CinemachineBrain>() : FindFirstObjectByType<CinemachineBrain>();
        if (brain != null)
        {
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, blendSeconds);
        }
        GameObject go = new GameObject("ArenaLockCamera");
        go.transform.SetParent(transform, false);
        go.transform.position = new Vector3(center.x, center.y, main != null ? main.transform.position.z : -10f);
        CinemachineCamera cam = go.AddComponent<CinemachineCamera>();
        if (brain != null && brain.ActiveVirtualCamera is CinemachineCamera live) cam.Lens = live.Lens;
        cam.Lens.OrthographicSize = orthoSize;
        cam.Priority = 90;
        return cam;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireCube(area.center, area.size);
        Gizmos.DrawWireCube(center, new Vector2(orthoSize * 2f * 16f / 9f, orthoSize * 2f));
    }
}
