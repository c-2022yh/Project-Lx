using System;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>씬을 수정하지 않고 Unity 직렬화 API로 스토리 보스 설정을 기록한다.</summary>
public static class StoryBossInspectorAudit
{
    private const string RequestPath = ".codex-work/story_boss_inspection.request";
    private const string ReportPath = ".codex-work/story_boss_inspection.txt";
    private static double nextCheck;
    private static readonly string[] ScenePaths =
    {
        "Assets/Scenes/Test/WorldTest/WT_New_02.unity",
        "Assets/Scenes/Test/WorldTest/WT_04.unity",
        "Assets/Scenes/Test/WorldTest/Test_Map10_Imugi.unity",
        "Assets/Scenes/BossRush/BossRush_Seorin.unity",
        "Assets/Scenes/BossRush/BossRush_GaksiFox.unity",
        "Assets/Scenes/BossRush/BossRush_Shinmok.unity",
        "Assets/Scenes/Test/WorldTest/Test_F01_Story.unity"
    };
    private static readonly Type[] ComponentTypes =
    {
        typeof(GolemBossController), typeof(GaksiFoxBossController),
        typeof(MaskedDuelistBossController), typeof(BossRoom),
        typeof(BossRushArena), typeof(ArenaGate), typeof(BossRushMap), typeof(BossRushSession),
        typeof(ProjectLx.PlayerRuntime.PlayerActor), typeof(GaksiFoxStoryDetection), typeof(StoryBossDefeatSave),
        typeof(RelicChest), typeof(BossRushRelicChest), typeof(AcquireTrigger), typeof(TestStartRelics),
        typeof(GaramFirstMeeting), typeof(GaramChaseSection), typeof(GaramChaseEndZone)
    };
    private static readonly string[] Fields =
    {
        "autoBegin", "arenaX", "standaloneArenaSize", "animator", "spriteRenderer",
        "boss", "hideBossUntilIntro", "doors", "clearFlag", "clearDialogue", "showEnding",
        "bossPrefab", "bossSpawn", "preparationGate", "exitGate", "arena", "openAfterSeconds",
        "useRoomCamera", "cameraCenter", "cameraSize", "introDelay", "cardSeconds",
        "clearHitStop", "clearSlowScale", "clearSlowSeconds", "unlockDelay", "showDefeatCard",
        "moonPresentation", "stonePillarDoors", "fog", "ambience", "approachWarning", "approachRocks",
        "showHealthBar", "overheadHealthBar", "bossBehindPlayer", "doorDropHeight", "doorMoveSeconds",
        "useDefaultClearDialogue", "playerLayers", "solidLayers", "moveSpeed", "attackHeight",
        "meleeRange", "dashRange", "castRange", "castHeight", "rewardMode", "kind", "relicPool",
        "relicSelectionPanel", "hideAfterAcquisition", "when", "itemName", "onlyOnce", "pickupRadius", "relics"
    };

    [InitializeOnLoadMethod]
    private static void ScheduleRequestedAudit()
    {
        EditorApplication.update -= RunRequestedAudit;
        EditorApplication.update += RunRequestedAudit;
    }

    private static void RunRequestedAudit()
    {
        if (EditorApplication.timeSinceStartup < nextCheck) return;
        nextCheck = EditorApplication.timeSinceStartup + 1d;
        if (!File.Exists(RequestPath) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isPlaying) return;
        Inspect();
    }

    [MenuItem("Project Lx/Boss/스토리 보스 Inspector 점검 (읽기 전용)")]
    private static void Inspect()
    {
        var report = new StringBuilder();
        report.AppendLine("Story boss Inspector audit — " + DateTime.Now.ToString("s"));
        report.AppendLine("Playing=" + EditorApplication.isPlaying + ", timeScale=" + Time.timeScale);
        if (EditorApplication.isPlaying)
        {
            BossRushSession session = BossRushSession.Instance;
            report.AppendLine("RushSession=" + (session != null ? session.name : "none")
                + ", CampaignSlot=" + GameSession.HasSlot + ", LegacyRush=" + BossRushRoute.IsActive);
            if (session != null)
                report.AppendLine("RushPhase=" + session.Progress.Phase + ", Stage=" + session.Progress.StageIndex
                    + ", Player=" + (session.Player != null ? session.Player.name : "none"));
        }
        foreach (string path in ScenePaths)
        {
            Scene scene = SceneManager.GetSceneByPath(path);
            bool preview = !scene.IsValid() || !scene.isLoaded;
            if (preview && EditorApplication.isPlaying) continue;
            report.AppendLine("\nSCENE " + path + (preview ? " [saved scene]" : " [loaded scene, includes unsaved values]"));
            try
            {
                if (preview) scene = EditorSceneManager.OpenPreviewScene(path);
                foreach (Type type in ComponentTypes)
                {
                    int count = 0;
                    foreach (GameObject root in scene.GetRootGameObjects())
                    foreach (Component component in root.GetComponentsInChildren(type, true))
                    {
                        count++;
                        report.AppendLine(type.Name + " @ " + HierarchyPath(component.transform));
                        report.AppendLine("  activeSelf=" + component.gameObject.activeSelf
                            + ", activeInHierarchy=" + component.gameObject.activeInHierarchy
                            + ", enabled=" + ((Behaviour)component).enabled
                            + ", layer=" + LayerMask.LayerToName(component.gameObject.layer));
                        report.AppendLine("  position=" + component.transform.position);
                        report.AppendLine("  scale=" + component.transform.lossyScale);
                        foreach (Collider2D collider in component.GetComponents<Collider2D>())
                            report.AppendLine("  collider=" + collider.GetType().Name + ", trigger=" + collider.isTrigger
                                + ", enabled=" + collider.enabled + ", bounds=" + collider.bounds);
                        if (EditorApplication.isPlaying)
                        {
                            if (component is MaskedDuelistBossController duelist)
                                report.AppendLine("  diagnostic=" + duelist.EncounterDiagnostic());
                            foreach (string field in new[] { "state", "engaged", "playerHealth", "player", "routine", "arena" })
                            {
                                FieldInfo runtimeField = type.GetField(field, BindingFlags.Instance | BindingFlags.NonPublic);
                                if (runtimeField != null) report.AppendLine("  runtime." + field + "=" + runtimeField.GetValue(component));
                            }
                        }
                        using var serialized = new SerializedObject(component);
                        foreach (string field in Fields)
                        {
                            SerializedProperty property = serialized.FindProperty(field);
                            if (property == null) continue;
                            report.AppendLine("  " + field + "=" + ValueOf(property));
                            if (property.propertyType == SerializedPropertyType.ObjectReference
                                && property.objectReferenceValue is Component target)
                                report.AppendLine("    targetPosition=" + target.transform.position);
                        }
                    }
                    report.AppendLine(type.Name + " count=" + count);
                }
                if (path == "Assets/Scenes/BossRush/BossRush_Seorin.unity")
                    InspectSpriteMaterials(scene, report);
            }
            catch (Exception error)
            {
                report.AppendLine("ERROR " + error);
            }
            finally
            {
                if (preview && scene.IsValid()) EditorSceneManager.ClosePreviewScene(scene);
            }
        }
        Directory.CreateDirectory(".codex-work");
        File.WriteAllText(ReportPath, report.ToString(), new UTF8Encoding(false));
        if (File.Exists(RequestPath)) File.Delete(RequestPath);
        Debug.Log("[StoryBossInspectorAudit] " + Path.GetFullPath(ReportPath));
    }

    private static void InspectSpriteMaterials(Scene scene, StringBuilder report)
    {
        report.AppendLine("SPRITE MATERIALS");
        var inspectedShaders = new System.Collections.Generic.HashSet<Shader>();
        foreach (GameObject root in scene.GetRootGameObjects())
        foreach (SpriteRenderer renderer in root.GetComponentsInChildren<SpriteRenderer>(true))
        {
            foreach (Material material in renderer.sharedMaterials)
            {
                Shader shader = material != null ? material.shader : null;
                bool error = shader != null && ShaderUtil.ShaderHasError(shader);
                report.AppendLine("SPRITE " + HierarchyPath(renderer.transform)
                    + " | active=" + renderer.gameObject.activeInHierarchy + ", enabled=" + renderer.enabled
                    + " | sprite=" + (renderer.sprite != null ? AssetDatabase.GetAssetPath(renderer.sprite) : "none")
                    + " | material=" + (material != null ? material.name + " @ " + AssetDatabase.GetAssetPath(material) : "null")
                    + " | shader=" + (shader != null ? shader.name : "null")
                    + " | supported=" + (shader != null && shader.isSupported) + ", error=" + error);
                if (shader == null || !error || !inspectedShaders.Add(shader)) continue;
                foreach (var message in ShaderUtil.GetShaderMessages(shader))
                    report.AppendLine("SHADER " + message.severity + " " + message.message
                        + " @ " + message.file + ":" + message.line);
            }
        }
    }

    private static string ValueOf(SerializedProperty property)
    {
        if (property.isArray && property.propertyType != SerializedPropertyType.String)
        {
            var values = new string[property.arraySize];
            for (int i = 0; i < values.Length; i++) values[i] = ValueOf(property.GetArrayElementAtIndex(i));
            return "[" + string.Join(", ", values) + "]";
        }
        return property.propertyType switch
        {
            SerializedPropertyType.Boolean => property.boolValue.ToString(),
            SerializedPropertyType.String => property.stringValue,
            SerializedPropertyType.Float => property.floatValue.ToString(),
            SerializedPropertyType.Vector2 => property.vector2Value.ToString(),
            SerializedPropertyType.LayerMask => property.intValue.ToString(),
            SerializedPropertyType.Enum => property.enumNames[property.enumValueIndex],
            SerializedPropertyType.ObjectReference => property.objectReferenceValue is Component component
                ? HierarchyPath(component.transform) + " @ " + component.transform.position
                : property.objectReferenceValue != null ? property.objectReferenceValue.name : "null",
            _ => property.propertyType.ToString()
        };
    }

    private static string HierarchyPath(Transform target)
    {
        string path = target.name;
        while (target.parent != null)
        {
            target = target.parent;
            path = target.name + "/" + path;
        }
        return path;
    }
}
