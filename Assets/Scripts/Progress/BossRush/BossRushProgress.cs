using System;

public enum BossRushPhase { ChoosingClass, Ready, Loading, Fighting, ChoosingReward, Completed }

/// <summary>One in-memory run. A reward must be resolved before advancing.</summary>
public sealed class BossRushProgress
{
    public int StageCount { get; }
    public int StageIndex { get; private set; } = -1;
    public BossRushPhase Phase { get; private set; } = BossRushPhase.ChoosingClass;

    public BossRushProgress(int stageCount)
    {
        if (stageCount < 1) throw new ArgumentOutOfRangeException(nameof(stageCount));
        StageCount = stageCount;
    }

    public bool ConfirmClass()
    {
        if (Phase != BossRushPhase.ChoosingClass) return false;
        Phase = BossRushPhase.Ready;
        return true;
    }

    public bool EnterNextStage()
    {
        if (Phase != BossRushPhase.Ready || StageIndex + 1 >= StageCount) return false;
        StageIndex++;
        Phase = BossRushPhase.Loading;
        return true;
    }

    public bool Arrive()
    {
        if (Phase != BossRushPhase.Loading) return false;
        Phase = BossRushPhase.Fighting;
        return true;
    }

    public bool ClearBoss()
    {
        if (Phase != BossRushPhase.Fighting) return false;
        Phase = BossRushPhase.ChoosingReward;
        return true;
    }

    public bool ResolveReward()
    {
        if (Phase != BossRushPhase.ChoosingReward) return false;
        Phase = StageIndex + 1 == StageCount ? BossRushPhase.Completed : BossRushPhase.Ready;
        return true;
    }
}
