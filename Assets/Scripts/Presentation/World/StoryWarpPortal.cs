using System.Collections;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.UI;
using ProjectLx.PlayerRuntime;

/// <summary>
/// 같은 씬 안의 떨어진 곳으로 옮겨 주는 포탈. 플레이어가 닿으면 화면이 어두워지고,
/// 그동안 arrival 자리로 옮긴 뒤 카메라를 끊어서(블렌드 없이) 붙이고 다시 밝아진다.
/// 씬을 새로 부르지 않아서 몬스터·기록이 그대로 남는다. (WT_03 광장처럼 밖에서 안 보여야 하는 방에 쓴다)
/// 이 물체에 Trigger 콜라이더가 있어야 한다. arrival은 다른 포탈의 트리거 밖에 둔다.
/// </summary>
public class StoryWarpPortal : MonoBehaviour
{
    [Tooltip("도착 자리 (플레이어 발밑 기준이 아니라 플레이어 중심이 올 자리)")]
    public Transform arrival;
    [Min(0.05f)] public float fadeOutSeconds = 0.3f;
    [Min(0.05f)] public float fadeInSeconds = 0.4f;
    public SoundCue warpSound = new SoundCue();

    private static bool busy;
    private static CanvasGroup overlay;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (busy || arrival == null || SceneFader.IsTransitioning) return;
        PlayerActor player = other.GetComponentInParent<PlayerActor>();
        if (player == null) return;
        StartCoroutine(Warp(player.transform));
    }

    private IEnumerator Warp(Transform player)
    {
        busy = true;
        CanvasGroup cover = Overlay();
        GameAudio.Play(warpSound, transform.position);
        yield return Fade(cover, cover.alpha, 1f, fadeOutSeconds);

        Vector3 from = player.position;
        Vector3 to = arrival.position; to.z = from.z;
        Rigidbody2D rb = player.GetComponent<Rigidbody2D>();
        player.position = to;
        if (rb != null) { rb.position = to; rb.linearVelocity = Vector2.zero; }
        Physics2D.SyncTransforms();
        CinemachineCore.OnTargetObjectWarped(player, to - from);

        // 카메라 구역(ArenaCameraLock 등)이 바뀌어도 화면이 미끄러지지 않게 몇 프레임 동안 끊어서 붙인다
        CinemachineBrain brain = Camera.main != null ? Camera.main.GetComponent<CinemachineBrain>() : null;
        CinemachineBlendDefinition keep = brain != null ? brain.DefaultBlend : default;
        for (int i = 0; i < 4; i++)
        {
            if (brain != null) brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);
            yield return null;
        }
        if (brain != null) brain.DefaultBlend = keep;

        yield return Fade(cover, 1f, 0f, fadeInSeconds);
        busy = false;
    }

    private static IEnumerator Fade(CanvasGroup g, float a, float b, float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            g.alpha = Mathf.Lerp(a, b, t / seconds);
            yield return null;
        }
        g.alpha = b;
    }

    private static CanvasGroup Overlay()
    {
        if (overlay != null) return overlay;
        var go = new GameObject("StoryWarpOverlay", typeof(Canvas), typeof(CanvasGroup));
        DontDestroyOnLoad(go);
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 990;
        var img = new GameObject("Black", typeof(RectTransform), typeof(Image));
        img.transform.SetParent(go.transform, false);
        var rt = (RectTransform)img.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        img.GetComponent<Image>().color = Color.black;
        img.GetComponent<Image>().raycastTarget = false;
        overlay = go.GetComponent<CanvasGroup>();
        overlay.alpha = 0f; overlay.blocksRaycasts = false; overlay.interactable = false;
        return overlay;
    }

    private void OnDisable()
    {
        // 옮기는 도중 꺼지면 다음 포탈이 막히지 않게 풀어 둔다
        if (busy) { busy = false; if (overlay != null) overlay.alpha = 0f; }
    }

    private void OnDrawGizmos()
    {
        if (arrival == null) return;
        Gizmos.color = new Color(1f, 0.6f, 0.2f);
        Gizmos.DrawLine(transform.position, arrival.position);
        Gizmos.DrawWireSphere(arrival.position, 0.4f);
    }
}
