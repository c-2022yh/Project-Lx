using System;
using System.Collections;
using System.Collections.Generic;
using ProjectLx.PlayerRuntime;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 쇄도(PiercingDash) 연출. Player 프리팹에 붙어 있어 어느 맵에서나 쇄도를 쓸 때마다 대시 끝에서 터진다.
/// HTML 시안 "쇄도 막타 시안"과 같은 순서·모양으로 그린다 (그리는 코드는 SkillFinisherDirector.Kill.cs).
///
///  빨아들이기 → 멈춤(흰 실루엣) → 폭발(화면 플래시 · 가로선 · 십자 · 충격파 · 속도선 · 불티 · 그을음)
///
///  빗나감 : 세기 0.4, 짧게 (빨아들이기 0.1초), 멈춤 때 실루엣 없음
///  연타   : 세기 0.6, 짧게 (빨아들이기 0.1초), 적이 끝점 쪽으로 10% 끌림
///  막타   : 세기 1.25, 빨아들이기 0.34초 + 줌 블러 · 고리 세 겹 · 검은 점 · 적 35% 끌림 · 그림 섬광
///
/// 처치 여부는 대시가 끝나야 확실하므로 미리 HP로 짐작하지 않는다.
/// 스킬 코드·플레이어·적은 고치지 않고, 이벤트를 듣고 따로 그리기만 한다.
/// 연출 시간은 실제 시간(unscaled)으로 흐른다.
/// </summary>
public partial class SkillFinisherDirector : MonoBehaviour
{
    private enum Grade { Miss, Hit, Kill }

    [Header("색")]
    [SerializeField] private SkillFinisherPalette palette;

    [Header("확인용")]
    [Tooltip("켜면 쇄도마다 결과(빗나감/맞힘/처치, 맞은 적 수)를 콘솔에 남긴다.")]
    [SerializeField] private bool logResult;

    [Header("그리는 층")]
    [SerializeField] private string sortingLayer = "Effects";
    [SerializeField] private int sortingOrder = 600;

    private PlayerActor player;
    private PlayerSkillComponent skill;
    private PlayerKillTrackerComponent killTracker;
    private PlayerRelicManager relics;
    private float nextFindTime;

    private Cast current;
    private Material alphaMat, addMat, solidMat, lineAddMat;

    private Volume volume;
    private VolumeProfile profile;
    private Vignette vignette;
    private Coroutine vignetteRoutine;

    private readonly List<Fx> fxList = new List<Fx>();

    private sealed class Cast
    {
        public PiercingDashSkillData skill;
        public float dir;
        public readonly HashSet<Enemy> hits = new HashSet<Enemy>();
        public bool killed;
        public bool cancelled;
        // 시안의 대시 잔상 띠
        public Vector3 trailStart, trailEnd;
        public bool dashDone;
        // 막타 폭발 자리 (처치된 적의 몸 가운데)
        public bool hasKillPos;
        public Vector3 killPos;
        public readonly Dictionary<Enemy, Vector3> lastSeen = new Dictionary<Enemy, Vector3>();
        public float trailFadeAt = -1f;
    }

    private sealed class Fx
    {
        public GameObject go;
        public SpriteRenderer sr;
        public float start, duration;
        public Action<Fx, float> tick;
        public Action onEnd;
    }

    // ───────────────────────── 연결 ─────────────────────────

    private void OnEnable() => TryBind();

    private void OnDisable()
    {
        Unbind();
        for (int i = fxList.Count - 1; i >= 0; i--) EndFx(fxList[i]);
        fxList.Clear();
        current = null;
        CleanupFinale();
        CleanupTrail();
        HookRender(false);
    }

    private void OnDestroy()
    {
        if (volume != null) Destroy(volume.gameObject);
        if (profile != null) Destroy(profile);
        DestroyMat(alphaMat); DestroyMat(addMat); DestroyMat(solidMat); DestroyMat(lineAddMat);
        DestroyFinaleAssets();
    }

    private void TryBind()
    {
        if (player != null) return;
        // Player 프리팹에 붙어 있으면 자기 플레이어를 쓴다. 따로 둔 경우에만 씬에서 찾는다.
        PlayerActor p = GetComponentInParent<PlayerActor>();
        if (p == null) p = FindFirstObjectByType<PlayerActor>();
        if (p == null) return;
        // 같은 플레이어에 이미 붙은 연출이 있으면 두 번 터지지 않게 빠진다 (프리팹 + 손으로 붙인 경우 등).
        foreach (SkillFinisherDirector other in FindObjectsByType<SkillFinisherDirector>(FindObjectsSortMode.None))
            if (other != this && other.isActiveAndEnabled && other.player == p) return;
        player = p;
        skill = p.GetComponent<PlayerSkillComponent>();
        killTracker = p.GetComponent<PlayerKillTrackerComponent>();
        relics = p.GetComponent<PlayerRelicManager>();
        if (skill != null) skill.OnSkillUsed += HandleSkillUsed;
        if (killTracker != null) killTracker.OnEnemyKilled += HandleEnemyKilled;
    }

    private void Unbind()
    {
        if (skill != null) skill.OnSkillUsed -= HandleSkillUsed;
        if (killTracker != null) killTracker.OnEnemyKilled -= HandleEnemyKilled;
        player = null; skill = null; killTracker = null; relics = null;
    }

    private void Update()
    {
        // 플레이어가 다시 생기거나 바뀌면 다시 붙는다.
        if (player == null && Time.unscaledTime >= nextFindTime)
        {
            nextFindTime = Time.unscaledTime + 0.5f;
            Unbind();
            TryBind();
        }
        TickFx();
    }

    private void LateUpdate() => HideOldDashFx();

    private void HandleSkillUsed(SkillData used)
    {
        if (!(used is PiercingDashSkillData dash) || player == null) return;
        if (current != null) current.cancelled = true;
        hideOldUntil = Time.unscaledTime + 2.5f;
        StartCoroutine(RunCast(dash));
    }

    private void HandleEnemyKilled(GameObject enemy)
    {
        if (current == null) return;
        current.killed = true;
        if (enemy != null && !current.hasKillPos)
        {
            current.killPos = BodyCenter(enemy);
            current.hasKillPos = true;
        }
    }

    private static Vector3 BodyCenter(GameObject go)
    {
        Vector3 p = go.transform.position;
        Enemy e = go.GetComponent<Enemy>();
        SpriteRenderer sr = e != null && e.Sr != null ? e.Sr : go.GetComponentInChildren<SpriteRenderer>();
        if (sr != null && sr.sprite != null) p = sr.bounds.center;
        p.z = 0f;
        return p;
    }

    // ───────────────────────── 진행 ─────────────────────────

    private IEnumerator RunCast(PiercingDashSkillData dash)
    {
        var cast = new Cast { skill = dash, dir = player.isFacingRight ? 1f : -1f };
        current = cast;
        SkillFinisherPalette.Colors colors = ResolveColors();

        // 시간으로 맞추지 않고 실제 대시를 따라간다 (프레임이 느려도 어긋나지 않게).
        // 쇄도는 대시하는 동안 SetPhysicsFreeze로 중력을 0으로 둔다: 0이 되면 시작, 돌아오면 끝.
        float safety = dash.windupTime + dash.activeTime + dash.recoveryTime + 1f;
        float waited = 0f;
        bool started = false;
        Vector3 startPos = player.transform.position;

        while (true)
        {
            yield return new WaitForFixedUpdate();
            waited += Time.fixedDeltaTime;

            bool running = player != null && player.Skill != null && player.Skill.IsUsingSkill;
            if (cast.cancelled || player == null || waited > safety || (!running && !started))
            {
                Abort(cast);
                yield break;
            }

            bool frozen = player.rb != null && player.rb.gravityScale == 0f;
            bool moved = Mathf.Abs(player.transform.position.x - startPos.x) > 0.15f;
            if (!started && (frozen || moved))
            {
                started = true;
                StartDashTrail(cast, colors, startPos);
            }
            if (!started) continue;

            SampleHits(cast);
            if (!frozen || !running) break; // 대시 끝
        }

        cast.trailEnd = PlayerCenter();
        cast.dashDone = true;
        // 처치 알림이 같은 프레임 뒤에 올 수도 있어 한 프레임 기다린다.
        yield return null;
        if (current == cast) current = null;
        if (player == null) yield break;
        foreach (KeyValuePair<Enemy, Vector3> pair in cast.lastSeen)
        {
            // 죽었거나(IsDead) 이미 사라진(Destroy) 적이면 처치로 본다.
            bool dead = pair.Key == null || pair.Key.IsDead;
            if (!dead) continue;
            cast.killed = true;
            if (!cast.hasKillPos) { cast.killPos = pair.Key != null ? BodyCenter(pair.Key.gameObject) : pair.Value; cast.hasKillPos = true; }
        }

        Grade grade = cast.killed ? Grade.Kill : cast.hits.Count > 0 ? Grade.Hit : Grade.Miss;
        // 막타는 처치된 적이 있던 자리에서 터진다. 연타·빗나감은 시안처럼 대시 끝(플레이어)에서.
        Vector3 end = grade == Grade.Kill && cast.hasKillPos ? cast.killPos : PlayerCenter();
        if (logResult) Debug.Log($"[SkillFinisher] {grade} · 맞은 적 {cast.hits.Count} · 끝 {end}", this);
        yield return MockupSequence(cast, end, colors, grade);
    }

    private void Abort(Cast cast)
    {
        cast.cancelled = true;
        if (cast.trailFadeAt < 0f) cast.trailFadeAt = Time.unscaledTime;
        if (current == cast) current = null;
    }

    private void SampleHits(Cast cast)
    {
        if (player == null) return;
        PiercingDashSkillData d = cast.skill;
        Vector2 center = (Vector2)player.transform.position + new Vector2(d.dashHitBoxOffset.x * cast.dir, d.dashHitBoxOffset.y);
        foreach (Collider2D c in Physics2D.OverlapBoxAll(center, d.dashHitBoxSize, 0f, d.enemyLayer))
        {
            Enemy e = c.GetComponent<Enemy>();
            if (e == null) e = c.GetComponentInParent<Enemy>();
            if (e == null) continue;
            cast.hits.Add(e);
            cast.lastSeen[e] = BodyCenter(e.gameObject);
        }
    }

    private Vector3 PlayerCenter()
    {
        Vector3 p = player.transform.position;
        SpriteRenderer sr = player.sr;
        if (sr != null && sr.sprite != null) p.y = sr.bounds.center.y;
        p.z = 0f;
        return p;
    }

    private SkillFinisherPalette.Colors ResolveColors()
    {
        if (palette != null) return palette.Resolve(relics != null ? relics.EquippedRelics : null);
        return new SkillFinisherPalette.Colors(SkillFinisherPalette.Hex("3D8BFF"), SkillFinisherPalette.Hex("E8F4FF"), SkillFinisherPalette.Hex("08142E"));
    }

    // ───────────────────────── 비네트 ─────────────────────────

    private void PlayVignette(float intensity, float weight, Color color, float holdTime, float priority = 60f)
    {
        EnsureVolume();
        if (volume == null) return;
        volume.priority = priority;
        vignette.intensity.value = intensity;
        vignette.color.value = color;
        if (vignetteRoutine != null) StopCoroutine(vignetteRoutine);
        vignetteRoutine = StartCoroutine(VignetteRoutine(weight, holdTime));
    }

    private IEnumerator VignetteRoutine(float weight, float holdTime)
    {
        float start = Time.unscaledTime;
        float hold = Mathf.Max(0.02f, holdTime);
        float rise = Mathf.Min(0.03f, hold * 0.2f);
        float total = hold + 0.12f; // 진하게 머문 뒤 짧게 풀림
        while (true)
        {
            float e = Time.unscaledTime - start;
            if (e >= total) break;
            float w = e < rise ? e / rise : e < hold ? 1f : 1f - (e - hold) / (total - hold);
            volume.weight = Mathf.Clamp01(w) * weight;
            yield return null;
        }
        volume.weight = 0f;
        vignetteRoutine = null;
    }

    private void EnsureVolume()
    {
        if (volume != null) return;
        var go = new GameObject("막타 비네트 (Runtime)");
        go.transform.SetParent(transform, false);
        go.layer = 0; // 카메라 Volume Mask의 Default
        volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 60f; // 플레이어 기본 비네트보다 위
        volume.weight = 0f;
        profile = ScriptableObject.CreateInstance<VolumeProfile>();
        profile.hideFlags = HideFlags.DontSave;
        vignette = profile.Add<Vignette>(true);
        vignette.smoothness.Override(0.45f);
        vignette.intensity.Override(0.5f);
        vignette.color.Override(Color.black);
        volume.sharedProfile = profile;
    }

    // ───────────────────────── 공통 ─────────────────────────

    private Fx Spawn(string name, Sprite sprite, Material mat, Vector3 at, float duration, int orderOffset)
    {
        var go = new GameObject(name);
        go.transform.position = at;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        if (mat != null) sr.sharedMaterial = mat;
        sr.sortingLayerName = sortingLayer;
        sr.sortingOrder = sortingOrder + orderOffset;
        var fx = new Fx { go = go, sr = sr, start = Time.unscaledTime, duration = duration };
        fxList.Add(fx);
        return fx;
    }

    private void TickFx()
    {
        float now = Time.unscaledTime;
        for (int i = fxList.Count - 1; i >= 0; i--)
        {
            Fx f = fxList[i];
            if (f.go == null) { f.onEnd?.Invoke(); fxList.RemoveAt(i); continue; }
            float k = f.duration <= 0f ? 1f : (now - f.start) / f.duration;
            if (k >= 1f)
            {
                fxList.RemoveAt(i);
                EndFx(f);
                continue;
            }
            f.tick?.Invoke(f, k);
        }
    }

    private static void EndFx(Fx f)
    {
        f.onEnd?.Invoke();
        f.onEnd = null;
        if (f.go != null) Destroy(f.go);
    }

    private Shader FxShader
    {
        get
        {
            Shader s = palette != null ? palette.shader : null;
            return s != null ? s : Shader.Find("ProjectLx/Finisher Sprite");
        }
    }

    private Material AlphaMat => alphaMat != null ? alphaMat : alphaMat = MakeMat(BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha, 0f);
    private Material AddMat => addMat != null ? addMat : addMat = MakeMat(BlendMode.SrcAlpha, BlendMode.One, 0f);
    private Material SolidMat => solidMat != null ? solidMat : solidMat = MakeMat(BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha, 1f);
    /// <summary>LineRenderer용 더하기 재질: 스프라이트 색(unity_SpriteColor) 대신 정점 색만 쓴다.</summary>
    private Material LineAddMat => lineAddMat != null ? lineAddMat : lineAddMat = MakeMat(BlendMode.SrcAlpha, BlendMode.One, 0f, false);

    private Material MakeMat(BlendMode src, BlendMode dst, float solid, bool spriteColor = true)
    {
        Shader s = FxShader;
        if (s == null) { Debug.LogWarning("[SkillFinisher] ProjectLx/Finisher Sprite 셰이더를 못 찾았어요.", this); return null; }
        var m = new Material(s) { hideFlags = HideFlags.DontSave, name = "FinisherFx" };
        m.SetFloat("_SrcBlend", (float)src);
        m.SetFloat("_DstBlend", (float)dst);
        m.SetFloat("_Solid", solid);
        m.SetFloat("_UseSpriteColor", spriteColor ? 1f : 0f);
        return m;
    }

    private static void DestroyMat(Material m) { if (m != null) Destroy(m); }

    private static Color WithAlpha(Color c, float a) { c.a = Mathf.Clamp01(a); return c; }
}
