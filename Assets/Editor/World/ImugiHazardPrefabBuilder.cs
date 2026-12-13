using UnityEditor;
using UnityEngine;

/// <summary>
/// 이무기 구역 장애물 프리팹을 만든다. 메뉴 [Project Lx/Story/이무기 장애물 프리팹 만들기]
///   Imugi_WaterBomb        물폭탄 (가시 대신)
///   Imugi_SerpentHead      뱀 머리 (혼자, 감지 칸 포함)
///   Imugi_SerpentHead_x3   뱀 머리 3개 묶음 (오른쪽으로 4칸씩, 차례로 솟음)
/// 임시 그림: Assets/Sprites/Story/Objects/Obj_Imugi_WaterBomb_A.png, Obj_Imugi_SerpentHead_A.png
///   (같은 이름으로 그림을 바꿔 끼우면 FitToCells가 칸 크기를 유지한다)
/// 물결·물보라 그림은 Assets/Sprites/Story/Generated/Imugi/ 에 만든다.
/// </summary>
public static class ImugiHazardPrefabBuilder
{
    public const string PrefabDir = "Assets/Prefabs/Story/";
    public const string BombPath = PrefabDir + "Imugi_WaterBomb.prefab";
    public const string HeadPath = PrefabDir + "Imugi_SerpentHead.prefab";
    public const string ChainPath = PrefabDir + "Imugi_SerpentHead_x3.prefab";
    public const float ChainSpacing = 4f;

    private const string ObjDir = "Assets/Sprites/Story/Objects/";
    private const string FxDir = "Assets/Sprites/Story/Generated/Imugi/";
    private const float Rise = 4f;

    [MenuItem("Project Lx/Story/이무기 장애물 프리팹 만들기")]
    public static void BuildAll()
    {
        Sprite bomb = EnsureObjectArt("Obj_Imugi_WaterBomb_A", 128, 128, PaintBomb);
        Sprite head = EnsureObjectArt("Obj_Imugi_SerpentHead_A", 96, 384, PaintHead);
        Sprite ring = EnsureFx("Fx_Imugi_Ripple", 128, 64, PaintRing);
        Sprite splash = EnsureFx("Fx_Imugi_Splash", 128, 128, PaintSplash);

        BuildBomb(bomb, splash);
        // 뱀 머리는 이미 있으면 그대로 둔다 (새로 저장하면 씬에 놓인 것들과 연결이 끊길 수 있음)
        if (AssetDatabase.LoadAssetAtPath<GameObject>(HeadPath) == null) BuildHead(head, ring, true, HeadPath);
        if (AssetDatabase.LoadAssetAtPath<GameObject>(ChainPath) == null) BuildChain(head, ring);
        AssetDatabase.SaveAssets();
        Debug.Log("[ImugiHazard] 프리팹 3개를 만들었어요: " + PrefabDir);
    }

    // ───────────── 프리팹 ─────────────

    /// <summary>
    /// 물폭탄 ("다가가면 부풀다 터짐"). 프리팹이 이미 있으면 그 안을 고쳐 저장한다
    /// (맨 위 물체는 그대로라 씬에 놓인 물폭탄들이 끊기지 않고 바뀐다).
    /// </summary>
    private static void BuildBomb(Sprite art, Sprite splash)
    {
        Sprite circle = EnsureFx("Fx_Imugi_BurstRing", 128, 128, PaintCircleRing);
        bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(BombPath) != null;
        GameObject root = exists ? PrefabUtility.LoadPrefabContents(BombPath) : new GameObject("Imugi_WaterBomb");
        for (int i = root.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(root.transform.GetChild(i).gameObject);

        var col = root.GetComponent<CircleCollider2D>(); if (col == null) col = root.AddComponent<CircleCollider2D>();
        var wb = root.GetComponent<WaterBomb>(); if (wb == null) wb = root.AddComponent<WaterBomb>();
        col.isTrigger = true; col.radius = wb.triggerRadius;

        var body = new GameObject("Body");                              // 부풀 때 가운데를 중심으로 커지게 빈 물체
        body.transform.SetParent(root.transform, false);
        var artGo = new GameObject("Art");
        artGo.transform.SetParent(body.transform, false);
        artGo.transform.localPosition = new Vector3(0f, -0.5f, 0f);    // 그림 기준점 = 아래 가운데 → 칸 바닥
        var sr = artGo.AddComponent<SpriteRenderer>();
        sr.sprite = art; sr.sortingLayerName = "Enemy"; sr.sortingOrder = 5;
        var fit = artGo.AddComponent<FitToCells>(); fit.height = 1f;
        Fit(sr, 1f);

        var ringGo = new GameObject("Ring");                            // 터질 범위 (부풀 때만 보임)
        ringGo.transform.SetParent(root.transform, false);
        var rsr = ringGo.AddComponent<SpriteRenderer>();
        rsr.sprite = circle; rsr.sortingLayerName = "Effects"; rsr.sortingOrder = 3; rsr.color = new Color(1f, 0.45f, 0.35f, 0.5f);
        rsr.enabled = false;

        var sp = new GameObject("Splash");
        sp.transform.SetParent(root.transform, false);
        var ssr = sp.AddComponent<SpriteRenderer>();
        ssr.sprite = splash; ssr.sortingLayerName = "Effects"; ssr.sortingOrder = 5; ssr.color = new Color(0.75f, 0.92f, 1f, 1f);
        ssr.enabled = false;

        var hurt = new GameObject("Hurtbox");                           // 플레이어 공격을 받는 칸
        hurt.transform.SetParent(root.transform, false);
        hurt.layer = LayerMask.NameToLayer("Enemy") >= 0 ? LayerMask.NameToLayer("Enemy") : 0;
        var hc = hurt.AddComponent<CircleCollider2D>();
        hc.isTrigger = true; hc.radius = 0.5f;
        hurt.AddComponent<WaterBombHurtbox>().bomb = wb;

        wb.body = body.transform; wb.bodyRenderer = sr; wb.ring = rsr; wb.splash = ssr;
        if (exists) { PrefabUtility.SaveAsPrefabAsset(root, BombPath); PrefabUtility.UnloadPrefabContents(root); }
        else Save(root, BombPath);
    }

    private static GameObject BuildHead(Sprite art, Sprite ring, bool ownSensor, string path)
    {
        GameObject root = MakeHead(art, ring, ownSensor);
        return Save(root, path);
    }

    private static GameObject MakeHead(Sprite art, Sprite ring, bool ownSensor)
    {
        var root = new GameObject("Imugi_SerpentHead");
        var head = root.AddComponent<SerpentHead>();
        head.riseHeight = Rise;

        var body = new GameObject("Body");
        body.transform.SetParent(root.transform, false);
        var box = body.AddComponent<BoxCollider2D>();
        box.isTrigger = true; box.size = new Vector2(0.8f, Rise - 0.3f); box.offset = new Vector2(0f, (Rise - 0.3f) * 0.5f);
        var hit = body.AddComponent<HazardTouch>();

        var artGo = new GameObject("Art");
        artGo.transform.SetParent(body.transform, false);
        var sr = artGo.AddComponent<SpriteRenderer>();
        sr.sprite = art; sr.sortingLayerName = "Ground"; sr.sortingOrder = -1;   // 땅 그림 뒤 → 땅 속에서 솟아 나오는 것처럼
        var fit = artGo.AddComponent<FitToCells>(); fit.height = Rise;
        Fit(sr, Rise);

        var warn = new GameObject("Warn");
        warn.transform.SetParent(root.transform, false);
        warn.transform.localPosition = new Vector3(0f, 0.1f, 0f);
        var wsr = warn.AddComponent<SpriteRenderer>();
        wsr.sprite = ring; wsr.sortingLayerName = "Effects"; wsr.sortingOrder = 4; wsr.color = new Color(0.8f, 0.95f, 1f, 1f);
        wsr.enabled = false;

        head.body = body.transform; head.hit = hit; head.warn = wsr;

        if (ownSensor)
        {
            var sense = new GameObject("Sense");
            sense.transform.SetParent(root.transform, false);
            var sb = sense.AddComponent<BoxCollider2D>();
            sb.isTrigger = true; sb.size = new Vector2(8f, Rise + 2f); sb.offset = new Vector2(0f, (Rise + 2f) * 0.5f);
            head.sensor = sense.AddComponent<PlayerSensor2D>();
        }
        return root;
    }

    private static void BuildChain(Sprite art, Sprite ring)
    {
        var root = new GameObject("Imugi_SerpentHead_x3");
        var chain = root.AddComponent<SerpentHeadChain>();
        chain.heads = new SerpentHead[3];
        for (int i = 0; i < 3; i++)
        {
            GameObject h = MakeHead(art, ring, false);
            h.name = "Head_" + (i + 1);
            h.transform.SetParent(root.transform, false);
            h.transform.localPosition = new Vector3(i * ChainSpacing, 0f, 0f);
            chain.heads[i] = h.GetComponent<SerpentHead>();
        }
        var sense = new GameObject("Sense");
        sense.transform.SetParent(root.transform, false);
        var sb = sense.AddComponent<BoxCollider2D>();
        float w = ChainSpacing * 2f + 8f;
        sb.isTrigger = true; sb.size = new Vector2(w, Rise + 2f); sb.offset = new Vector2(ChainSpacing, (Rise + 2f) * 0.5f);
        chain.sensor = sense.AddComponent<PlayerSensor2D>();
        Save(root, ChainPath);
    }

    private static void Fit(SpriteRenderer sr, float h)
    {
        if (sr.sprite == null) return;
        float k = h / Mathf.Max(0.001f, sr.sprite.bounds.size.y);
        sr.transform.localScale = new Vector3(k, k, 1f);
    }

    private static GameObject Save(GameObject root, string path)
    {
        if (!AssetDatabase.IsValidFolder(PrefabDir.TrimEnd('/'))) AssetDatabase.CreateFolder("Assets/Prefabs", "Story");
        GameObject p = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return p;
    }

    // ───────────── 임시 그림 ─────────────

    private delegate Color32 Painter(float u, float v);

    private static Sprite EnsureObjectArt(string name, int w, int h, Painter paint)
    {
        string path = ObjDir + name + ".png";
        if (!System.IO.File.Exists(path)) WritePng(path, w, h, paint);
        AssetDatabase.ImportAsset(path);
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static Sprite EnsureFx(string name, int w, int h, Painter paint)
    {
        if (!AssetDatabase.IsValidFolder(FxDir.TrimEnd('/')))
        {
            if (!AssetDatabase.IsValidFolder("Assets/Sprites/Story/Generated")) AssetDatabase.CreateFolder("Assets/Sprites/Story", "Generated");
            AssetDatabase.CreateFolder("Assets/Sprites/Story/Generated", "Imugi");
        }
        string path = FxDir + name + ".png";
        if (!System.IO.File.Exists(path)) WritePng(path, w, h, paint);
        AssetDatabase.ImportAsset(path);
        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single;
        ti.spritePixelsPerUnit = 128f; ti.alphaIsTransparency = true; ti.mipmapEnabled = false;
        var s = new TextureImporterSettings(); ti.ReadTextureSettings(s); s.spriteAlignment = (int)SpriteAlignment.Center; ti.SetTextureSettings(s);
        ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static void WritePng(string path, int w, int h, Painter paint)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
            px[y * w + x] = paint((x + 0.5f) / w, (y + 0.5f) / h);
        tex.SetPixels32(px); tex.Apply();
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }

    private static Color32 Lerp(Color a, Color b, float t) => Color.Lerp(a, b, t);

    // 물방울: 아래가 조금 납작한 동그라미, 굵은 테두리, 하이라이트
    private static Color32 PaintBomb(float u, float v)
    {
        float x = (u - 0.5f) * 2f, y = (v - 0.48f) * 2.1f;
        float d = Mathf.Sqrt(x * x + y * y);
        if (d > 0.96f) return new Color32(0, 0, 0, 0);
        if (d > 0.84f) return new Color32(14, 36, 52, 255);
        float hl = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(x, y), new Vector2(-0.35f, 0.4f)) / 0.28f);
        Color c = Color.Lerp(new Color(0.20f, 0.55f, 0.78f), new Color(0.55f, 0.85f, 0.98f), Mathf.Clamp01(0.6f - y * 0.4f));
        c = Color.Lerp(c, Color.white, hl);
        return new Color(c.r, c.g, c.b, 0.92f);
    }

    // 뱀 목 + 머리 (아래 가운데가 기준점): 아래는 목, 위 1/4은 머리와 눈
    private static Color32 PaintHead(float u, float v)
    {
        float x = (u - 0.5f) * 2f;
        float neck = 0.55f + 0.1f * Mathf.Sin(v * 9f);
        bool isHead = v > 0.74f;
        float hw = isHead ? 0.92f * Mathf.Sqrt(Mathf.Clamp01(1f - Mathf.Pow((v - 0.86f) / 0.13f, 2f))) : neck;
        if (Mathf.Abs(x) > hw) return new Color32(0, 0, 0, 0);
        if (Mathf.Abs(x) > hw - 0.12f) return new Color32(10, 24, 22, 255);
        float scale = Mathf.Repeat(v * 22f + (Mathf.Abs(x) * 2f), 1f) < 0.15f ? 0.8f : 1f;
        Color c = Color.Lerp(new Color(0.12f, 0.32f, 0.30f), new Color(0.28f, 0.52f, 0.45f), 0.5f + x * 0.5f) * scale;
        if (!isHead && Mathf.Abs(x) < 0.25f) c = Color.Lerp(c, new Color(0.72f, 0.70f, 0.50f), 0.6f);   // 배 비늘
        if (isHead && Mathf.Abs(Mathf.Abs(x) - 0.42f) < 0.11f && Mathf.Abs(v - 0.88f) < 0.025f) c = new Color(1f, 0.82f, 0.25f);   // 눈
        c.a = 1f;
        return c;
    }

    private static Color32 PaintRing(float u, float v)
    {
        float x = (u - 0.5f) * 2f, y = (v - 0.5f) * 2f;
        float d = Mathf.Sqrt(x * x + y * y);
        float a = Mathf.Clamp01(1f - Mathf.Abs(d - 0.75f) / 0.16f);
        return new Color(1f, 1f, 1f, a * 0.9f);
    }

    private static Color32 PaintCircleRing(float u, float v)
    {
        float x = (u - 0.5f) * 2f, y = (v - 0.5f) * 2f;
        float d = Mathf.Sqrt(x * x + y * y);
        float edge = Mathf.Clamp01(1f - Mathf.Abs(d - 0.93f) / 0.06f);
        float fill = d < 0.93f ? 0.18f : 0f;
        return new Color(1f, 1f, 1f, Mathf.Max(edge, fill));
    }

    private static Color32 PaintSplash(float u, float v)
    {
        float x = (u - 0.5f) * 2f, y = (v - 0.5f) * 2f;
        float d = Mathf.Sqrt(x * x + y * y);
        float ang = Mathf.Atan2(y, x);
        float spike = 0.6f + 0.25f * Mathf.Abs(Mathf.Sin(ang * 5f));
        float a = d < spike ? Mathf.Clamp01((d - spike * 0.55f) / (spike * 0.45f)) : 0f;
        return new Color(1f, 1f, 1f, a);
    }
}
