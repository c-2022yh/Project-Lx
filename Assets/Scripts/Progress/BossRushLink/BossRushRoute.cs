using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 보스러시 모드 표시 + 대기실 ↔ 스토리 맵 보스 아레나 사이 길 안내 (12.15).
///
/// 보스 아레나를 따로 복사하지 않고, 스토리 맵의 보스 아레나 바로 앞에 둔 도착 지점(SceneSpawnPoint)으로 보낸다.
/// 스토리 모드(IsActive == false)에서는 아무것도 하지 않는다. 대기실 문·돌아가는 포탈도 스토리 모드에서는 꺼진다.
///
/// 흐름
///   타이틀 "게임하기 → 보스러시" → 대기실(BossRush_Lobby)
///   대기실 문: 보스 하나 골라 가기(Single) / 연속 도전(Run: 신목 → 각시여우 → 서린)
///   이무기는 보스러시에서 빠졌다 (12.15). 서린은 맵10(Test_Map10_Imugi) 이무기 아레나를 빌려 쓴다
///   (아레나 안 BossRushBossSwap이 보스러시 서린일 때만 이무기 자리를 서린 자리로 바꾼다. 스토리 모드는 그대로).
///   보스 쪽에서 Esc → 대기실 (12.15, "대기실로" 포탈 대신. 포탈은 지우지 않고 꺼 둔다). 연속 도전 중이면 다음 보스로 한 칸 나아간다.
///   (지금은 보스 싸움 장치가 없어서 Esc로 돌아오면 깬 것으로 친다. 보스가 생기면 NotifyBossCleared를 부르면 된다.)
///
/// 세이브 슬롯 없이 메모리에서만 돈다. 타이틀로 가면 꺼진다.
/// 정환 님의 BossRushSession(클래스 상자·보상)과는 아직 이어 붙이지 않았다. 보스가 생기면 그때 연결한다.
/// </summary>
public static class BossRushRoute
{
    public const string LobbySceneName = "BossRush_Lobby";
    public const string LobbySpawnId = "BR_Lobby";

    public enum Boss { Shinmok, GaksiFox, Toad, Imugi, Serin }

    public readonly struct BossStop
    {
        public readonly Boss boss;
        public readonly string displayName;
        public readonly string sceneName;
        public readonly string arrivalSpawnId;

        public BossStop(Boss boss, string displayName, string sceneName, string arrivalSpawnId)
        {
            this.boss = boss;
            this.displayName = displayName;
            this.sceneName = sceneName;
            this.arrivalSpawnId = arrivalSpawnId;
        }
    }

    /// <summary>보스마다 어느 씬의 어느 도착 지점으로 보낼지. 도착 지점 이름(spawnId)은 각 씬의 SceneSpawnPoint와 같아야 한다.</summary>
    public static readonly BossStop[] Stops =
    {
        new BossStop(Boss.Shinmok,  "신목",     "WT_New_02",        "BR_Arrive_Shinmok"),
        new BossStop(Boss.GaksiFox, "각시여우", "WT_04",            "BR_Arrive_GaksiFox"),
        new BossStop(Boss.Toad,     "업두꺼비", "WT_06",            "BR_Arrive_Toad"),
        new BossStop(Boss.Imugi,    "이무기",   "Test_Map10_Imugi", "BR_Arrive_Imugi"),
        // 서린: WT_Final 빈 꽃방 대신 맵10 이무기 아레나를 빌려 쓴다 (도착 지점도 이무기 것을 같이 쓴다).
        new BossStop(Boss.Serin,    "서린",     "Test_Map10_Imugi", "BR_Arrive_Imugi"),
    };

    /// <summary>보스러시에서 뺀 보스 (대기실 문도 꺼지고 연속 도전 순서에도 없다). 이무기 아레나는 서린이 쓴다.</summary>
    public static readonly Boss[] Excluded = { Boss.Imugi };

    public static bool IsSelectable(Boss boss) => System.Array.IndexOf(Excluded, boss) < 0;

    /// <summary>보스러시로 이 보스에게 와 있는가 (스토리 모드면 늘 false).</summary>
    public static bool IsFighting(Boss boss) => IsActive && Current == boss;

    /// <summary>연속 도전 순서 (업두꺼비는 지금 맵만 있어서 빠져 있다).</summary>
    public static readonly Boss[] RunOrder = { Boss.Shinmok, Boss.GaksiFox, Boss.Serin };

    /// <summary>보스러시 모드인가. 스토리 모드면 false.</summary>
    public static bool IsActive { get; private set; }

    /// <summary>연속 도전 중인가 (아니면 대기실에서 하나 골라 간 것).</summary>
    public static bool IsRun { get; private set; }

    /// <summary>연속 도전에서 다음에 싸울 보스의 순번 (0부터). RunOrder.Length면 다 깬 것.</summary>
    public static int RunIndex { get; private set; }

    /// <summary>지금 가 있는(또는 마지막으로 간) 보스.</summary>
    public static Boss? Current { get; private set; }

    public static bool RunFinished => RunIndex >= RunOrder.Length;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        IsActive = false;
        IsRun = false;
        RunIndex = 0;
        Current = null;
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // 타이틀로 돌아가면 보스러시 모드를 끈다 (다음에 스토리를 고르면 평소대로).
        if (mode == LoadSceneMode.Single && scene.name == GameFlow.TitleSceneName) End();
    }

    public static BossStop StopOf(Boss boss)
    {
        foreach (BossStop stop in Stops)
            if (stop.boss == boss) return stop;
        return Stops[0];
    }

    public static Boss? NextRunBoss => RunFinished ? (Boss?)null : RunOrder[RunIndex];

    /// <summary>타이틀에서 "보스러시"를 골랐을 때. 세이브 슬롯 없이 대기실로 간다.</summary>
    public static void StartFromTitle()
    {
        if (SceneFader.IsTransitioning || GameSession.HasSlot) return;
        if (!Application.CanStreamedLevelBeLoaded(LobbySceneName))
        {
            Debug.LogError($"[BossRushRoute] Add scene '{LobbySceneName}' to the active Build Profile.");
            return;
        }

        RunState.EnterBossRush();
        IsActive = true;
        IsRun = false;
        RunIndex = 0;
        Current = null;
        Time.timeScale = 1f;
        SceneTransitionData.TargetSpawnId = LobbySpawnId;
        SceneFader.LoadScene(LobbySceneName);
    }

    /// <summary>대기실에서 보스 하나를 골라 간다.</summary>
    public static bool GoToBoss(Boss boss) => IsSelectable(boss) && Travel(boss, false);

    /// <summary>연속 도전: 처음부터 다시 시작하거나 이어서 다음 보스로 간다.</summary>
    public static bool GoToNextRunBoss()
    {
        if (!IsActive) return false;
        if (RunFinished) RunIndex = 0;
        return Travel(RunOrder[RunIndex], true);
    }

    /// <summary>
    /// 보스를 깼을 때 부른다 (보스 싸움 장치가 생기면 거기서). 연속 도전이면 다음 순번으로 넘어간다.
    /// 지금은 아레나의 "대기실로" 포탈이 대신 부른다.
    /// </summary>
    public static void NotifyBossCleared()
    {
        if (!IsActive || !IsRun || Current == null || RunFinished) return;
        if (RunOrder[RunIndex] == Current.Value) RunIndex++;
    }

    /// <summary>대기실로 돌아간다.</summary>
    public static bool ReturnToLobby()
    {
        if (!IsActive || SceneFader.IsTransitioning) return false;
        Time.timeScale = 1f;
        SceneTransitionData.TargetSpawnId = LobbySpawnId;
        SceneFader.LoadScene(LobbySceneName);
        return true;
    }

    /// <summary>
    /// 보스러시 중 Esc (UIManager가 열린 창이 하나도 없을 때만 부른다).
    /// 보스 쪽 씬이면 대기실로 돌아가고 true. 스토리 모드이거나 대기실 안이면 false라서 평소처럼 일시정지가 열린다.
    /// 옛 "대기실로" 포탈과 같이, 연속 도전 중이면 지금 보스를 깬 것으로 친다.
    /// </summary>
    public static bool TryEscapeToLobby()
    {
        if (!IsActive || SceneManager.GetActiveScene().name == LobbySceneName) return false;
        if (SceneFader.IsTransitioning) return true;   // 이미 넘어가는 중: 일시정지도 열지 않는다
        NotifyBossCleared();
        return ReturnToLobby();
    }

    private static bool Travel(Boss boss, bool run)
    {
        if (!IsActive || SceneFader.IsTransitioning) return false;
        BossStop stop = StopOf(boss);
        if (!Application.CanStreamedLevelBeLoaded(stop.sceneName))
        {
            Debug.LogError($"[BossRushRoute] '{stop.sceneName}' 씬이 빌드 목록에 없어요.");
            return false;
        }

        IsRun = run;
        Current = boss;
        Time.timeScale = 1f;
        SceneTransitionData.TargetSpawnId = stop.arrivalSpawnId;
        SceneFader.LoadScene(stop.sceneName);
        return true;
    }

    private static void End()
    {
        IsActive = false;
        IsRun = false;
        RunIndex = 0;
        Current = null;
    }
}
