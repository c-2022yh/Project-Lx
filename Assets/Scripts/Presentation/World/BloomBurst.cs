using System.Collections;
using UnityEngine;

/// <summary>
/// 빛이 터지는 연출 한 번 (연꽃이 필 때, 단서를 관찰할 때 등).
///   번쩍 빛 → 퍼지는 고리 → 휘감아 도는 빛줄기 3개 → 튀는 빛가루. 0.9초 뒤 스스로 사라진다.
/// 그림 파일 없이 코드로 그린다. BloomBurst.Play(자리, 색, 크기)로 부른다.
/// </summary>
public class BloomBurst : MonoBehaviour
{
    private const float Duration = 0.9f;
    private const int ArcPoints = 40;

    private static Material additive;
    private static Sprite dot, ring;

    private Color color;
    private float size;
    private SpriteRenderer flash, halo;
    private LineRenderer[] arcs;
    private float[] arcStart, arcSpin, arcTilt;

    public static void Play(Vector3 position, Color color, float size, string sortingLayer = "Effects", int order = 20)
    {
        var go = new GameObject("빛 터짐");
        go.transform.position = position;
        var b = go.AddComponent<BloomBurst>();
        b.color = color;
        b.size = size;
        b.Build(sortingLayer, order);
    }

    private void Build(string layer, int order)
    {
        if (additive == null)
        {
            Shader sh = Shader.Find("ProjectLx/Mood Additive Sprite");
            additive = new Material(sh != null ? sh : Shader.Find("Sprites/Default"));
        }
        if (dot == null) dot = MakeSprite(128, (d) => Mathf.Pow(Mathf.Clamp01(1f - d), 2f));
        if (ring == null) ring = MakeSprite(256, (d) => Mathf.Exp(-Mathf.Pow((d - 0.86f) / 0.05f, 2f)));

        flash = MakeRenderer("번쩍", dot, layer, order + 2);
        halo = MakeRenderer("고리", ring, layer, order + 1);

        arcs = new LineRenderer[3];
        arcStart = new float[3];
        arcSpin = new float[3];
        arcTilt = new float[3];
        for (int i = 0; i < arcs.Length; i++)
        {
            var go = new GameObject("빛줄기");
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.positionCount = ArcPoints;
            lr.sharedMaterial = additive;
            lr.sortingLayerName = layer;
            lr.sortingOrder = order;
            lr.numCapVertices = 4;
            lr.widthCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.7f, 1f), new Keyframe(1f, 0.2f));
            arcs[i] = lr;
            arcStart[i] = Random.Range(0f, 360f);
            arcSpin[i] = (i % 2 == 0 ? 1f : -1f) * Random.Range(160f, 260f);
            arcTilt[i] = Random.Range(0.45f, 1f);   // 납작한 타원 → 휘감는 느낌
        }

        Sparks(layer, order + 3);
        StartCoroutine(Run());
    }

    private SpriteRenderer MakeRenderer(string name, Sprite s, string layer, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s;
        sr.sharedMaterial = additive;
        sr.sortingLayerName = layer;
        sr.sortingOrder = order;
        return sr;
    }

    private void Sparks(string layer, int order)
    {
        var go = new GameObject("빛가루");
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = 0.2f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(size * 0.8f, size * 2.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
        main.startColor = color;
        main.gravityModifier = -0.05f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 28) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = size * 0.1f;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(color, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = additive;
        r.sortingLayerName = layer;
        r.sortingOrder = order;
        ps.Play();
    }

    private IEnumerator Run()
    {
        for (float t = 0f; t < Duration; t += Time.deltaTime)
        {
            float k = t / Duration;

            // 번쩍: 금방 커졌다 사라짐
            float fk = Mathf.Clamp01(t / 0.35f);
            flash.transform.localScale = Vector3.one * size * Mathf.Lerp(0.6f, 1.6f, fk);
            flash.color = WithAlpha(Color.Lerp(Color.white, color, fk), 1f - fk);

            // 고리: 바깥으로 퍼지며 흐려짐
            float rk = 1f - (1f - k) * (1f - k);
            halo.transform.localScale = Vector3.one * size * Mathf.Lerp(0.3f, 1.4f, rk);
            halo.color = WithAlpha(color, (1f - k) * 0.9f);

            // 빛줄기: 돌면서 커지고 가늘어지며 사라짐
            for (int i = 0; i < arcs.Length; i++)
            {
                float radius = size * Mathf.Lerp(0.25f, 0.75f + i * 0.12f, rk);
                float start = arcStart[i] + arcSpin[i] * k;
                float span = Mathf.Lerp(80f, 220f, rk);
                for (int p = 0; p < ArcPoints; p++)
                {
                    float a = (start + span * p / (ArcPoints - 1)) * Mathf.Deg2Rad;
                    arcs[i].SetPosition(p, new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius * arcTilt[i], 0f));
                }
                arcs[i].widthMultiplier = size * 0.06f * (1f - k * 0.7f);
                Color c = Color.Lerp(Color.white, color, k);
                arcs[i].startColor = WithAlpha(c, 0f);
                arcs[i].endColor = WithAlpha(c, 1f - k);
            }
            yield return null;
        }
        Destroy(gameObject, 1f);   // 빛가루가 다 떨어질 때까지
        flash.enabled = halo.enabled = false;
        foreach (var lr in arcs) lr.enabled = false;
    }

    private static Color WithAlpha(Color c, float a) { c.a = a; return c; }

    private static Sprite MakeSprite(int n, System.Func<float, float> alphaByDistance)
    {
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[n * n];
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
            px[y * n + x] = new Color(1f, 1f, 1f, alphaByDistance(Mathf.Sqrt(dx * dx + dy * dy)));
        }
        tex.SetPixels(px);
        tex.Apply();
        return UnityEngine.Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
    }
}
