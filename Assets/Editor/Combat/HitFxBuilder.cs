using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 타격 이펙트 시안 프리팹. 메뉴 [Project Lx/Combat/타격 이펙트 프리팹 만들기]
///
/// 프리팹은 부품을 붙여서 만든다 (상속·변형 없이):
///   맨 위 FxLifetime  +  그림 조각마다 SpriteRenderer + FxPop  +  파티클(불꽃·먹물·연기)
///   Assets/Prefabs/Feedback/FX_Hit_Normal · FX_Hit_Critical · FX_Hit_Kill · FX_Hit_Boss
/// 설정(Resources/HitFxSettings)에 프리팹을 넣어 주면 CombatFeedback이 적을 때릴 때 띄운다.
/// 그림: Assets/Sprites/Feedback (굵은 외곽선·단색 그림체에 맞춰 경계가 또렷한 모양)
/// 재질: Assets/Materials/Feedback
/// 이미 있는 파일은 다시 만들지 않는다. 다시 만들고 싶으면 그 파일을 지우고 메뉴를 누른다.
/// </summary>
public static class HitFxBuilder
{
    private const string MenuPath = "Project Lx/Combat/타격 이펙트 프리팹 만들기";
    private const string SpriteDir = "Assets/Sprites/Feedback";
    private const string MaterialDir = "Assets/Materials/Feedback";
    private const string PrefabDir = "Assets/Prefabs/Feedback";
    private const string SettingsPath = "Assets/Resources/HitFxSettings.asset";
    private const string Layer = "Effects";

    private static Sprite streak, ring, disc, needle, soft;
    private static Material additive, alpha, sparkMat, inkMat, smokeMat;

    [MenuItem(MenuPath)]
    public static void Build()
    {
        Folder(SpriteDir); Folder(MaterialDir); Folder(PrefabDir);

        streak = MakeSprite("Fx_Streak", 256, 64, 128, (u, v) =>
        {
            float x = (u - 0.5f) * 2f, y = (v - 0.5f) * 2f;
            float half = Mathf.Pow(Mathf.Max(0f, 1f - x * x), 0.7f);
            return Edge(half - Mathf.Abs(y), 64);
        });
        ring = MakeSprite("Fx_Ring", 128, 128, 128, (u, v) =>
        {
            float r = new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f;
            return Mathf.Min(Edge(0.97f - r, 128), Edge(r - 0.8f, 128));
        });
        disc = MakeSprite("Fx_Disc", 64, 64, 64, (u, v) => Edge(1f - new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f, 64));
        needle = MakeSprite("Fx_Needle", 64, 16, 64, (u, v) =>
        {
            float x = Mathf.Abs((u - 0.5f) * 2f), y = Mathf.Abs((v - 0.5f) * 2f);
            return Edge(1f - x - y, 16);
        });
        soft = MakeSprite("Fx_Soft", 64, 64, 64, (u, v) =>
            Mathf.Pow(Mathf.Clamp01(1f - new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f), 1.6f));

        additive = MakeMaterial("M_Fx_Additive", "ProjectLx/Mood Additive Sprite", null);
        alpha = MakeMaterial("M_Fx_Alpha", "Universal Render Pipeline/2D/Sprite-Unlit-Default", null);
        sparkMat = MakeMaterial("M_Fx_Spark", "ProjectLx/Mood Additive Sprite", needle);
        inkMat = MakeMaterial("M_Fx_Ink", "Universal Render Pipeline/2D/Sprite-Unlit-Default", disc);
        smokeMat = MakeMaterial("M_Fx_Smoke", "Universal Render Pipeline/2D/Sprite-Unlit-Default", soft);

        Color white = Color.white;
        Color gold = new Color(1f, 0.85f, 0.4f);
        Color ink0 = new Color(0.05f, 0.05f, 0.07f), ink1 = new Color(0.14f, 0.11f, 0.13f);

        var normal = MakePrefab("FX_Hit_Normal", 0.6f, root =>
        {
            Part(root, "베기 번쩍", streak, additive, white, 0f, 0f, 0.12f, new Vector2(0.6f, 0.3f), new Vector2(2.4f, 0.06f), 12);
            Part(root, "엇갈린 번쩍", streak, additive, new Color(1f, 1f, 1f, 0.8f), 90f, 0f, 0.09f, new Vector2(0.3f, 0.2f), new Vector2(1.1f, 0.04f), 12);
            Part(root, "고리", ring, additive, new Color(1f, 1f, 1f, 0.7f), 0f, 0f, 0.16f, Vector2.one * 0.3f, Vector2.one * 1.4f, 11);
            Burst(root, "불꽃", sparkMat, 7, new Vector2(9f, 15f), new Vector2(0.1f, 0.2f), new Vector2(0.25f, 0.45f), white, gold, 0f, 35f, true, 13);
            Burst(root, "먹물", inkMat, 4, new Vector2(3f, 6f), new Vector2(0.25f, 0.4f), new Vector2(0.08f, 0.18f), ink0, ink1, 1.5f, 60f, false, 10);
        });

        var critical = MakePrefab("FX_Hit_Critical", 0.8f, root =>
        {
            Part(root, "금빛 번쩍 1", streak, additive, gold, 35f, 0f, 0.14f, new Vector2(0.6f, 0.35f), new Vector2(3f, 0.07f), 12);
            Part(root, "금빛 번쩍 2", streak, additive, gold, -35f, 0.02f, 0.14f, new Vector2(0.6f, 0.35f), new Vector2(3f, 0.07f), 12);
            Part(root, "흰 심", streak, additive, white, 0f, 0f, 0.1f, new Vector2(0.4f, 0.2f), new Vector2(1.6f, 0.05f), 13);
            Part(root, "금빛 고리", ring, additive, new Color(gold.r, gold.g, gold.b, 0.9f), 0f, 0f, 0.2f, Vector2.one * 0.3f, Vector2.one * 1.9f, 11);
            Part(root, "흰 고리", ring, additive, new Color(1f, 1f, 1f, 0.7f), 0f, 0.05f, 0.15f, Vector2.one * 0.2f, Vector2.one * 1.3f, 11);
            Burst(root, "불꽃", sparkMat, 14, new Vector2(11f, 18f), new Vector2(0.12f, 0.24f), new Vector2(0.3f, 0.55f), white, gold, 0f, 40f, true, 13);
            Burst(root, "먹물", inkMat, 7, new Vector2(3f, 7f), new Vector2(0.25f, 0.45f), new Vector2(0.08f, 0.2f), ink0, ink1, 1.5f, 70f, false, 10);
        });

        var kill = MakePrefab("FX_Hit_Kill", 1.2f, root =>
        {
            Part(root, "큰 번쩍", streak, additive, white, 0f, 0f, 0.16f, new Vector2(0.8f, 0.4f), new Vector2(3.4f, 0.08f), 12);
            Part(root, "흰 고리", ring, additive, new Color(1f, 1f, 1f, 0.85f), 0f, 0f, 0.24f, Vector2.one * 0.3f, Vector2.one * 2.4f, 11);
            Part(root, "먹 고리", ring, alpha, new Color(0.08f, 0.08f, 0.1f, 0.8f), 0f, 0.04f, 0.3f, Vector2.one * 0.2f, Vector2.one * 1.8f, 10);
            Burst(root, "불꽃", sparkMat, 18, new Vector2(10f, 18f), new Vector2(0.12f, 0.26f), new Vector2(0.3f, 0.55f), white, gold, 0f, 60f, true, 13);
            Burst(root, "먹물", inkMat, 14, new Vector2(4f, 9f), new Vector2(0.3f, 0.55f), new Vector2(0.1f, 0.25f), ink0, ink1, 2f, 100f, false, 10);
            Burst(root, "그을음 연기", smokeMat, 6, new Vector2(0.5f, 1.5f), new Vector2(0.5f, 0.8f), new Vector2(0.6f, 1.1f),
                new Color(0.08f, 0.08f, 0.1f, 0.6f), new Color(0.15f, 0.13f, 0.15f, 0.5f), -0.2f, 80f, false, 9);
        });

        var boss = MakePrefab("FX_Hit_Boss", 0.7f, root =>
        {
            Part(root, "베기 번쩍", streak, additive, white, 0f, 0f, 0.13f, new Vector2(0.7f, 0.35f), new Vector2(2.8f, 0.07f), 12);
            Part(root, "고리", ring, additive, new Color(1f, 1f, 1f, 0.75f), 0f, 0f, 0.18f, Vector2.one * 0.3f, Vector2.one * 1.8f, 11);
            Burst(root, "불꽃", sparkMat, 10, new Vector2(10f, 16f), new Vector2(0.1f, 0.22f), new Vector2(0.3f, 0.5f), white, gold, 0f, 40f, true, 13);
            Burst(root, "먹물", inkMat, 5, new Vector2(3f, 6f), new Vector2(0.25f, 0.4f), new Vector2(0.08f, 0.18f), ink0, ink1, 1.5f, 60f, false, 10);
        });

        var settings = AssetDatabase.LoadAssetAtPath<HitFxSettings>(SettingsPath);
        if (settings == null)
        {
            settings = ScriptableObject.CreateInstance<HitFxSettings>();
            AssetDatabase.CreateAsset(settings, SettingsPath);
        }
        if (settings.normal == null) settings.normal = normal;
        if (settings.critical == null) settings.critical = critical;
        if (settings.kill == null) settings.kill = kill;
        if (settings.boss == null) settings.boss = boss;
        if (settings.flashMaterial == null) settings.flashMaterial = additive;
        EditorUtility.SetDirty(settings);
        AssetDatabase.SaveAssets();

        Debug.Log("[HitFxBuilder] 타격 이펙트 프리팹을 만들었어요: " + PrefabDir + "  (플레이 중 F8로 켜고 끄기)");
        Selection.activeObject = settings;
    }

    [MenuItem(MenuPath, true)]
    private static bool Validate() => !EditorApplication.isPlaying;

    // ───────────── 조립 부품 ─────────────

    private static GameObject MakePrefab(string name, float lifetime, Action<Transform> fill)
    {
        string path = PrefabDir + "/" + name + ".prefab";
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing != null) return existing;
        var go = new GameObject(name);
        go.AddComponent<FxLifetime>().seconds = lifetime;
        fill(go.transform);
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
        UnityEngine.Object.DestroyImmediate(go);
        return prefab;
    }

    private static void Part(Transform root, string name, Sprite sprite, Material mat, Color color, float angle,
        float delay, float duration, Vector2 from, Vector2 to, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root, false);
        go.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sharedMaterial = mat;
        sr.color = color;
        sr.sortingLayerName = Layer;
        sr.sortingOrder = order;
        var pop = go.AddComponent<FxPop>();
        pop.delay = delay;
        pop.duration = duration;
        pop.scaleFrom = from;
        pop.scaleTo = to;
    }

    private static void Burst(Transform root, string name, Material mat, int count, Vector2 speed, Vector2 life, Vector2 size,
        Color c0, Color c1, float gravity, float coneAngle, bool stretch, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 0.3f;
        main.loop = false;
        main.playOnAwake = true;
        main.useUnscaledTime = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
        main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
        main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
        main.startColor = new ParticleSystem.MinMaxGradient(c0, c1);
        main.gravityModifier = gravity;
        main.maxParticles = 64;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = coneAngle;
        shape.radius = 0.05f;
        shape.rotation = new Vector3(0f, 90f, 0f);   // +x(공격 방향)으로 뿜는다

        var limit = ps.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.drag = stretch ? 6f : 3f;

        var sizeLife = ps.sizeOverLifetime;
        sizeLife.enabled = true;
        sizeLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));

        var colorLife = ps.colorOverLifetime;
        colorLife.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
        colorLife.color = g;

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.renderMode = stretch ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
        if (stretch) { r.velocityScale = 0.035f; r.lengthScale = 1f; }
        r.sortingLayerName = Layer;
        r.sortingOrder = order;
    }

    // ───────────── 재료 ─────────────

    private static float Edge(float signedDistance, float pixels) => Mathf.Clamp01(signedDistance * pixels * 0.5f + 0.5f);

    private static void Folder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        Folder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    private static Sprite MakeSprite(string name, int w, int h, float ppu, Func<float, float, float> alphaAt)
    {
        string path = SpriteDir + "/" + name + ".png";
        if (!File.Exists(path))
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float a = Mathf.Clamp01(alphaAt((x + 0.5f) / w, (y + 0.5f) / h));
                px[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
            tex.SetPixels32(px);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);

            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = ppu;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.filterMode = FilterMode.Bilinear;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            var settings = new TextureImporterSettings();
            imp.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            imp.SetTextureSettings(settings);
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static Material MakeMaterial(string name, string shaderName, Sprite texture)
    {
        string path = MaterialDir + "/" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        Shader shader = Shader.Find(shaderName);
        if (shader == null) { Debug.LogError("[HitFxBuilder] 셰이더를 못 찾았어요: " + shaderName); return null; }
        mat = new Material(shader) { name = name };
        if (texture != null) mat.SetTexture("_MainTex", texture.texture);
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }
}
