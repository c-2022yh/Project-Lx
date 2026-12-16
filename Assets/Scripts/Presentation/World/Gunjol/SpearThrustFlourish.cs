using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// 창 찌르기 연출만 맡는 부품. 공격 판정·이동은 EnemyWolfAttack 그대로 두고,
// 그림만 보고 예비동작 번쩍임 · 찌를 때 늘어나는 잔상 · 뒤따르는 잔상을 덧그린다.
// 몸(물리) 크기는 건드리지 않는다.
[DisallowMultipleComponent]
public class SpearThrustFlourish : MonoBehaviour
{
    [Header("연결 (비우면 자동)")]
    public SpriteRenderer body;
    public EnemyWolfAttack attack;

    [Header("그림")]
    [Tooltip("막을 수 있는(패링) 찌르기의 예비동작 그림")]
    public Sprite parryWindup;
    [Tooltip("막을 수 없는 돌진 찌르기의 예비동작 그림")]
    public Sprite heavyWindup;
    [Tooltip("창이 뻗은 그림들")]
    public Sprite[] thrustFrames;
    [Tooltip("그림이 오른쪽을 보면 켬")]
    public bool spriteFacesRight;

    [Header("예비동작 번쩍임 (창끝)")]
    public Light2D tipLight;
    [Tooltip("창끝 위치 (몸 기준, 앞쪽 +x)")]
    public Vector2 tipOffset = new Vector2(1.1f, 0.35f);
    public Color parryGlint = new Color(1f, 0.82f, 0.3f, 1f);
    public Color heavyGlint = new Color(1f, 0.22f, 0.15f, 1f);
    public float glintIntensity = 2.2f;
    public float glintTime = 0.22f;
    [Tooltip("번쩍일 때 몸에 겹치는 빛 그림자 진하기")]
    [Range(0f, 1f)] public float silhouetteAlpha = 0.55f;

    [Header("찌를 때 늘어나는 잔상")]
    [Tooltip("앞으로 늘어나는 비율")]
    public float stretch = 1.32f;
    [Tooltip("몸 중심에서 등 쪽 끝까지 거리 (이 점은 고정)")]
    public float backDistance = 0.46f;
    public float stretchLife = 0.14f;
    public Color stretchColor = new Color(0.92f, 0.95f, 1f, 0.6f);

    [Header("뒤따르는 잔상")]
    public float ghostEvery = 0.035f;
    public float ghostLife = 0.2f;
    public Color ghostColor = new Color(0.55f, 0.62f, 0.8f, 0.45f);

    class Ghost
    {
        public SpriteRenderer sr;
        public float age, life, fromScaleX, toScaleX;
        public Color color;
        public bool alive;
    }

    readonly List<Ghost> ghosts = new List<Ghost>();
    Transform holder;
    Material silhouetteMat;
    Sprite lastSprite;
    bool wasThrusting;
    float ghostTimer;
    float glintAge = -1f;
    Color glintColor;
    Ghost glintGhost;

    void Awake()
    {
        if (body == null) body = GetComponent<SpriteRenderer>();
        if (attack == null) attack = GetComponent<EnemyWolfAttack>();
        Shader s = Shader.Find("GUI/Text Shader");
        if (s != null) silhouetteMat = new Material(s);
        if (tipLight != null) tipLight.intensity = 0f;
    }

    void OnDisable()
    {
        foreach (var g in ghosts) if (g.sr != null) g.sr.gameObject.SetActive(false);
        if (tipLight != null) tipLight.intensity = 0f;
        glintAge = -1f;
        wasThrusting = false;
    }

    void OnDestroy()
    {
        if (holder != null) Destroy(holder.gameObject);
        if (silhouetteMat != null) Destroy(silhouetteMat);
    }

    int Facing => spriteFacesRight ? (body.flipX ? -1 : 1) : (body.flipX ? 1 : -1);

    bool IsThrustSprite(Sprite s)
    {
        if (s == null || thrustFrames == null) return false;
        foreach (var f in thrustFrames) if (f == s) return true;
        return false;
    }

    void LateUpdate()
    {
        if (body == null) return;
        bool attacking = attack != null && attack.IsAttacking;
        Sprite cur = body.sprite;

        // 1) 예비동작에 들어선 순간 창끝 번쩍임
        if (attacking && cur != lastSprite)
        {
            if (cur != null && cur == parryWindup) StartGlint(parryGlint);
            else if (cur != null && cur == heavyWindup) StartGlint(heavyGlint);
        }

        // 2) 창이 뻗는 첫 순간 늘어난 잔상, 뻗어 있는 동안 뒤따르는 잔상
        bool thrusting = attacking && IsThrustSprite(cur);
        if (thrusting && !wasThrusting)
        {
            SpawnStretch(cur);
            ghostTimer = 0f;
        }
        if (thrusting)
        {
            ghostTimer -= Time.deltaTime;
            if (ghostTimer <= 0f)
            {
                ghostTimer = ghostEvery;
                Spawn(cur, body.transform.position, 1f, 1f, ghostColor, ghostLife, -1, null);
            }
        }
        wasThrusting = thrusting;
        lastSprite = cur;

        TickGlint();
        TickGhosts();
    }

    void StartGlint(Color c)
    {
        glintAge = 0f;
        glintColor = c;
        if (silhouetteMat != null)
        {
            Color sc = c; sc.a = silhouetteAlpha;
            glintGhost = Spawn(body.sprite, body.transform.position, 1f, 1f, sc, glintTime, 1, silhouetteMat);
        }
        if (tipLight != null)
        {
            tipLight.color = c;
            tipLight.transform.position = body.transform.position +
                new Vector3(tipOffset.x * Facing, tipOffset.y, 0f);
        }
    }

    void TickGlint()
    {
        if (glintAge < 0f) return;
        glintAge += Time.deltaTime;
        float t = Mathf.Clamp01(glintAge / Mathf.Max(0.01f, glintTime));
        float k = t < 0.25f ? t / 0.25f : 1f - (t - 0.25f) / 0.75f; // 빨리 켜지고 천천히 꺼짐
        if (tipLight != null) tipLight.intensity = glintIntensity * k;
        if (glintGhost != null && glintGhost.alive) glintGhost.sr.transform.position = body.transform.position;
        if (t >= 1f)
        {
            glintAge = -1f;
            glintGhost = null;
            if (tipLight != null) tipLight.intensity = 0f;
        }
    }

    void SpawnStretch(Sprite s)
    {
        // 등 쪽 끝을 고정한 채 앞으로 늘린다.
        float shift = (stretch - 1f) * backDistance * Facing;
        Vector3 pos = body.transform.position + new Vector3(shift, 0f, 0f);
        Spawn(s, pos, stretch, 1f, stretchColor, stretchLife, 1, null);
    }

    Ghost Spawn(Sprite s, Vector3 pos, float fromX, float toX, Color c, float life, int orderOffset, Material mat)
    {
        if (s == null) return null;
        if (holder == null)
        {
            holder = new GameObject(name + " · 잔상").transform;
            holder.hideFlags = HideFlags.DontSave;
        }
        Ghost g = null;
        foreach (var x in ghosts) if (!x.alive) { g = x; break; }
        if (g == null)
        {
            var go = new GameObject("잔상");
            go.hideFlags = HideFlags.DontSave;
            go.transform.SetParent(holder, false);
            g = new Ghost { sr = go.AddComponent<SpriteRenderer>() };
            ghosts.Add(g);
        }
        g.sr.gameObject.SetActive(true);
        g.sr.sprite = s;
        g.sr.flipX = body.flipX;
        g.sr.flipY = body.flipY;
        g.sr.sharedMaterial = mat != null ? mat : body.sharedMaterial;
        g.sr.sortingLayerID = body.sortingLayerID;
        g.sr.sortingOrder = body.sortingOrder + orderOffset;
        g.sr.color = c;
        Vector3 bs = body.transform.lossyScale;
        g.sr.transform.position = pos;
        g.sr.transform.localScale = new Vector3(Mathf.Abs(bs.x) * fromX, Mathf.Abs(bs.y), 1f);
        g.age = 0f; g.life = Mathf.Max(0.01f, life);
        g.fromScaleX = Mathf.Abs(bs.x) * fromX; g.toScaleX = Mathf.Abs(bs.x) * toX;
        g.color = c; g.alive = true;
        return g;
    }

    void TickGhosts()
    {
        float dt = Time.deltaTime;
        foreach (var g in ghosts)
        {
            if (!g.alive) continue;
            g.age += dt;
            float t = g.age / g.life;
            if (t >= 1f) { g.alive = false; g.sr.gameObject.SetActive(false); continue; }
            Color c = g.color; c.a *= 1f - t;
            g.sr.color = c;
            Vector3 sc = g.sr.transform.localScale;
            sc.x = Mathf.Lerp(g.fromScaleX, g.toScaleX, t * t);
            g.sr.transform.localScale = sc;
        }
    }
}
