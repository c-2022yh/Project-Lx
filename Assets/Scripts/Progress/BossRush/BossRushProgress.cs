using System;

public enum BossRushPhase { ChoosingClass, Ready, Fighting, StageCleared, Loading, ChoosingReward, Completed, Retrying, Failed }

/// <summary>One in-memory run, with rewards claimed in the next stage's preparation room.</summary>
public sealed class BossRushProgress
{
    public int StageCount { get; }
    public bool UnlimitedRetries { get; }
    public int RemainingRetries { get; private set; }
    public int StageIndex { get; private set; }
    public BossRushPhase Phase { get; private set; } = BossRushPhase.ChoosingClass;

    public BossRushProgress(int stageCount, int retryCount = 2, bool unlimitedRetries = false)
    {
        if (stageCount < 1) throw new ArgumentOutOfRangeException(nameof(stageCount));
        if (retryCount < 0) throw new ArgumentOutOfRangeException(nameof(retryCount));
        StageCount = stageCount;
        RemainingRetries = retryCount;
        UnlimitedRetries = unlimitedRetries;
    }

    public bool ConfirmClass()
    {
        if (Phase != BossRushPhase.ChoosingClass) return false;
        Phase = BossRushPhase.Ready;
        return true;
    }

    public bool EnterNextStage()
    {
        if (Phase != BossRushPhase.StageCleared || StageIndex + 1 >= StageCount) return false;
        StageIndex++;
        Phase = BossRushPhase.Loading;
        return true;
    }

    public bool Arrive()
    {
        if (Phase != BossRushPhase.Loading) return false;
        Phase = BossRushPhase.ChoosingReward;
        return true;
    }

    public bool BeginFight()
    {
        if (Phase != BossRushPhase.Ready) return false;
        Phase = BossRushPhase.Fighting;
        return true;
    }

    public bool ClearBoss()
    {
        if (Phase != BossRushPhase.Fighting) return false;
        Phase = StageIndex + 1 == StageCount ? BossRushPhase.Completed : BossRushPhase.StageCleared;
        return true;
    }

    public bool ResolveReward()
    {
        if (Phase != BossRushPhase.ChoosingReward) return false;
        Phase = BossRushPhase.Ready;
        return true;
    }

    public bool RegisterDeath()
    {
        if (Phase != BossRushPhase.Fighting) return false;
        if (!UnlimitedRetries && RemainingRetries == 0) Phase = BossRushPhase.Failed;
        else
        {
            if (!UnlimitedRetries) RemainingRetries--;
            Phase = BossRushPhase.Retrying;
        }
        return true;
    }

    public bool ResumeFight()
    {
        if (Phase != BossRushPhase.Retrying) return false;
        Phase = BossRushPhase.Ready;
        return true;
    }
}
