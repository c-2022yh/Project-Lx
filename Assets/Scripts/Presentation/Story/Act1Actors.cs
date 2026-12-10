using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 1막 시작 연출의 등장인물: 해치(길잡이), 가람(쫓아오는 검은 검사), 흐릿한 보주, 흩날리는 입자.
/// 모두 Act1Opening이 만들고 움직인다. 그림은 Act1Art에서 가져온다.
/// </summary>
public class Act1Guide : MonoBehaviour
{
    public enum GuideMode { Manual, Lead, Follow }

    /// <summary>Manual: 연출이 직접 움직인다. Lead: 플레이어 앞에서 길을 비춘다. Follow: 뒤에서 따라온다.</summary>
    public GuideMode Mode = GuideMode.Manual;

    /// <summary>겁먹어서 바들바들 떤다.</summary>
    public bool Trembling;

    private const float LeadAhead = 4.5f;
    private const float LeadMaxX = 76f;   // 더블 점프 벽 앞까지만 앞서간다

    private Player player;
    private SpriteRenderer body;
    private Light2D glow;
    private Sprite[] frames;
    private Vector2 basePos;
    private Vector2 goal;
    private Vector2 velocity;
    private bool tweening;
    private float glowTarget = 1f;

    public Vector2 Position => basePos;

    public static Act1Guide Create(Transform parent, Player player, int layer, int order, Vector2 pos)
    {
        GameObject go = new GameObject("Act1_Guide");
        go.transform.SetParent(parent, false);
        go.transform.position = pos;

        Act1Guide g = go.AddComponent<Act1Guide>();
        g.player = player;
        g.frames = Act1Art.GuideFrames;
        g.body = Act1Art.NewSprite("Body", go.transform, g.frames[0], Act1Art.GuideHeight, layer, order);
        g.glow = Act1Art.AddLight(go, new Color(1f, 0.72f, 0.42f), 0.9f, 4.5f);
        g.basePos = g.goal = pos;
        return g;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (player != null && !tweening)
        {
            Vector2 p = player.transform.position;
            if (Mode == GuideMode.Lead)
            {
                float x = Mathf.Min(p.x + LeadAhead, LeadMaxX);
                goal = new Vector2(x, Act1Art.GroundAt(x) + 2.4f);
            }
            else if (Mode == GuideMode.Follow)
            {
                goal = p + new Vector2(player.isFacingRight ? -1.3f : 1.3f, 2.1f);
            }

            float smooth = Mode == GuideMode.Lead ? 0.22f : Mode == GuideMode.Follow ? 0.45f : 0.12f;
            basePos = Vector2.SmoothDamp(basePos, goal, ref velocity, smooth, 40f, dt);
        }

        Vector2 jitter = Trembling ? Random.insideUnitCircle * 0.05f : Vector2.zero;
        float bob = Mathf.Sin(Time.time * 3.1f) * 0.12f;
        transform.position = new Vector3(basePos.x + jitter.x, basePos.y + bob + jitter.y, 0f);

        // 움직이는 쪽을 본다. 멈춰 있으면 플레이어 쪽 (그림은 오른쪽을 보고 있다고 본다)
        float face = Mathf.Abs(velocity.x) > 0.4f ? velocity.x
            : player != null ? player.transform.position.x - basePos.x : 1f;
        if (Mathf.Abs(face) > 0.01f) body.flipX = face < 0f;

        if (frames.Length > 1) body.sprite = frames[(int)(Time.time * 8f) % frames.Length];

        float flicker = 1f + Mathf.Sin(Time.time * 7.3f) * 0.05f;
        glow.intensity = Mathf.Lerp(glow.intensity, glowTarget * 0.9f * flicker, dt * 3f);
    }

    public void SetGlow(float k) => glowTarget = k;

    public IEnumerator MoveTo(Vector2 to, float time)
    {
        Mode = GuideMode.Manual;
        tweening = true;
        Vector2 from = basePos;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float u = Mathf.SmoothStep(0f, 1f, t / time);
            velocity = (to - from) / Mathf.Max(time, 0.01f);
            basePos = Vector2.Lerp(from, to, u);
            yield return null;
        }
        basePos = goal = to;
        velocity = Vector2.zero;
        tweening = false;
    }

    /// <summary>한 번 콕 찌르고 돌아온다.</summary>
    public IEnumerator Poke(Vector2 dir)
    {
        Vector2 home = basePos;
        yield return MoveTo(home + dir.normalized * 0.55f, 0.1f);
        yield return MoveTo(home, 0.18f);
    }

    /// <summary>킁킁: 고개를 세 번 까딱인다.</summary>
    public IEnumerator Sniff()
    {
        Vector2 home = basePos;
        for (int i = 0; i < 3; i++)
        {
            yield return MoveTo(home + new Vector2(0f, -0.14f), 0.09f);
            yield return MoveTo(home, 0.09f);
        }
    }
}

/// <summary>쫓아오는 검은 검사 (가람). 그을음을 흩날리며 땅을 따라 미끄러지듯 온다.</summary>
public class Act1Garam : MonoBehaviour
{
    /// <summary>켜져 있으면 플레이어를 쫓는다. 멀면 빨라지고 가까우면 느려진다 (계속 등 뒤에 붙어 있게).</summary>
    public bool Chasing;

    private Player player;
    private SpriteRenderer body;
    private Light2D eyes;
    private Sprite idle, raise;
    private Sprite[] run;
    private float alpha;
    private float feetY;
    private float puffTimer;
    private bool raised;

    public float X => transform.position.x;

    public static Act1Garam Create(Transform parent, Player player, int layer, int order, Vector2 feet)
    {
        GameObject go = new GameObject("Act1_Garam");
        go.transform.SetParent(parent, false);
        go.transform.position = feet;

        Act1Garam g = go.AddComponent<Act1Garam>();
        g.player = player;
        g.idle = Act1Art.GaramIdle;
        g.raise = Act1Art.GaramRaise;
        g.run = Act1Art.GaramRun;
        g.feetY = feet.y;
        g.body = Act1Art.NewSprite("Body", go.transform, g.idle, Act1Art.GaramHeight, layer, order);
        Act1Art.AnchorFeet(g.body);

        GameObject e = new GameObject("Eyes");
        e.transform.SetParent(go.transform, false);
        e.transform.localPosition = new Vector3(0.1f, Act1Art.GaramHeight * 0.86f, 0f);
        g.eyes = Act1Art.AddLight(e, new Color(1f, 0.25f, 0.2f), 0f, 1.6f);

        g.SetAlpha(0f);
        return g;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        float x = transform.position.x;
        if (Chasing && player != null)
        {
            float gap = player.transform.position.x - x;
            float speed = gap > 9f ? 11.5f : gap > 3.5f ? 7.8f : 4.2f;
            x += speed * dt;
            if (run.Length > 0) body.sprite = run[(int)(Time.time * 10f) % run.Length];
        }
        else if (!raised && body.sprite != idle && run.Length > 0)
        {
            body.sprite = idle;
        }

        // 발은 땅 높이를 따라간다 (계단에서 부드럽게)
        feetY = Mathf.MoveTowards(feetY, Act1Art.GroundAt(x), 10f * dt);
        transform.position = new Vector3(x, feetY, 0f);

        // 그을음이 흩날린다
        puffTimer -= dt;
        if (alpha > 0.3f && puffTimer <= 0f)
        {
            puffTimer = Chasing ? 0.05f : 0.16f;
            Vector2 at = new Vector2(x + Random.Range(-0.5f, 0.3f), feetY + Random.Range(0.2f, Act1Art.GaramHeight * 0.9f));
            Act1Puff.Spawn(at, Act1Art.Soft, new Color(0.04f, 0.04f, 0.06f, 0.75f * alpha),
                new Vector2(Random.Range(-1.6f, -0.4f), Random.Range(0.2f, 1f)), 0.6f, 1.1f, 0.5f, 0.1f,
                body.sortingLayerID, body.sortingOrder - 1);
        }
    }

    public void SetAlpha(float a)
    {
        alpha = a;
        Color c = body.color;
        c.a = a;
        body.color = c;
        if (eyes != null) eyes.intensity = raised ? 2.2f * a : 0.9f * a;
    }

    /// <summary>그을음이 안쪽으로 모여 형체가 된다.</summary>
    public IEnumerator Materialize(float time)
    {
        Vector2 center = (Vector2)transform.position + new Vector2(0f, Act1Art.GaramHeight * 0.5f);
        for (int i = 0; i < 18; i++)
        {
            Vector2 from = center + Random.insideUnitCircle.normalized * Random.Range(1.5f, 2.5f);
            Act1Puff.Spawn(from, Act1Art.Soft, new Color(0.04f, 0.04f, 0.06f, 0.9f), (center - from) / time,
                0f, time, 0.8f, 0.3f, body.sortingLayerID, body.sortingOrder + 1);
        }
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            SetAlpha(Mathf.SmoothStep(0f, 1f, t / time));
            yield return null;
        }
        SetAlpha(1f);
    }

    public IEnumerator WalkTo(float targetX, float time)
    {
        float from = transform.position.x;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float x = Mathf.Lerp(from, targetX, Mathf.SmoothStep(0f, 1f, t / time));
            transform.position = new Vector3(x, transform.position.y, 0f);
            if (run.Length > 0) body.sprite = run[(int)(Time.time * 8f) % run.Length];
            yield return null;
        }
        transform.position = new Vector3(targetX, transform.position.y, 0f);
        if (!raised) body.sprite = idle;
    }

    public void Raise()
    {
        raised = true;
        Act1Art.SetSprite(body, raise, Act1Art.GaramHeight);
        Act1Art.AnchorFeet(body);
        SetAlpha(alpha);
    }

    public void Lower()
    {
        raised = false;
        Act1Art.SetSprite(body, idle, Act1Art.GaramHeight);
        Act1Art.AnchorFeet(body);
        SetAlpha(alpha);
    }

    /// <summary>보주 빛에 밀려난다 (왼쪽으로).</summary>
    public IEnumerator KnockBack(float distance, float time)
    {
        float from = transform.position.x;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float u = 1f - Mathf.Pow(1f - t / time, 3f);
            transform.position = new Vector3(from - distance * u, transform.position.y, 0f);
            yield return null;
        }
    }

    /// <summary>그을음으로 흩어지며 뒤로 물러난다.</summary>
    public IEnumerator Dissolve(float time, float retreat)
    {
        float from = transform.position.x;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float u = t / time;
            transform.position = new Vector3(from - retreat * u, transform.position.y, 0f);
            SetAlpha(1f - u);
            if (Random.value < 0.6f)
            {
                Vector2 at = (Vector2)transform.position + new Vector2(Random.Range(-0.5f, 0.5f), Random.Range(0.2f, Act1Art.GaramHeight));
                Act1Puff.Spawn(at, Act1Art.Soft, new Color(0.04f, 0.04f, 0.06f, 0.8f),
                    new Vector2(Random.Range(-1.5f, 0.5f), Random.Range(0.3f, 1.5f)), 0.4f, 1.2f, 0.6f, 0.15f,
                    body.sortingLayerID, body.sortingOrder + 1);
            }
            yield return null;
        }
        Destroy(gameObject);
    }
}

/// <summary>아직 진짜 보주가 아닌 흐릿한 보주. 플레이어 어깨 뒤에 떠 있다가 막다른 곳에서 빛을 터뜨린다.</summary>
public class Act1DimOrb : MonoBehaviour
{
    private const float Size = 0.55f;

    private Player player;
    private SpriteRenderer body;
    private Light2D glow;
    private Vector2 pos;
    private Vector2 velocity;
    private bool manual;
    private float alpha, alphaTarget;
    private float flare;

    public Vector2 Position => pos;

    public static Act1DimOrb Create(Transform parent, Player player, int layer, int order)
    {
        GameObject go = new GameObject("Act1_DimOrb");
        go.transform.SetParent(parent, false);

        Act1DimOrb o = go.AddComponent<Act1DimOrb>();
        o.player = player;
        o.body = Act1Art.NewSprite("Body", go.transform, Act1Art.Orb, Size, layer, order);
        o.glow = Act1Art.AddLight(go, new Color(0.6f, 0.78f, 1f), 0f, 2.6f);
        o.pos = o.Target();
        go.transform.position = o.pos;
        return o;
    }

    private Vector2 Target()
    {
        if (player == null) return pos;
        Vector2 p = player.transform.position;
        return p + new Vector2(player.isFacingRight ? -0.9f : 0.9f, 1.8f);
    }

    public void SetVisible(bool visible, bool instant)
    {
        alphaTarget = visible ? 0.55f : 0f;
        if (instant) alpha = alphaTarget;
        Apply();
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (!manual) pos = Vector2.SmoothDamp(pos, Target(), ref velocity, 0.3f, 30f, dt);
        transform.position = new Vector3(pos.x, pos.y + Mathf.Sin(Time.time * 2.2f) * 0.08f, 0f);

        alpha = Mathf.MoveTowards(alpha, alphaTarget, dt * 0.8f);
        flare = Mathf.MoveTowards(flare, 0f, dt * 6f);
        Apply();
    }

    private void Apply()
    {
        Color c = body.color;
        c.a = alpha;
        body.color = c;
        glow.intensity = alpha * 0.7f + flare;
        glow.pointLightOuterRadius = 2.6f + flare * 1.6f;
    }

    /// <summary>빛을 터뜨린다.</summary>
    public void Flare()
    {
        flare = 8f;
        alphaTarget = 1f;
        alpha = 1f;
        Apply();
    }

    public IEnumerator HoverTo(Vector2 to, float time)
    {
        manual = true;
        Vector2 from = pos;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            pos = Vector2.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / time));
            yield return null;
        }
        pos = to;
    }

    /// <summary>진짜 보주가 나타나면 녹아 사라진다.</summary>
    public IEnumerator Vanish(float time)
    {
        flare = 2.5f;
        alphaTarget = 0f;
        for (float t = 0f; t < time; t += Time.deltaTime) yield return null;
        Destroy(gameObject);
    }
}

/// <summary>꽃잎·물방울·그을음처럼 잠깐 날리다 사라지는 입자 하나.</summary>
public class Act1Puff : MonoBehaviour
{
    private SpriteRenderer sr;
    private Vector2 velocity;
    private float gravity;
    private float life, age;
    private float size0, size1;
    private float alpha0;
    private float spin;

    public static void Spawn(Vector2 pos, Sprite sprite, Color color, Vector2 velocity, float gravity,
        float life, float sizeStart, float sizeEnd, int layer, int order)
    {
        GameObject go = new GameObject("Act1_Puff");
        go.transform.position = pos;
        Act1Puff p = go.AddComponent<Act1Puff>();
        p.sr = go.AddComponent<SpriteRenderer>();
        p.sr.sprite = sprite;
        p.sr.color = color;
        p.sr.sortingLayerID = layer;
        p.sr.sortingOrder = order;
        p.velocity = velocity;
        p.gravity = gravity;
        p.life = Mathf.Max(0.05f, life);
        p.size0 = sizeStart;
        p.size1 = sizeEnd;
        p.alpha0 = color.a;
        p.spin = Random.Range(-240f, 240f);
        p.Apply(0f);
    }

    /// <summary>한 점에서 사방으로 터진다. gravity가 음수면 아래로 떨어진다.</summary>
    public static void Burst(Vector2 center, Sprite sprite, Color color, int count, float speed, float gravity,
        float life, float size, int layer, int order)
    {
        for (int i = 0; i < count; i++)
        {
            Vector2 dir = Random.insideUnitCircle.normalized;
            if (dir.y < 0f) dir.y *= 0.4f;
            Spawn(center, sprite, color, dir * speed * Random.Range(0.5f, 1f), gravity,
                life * Random.Range(0.7f, 1.1f), size, size * 0.6f, layer, order);
        }
    }

    /// <summary>빛 고리가 퍼진다.</summary>
    public static void Ring(Vector2 center, int layer, int order)
    {
        Spawn(center, Act1Art.Ring, new Color(0.85f, 0.93f, 1f, 0.9f), Vector2.zero, 0f, 0.6f, 0.5f, 14f, layer, order);
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        age += dt;
        velocity.y += gravity * dt;
        transform.position += (Vector3)(velocity * dt);
        transform.Rotate(0f, 0f, spin * dt);
        Apply(age / life);
        if (age >= life) Destroy(gameObject);
    }

    private void Apply(float u)
    {
        float s = Mathf.Lerp(size0, size1, u);
        float baseSize = sr.sprite != null ? Mathf.Max(sr.sprite.bounds.size.x, 0.01f) : 1f;
        float k = s / baseSize;
        transform.localScale = new Vector3(k, k, 1f);
        Color c = sr.color;
        c.a = alpha0 * (1f - u * u);
        sr.color = c;
    }
}
