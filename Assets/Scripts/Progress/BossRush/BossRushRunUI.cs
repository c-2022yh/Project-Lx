using UnityEngine;

/// <summary>Temporary run status and result screen without campaign UI assets.</summary>
public sealed class BossRushRunUI : MonoBehaviour
{
    private void OnGUI()
    {
        BossRushSession session = BossRushSession.Instance;
        if (session == null || session.gameObject != gameObject || session.Progress == null) return;
        BossRushProgress progress = session.Progress;
        GUIStyle label = new GUIStyle(GUI.skin.label) { fontSize = 24 };
        GUI.Label(new Rect(24f, 24f, 420f, 42f), $"재도전 기회: {progress.RemainingRetries}", label);
        if (progress.Phase != BossRushPhase.Completed && progress.Phase != BossRushPhase.Failed) return;

        Rect panel = new Rect((Screen.width - 360f) * 0.5f, (Screen.height - 180f) * 0.5f, 360f, 180f);
        GUI.Box(panel, GUIContent.none);
        GUIStyle title = new GUIStyle(label) { alignment = TextAnchor.MiddleCenter };
        GUI.Label(new Rect(panel.x, panel.y + 24f, panel.width, 48f),
            progress.Phase == BossRushPhase.Completed ? "보스 러시 클리어" : "도전 종료", title);
        if (GUI.Button(new Rect(panel.x + 60f, panel.y + 100f, 240f, 48f), "타이틀로")
            && !SceneFader.IsPlayerControlBlocked) GameFlow.GoToTitle();
    }
}
