using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class SeorinPrefabBuilder
{
    private const string Folder = "Assets/Prefabs/Bosses/Seorin";
    private const string PrefabPath = Folder + "/Boss_Seorin.prefab";
    private const string SourceClips = "Assets/Prefabs/Player/PlayerAnimation";
    private const string SourceSprites = "Assets/Sprites/Player";
    private const string Generated = ".codex-work/generated/masked_player";
    private const string UnlitMaterialPath = "Assets/Resources/Presentation/M_VfxSprite.mat";
    private const float UnitsPerPixel = 2.65f / 350f;

    private static string ProjectPath(string path) =>
        Path.Combine(Path.GetDirectoryName(Application.dataPath), path);

    private static readonly (string State, string Clip, string Source, string Art, int Count, bool Loop)[] Motions =
    {
        ("Idle", "Player_Idle", "Standing", "Standing", 3, true),
        ("Run", "Player_Run", "Run", "Run_Redraw", 6, true),
        ("Attack1", "Player_Attack1", "Attack", "Attack", 5, false),
        ("Attack2", "Player_Attack2", "Attack", "Attack", 3, false),
        ("Dash", "Player_Dash", "Dash", "Dash", 1, false),
        ("Cast", "Skill_Fireball", "Cast", "Cast", 2, false),
        ("Hit", "Player_Hit", "Hit", "Hit", 2, false),
        ("Death", "Player_Death", "Death", "Death", 2, false),
        ("Jump", "Player_Jump", "Jump", "Jump", 4, false),
        ("DoubleJump", "Player_DoubleJump", "DoubleJump", "DoubleJump", 4, false),
    };

    [MenuItem("Project Lx/Boss/Create Seorin Prefab")]
    public static void Create()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Exit Play Mode before creating the Seorin prefab.");

        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (existing != null)
        {
            Selection.activeObject = existing;
            return;
        }

        foreach (var motion in Motions)
        {
            if (AssetDatabase.LoadAssetAtPath<AnimationClip>(SourceClips + "/" + motion.Clip + ".anim") == null)
                throw new FileNotFoundException("Missing source clip " + motion.Clip);

            for (int i = 1; i <= motion.Count; i++)
            {
                string name = motion.State + "_" + i + ".png";
                string source = SourceSprites + "/" + motion.Source + "/" + name;
                string art = Generated + "/" + motion.Art + "/" + name;
                if (AssetImporter.GetAtPath(source) is not TextureImporter)
                    throw new FileNotFoundException("Missing player sprite " + source, source);
                if (!File.Exists(ProjectPath(art)) && !File.Exists(ProjectPath(Folder + "/Sprites/" + name)))
                    throw new FileNotFoundException("Missing Seorin sprite " + art, art);
            }
        }

        Directory.CreateDirectory(ProjectPath(Folder + "/Sprites"));
        Directory.CreateDirectory(ProjectPath(Folder + "/Animations"));
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        Sprite idle = null;
        string controllerPath = Folder + "/Seorin.controller";
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
        if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        foreach (var motion in Motions)
        {
            var frames = new Sprite[motion.Count];
            for (int i = 0; i < frames.Length; i++)
            {
                string file = motion.State + "_" + (i + 1) + ".png";
                frames[i] = ImportSprite(file, motion.Source, motion.Art);
            }

            AnimationClip clip = CreateClip(motion.State, motion.Clip, frames, motion.Loop);
            AnimatorState state = Array.Find(machine.states, child => child.state.name == motion.State).state;
            if (state == null) state = machine.AddState(motion.State);
            state.motion = clip;
            EditorUtility.SetDirty(state);
            if (motion.State == "Idle")
            {
                machine.defaultState = state;
                idle = frames[0];
            }
        }
        EditorUtility.SetDirty(machine);

        EnsureCounterAnimation(controller);
        EnsureDashReadyAnimation(controller);
        GameObject prefab = CreatePrefab(controller, idle);
        AssetDatabase.SaveAssets();
        Validate(prefab);
        Selection.activeObject = prefab;
        Debug.Log("Created " + PrefabPath, prefab);
    }

    [InitializeOnLoadMethod]
    private static void UpgradeExistingSeorinAnimator()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Folder + "/Seorin.controller");
            if (controller == null) return;
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            bool needsCounter = !HasMotion(machine, "Counter");
            bool needsDashReady = !HasMotion(machine, "DashReady");
            if (needsCounter) EnsureCounterAnimation(controller);
            if (needsDashReady) EnsureDashReadyAnimation(controller);
            if (needsCounter || needsDashReady) AssetDatabase.SaveAssets();
        };
    }

    private static bool HasMotion(AnimatorStateMachine machine, string stateName) =>
        Array.Exists(machine.states, child => child.state.name == stateName && child.state.motion != null);

    [MenuItem("Project Lx/Boss/Update Seorin Attack Animations")]
    private static void UpdateAttackAnimations()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Folder + "/Seorin.controller") ??
            throw new FileNotFoundException("Missing Seorin Animator Controller.");
        EnsureCounterAnimation(controller);
        EnsureDashReadyAnimation(controller);
        AssetDatabase.SaveAssets();
        Debug.Log("Seorin Counter and DashReady animations are connected.", controller);
    }

    private static void EnsureCounterAnimation(AnimatorController controller)
    {
        var frames = new Sprite[3];
        for (int i = 0; i < frames.Length; i++)
        {
            string path = Folder + "/Sprites/Attack1_" + (i + 1) + ".png";
            frames[i] = AssetDatabase.LoadAssetAtPath<Sprite>(path) ??
                throw new FileNotFoundException("Missing Seorin counter sprite.", path);
        }

        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        AnimatorState state = Array.Find(machine.states, child => child.state.name == "Counter").state;
        if (state == null) state = machine.AddState("Counter");
        state.motion = CreateClip("Counter", "Skill_Parry", frames, false);
        EditorUtility.SetDirty(state);
        EditorUtility.SetDirty(machine);
    }

    private static void EnsureDashReadyAnimation(AnimatorController controller)
    {
        const string stateName = "DashReady";
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        if (HasMotion(machine, stateName)) return;

        string path = Folder + "/Animations/" + stateName + ".anim";
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip == null)
        {
            var attack = AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + "/Animations/Attack1.anim");
            var frames = AnimationUtility.GetObjectReferenceCurve(attack, SpriteBinding());
            if (frames == null || frames.Length < 2)
                throw new InvalidDataException("Seorin Attack1 is missing its opening poses.");

            clip = new AnimationClip { name = stateName, frameRate = attack.frameRate };
            AnimationUtility.SetObjectReferenceCurve(clip, SpriteBinding(), new[]
            {
                frames[0],
                frames[1],
                new ObjectReferenceKeyframe { time = 0.5f, value = frames[1].value }
            });
            AssetDatabase.CreateAsset(clip, path);
        }

        AnimatorState state = Array.Find(machine.states, child => child.state.name == stateName).state;
        if (state == null) state = machine.AddState(stateName);
        state.motion = clip;
        EditorUtility.SetDirty(state);
        EditorUtility.SetDirty(machine);
    }

    [MenuItem("Project Lx/Boss/Fix Seorin Run Scale")]
    private static void FixRunScale()
    {
        var run = Array.Find(Motions, motion => motion.State == "Run");
        for (int i = 1; i <= run.Count; i++)
        {
            string path = Folder + "/Sprites/Run_" + i + ".png";
            if (AssetImporter.GetAtPath(path) is not TextureImporter importer)
                throw new FileNotFoundException("Missing Seorin run sprite " + path, path);

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            SetRunScale(settings);
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();

            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null || !Mathf.Approximately(sprite.pixelsPerUnit, settings.spritePixelsPerUnit) ||
                Vector2.Distance(sprite.pivot, Vector2.Scale(sprite.rect.size, settings.spritePivot)) > 0.05f)
                throw new InvalidDataException("Seorin run settings were not applied to " + path);
        }
        Debug.Log("Adjusted and verified the scale and foot alignment of six Seorin run sprites.");
    }

    private static void SetRunScale(TextureImporterSettings settings)
    {
        const float originalPpu = 100f;
        const float runPpu = 92f;
        const float frameHeight = 480f;
        const float footY = 61f;
        // Keep the planted foot at the same world offset as the original centered pivot.
        float pivotY = footY + (frameHeight * 0.5f - footY) * (runPpu / originalPpu);
        settings.spritePixelsPerUnit = runPpu;
        settings.spriteAlignment = (int)SpriteAlignment.Custom;
        settings.spritePivot = new Vector2(0.5f, pivotY / frameHeight);
    }

    [MenuItem("Project Lx/Boss/Apply Seorin Size and Lighting")]
    private static void ApplySizeAndLighting()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            var renderer = root.GetComponentInChildren<SpriteRenderer>();
            ConfigureBody(root, renderer);
            if (PrefabUtility.SaveAsPrefabAsset(root, PrefabPath) == null)
                throw new IOException("Could not save " + PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        var savedRenderer = prefab.GetComponentInChildren<SpriteRenderer>();
        var savedCapsule = prefab.GetComponent<CapsuleCollider2D>();
        if (AssetDatabase.GetAssetPath(savedRenderer.sharedMaterial) != UnlitMaterialPath ||
            !Mathf.Approximately(savedRenderer.transform.localScale.x, savedRenderer.sprite.pixelsPerUnit * UnitsPerPixel) ||
            !Mathf.Approximately(savedCapsule.size.y, 2.35f))
            throw new InvalidDataException("Seorin size or lighting was not saved.");
        Debug.Log("Updated and verified Seorin prefab size and unlit sprite material.", prefab);
    }

    private static void ConfigureBody(GameObject root, SpriteRenderer renderer)
    {
        Sprite idle = renderer.sprite;
        Material unlit = AssetDatabase.LoadAssetAtPath<Material>(UnlitMaterialPath) ??
            throw new FileNotFoundException("Missing boss unlit material.", UnlitMaterialPath);
        renderer.sharedMaterial = unlit;
        renderer.color = Color.white;
        renderer.transform.localScale = Vector3.one * (idle.pixelsPerUnit * UnitsPerPixel);
        renderer.transform.localPosition = Vector3.up * ((idle.pivot.y - 61f) * UnitsPerPixel);

        var capsule = root.GetComponent<CapsuleCollider2D>();
        capsule.size = new Vector2(0.98f, 2.35f);
        capsule.offset = Vector2.up * (capsule.size.y * 0.5f);
    }

    private static Sprite ImportSprite(string file, string sourceFolder, string artFolder)
    {
        string path = Folder + "/Sprites/" + file;
        if (!File.Exists(ProjectPath(path)))
            File.Copy(ProjectPath(Generated + "/" + artFolder + "/" + file), ProjectPath(path));

        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var original = (TextureImporter)AssetImporter.GetAtPath(SourceSprites + "/" + sourceFolder + "/" + file);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        var settings = new TextureImporterSettings();
        original.ReadTextureSettings(settings);
        settings.spriteMode = (int)SpriteImportMode.Single;
        settings.spriteMeshType = SpriteMeshType.FullRect;
        if (sourceFolder == "Run") SetRunScale(settings);
        importer.SetTextureSettings(settings);
        importer.SaveAndReimport();

        return AssetDatabase.LoadAssetAtPath<Sprite>(path) ??
            throw new InvalidDataException("Could not import Seorin sprite " + path);
    }

    [MenuItem("Project Lx/Boss/Prepare Seorin Aura Sprites")]
    private static void PrepareAuraSprites()
    {
        int count = 0;
        foreach (var motion in Motions)
        {
            for (int i = 1; i <= motion.Count; i++)
            {
                string path = Folder + "/Sprites/" + motion.State + "_" + i + ".png";
                if (AssetImporter.GetAtPath(path) is not TextureImporter importer)
                    throw new FileNotFoundException("Missing Seorin sprite " + path, path);
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                if (settings.spriteMeshType == SpriteMeshType.FullRect) continue;
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);
                importer.SaveAndReimport();
                count++;
            }
        }
        Debug.Log($"Prepared Seorin aura sprite meshes ({count} sprites reimported).");
    }

    private static AnimationClip CreateClip(string state, string sourceName, Sprite[] frames, bool loop)
    {
        string path = Folder + "/Animations/" + state + ".anim";
        AnimationClip existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (existing != null) return existing;

        AnimationClip source = AssetDatabase.LoadAssetAtPath<AnimationClip>(SourceClips + "/" + sourceName + ".anim");
        EditorCurveBinding sourceBinding = Array.Find(AnimationUtility.GetObjectReferenceCurveBindings(source),
            curve => curve.type == typeof(SpriteRenderer) && curve.propertyName == "m_Sprite");
        var sourceKeys = AnimationUtility.GetObjectReferenceCurve(source, sourceBinding);
        if (sourceKeys == null || sourceKeys.Length == 0)
            throw new InvalidDataException("Missing sprite curve in " + sourceName);

        var keys = new ObjectReferenceKeyframe[sourceKeys.Length];
        var frameBySource = new Dictionary<Object, Sprite>();
        for (int i = 0; i < keys.Length; i++)
        {
            Object sprite = sourceKeys[i].value;
            if (sprite == null)
                throw new InvalidDataException("Missing keyframe sprite in " + sourceName);
            if (!frameBySource.TryGetValue(sprite, out Sprite replacement))
            {
                string sourceStem = Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(sprite));
                replacement = AssetDatabase.LoadAssetAtPath<Sprite>(Folder + "/Sprites/" + sourceStem + ".png");
                if (replacement == null)
                {
                    int fallbackIndex = frameBySource.Count;
                    if (fallbackIndex >= frames.Length)
                        throw new InvalidDataException("Missing replacement for " + sourceStem + " in " + sourceName);
                    replacement = frames[fallbackIndex];
                }
                frameBySource.Add(sprite, replacement);
            }

            keys[i] = new ObjectReferenceKeyframe { time = sourceKeys[i].time, value = replacement };
        }

        var clip = new AnimationClip { name = state, frameRate = source.frameRate };
        AnimationUtility.SetObjectReferenceCurve(clip, SpriteBinding(), keys);
        var settings = AnimationUtility.GetAnimationClipSettings(source);
        settings.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        AssetDatabase.CreateAsset(clip, path);
        return clip;
    }

    private static EditorCurveBinding SpriteBinding() =>
        EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite");

    private static GameObject CreatePrefab(AnimatorController animatorController, Sprite idle)
    {
        Scene preview = EditorSceneManager.NewPreviewScene();
        try
        {
            var root = new GameObject("Boss_Seorin") { layer = LayerMask.NameToLayer("Enemy"), tag = "Enemy" };
            SceneManager.MoveGameObjectToScene(root, preview);
            root.SetActive(false);

            var visual = new GameObject("Visual") { layer = root.layer };
            visual.transform.SetParent(root.transform, false);
            var renderer = visual.AddComponent<SpriteRenderer>();
            renderer.sprite = idle;
            renderer.sortingLayerName = "Enemy";
            var animator = visual.AddComponent<Animator>();
            animator.runtimeAnimatorController = animatorController;

            var controller = new SerializedObject(root.AddComponent<MaskedDuelistBossController>());
            controller.FindProperty("animator").objectReferenceValue = animator;
            controller.FindProperty("spriteRenderer").objectReferenceValue = renderer;
            controller.FindProperty("playerLayers").intValue = LayerMask.GetMask("Player");
            controller.FindProperty("solidLayers").intValue = LayerMask.GetMask("Ground", "GroundCover");
            controller.FindProperty("dashDamage").FindPropertyRelative("canBeParried").boolValue = true;
            controller.ApplyModifiedPropertiesWithoutUndo();

            var body = root.GetComponent<Rigidbody2D>();
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.constraints = RigidbodyConstraints2D.FreezeRotation;
            ConfigureBody(root, renderer);

            var marker = new SerializedObject(root.AddComponent<BossMarker>());
            marker.FindProperty("bossName").stringValue = "서린";
            marker.ApplyModifiedPropertiesWithoutUndo();
            root.GetComponent<EnemyHealth>().ConfigureSpawnHealth(300f, 100f);
            root.GetComponent<EnemyStats>().Offense.physicalAttack = 12f;
            root.SetActive(true);
            return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath) ??
                throw new IOException("Could not save " + PrefabPath);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(preview);
        }
    }

    private static void Validate(GameObject prefab)
    {
        var animator = prefab.GetComponentInChildren<Animator>();
        var controller = (AnimatorController)animator.runtimeAnimatorController;
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        if (prefab.GetComponent<MaskedDuelistBossController>() == null || machine.defaultState.name != "Idle")
            throw new InvalidDataException("Seorin prefab has an incomplete controller.");

        foreach (var motion in Motions)
        {
            AnimatorState state = Array.Find(machine.states, child => child.state.name == motion.State).state;
            if (state == null || state.motion is not AnimationClip clip)
                throw new InvalidDataException("Missing Seorin animation " + motion.State);

            var keys = AnimationUtility.GetObjectReferenceCurve(clip, SpriteBinding());
            if (keys == null || keys.Length == 0 || Array.Exists(keys,
                key => key.value is not Sprite sprite || !AssetDatabase.GetAssetPath(sprite).StartsWith(Folder + "/Sprites/", StringComparison.Ordinal)))
                throw new InvalidDataException("Invalid Seorin sprite keys in " + motion.State);
        }
    }
}
