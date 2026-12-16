using System.IO;
using UnityEditor;
using UnityEngine;

// Creates the base golem prefab and applies Shinmok art through a separate menu.
public static class GolemBossSetup
{
    public const string PrefabPath = "Assets/Prefabs/Bosses/Boss_Golem.prefab";
    public const string ShinmokPrefabPath = "Assets/Prefabs/Bosses/Shinmok/Boss_Shinmok.prefab";
    public const string PlaceholderPath = "Assets/Prefabs/Bosses/GolemPlaceholder.asset";

    [MenuItem("Project Lx/Boss/Apply Root Slams to Shinmok Prefab")]
    public static void ApplyShinmokRootSlams()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        AssetDatabase.Refresh();
        if (AssetDatabase.LoadAssetAtPath<GameObject>(ShinmokPrefabPath) == null)
            throw new System.InvalidOperationException("Shinmok prefab is missing: " + ShinmokPrefabPath);
        GameObject root = PrefabUtility.LoadPrefabContents(ShinmokPrefabPath);
        try
        {
            var controller = root.GetComponent<GolemBossController>();
            if (controller == null)
                throw new System.InvalidOperationException("Shinmok prefab is missing GolemBossController.");
            Sprite slamRoot = ImportShinmokSprite("char_shinmok_root_slam", 100f, new Vector2(0.5f, 0.5f));
            Sprite crushRoot = ImportShinmokSprite("char_shinmok_root_crush", 100f, new Vector2(0.5f, 0.5f));
            var attacks = new SerializedObject(controller);
            attacks.FindProperty("slamRootSprite").objectReferenceValue = slamRoot;
            attacks.FindProperty("crushRootSprite").objectReferenceValue = crushRoot;
            attacks.ApplyModifiedPropertiesWithoutUndo();
            Selection.activeObject = PrefabUtility.SaveAsPrefabAsset(root, ShinmokPrefabPath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Shinmok] Root slam sprites applied.");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    [MenuItem("Project Lx/Boss/Apply Falling Branch to Shinmok Prefab")]
    public static void ApplyShinmokFallingBranch()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        AssetDatabase.Refresh();
        if (AssetDatabase.LoadAssetAtPath<GameObject>(ShinmokPrefabPath) == null)
            throw new System.InvalidOperationException("Shinmok prefab is missing: " + ShinmokPrefabPath);

        GameObject root = PrefabUtility.LoadPrefabContents(ShinmokPrefabPath);
        try
        {
            var controller = root.GetComponent<GolemBossController>();
            if (controller == null)
                throw new System.InvalidOperationException("Shinmok prefab is missing GolemBossController.");

            Sprite branch = ImportShinmokSprite("char_shinmok_falling_branch_pointed", 100f, new Vector2(0.5f, 0.5f));
            var attacks = new SerializedObject(controller);
            attacks.FindProperty("rockSprite").objectReferenceValue = branch;
            SetSpriteArray(attacks.FindProperty("rockSprites"), branch);
            attacks.ApplyModifiedPropertiesWithoutUndo();
            Selection.activeObject = PrefabUtility.SaveAsPrefabAsset(root, ShinmokPrefabPath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Shinmok] Falling branch applied: " + ShinmokPrefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    [MenuItem("Project Lx/Boss/Apply Shinmok Art to Shinmok Prefab")]
    public static void ApplyShinmokArt()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        AssetDatabase.Refresh();
        if (AssetDatabase.LoadAssetAtPath<GameObject>(ShinmokPrefabPath) == null)
            throw new System.InvalidOperationException("Shinmok prefab is missing: " + ShinmokPrefabPath);

        GameObject root = PrefabUtility.LoadPrefabContents(ShinmokPrefabPath);
        try
        {
            var visual = root.GetComponent<GolemBossVisual>();
            var renderer = root.GetComponent<SpriteRenderer>();
            var collider = root.GetComponent<CapsuleCollider2D>();
            var controller = root.GetComponent<GolemBossController>();
            if (visual == null || renderer == null || collider == null || controller == null)
                throw new System.InvalidOperationException("Golem prefab is missing a required component.");

            // Match the full body canvas to the existing collider height and foot position.
            float pixelsPerUnit = 3020f / collider.size.y;
            Vector2 bodyPivot = new Vector2(0.5f, 0.5f - collider.offset.y / collider.size.y);
            Sprite body = ImportShinmokSprite("char_shinmok_body", pixelsPerUnit, bodyPivot);
            Sprite leftArm = ImportShinmokSprite("char_shinmok_arm_left", pixelsPerUnit, new Vector2(0.90f, 0.45f));
            Sprite rightArm = ImportShinmokSprite("char_shinmok_arm_right", pixelsPerUnit, new Vector2(0.10f, 0.43f));

            var art = new SerializedObject(visual);
            SetSpriteArray(art.FindProperty("idleSprites"), body);
            art.FindProperty("summonSprites").arraySize = 0;
            art.FindProperty("phaseChangeSprites").arraySize = 0;
            art.FindProperty("leftArmSprite").objectReferenceValue = leftArm;
            art.FindProperty("rightArmSprite").objectReferenceValue = rightArm;
            art.FindProperty("leftArmPosition").vector2Value = collider.offset + new Vector2(-1.25f, 0.35f);
            art.FindProperty("rightArmPosition").vector2Value = collider.offset + new Vector2(1.25f, 0.35f);
            art.FindProperty("armScale").floatValue = 1f;
            // Shoulder anchors stay attached while the arms rotate around their imported pivots.
            Vector2 shoulderOffset = new Vector2(body.bounds.size.x * 0.18f, body.bounds.size.y * 0.20f);
            art.FindProperty("leftArmAnchor").objectReferenceValue = GetShoulder(root.transform,
                "Shinmok Left Shoulder", collider.offset + new Vector2(-shoulderOffset.x, shoulderOffset.y));
            art.FindProperty("rightArmAnchor").objectReferenceValue = GetShoulder(root.transform,
                "Shinmok Right Shoulder", collider.offset + shoulderOffset);
            art.FindProperty("armPrepareLift").floatValue = 0f;
            art.FindProperty("armStrikeDrop").floatValue = 0f;
            art.FindProperty("armPrepareRotation").floatValue = 35f;
            art.FindProperty("armStrikeRotation").floatValue = 12f;
            art.ApplyModifiedPropertiesWithoutUndo();

            var attacks = new SerializedObject(controller);
            foreach (string pattern in new[] { "slam", "crush", "rockfall" })
            {
                SerializedProperty motion = attacks.FindProperty(pattern).FindPropertyRelative("motion");
                foreach (string pose in new[] { "prepare", "strike", "recovery" })
                    motion.FindPropertyRelative(pose).arraySize = 0;
            }
            attacks.ApplyModifiedPropertiesWithoutUndo();

            var animation = root.GetComponent<EnemyAnimation>();
            if (animation != null)
            {
                var frames = new SerializedObject(animation);
                foreach (string field in new[] { "idleSprites", "walkSprites", "shootSprites", "dashSprites", "deathSprites" })
                    frames.FindProperty(field).arraySize = 0;
                frames.FindProperty("prepareSprite").objectReferenceValue = null;
                frames.FindProperty("hitSprite").objectReferenceValue = null;
                frames.ApplyModifiedPropertiesWithoutUndo();
            }

            renderer.sprite = body;
            renderer.drawMode = SpriteDrawMode.Simple;
            renderer.color = Color.white;
            renderer.flipX = false;
            Selection.activeObject = PrefabUtility.SaveAsPrefabAsset(root, ShinmokPrefabPath);
            AssetDatabase.SaveAssets();
            Debug.Log("[GolemBoss] Shinmok body and arms applied. Check arm alignment in Play Mode.");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    private static Sprite ImportShinmokSprite(string name, float pixelsPerUnit, Vector2 pivot)
    {
        string path = "Assets/Sprites/Bosses/Shinmok/" + name + ".png";
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
            throw new System.InvalidOperationException("Shinmok image is missing: " + path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = pixelsPerUnit;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.maxTextureSize = 4096;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)SpriteAlignment.Custom;
        settings.spritePivot = pivot;
        settings.spriteMeshType = SpriteMeshType.FullRect;
        importer.SetTextureSettings(settings);
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path)
            ?? throw new System.InvalidOperationException("Failed to import Shinmok sprite: " + path);
    }

    private static Transform GetShoulder(Transform root, string name, Vector2 position)
    {
        Transform shoulder = root.Find(name);
        if (shoulder != null) return shoulder;
        shoulder = new GameObject(name).transform;
        shoulder.SetParent(root, false);
        shoulder.localPosition = position;
        return shoulder;
    }

    private static void SetSpriteArray(SerializedProperty property, Sprite sprite)
    {
        property.arraySize = 1;
        property.GetArrayElementAtIndex(0).objectReferenceValue = sprite;
    }

    [MenuItem("Project Lx/Boss/Create Golem Prefab")]
    public static void Create()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (existing != null) { Selection.activeObject = existing; return; }
        Directory.CreateDirectory("Assets/Prefabs/Bosses");
        AssetDatabase.Refresh();
        Sprite placeholder = LoadPlaceholder();
        var root = new GameObject("Boss_Golem");
        root.layer = LayerMask.NameToLayer("Enemy");
        root.tag = "Enemy";
        try
        {
            var renderer = root.AddComponent<SpriteRenderer>();
            renderer.sprite = placeholder;
            renderer.drawMode = SpriteDrawMode.Sliced;
            renderer.size = new Vector2(2.6f, 3.6f);
            renderer.color = new Color(0.48f, 0.53f, 0.58f);
            renderer.sortingLayerName = "Enemy";
            var body = root.AddComponent<Rigidbody2D>();
            body.gravityScale = 5f;
            body.constraints = RigidbodyConstraints2D.FreezePositionX | RigidbodyConstraints2D.FreezeRotation;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            var collider = root.AddComponent<CapsuleCollider2D>();
            collider.size = new Vector2(2.6f, 3.6f);
            collider.excludeLayers = 1 << LayerMask.NameToLayer("Player");
            root.AddComponent<EnemyStats>();
            root.AddComponent<Enemy>();
            var health = root.AddComponent<EnemyHealth>();
            root.AddComponent<EnemyAnimation>();
            root.AddComponent<GolemBossVisual>();
            var boss = root.AddComponent<GolemBossController>();
            var hp = new SerializedObject(health);
            hp.FindProperty("maxHp").floatValue = 300f;
            hp.FindProperty("energyReward").floatValue = 100f;
            hp.FindProperty("damagePopupOffset").vector3Value = new Vector3(0f, 2.3f, 0f);
            hp.FindProperty("hitBlinkCount").intValue = 1;
            var slime = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemies/Enemy_Slime.prefab");
            if (slime != null)
            {
                var source = new SerializedObject(slime.GetComponent<EnemyHealth>());
                hp.FindProperty("damagePopupPrefab").objectReferenceValue = source.FindProperty("damagePopupPrefab").objectReferenceValue;
                hp.FindProperty("hitEffectPrefab").objectReferenceValue = source.FindProperty("hitEffectPrefab").objectReferenceValue;
                var setup = new SerializedObject(boss);
                var prefabs = setup.FindProperty("minionPrefabs");
                prefabs.arraySize = 1;
                prefabs.GetArrayElementAtIndex(0).objectReferenceValue = slime;
                setup.ApplyModifiedPropertiesWithoutUndo();
            }
            hp.ApplyModifiedPropertiesWithoutUndo();
            Selection.activeObject = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            AssetDatabase.SaveAssets();
            Debug.Log("[GolemBoss] Prefab ready: " + PrefabPath);
        }
        finally { Object.DestroyImmediate(root); }
    }

    private static Sprite LoadPlaceholder()
    {
        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(PlaceholderPath))
            if (asset is Sprite sprite) return sprite;
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        texture.name = "Golem White Primitive";
        texture.filterMode = FilterMode.Point;
        texture.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
        texture.Apply();
        AssetDatabase.CreateAsset(texture, PlaceholderPath);
        var result = Sprite.Create(texture, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 2f, 0, SpriteMeshType.FullRect);
        result.name = "Golem Placeholder";
        AssetDatabase.AddObjectToAsset(result, texture);
        AssetDatabase.SaveAssets();
        return result;
    }
}
