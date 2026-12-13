using System.Collections;
using UnityEngine;

/// <summary>
/// 쇄도 연출의 입구와 공용 도구. 실제 그리기(막타 · 연타 · 빗나감)는 새 시안을 옮긴
/// SkillFinisherDirector.Finale.cs (FinaleSequence)에서 한다.
/// 처치는 대시가 끝나야 확실하므로, 게임에서는 대시 끝에서 빨아들이기부터 보여 준다.
/// </summary>
public partial class SkillFinisherDirector
{
    /// <summary>
    /// 테스트용: 적을 죽이지 않아도 막타 연출만 바로 보여 준다. 실제 피해는 없다.
    /// 가장 가까운 적(8칸 안)이 있으면 그 적이 맞은 자리(몸 가운데)에서 터지고, 그 적을 끌어당기는 모습까지 보여 준다.
    /// 적이 없으면 플레이어 자리에서 터진다.
    /// </summary>
    public void PreviewKill()
    {
        if (player == null) TryBind();
        if (player == null)
        {
            // 같은 플레이어에 붙은 다른 연출이 이미 일하고 있으면 그쪽에 넘긴다.
            foreach (SkillFinisherDirector other in FindObjectsByType<SkillFinisherDirector>(FindObjectsSortMode.None))
                if (other != this && other.player != null) { other.PreviewKill(); return; }
        }
        if (player == null) { Debug.LogWarning("[SkillFinisher] 플레이어가 없어 미리보기를 못 해요.", this); return; }
        var cast = new Cast { dir = player.isFacingRight ? 1f : -1f, dashDone = true };
        Vector3 from = PlayerCenter();
        cast.trailEnd = from;
        cast.trailFadeAt = 0f; // 미리보기에는 대시가 없으니 띠도 없다
        Enemy near = null; float best = 8f;
        foreach (Enemy e in FindObjectsByType<Enemy>(FindObjectsSortMode.None))
        {
            if (e == null || e.Sr == null || !e.Sr.enabled) continue;
            float d = Vector2.Distance(e.transform.position, from);
            if (d < best) { best = d; near = e; }
        }
        Vector3 end = from;
        if (near != null) { cast.hits.Add(near); end = BodyCenter(near.gameObject); }
        SkillFinisherPalette.Colors c = ResolveColors();
        Debug.Log($"[SkillFinisher] 막타 미리보기 · 터지는 자리 {(near != null ? near.name : "플레이어")}", this);
        StartCoroutine(PreviewNextFrame(cast, end, c, Grade.Kill));
    }

    private IEnumerator PreviewNextFrame(Cast cast, Vector3 end, SkillFinisherPalette.Colors c, Grade g)
    {
        // 키 입력·명령이 처리된 프레임은 시간이 이미 흘러 있을 수 있어 다음 프레임에 시작한다.
        yield return null;
        yield return MockupSequence(cast, end, c, g);
    }

    // ───────────────────────── 순서 ─────────────────────────

    /// <summary>쇄도 결과에 맞는 연출. colors는 예전 연출이 쓰던 유물 색이고, 새 시안은 고정 남보라색을 쓴다.</summary>
    private IEnumerator MockupSequence(Cast cast, Vector3 end, SkillFinisherPalette.Colors c, Grade grade)
    {
        yield return FinaleSequence(cast, end, grade);
    }

    // ───────────────────────── 도구 ─────────────────────────

    /// <summary>적 그림: 빨아들이는 동안 끝점 쪽으로 끌려가고(막타 35%, 연타 10%, 점점 빨리), 멈춤 동안 하얗게.</summary>
    private void SpawnKillEnemy(Enemy e, Vector3 end, float pull, float stop, float pullRatio)
    {
        if (e == null || e.Sr == null || !e.Sr.enabled || e.Sr.sprite == null) return;
        SpriteRenderer src = e.Sr;
        Vector3 basePos = src.transform.position;
        Vector3 offset = end - basePos; offset.z = 0f;
        offset *= pullRatio;
        Material normal = src.sharedMaterial;
        float life = pull + stop;
        Fx f = Spawn("막타_적그림", src.sprite, normal, basePos, life, 0);
        f.go.transform.rotation = src.transform.rotation;
        f.go.transform.localScale = src.transform.lossyScale;
        f.sr.flipX = src.flipX;
        f.sr.flipY = src.flipY;
        f.sr.color = src.color;
        f.sr.sortingLayerID = src.sortingLayerID;
        f.sr.sortingOrder = src.sortingOrder;
        src.enabled = false;
        bool white = false;
        f.tick = (x, kk) =>
        {
            float t = kk * life;
            x.go.transform.position = basePos + offset * EaseIn(Mathf.Clamp01(t / pull));
            if (!white && t >= pull)
            {
                white = true;
                x.sr.sharedMaterial = SolidMat;
                x.sr.color = Color.white;
                x.sr.sortingLayerName = sortingLayer;
                x.sr.sortingOrder = sortingOrder + 8;
            }
        };
        f.onEnd = () => { if (src != null) src.enabled = true; };
    }

    /// <summary>플레이어 흰 실루엣. 어두운 화면보다 위에 그린다.</summary>
    private void SpawnPlayerFlash(float time)
    {
        SpriteRenderer src = player != null ? player.sr : null;
        if (src == null) return;
        Fx f = Spawn("막타_실루엣", src.sprite, SolidMat, src.transform.position, time, 8);
        f.tick = (x, kk) =>
        {
            if (src == null) return;
            x.go.transform.position = src.transform.position;
            x.go.transform.rotation = src.transform.rotation;
            x.go.transform.localScale = src.transform.lossyScale * 1.05f;
            x.sr.sprite = src.sprite;
            x.sr.flipX = src.flipX;
            x.sr.flipY = src.flipY;
            x.sr.color = Color.white;
        };
    }

    /// <summary>카메라를 따라다니며 화면을 꽉 채우는 사각형.</summary>
    private void SpawnScreenRect(string name, Camera cam, Material mat, int order, float life, System.Func<float, Color> color)
    {
        if (cam == null || life <= 0f) return;
        Fx f = Spawn(name, FinisherSprites.Square, mat, cam.transform.position, life, order);
        f.tick = (x, kk) =>
        {
            if (cam == null) return;
            Vector3 p = cam.transform.position; p.z = 0f;
            x.go.transform.position = p;
            float h = (cam.orthographic ? cam.orthographicSize : 6f) * 2.4f;
            x.go.transform.localScale = new Vector3(h * cam.aspect, h, 1f);
            x.sr.color = color(kk * life);
        };
        f.sr.color = color(0f);
    }

    // 시안(HTML 캔버스)은 sRGB에서 섞고, 이 프로젝트는 Linear 색 공간에서 섞는다.
    // 화면 전체를 덮는 판은 같은 알파라도 어두운색은 훨씬 옅게 보이므로 시안처럼 보이게 바꿔 준다.
    private static float LinearDark(float a) => 1f - Mathf.Pow(1f - Mathf.Clamp01(a), 2.2f);

    private static float EaseIn(float x) { x = Mathf.Clamp01(x); return x * x * x; }
}
