using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 단서를 살펴봐야 풀리는 막힘. 단서(ClueSpot)를 한 번 보기 전까지는
///   - disableWhileLocked에 넣은 부품(예: 대시 오브와 그 콜라이더 · 빛)을 꺼 두고
///   - dimWhileLocked 그림을 어둡게 칠하고
///   - lockedVisual(예: 그을음 덩어리)을 보여 준다.
/// 단서를 본 뒤 플레이어가 revealDistance 안으로 오면, 막힘이 타 없어지는 모습을 보여 주고 부품을 다시 켠다.
/// 이미 본 기록이 있으면 씬이 시작될 때 바로 풀린 채로 둔다.
/// 대시 오브 같은 다른 부품의 코드는 건드리지 않고 켜고 끄기만 한다.
/// </summary>
public class StoryClueLock : MonoBehaviour
{
    [Header("풀리는 조건")]
    [Tooltip("이 단서를 살펴보면 풀린다")]
    public ClueSpot clue;

    [Header("막혀 있는 동안")]
    [Tooltip("막혀 있는 동안 꺼 둘 부품 (대시 오브 스크립트, 그 콜라이더, 빛 등)")]
    public Behaviour[] disableWhileLocked = new Behaviour[0];
    [Tooltip("막혀 있는 동안 어둡게 칠할 그림")]
    public SpriteRenderer[] dimWhileLocked = new SpriteRenderer[0];
    public Color dimColor = new Color(0.2f, 0.18f, 0.22f, 0.6f);
    [Tooltip("막힘의 모습 (그을음 덩어리 등). 풀리면 타 없어지고 꺼진다.")]
    public GameObject lockedVisual;

    [Header("풀릴 때")]
    [Tooltip("단서를 본 뒤 플레이어가 이 거리(칸) 안에 오면 타 없어지는 모습을 보여 준다")]
    [Min(0f)] public float revealDistance = 14f;
    [Min(0.1f)] public float burnSeconds = 1.1f;
    [Tooltip("타 없어지는 동안 그을음에 비치는 불빛 색")]
    public Color burnColor = new Color(1f, 0.55f, 0.2f, 1f);
    public SoundCue unlockSound = new SoundCue();

    public bool IsLocked => locked;

    private bool locked = true;
    private bool seenThisRun;
    private bool burning;
    private Transform player;
    private float nextCheck;
    private readonly Dictionary<SpriteRenderer, Color> originalColors = new Dictionary<SpriteRenderer, Color>();

    // 12.15: 보스러시 모드는 스토리 단서 없이 아레나로 바로 오므로 단서를 본 것으로 친다 (스토리 모드는 그대로).
    private bool ClueSeen => BossRushRoute.IsActive || seenThisRun || (clue != null && clue.Seen);

    private void OnEnable()
    {
        if (clue != null) clue.Inspected += HandleInspected;
    }

    private void OnDisable()
    {
        if (clue != null) clue.Inspected -= HandleInspected;
    }

    private void HandleInspected(ClueSpot _) => seenThisRun = true;

    private void Start()
    {
        foreach (SpriteRenderer r in dimWhileLocked)
            if (r != null && !originalColors.ContainsKey(r)) originalColors[r] = r.color;

        if (ClueSeen) { Unlock(false); return; }
        ApplyLocked();
    }

    // 꺼 둔 부품이 다른 곳에서 다시 켜지지 않게 막혀 있는 동안 계속 맞춘다
    private void LateUpdate()
    {
        if (!locked) return;
        if (!burning) ApplyLocked();
        if (burning || Time.time < nextCheck) return;
        nextCheck = Time.time + 0.2f;

        if (!ClueSeen) return;
        if (player == null)
        {
            var actor = FindAnyObjectByType<ProjectLx.PlayerRuntime.PlayerActor>();
            if (actor != null) player = actor.transform;
        }
        if (player != null && Vector2.Distance(player.position, transform.position) <= revealDistance)
            StartCoroutine(BurnAway());
    }

    private void ApplyLocked()
    {
        foreach (Behaviour b in disableWhileLocked) if (b != null && b.enabled) b.enabled = false;
        // 같은 색이면 다시 넣지 않는다 (매 프레임 넣으면 그림을 계속 다시 그리게 표시한다)
        foreach (SpriteRenderer r in dimWhileLocked) if (r != null && r.color != dimColor) r.color = dimColor;
        if (lockedVisual != null && !lockedVisual.activeSelf) lockedVisual.SetActive(true);
    }

    private IEnumerator BurnAway()
    {
        burning = true;
        GameAudio.Play(unlockSound, transform.position);
        CameraShake.Shake(CameraShake.Light);

        if (lockedVisual != null)
        {
            var renderers = lockedVisual.GetComponentsInChildren<SpriteRenderer>(true);
            var startColors = new Color[renderers.Length];
            for (int i = 0; i < renderers.Length; i++) startColors[i] = renderers[i].color;
            var lights = lockedVisual.GetComponentsInChildren<Light2D>(true);
            var startLights = new float[lights.Length];
            for (int i = 0; i < lights.Length; i++) startLights[i] = lights[i].intensity;
            foreach (ParticleSystem ps in lockedVisual.GetComponentsInChildren<ParticleSystem>(true))
                ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Vector3 baseScale = lockedVisual.transform.localScale;

            for (float t = 0f; t < burnSeconds; t += Time.deltaTime)
            {
                float k = t / burnSeconds;
                // 처음엔 불빛이 번지고, 뒤로 갈수록 투명해지며 조금 부풀었다 사라진다
                float glowK = Mathf.Sin(Mathf.Clamp01(k * 1.6f) * Mathf.PI);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Color c = Color.Lerp(startColors[i], burnColor, glowK * 0.6f);
                    c.a = startColors[i].a * (1f - k * k);
                    renderers[i].color = c;
                }
                for (int i = 0; i < lights.Length; i++) lights[i].intensity = startLights[i] * (1f - k);
                lockedVisual.transform.localScale = baseScale * (1f + 0.15f * k);
                yield return null;
            }
            lockedVisual.transform.localScale = baseScale;
            for (int i = 0; i < renderers.Length; i++) renderers[i].color = startColors[i];
            for (int i = 0; i < lights.Length; i++) lights[i].intensity = startLights[i];
        }
        Unlock(true);
        burning = false;
    }

    private void Unlock(bool withLight)
    {
        locked = false;
        if (lockedVisual != null) lockedVisual.SetActive(false);
        foreach (var pair in originalColors) if (pair.Key != null) pair.Key.color = pair.Value;
        foreach (Behaviour b in disableWhileLocked) if (b != null) b.enabled = true;
        if (withLight) CameraShake.Shake(CameraShake.Light);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.5f, 0.2f, 0.4f);
        Gizmos.DrawWireSphere(transform.position, revealDistance);
        if (clue != null)
        {
            Gizmos.color = new Color(1f, 0.8f, 0.3f, 0.8f);
            Gizmos.DrawLine(transform.position, clue.transform.position);
        }
    }
}
