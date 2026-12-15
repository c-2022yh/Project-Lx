using System;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

public static class GaksiFoxPrefabBuilder
{
    private const string Folder = "Assets/Prefabs/Bosses/GaksiFox";
    private const string Art = "Assets/Sprites/FoxBoss";
    private const string Generated = ".codex-work/generated";
    private static readonly Vector2 FootPivot = new(0.5f, 0.1602f);

    [MenuItem("Project Lx/Boss/Create Gaksi Fox Prefab")]
    public static void Create()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        string path = Folder + "/Boss_GaksiFox.prefab";
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing != null)
        {
            var animator = existing.GetComponentInChildren<Animator>();
            EnsureChop((AnimatorController)animator.runtimeAnimatorController);
            Validate(existing);
            Selection.activeObject = existing;
            return;
        }

        Directory.CreateDirectory(Folder);
        AssetDatabase.Refresh();

        AnimationClip idle = Clip("Idle", true, 0.6f,
            Frame("Idle/char_gaksi_fox_idle_1.png", 0f),
            Frame("Idle/char_gaksi_fox_idle_2.png", 0.2f),
            Frame("Idle/char_gaksi_fox_idle_3.png", 0.4f));

        var swing = GeneratedSprite("GaksiFoxFanSwing", "char_gaksi_fox_fan_attack_03_v3.png", FootPivot);
        AnimationClip fan = Clip("FanAttack", false, 0.52f,
            Frame("Attack/char_gaksi_fox_fan_attack_01.png", 0f),
            Frame("Attack/char_gaksi_fox_fan_attack_02.png", 0.2f),
            (swing, 0.4f));

        AnimationClip bell = Clip("BellCast", false, 0.7f,
            Frame("Attack/char_gaksi_fox_bell_shake_01.png", 0f),
            Frame("Attack/char_gaksi_fox_bell_shake_02.png", 0.25f),
            Frame("Attack/char_gaksi_fox_bell_shake_03.png", 0.43f));
        AnimationClip hit = Clip("Hit", false, 0.15f, Frame("Hit/char_gaksi_fox_hit_01.png", 0f));
        AnimationClip death = Clip("Death", false, 0.8f, Frame("Hit/char_gaksi_fox_death_01.png", 0f));

        var animatorController = BuildAnimator(idle, fan, bell, hit, death);
        EnsureChop(animatorController);
        var slash = GeneratedSprite("GaksiFoxFanSlash", "tex_gaksi_fox_fan_slash.png", new Vector2(0.5f, 0.5f));
        EnemyAttackHitbox hitbox = BuildHitbox(slash);
        Sprite idleSprite = (Sprite)AnimationUtility.GetObjectReferenceCurve(idle, SpriteBinding())[0].value;
        Selection.activeObject = BuildBoss(path, animatorController, idleSprite, hitbox);
        AssetDatabase.SaveAssets();
        Validate((GameObject)Selection.activeObject);
    }

    private static (Sprite sprite, float time) Frame(string name, float time)
    {
        string path = Art + "/" + name;
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (texture == null) throw new FileNotFoundException("Boss texture is missing.", path);

        string spriteName = Path.GetFileNameWithoutExtension(name);
        string spritePath = Folder + "/" + spriteName + ".asset";
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
        if (sprite == null)
        {
            sprite = MakeSprite(texture, spriteName, FootPivot);
            AssetDatabase.CreateAsset(sprite, spritePath);
        }
        return (sprite, time);
    }

    private static Sprite GeneratedSprite(string name, string fileName, Vector2 pivot)
    {
        string path = Folder + "/" + name + ".asset";
        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
            if (asset is Sprite sprite) return sprite;

        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = name };
        if (!ImageConversion.LoadImage(texture, File.ReadAllBytes(Path.Combine(Generated, fileName))))
            throw new InvalidDataException("Invalid boss PNG: " + fileName);

        AssetDatabase.CreateAsset(texture, path);
        Sprite result = MakeSprite(texture, name, pivot);
        AssetDatabase.AddObjectToAsset(result, texture);
        return result;
    }

    private static Sprite MakeSprite(Texture2D texture, string name, Vector2 pivot)
    {
        Sprite sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
            pivot, 100f, 0, SpriteMeshType.FullRect);
        sprite.name = name;
        return sprite;
    }

    private static EditorCurveBinding SpriteBinding() =>
        EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite");

    private static AnimationClip Clip(string name, bool loop, float duration, params (Sprite sprite, float time)[] frames)
    {
        string path = Folder + "/" + name + ".anim";
        var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (existing != null) return existing;

        var clip = new AnimationClip { name = name, frameRate = 60f };
        var keys = new ObjectReferenceKeyframe[frames.Length + 1];
        for (int i = 0; i < frames.Length; i++)
            keys[i] = new ObjectReferenceKeyframe { time = frames[i].time, value = frames[i].sprite };
        keys[^1] = new ObjectReferenceKeyframe { time = duration, value = frames[^1].sprite };
        AnimationUtility.SetObjectReferenceCurve(clip, SpriteBinding(), keys);
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        AssetDatabase.CreateAsset(clip, path);
        return clip;
    }

    private static AnimatorController BuildAnimator(params AnimationClip[] clips)
    {
        string path = Folder + "/GaksiFox.controller";
        var existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if (existing != null) return existing;

        var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        var machine = controller.layers[0].stateMachine;
        foreach (AnimationClip clip in clips)
        {
            var state = machine.AddState(clip.name);
            state.motion = clip;
            if (clip.name == "Idle") machine.defaultState = state;
        }
        return controller;
    }

    private static void EnsureChop(AnimatorController controller)
    {
        var machine = controller.layers[0].stateMachine;
        foreach (var state in machine.states)
            if (state.state.name == "FanChop") return;

        Sprite raised = GeneratedSprite("GaksiFoxFanRaised", "char_gaksi_fox_fan_chop_01.png", FootPivot);
        Sprite strike = GeneratedSprite("GaksiFoxFanSwing", "char_gaksi_fox_fan_attack_03_v3.png", FootPivot);
        const float windup = GaksiFoxBossController.FanChopWindup;
        AnimationClip clip = Clip("FanChop", false, windup + 0.16f, (raised, 0f), (strike, windup));
        AnimatorState chop = machine.AddState("FanChop");
        chop.motion = clip;
        EditorUtility.SetDirty(chop);
        EditorUtility.SetDirty(machine);
        AssetDatabase.SaveAssets();
    }

    private static EnemyAttackHitbox BuildHitbox(Sprite slash)
    {
        string path = Folder + "/GaksiFoxFanHitbox.prefab";
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing != null) return existing.GetComponent<EnemyAttackHitbox>();

        var root = new GameObject("GaksiFoxFanHitbox") { layer = LayerMask.NameToLayer("EnemyContact") };
        try
        {
            var area = root.AddComponent<BoxCollider2D>();
            area.size = new Vector2(1.7f, 1.45f);
            area.isTrigger = true;
            var hitbox = new SerializedObject(root.AddComponent<EnemyAttackHitbox>());
            hitbox.FindProperty("targetLayer").intValue = LayerMask.GetMask("Player");
            hitbox.ApplyModifiedPropertiesWithoutUndo();

            var visual = new GameObject("Slash");
            visual.transform.SetParent(root.transform, false);
            float scale = area.size.x / slash.bounds.size.x;
            visual.transform.localScale = Vector3.one * scale;
            var renderer = visual.AddComponent<SpriteRenderer>();
            renderer.sprite = slash;
            renderer.sortingLayerName = "Effects";

            return PrefabUtility.SaveAsPrefabAsset(root, path).GetComponent<EnemyAttackHitbox>();
        }
        finally { Object.DestroyImmediate(root); }
    }

    private static GameObject BuildBoss(string path, AnimatorController animatorController, Sprite idle, EnemyAttackHitbox hitbox)
    {
        var root = new GameObject("Boss_GaksiFox") { tag = "Enemy", layer = LayerMask.NameToLayer("Enemy") };
        try
        {
            var visual = new GameObject("Visual") { layer = root.layer };
            visual.transform.SetParent(root.transform, false);
            visual.transform.localPosition = Vector3.up * 0.25f;
            visual.transform.localScale = Vector3.one * 0.44f;
            var renderer = visual.AddComponent<SpriteRenderer>();
            renderer.sprite = idle;
            renderer.sortingLayerName = "Enemy";
            var animator = visual.AddComponent<Animator>();
            animator.runtimeAnimatorController = animatorController;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            var origin = new GameObject("FanAttackOrigin").transform;
            origin.SetParent(root.transform, false);
            origin.localPosition = new Vector3(1.05f, 0.85f, 0f);

            var controller = new SerializedObject(root.AddComponent<GaksiFoxBossController>());
            controller.FindProperty("animator").objectReferenceValue = animator;
            controller.FindProperty("spriteRenderer").objectReferenceValue = renderer;
            controller.FindProperty("fanHitboxPrefab").objectReferenceValue = hitbox;
            controller.FindProperty("fanAttackOrigin").objectReferenceValue = origin;
            controller.FindProperty("landingObstacles").intValue = LayerMask.GetMask("Ground", "Player", "FieldObject");
            controller.ApplyModifiedPropertiesWithoutUndo();

            var body = root.GetComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.constraints = RigidbodyConstraints2D.FreezeRotation;
            var capsule = root.GetComponent<CapsuleCollider2D>();
            capsule.size = new Vector2(0.72f, 1.65f);
            capsule.offset = Vector2.up * 1.15f;

            var marker = new SerializedObject(root.AddComponent<BossMarker>());
            marker.FindProperty("bossName").stringValue = "각시여우";
            marker.ApplyModifiedPropertiesWithoutUndo();
            var health = new SerializedObject(root.GetComponent<EnemyHealth>());
            health.FindProperty("maxHp").floatValue = 300f;
            health.FindProperty("energyReward").floatValue = 100f;
            health.ApplyModifiedPropertiesWithoutUndo();

            return PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { Object.DestroyImmediate(root); }
    }

    private static void Validate(GameObject prefab)
    {
        var setup = new SerializedObject(prefab.GetComponent<GaksiFoxBossController>());
        var animator = (Animator)setup.FindProperty("animator").objectReferenceValue;
        var controller = (AnimatorController)animator.runtimeAnimatorController;
        var machine = controller.layers[0].stateMachine;
        if (machine.defaultState.name != "Idle" || !System.Array.Exists(machine.states, state => state.state.name == "FanChop"))
            throw new InvalidDataException("Gaksi Fox animator states are incomplete.");
        foreach (var state in machine.states)
        {
            var clip = (AnimationClip)state.state.motion;
            foreach (var key in AnimationUtility.GetObjectReferenceCurve(clip, SpriteBinding()))
                if (key.value is not Sprite sprite || sprite.texture == null)
                    throw new InvalidDataException("Missing sprite in " + clip.name);
        }

        var hitbox = (EnemyAttackHitbox)setup.FindProperty("fanHitboxPrefab").objectReferenceValue;
        if (!hitbox.GetComponent<Collider2D>().isTrigger || hitbox.GetComponentInChildren<SpriteRenderer>().sprite == null)
            throw new InvalidDataException("Gaksi Fox fan hitbox or VFX is incomplete.");
    }

}
