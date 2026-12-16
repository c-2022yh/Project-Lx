using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 스토리 모드: 클래스 유물 3종을 처음부터 다 갖고 시작하지 않게 한다 (12.16).
/// 클래스 유물은 보주 만남(OrbMeeting)에서 하나만 골라 받는다.
///
/// Player 프리팹의 PlayerRelicManager.startingOwnedRelics에 3종이 들어 있는데,
/// 프리팹·유물 코드는 공용이라 고치지 않고, 실행 중에 그 씬의 플레이어 사본에서만 클래스 유물을 뺀다.
///   - 씬 로드 알림(sceneLoaded)은 Awake 뒤 · Start 전에 오므로, PlayerRelicManager.Start가 목록을 쓰기 전에 끝난다.
///   - 적용하는 때: 보주 만남이 있는 맵1(Test_F01_Story)이거나, 이미 보주 만남을 본 진행(이어하기·다음 맵).
///     다른 맵을 바로 실행해서 테스트할 때는 예전처럼 3종을 다 갖고 시작한다.
///   - 고른 클래스는 진행도(RunState)에 남아 RelicRuntimeBridge가 씬마다 다시 끼운다.
/// </summary>
public static class StoryClassStart
{
    public const string ChoiceSceneName = "Test_F01_Story";

    private static readonly FieldInfo StartingOwned =
        typeof(PlayerRelicManager).GetField("startingOwnedRelics", BindingFlags.Instance | BindingFlags.NonPublic);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        bool story = scene.name == ChoiceSceneName
            || (RunState.Current != null && RunState.Current.HasFlag(OrbMeeting.Flag));
        if (!story) return;

        if (StartingOwned == null)
        {
            Debug.LogWarning("[StoryClassStart] PlayerRelicManager.startingOwnedRelics를 못 찾았어요. 클래스 유물 3종이 그대로 들어갑니다.");
            return;
        }

        foreach (PlayerRelicManager manager in Object.FindObjectsByType<PlayerRelicManager>(FindObjectsSortMode.None))
        {
            if (StartingOwned.GetValue(manager) is List<RelicData> list)
                list.RemoveAll(r => r != null && r.IsClassRelic);
        }
    }
}
