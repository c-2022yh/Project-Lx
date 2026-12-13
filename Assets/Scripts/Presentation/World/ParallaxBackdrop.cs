using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// 카메라를 따라가며 천천히(또는 빠르게) 움직이는 배경·전경 층. 가로로 끝없이 이어진다.
///   follow 1 = 카메라에 붙어 안 움직이는 것처럼(아주 먼 하늘), 0 = 땅과 같이 움직임, 음수 = 카메라보다 빨리(가까운 전경)
/// SpriteRenderer를 Tiled로 넓게 그려서 이음매 없이 반복한다. 그림 자체는 건드리지 않고 자리만 옮긴다.
/// single을 켜면 반복하지 않고 한 장만 쓴다 (이음매가 안 맞는 그림용): 구역 가운데(anchorX)에서 카메라를
/// followX만큼 따라가고, cover 크기(월드)를 다 덮도록 그림 크기를 스스로 맞춘다 (해상도가 다른 그림으로 바꿔도 그대로).
/// </summary>
[ExecuteAlways]
[DefaultExecutionOrder(10000)]   // 다른 LateUpdate 뒤에
[RequireComponent(typeof(SpriteRenderer))]
public class ParallaxBackdrop : MonoBehaviour
{
    [Range(-1f, 1f)] public float followX = 0.8f;
    [Range(-1f, 1f)] public float followY = 0.9f;
    [Tooltip("층의 기준 높이(월드). 카메라가 이 높이에 있을 때 그림 가운데가 화면 가운데")]
    public float anchorY;
    [Tooltip("화면 몇 배 너비로 그릴지")]
    [Min(1f)] public float widthInScreens = 3f;

    [Header("한 장 (반복 안 함)")]
    public bool single;
    [Tooltip("카메라가 이 x에 있을 때 그림 가운데가 화면 가운데")]
    public float anchorX;
    [Tooltip("그림이 덮어야 하는 크기 (월드). 그림 비율은 유지하고 둘 다 덮도록 키운다")]
    public Vector2 cover;
    [Tooltip("시차가 걸리는 범위 (anchor에서 가로·세로 반 크기). 이 밖에서는 카메라를 그대로 따라가서 화면을 늘 덮는다. 0이면 끝없이")]
    public Vector2 range;

    [Tooltip("그림 비율을 무시하고 cover 크기에 딱 맞게 늘인다 (가로·세로 따로). 그림 전체를 화면 크기에 정확히 맞출 때")]
    public bool stretch;

    [Tooltip("그림 한 장 전체가 한 화면에 딱 들어오게: 크기를 카메라 화면에 맞추고 카메라에 붙어 다닌다 (아주 먼 배경용). 켜면 cover·follow·range는 쓰지 않는다")]
    public bool fitView;

    private SpriteRenderer sr;
    private Camera cam;

    private void OnEnable()
    {
        sr = GetComponent<SpriteRenderer>();
        sr.drawMode = SpriteDrawMode.Tiled;
        // 시네머신이 카메라를 옮긴 바로 뒤에 따라간다 (순서가 엇갈리면 한 프레임씩 늦어 떨린다)
        CinemachineCore.CameraUpdatedEvent.AddListener(OnCameraUpdated);
    }

    private void OnDisable() => CinemachineCore.CameraUpdatedEvent.RemoveListener(OnCameraUpdated);

    private void OnCameraUpdated(CinemachineBrain brain)
    {
        if (brain != null && brain.OutputCamera != null) cam = brain.OutputCamera;
        Follow();
    }

    private void LateUpdate() => Follow();

    private void Follow()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null || sr == null || sr.sprite == null) return;
        if (single) { Single(); return; }

        float tileW = sr.sprite.bounds.size.x * transform.lossyScale.x;
        if (tileW <= 0.001f) return;
        float viewW = cam.orthographicSize * 2f * cam.aspect;
        float scaleX = Mathf.Max(0.0001f, transform.lossyScale.x);
        int n = Mathf.CeilToInt(viewW * widthInScreens / tileW + 1f);
        if (n % 2 == 0) n++;   // 홀수 장이어야 가운데 장이 화면 한가운데 온다 (이음매가 가운데 안 생김)
        var size = new Vector2(n * tileW / scaleX, sr.sprite.bounds.size.y);
        if (sr.size != size) sr.size = size;   // 바뀔 때만 (매 프레임 바꾸면 그림을 계속 다시 만든다)

        Vector3 c = cam.transform.position;
        float x = c.x - Mathf.Repeat(c.x * (1f - followX), tileW);
        float y = anchorY + (c.y - anchorY) * followY;
        transform.position = new Vector3(x, y, transform.position.z);
    }

    private void Single()
    {
        Vector2 size = sr.sprite.bounds.size;
        if (size.x <= 0.001f || size.y <= 0.001f) return;
        if (sr.size != size) sr.size = size;
        if (fitView)
        {
            // 화면을 빈틈없이 덮는 가장 작은 크기 (비율 유지) → 그림이 거의 다 보인다
            float viewH = cam.orthographicSize * 2f, viewW = viewH * cam.aspect;
            float f = Mathf.Max(viewW / size.x, viewH / size.y) * 1.01f;
            var fs = new Vector3(f, f, 1f);
            if (transform.localScale != fs) transform.localScale = fs;
            Vector3 cp = cam.transform.position;
            transform.position = new Vector3(cp.x, cp.y, transform.position.z);
            return;
        }
        if (cover.x > 0f && cover.y > 0f)
        {
            float k = Mathf.Max(cover.x / size.x, cover.y / size.y);
            Vector3 s = stretch ? new Vector3(cover.x / size.x, cover.y / size.y, 1f) : new Vector3(k, k, 1f);
            if (transform.localScale != s) transform.localScale = s;
        }
        Vector3 c = cam.transform.position;
        float x = Follow(c.x, anchorX, followX, range.x);
        float y = Follow(c.y, anchorY, followY, range.y);
        transform.position = new Vector3(x, y, transform.position.z);
    }

    // 범위 안에서는 follow만큼, 범위 밖으로 나간 만큼은 카메라와 똑같이 따라간다
    private static float Follow(float cam, float anchor, float follow, float half)
    {
        float d = cam - anchor;
        if (half <= 0f) return anchor + d * follow;
        float inside = Mathf.Clamp(d, -half, half);
        return anchor + inside * follow + (d - inside);
    }
}
