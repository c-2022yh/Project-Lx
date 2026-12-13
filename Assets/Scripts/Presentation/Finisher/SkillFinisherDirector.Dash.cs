using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 쇄도 대시 자체의 모습.
///  - 빛 꼬리: 출발점부터 캐릭터까지, 막타 시안과 같은 번진 빛(테두리 없음)으로 그린다.
///    캐릭터 쪽이 밝고 굵고, 뒤로 갈수록 가늘고 흐려진다. 보라 번짐 → 연보라 → 흰 심지 3겹 + 캐릭터 쪽 머리 빛.
///  - 흩날리는 빛: 대시가 지나간 자리에서 양 끝이 뾰족한 빛 조각과 둥근 빛 입자가 생겨, 뒤쪽으로 밀리며 흩어지다 사라진다.
///    대시가 끝나도 꼬리가 남아 있는 동안 조금씩 더 생긴다.
///  - 꼬리는 폭발이 시작되면 dashTrailFade초에 걸쳐 사라지고, 이미 생긴 빛 조각·입자는 제 수명대로 남았다가 사라진다.
///  - 예전 흰 대시 연출(사선 칼자국 FX_DashSlash, 흰 섬광 FX_PiercingDashFlash, 맞을 때 불꽃 FX_PierceSpark)은
///    시안과 겹치지 않게 쇄도 동안만 지운다. 스킬 데이터·프리팹은 고치지 않는다.
/// 크기는 모두 화면 높이(H)에 곱한다. 색은 막타 시안의 남보라(PUR · LAV · BLU · WHT)를 쓴다.
/// </summary>
public partial class SkillFinisherDirector
{
    [Header("대시 빛 꼬리 (새 시안 스타일)")]
    [SerializeField] private bool dashTrail = true;
    [Tooltip("캐릭터 쪽 꼬리 굵기 = 화면 높이 × 이 값")]
    [SerializeField] private float dashTrailWidth = 0.055f;
    [Tooltip("꼬리 끝(출발점 쪽) 굵기 비율")]
    [SerializeField, Range(0f, 1f)] private float dashTrailTailWidth = 0.12f;
    [Tooltip("폭발이 시작된 뒤 꼬리가 사라지는 시간")]
    [SerializeField] private float dashTrailFade = 0.25f;
    [Tooltip("대시하며 빛 조각·입자가 하나 생기는 간격 = 화면 높이 × 이 값만큼 나아갈 때마다")]
    [SerializeField] private float dashBitSpacing = 0.025f;
    [Tooltip("대시가 끝난 뒤 꼬리가 남아 있는 동안 1초에 더 생기는 빛 조각·입자 수")]
    [SerializeField] private float dashIdleRate = 20f;
    [Tooltip("빛 조각(뾰족) 비율. 나머지는 둥근 빛 입자")]
    [SerializeField, Range(0f, 1f)] private float dashShardRatio = 0.45f;
    [SerializeField] private int dashMaxBits = 160;

    [Header("예전 쇄도 연출 숨기기")]
    [Tooltip("켜면 쇄도 동안 예전 흰 대시 연출을 지우고 시안 연출만 보인다.")]
    [SerializeField] private bool hideOldDashFx = true;
    [SerializeField] private string[] oldDashFxNames = { "FX_DashSlash(Clone)", "FX_PierceSpark(Clone)" };

    private float hideOldUntil;

    private FinisherCanvas trailCanvas;
    private Coroutine trailRoutine;

    /// <summary>흩날리는 빛 하나. 좌표는 캔버스 좌표(가운데 = 출발점, y 아래로 +).</summary>
    private struct TrailBit
    {
        public bool shard;
        public float x, y, vx, vy, rot, size, a, age, life;
        public Texture2D tex;
    }

    private readonly List<TrailBit> trailBits = new List<TrailBit>();

    private void StartDashTrail(Cast cast, SkillFinisherPalette.Colors c, Vector3 startPos)
    {
        hideOldUntil = Time.unscaledTime + 2.5f;
        HideOldDashFx();
        if (!dashTrail || player == null) return;
        Vector3 s = PlayerCenter();
        s.x = startPos.x;
        cast.trailStart = s;

        CleanupTrail(); // 앞 쇄도의 꼬리가 남아 있으면 끊는다
        Material mat = CanvasMat;
        if (mat == null) return;
        trailCanvas = new FinisherCanvas(mat, sortingLayer, sortingOrder - 2) { Center = s };
        trailRoutine = StartCoroutine(DashTrailRoutine(cast, trailCanvas));
    }

    private void CleanupTrail()
    {
        if (trailRoutine != null) { StopCoroutine(trailRoutine); trailRoutine = null; }
        if (trailCanvas != null) { trailCanvas.Dispose(); trailCanvas = null; }
        trailBits.Clear();
    }

    private IEnumerator DashTrailRoutine(Cast cast, FinisherCanvas cv)
    {
        float last = Time.unscaledTime, acc = 0f;
        float headX = cast.trailStart.x;
        while (trailCanvas == cv)
        {
            float now = Time.unscaledTime;
            float dt = Mathf.Clamp(now - last, 0f, 0.05f);
            last = now;

            Camera cam = Camera.main;
            float H = cam != null && cam.orthographic ? cam.orthographicSize * 2f : 10f;
            float fade = cast.trailFadeAt < 0f ? 1f : 1f - (now - cast.trailFadeAt) / Mathf.Max(0.01f, dashTrailFade);
            if (fade <= 0f && trailBits.Count == 0) break;

            float p0 = cast.trailStart.x;
            float ex = cast.dashDone ? cast.trailEnd.x : (player != null ? PlayerCenter().x : p0);
            float len = ex - p0;
            float dir = len < 0f ? -1f : 1f;

            // 새 빛 조각·입자
            if (fade > 0f && Mathf.Abs(len) > 0.01f)
            {
                if (!cast.dashDone)
                {
                    acc += Mathf.Abs(ex - headX) / Mathf.Max(0.001f, H * dashBitSpacing);
                    headX = ex;
                }
                else acc += dt * dashIdleRate * fade;
                while (acc >= 1f)
                {
                    acc -= 1f;
                    if (trailBits.Count < dashMaxBits) trailBits.Add(MakeTrailBit(!cast.dashDone, len, dir, H, fade));
                }
            }

            // 움직이기
            for (int i = trailBits.Count - 1; i >= 0; i--)
            {
                TrailBit b = trailBits[i];
                b.age += dt;
                if (b.age >= b.life) { trailBits.RemoveAt(i); continue; }
                float drag = Mathf.Exp(-3f * dt);
                b.vx *= drag; b.vy *= drag;
                b.x += b.vx * dt; b.y += b.vy * dt;
                trailBits[i] = b;
            }

            cv.Begin();
            if (fade > 0f && Mathf.Abs(len) > 0.01f) DrawTrailTail(cv, len, H, fade);
            DrawTrailBits(cv);
            cv.End();
            yield return null;
        }
        if (trailCanvas == cv) { cv.Dispose(); trailCanvas = null; trailBits.Clear(); }
        trailRoutine = null;
    }

    /// <summary>
    /// 꼬리: 출발점(t=0) → 캐릭터(t=1)를 짧은 마디로 나눠, 마디마다 번진 빛을 길게 겹쳐 그린다.
    /// 빛 그림 자체가 가장자리로 갈수록 사라지는 둥근 번짐이라 겹치면 테두리 없는 띠가 된다.
    /// </summary>
    private void DrawTrailTail(FinisherCanvas cv, float len, float H, float fade)
    {
        const int N = 28;
        float seg = Mathf.Abs(len) / N;
        float baseW = H * dashTrailWidth;
        Texture2D pur = FinisherSprites.Glow(PUR), lav = FinisherSprites.Glow(LAV), wht = FinisherSprites.Glow(WHT);
        for (int i = 0; i < N; i++)
        {
            float t = (i + 0.5f) / N;
            float x = len * t;
            float thick = baseW * (dashTrailTailWidth + (1f - dashTrailTailWidth) * Mathf.Pow(t, 1.4f));
            float a = fade * Mathf.Pow(t, 1.6f);
            float w = Mathf.Max(seg * 3f, thick * 0.8f);
            cv.Glow(pur, x, 0f, w * 1.2f, thick * 2.4f, a * 0.35f);
            cv.Glow(lav, x, 0f, w, thick, a * 0.55f);
            cv.Glow(wht, x, 0f, w, thick * 0.28f, a * 0.8f * t);
        }
        // 캐릭터 쪽 머리 빛
        cv.Glow(pur, len, 0f, H * 0.14f, H * 0.14f, fade * 0.45f);
        cv.Glow(lav, len, 0f, H * 0.22f, H * 0.03f, fade * 0.6f);
        cv.Glow(wht, len, 0f, H * 0.045f, H * 0.045f, fade * 0.85f);
    }

    private TrailBit MakeTrailBit(bool dashing, float len, float dir, float H, float fade)
    {
        // 대시 중에는 캐릭터 바로 뒤에서, 끝난 뒤에는 꼬리 전체에서 (캐릭터 쪽에 더 많이)
        float t = dashing ? 1f - Mathf.Pow(Random.value, 2f) * 0.35f : Mathf.Pow(Random.value, 0.6f);
        var b = new TrailBit
        {
            shard = Random.value < dashShardRatio,
            x = len * t,
            y = Rnd(-1f, 1f) * H * 0.035f * (0.3f + 0.7f * t),
            a = (0.5f + 0.5f * t) * (dashing ? 1f : fade),
        };
        if (b.shard)
        {
            // 양 끝이 뾰족한 빛 조각: 대시 방향으로 누운 채 뒤쪽으로 밀려난다.
            b.size = H * Rnd(0.04f, 0.11f);
            b.rot = (dir < 0f ? Mathf.PI : 0f) + Rnd(-0.2f, 0.2f);
            b.vx = -dir * H * Rnd(0.05f, 0.25f);
            b.vy = Rnd(-1f, 1f) * H * 0.06f;
            b.life = Rnd(0.25f, 0.5f);
            b.tex = FinisherSprites.Glow(LAV);
        }
        else
        {
            // 둥근 빛 입자: 뒤로 조금 밀리며 위로 살짝 떠오른다 (캔버스 y는 아래로 +).
            b.size = H * Rnd(0.01f, 0.024f);
            b.vx = -dir * H * Rnd(0.02f, 0.15f);
            b.vy = Rnd(-1f, 1f) * H * 0.08f - H * 0.04f;
            b.life = Rnd(0.3f, 0.6f);
            float k = Random.value;
            b.tex = FinisherSprites.Glow(k < 0.3f ? PUR : k < 0.65f ? LAV : BLU);
        }
        return b;
    }

    private void DrawTrailBits(FinisherCanvas cv)
    {
        Texture2D pur = FinisherSprites.Glow(PUR), wht = FinisherSprites.Glow(WHT);
        foreach (TrailBit b in trailBits)
        {
            float k = b.age / b.life;
            float alpha = b.a * Mathf.Min(b.age / 0.05f, 1f) * Mathf.Pow(1f - k, 1.5f);
            if (alpha <= 0f) continue;
            if (b.shard)
            {
                float L = b.size * (1f - 0.4f * k);
                cv.Glow(pur, b.x, b.y, L * 1.3f, L * 0.35f, alpha * 0.35f, b.rot);
                cv.Glow(b.tex, b.x, b.y, L, L * 0.13f, alpha * 0.9f, b.rot);
                cv.Glow(wht, b.x, b.y, L * 0.55f, L * 0.04f, alpha, b.rot);
            }
            else
            {
                cv.Glow(b.tex, b.x, b.y, b.size, b.size, alpha);
                cv.Glow(wht, b.x, b.y, b.size * 0.35f, b.size * 0.35f, alpha * 0.7f);
            }
        }
    }

    /// <summary>예전 흰 대시 연출을 지운다 (쇄도가 시작된 뒤 잠깐 동안만).</summary>
    private void HideOldDashFx()
    {
        if (!hideOldDashFx || player == null) return;
        if (current == null && Time.unscaledTime > hideOldUntil) return;

        foreach (PiercingDashFlashVisual old in player.GetComponentsInChildren<PiercingDashFlashVisual>(true))
            if (old != null) Destroy(old.gameObject);

        if (oldDashFxNames == null || oldDashFxNames.Length == 0) return;
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded) continue;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (!root.activeSelf) continue;
                foreach (string n in oldDashFxNames)
                    if (root.name == n) { root.SetActive(false); Destroy(root); break; }
            }
        }
    }
}
