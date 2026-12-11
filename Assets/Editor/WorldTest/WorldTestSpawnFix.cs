using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 월드맵 테스트 씬의 시작점(WT_StartPoint)과 도착 지점(WT_From_*)이 땅에 박히거나 허공에 뜨지 않게 보정한다.
/// 플레이어 캡슐(오프셋 0,-0.3 / 크기 0.7×2.7)이 어디와도 안 겹치고, 발이 바닥 위 약 0.05에 오는 자리만 "정상"으로 본다.
/// 정상이 아닌 지점만 같은 방 근처(좌우 24칸, 위 10 · 아래 14)에서 가까운 자리를 찾아 옮긴다. 제 포탈(Portal_To_WT*)과 겹치는 자리는 피한다.
/// 지형·오브젝트는 건드리지 않는다. 열려 있는 씬이 dirty(저장 안 됨)면 아무것도 하지 않는다.
/// </summary>
public static class WorldTestSpawnFix
{
    private const string Tag = "[WorldTest] ";
    private const float Lift = 1.7f, Lo = 1.6f, Hi = 1.95f;

    private static Scene S;
    private static readonly ContactFilter2D Filter = new ContactFilter2D { useTriggers = false };
    private static readonly Collider2D[] Buf = new Collider2D[32];
    private static readonly RaycastHit2D[] Hits = new RaycastHit2D[16];
    private static readonly List<Rect> PortalRects = new List<Rect>();

    [MenuItem("Project Lx/World Test/시작·도착 지점 자리 보정")]
    public static void Run()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
            if (SceneManager.GetSceneAt(i).isDirty) { Debug.LogError(Tag + "열린 씬이 저장 안 된 상태라 중단: " + SceneManager.GetSceneAt(i).name); return; }

        string f = WorldTestData.Folder + "/";
        var paths = new List<string> { WorldTestData.F01Scene };
        foreach (string n in new[] { "WT_02", "WT_03", "WT_04", "WT_05", "WT_06", "WT_07", "WT_08", "WT_09" }) paths.Add(f + n + ".unity");
        paths.Add(WorldTestData.Map10Scene);
        paths.Add(f + "WT_Final.unity");
        foreach (string p in paths) FixScene(p);
    }

    private static bool Free(Vector2 p)
    {
        int n = Physics2D.OverlapCapsule(new Vector2(p.x, p.y - 0.3f), new Vector2(0.7f, 2.7f), CapsuleDirection2D.Vertical, 0f, Filter, Buf);
        for (int i = 0; i < n; i++) if (Buf[i].gameObject.scene == S) return false;
        return true;
    }

    private static bool Stand(Vector2 p, out float dist, float lo, float hi)
    {
        dist = -1f;
        int n = Physics2D.Raycast(p, Vector2.down, Filter, Hits, 3f);
        float best = float.MaxValue;
        for (int i = 0; i < n; i++) if (Hits[i].collider.gameObject.scene == S && Hits[i].distance < best) best = Hits[i].distance;
        if (best == float.MaxValue) return false;
        dist = best;
        return best >= lo && best <= hi;
    }

    private static bool InPortal(Vector2 p)
    {
        var r = new Rect(p.x - 0.35f, p.y - 1.65f, 0.7f, 2.7f);
        foreach (Rect pr in PortalRects) if (pr.Overlaps(r)) return true;
        return false;
    }

    private static void FixScene(string path)
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null) return;
        string sn = Path.GetFileNameWithoutExtension(path);
        Scene s = SceneManager.GetSceneByPath(path);
        bool wasOpen = s.isLoaded;
        if (!wasOpen) s = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        S = s;
        Physics2D.SyncTransforms();

        PortalRects.Clear();
        foreach (GameObject go in s.GetRootGameObjects())
            foreach (AutoScenePortal po in go.GetComponentsInChildren<AutoScenePortal>(true))
                if (po.name.StartsWith("Portal_To_WT") && po.TryGetComponent(out Collider2D c))
                    PortalRects.Add(new Rect(c.bounds.min.x, c.bounds.min.y, c.bounds.size.x, c.bounds.size.y));

        int good = 0, moved = 0, failed = 0;
        foreach (GameObject go in s.GetRootGameObjects())
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
            {
                if (t.name != "WT_StartPoint" && !t.name.StartsWith("WT_From_")) continue;
                Vector2 o = t.position;
                if (Free(o) && Stand(o, out _, 1.6f, 1.8f)) { good++; continue; }

                bool found = false; Vector2 bestPos = o; float bestScore = float.MaxValue;
                for (int dx = 0; dx <= 24 && !found; dx++)
                for (int sg = -1; sg <= 1; sg += 2)
                {
                    if (dx == 0 && sg == 1) continue;
                    float x = o.x + sg * dx;
                    for (float y = o.y + 10f; y >= o.y - 14f; y -= 0.05f)
                    {
                        var cand = new Vector2(x, y);
                        if (!Stand(cand, out float d, Lo, Hi)) continue;
                        var fixedPos = new Vector2(x, y - d + Lift);
                        if (!Free(fixedPos) || InPortal(fixedPos)) continue;
                        float score = dx + 0.3f * Mathf.Abs(fixedPos.y - o.y);
                        if (score < bestScore) { bestScore = score; bestPos = fixedPos; found = true; }
                    }
                }
                if (found)
                {
                    t.position = new Vector3(bestPos.x, bestPos.y, t.position.z);
                    EditorUtility.SetDirty(t); moved++;
                    Debug.Log(Tag + sn + " " + t.name + " " + o.ToString("F1") + " → " + bestPos.ToString("F1"));
                }
                else { failed++; Debug.LogWarning(Tag + sn + " " + t.name + " 서 있을 자리를 못 찾았어요 @" + o.ToString("F1")); }
            }
        if (moved > 0) { EditorSceneManager.MarkSceneDirty(s); EditorSceneManager.SaveScene(s); }
        Debug.Log(Tag + sn + ": 정상 " + good + ", 옮김 " + moved + ", 실패 " + failed);
        if (!wasOpen) EditorSceneManager.CloseScene(s, true);
    }
}
