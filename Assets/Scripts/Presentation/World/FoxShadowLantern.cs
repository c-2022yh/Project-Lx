using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using ProjectLx.PlayerRuntime;

/// <summary>
/// 여우 그림자 등불. 가까이 가서 ↑(상호작용)를 누르면 불이 켜지고, 그 빛에만 보이는 것들이 드러난다.
///   reveal: 처음에는 꺼 두었다가 불이 켜지면 켜는 것 (숨은 발판, 변장한 여우의 여우 그림자, 정체를 드러낸 여우 몬스터 등).
///           켜질 때 그 안의 그림은 투명에서 서서히 나타난다.
///   hide:   불이 켜지면 사라지는 것 (사람 모습으로 서 있던 변장 하인 그림 등).
/// 한 판에 한 번 켜면 "lantern.아이디" 기록이 남아, 다시 들어와도 켜진 채로 시작한다.
/// 이 물체에 Trigger 콜라이더가 있어야 한다. 안내 패널은 KeyPrompt를 같이 붙인다.
/// </summary>
public class FoxShadowLantern : MonoBehaviour, IInteractable
{
    [Tooltip("기록 이름 (lantern.이 아이디)")]
    public string id = "foxlantern";
    public string interactionText = "등불 켜기";

    [Tooltip("등불 그림 (꺼짐/켜짐 색이 바뀜)")]
    public SpriteRenderer lamp;
    public Color offColor = new Color(0.45f, 0.42f, 0.46f);
    public Color onColor = Color.white;
    [Tooltip("켜지면 밝아지는 빛 (없어도 됨)")]
    public Light2D glow;
    public float glowIntensity = 1.4f;

    public List<GameObject> reveal = new List<GameObject>();
    public List<GameObject> hide = new List<GameObject>();
    [Min(0.05f)] public float fadeTime = 0.8f;

    public SoundCue lightSound = new SoundCue();

    public string InteractionText => interactionText;
    public string Flag => "lantern." + id;
    public bool IsLit { get; private set; }

    private PlayerActor nearby;

    private void Start()
    {
        bool lit = RunState.Current != null && RunState.Current.HasFlag(Flag);
        foreach (GameObject g in reveal) if (g != null) g.SetActive(lit);
        foreach (GameObject g in hide) if (g != null) g.SetActive(!lit);
        SetLamp(lit ? 1f : 0f);
        if (lit) Lit();
    }

    public void Interact(PlayerActor player)
    {
        if (IsLit) return;
        Lit();
        RunState.Current?.SetFlag(Flag);
        GameAudio.Play(lightSound, transform.position, transform);
        CameraShake.Shake(0.08f);
        StartCoroutine(Reveal());
    }

    private void Lit()
    {
        IsLit = true;
        if (nearby != null) nearby.ClearInteractable(this);
        KeyPrompt prompt = GetComponent<KeyPrompt>();
        if (prompt != null) prompt.enabled = false;
    }

    private IEnumerator Reveal()
    {
        // 숨은 것들을 켜되 그림은 투명에서 시작한다
        var fades = new List<(SpriteRenderer r, float a)>();
        foreach (GameObject g in reveal)
        {
            if (g == null) continue;
            g.SetActive(true);
            foreach (SpriteRenderer r in g.GetComponentsInChildren<SpriteRenderer>(true))
            {
                fades.Add((r, r.color.a));
                Color c = r.color; c.a = 0f; r.color = c;
            }
        }
        var outs = new List<(SpriteRenderer r, float a)>();
        foreach (GameObject g in hide)
            if (g != null)
                foreach (SpriteRenderer r in g.GetComponentsInChildren<SpriteRenderer>(true)) outs.Add((r, r.color.a));

        for (float t = 0f; t < fadeTime; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / fadeTime);
            SetLamp(k);
            foreach (var (r, a) in fades) if (r != null) { Color c = r.color; c.a = a * k; r.color = c; }
            foreach (var (r, a) in outs) if (r != null) { Color c = r.color; c.a = a * (1f - k); r.color = c; }
            yield return null;
        }
        SetLamp(1f);
        foreach (var (r, a) in fades) if (r != null) { Color c = r.color; c.a = a; r.color = c; }
        foreach (GameObject g in hide) if (g != null) g.SetActive(false);
    }

    private void SetLamp(float k)
    {
        if (lamp != null) lamp.color = Color.Lerp(offColor, onColor, k);
        if (glow != null) glow.intensity = glowIntensity * k;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (IsLit) return;
        var p = other.GetComponentInParent<PlayerActor>();
        if (p == null) return;
        nearby = p;
        p.SetInteractable(this);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        var p = other.GetComponentInParent<PlayerActor>();
        if (p == null || p != nearby) return;
        p.ClearInteractable(this);
        nearby = null;
    }

    private void OnDisable()
    {
        if (nearby != null) nearby.ClearInteractable(this);
        nearby = null;
    }
}
