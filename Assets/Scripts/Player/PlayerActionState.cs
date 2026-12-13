#pragma warning disable CS0108 // Concrete API intentionally hides the shared compatibility view.
using System.Collections;
using UnityEngine;


[System.Serializable]
public partial class PlayerActionState : global::ProjectLx.PlayerRuntime.PlayerModule, global::ProjectLx.PlayerRuntime.IPlayerActionState
{
    //현재 상태
    [Header("Current Action State")]
    [SerializeField] private PlayerActionType currentState = PlayerActionType.Normal;

    public PlayerActionType CurrentState => currentState;
    [System.NonSerialized]
    private bool skillMovementAllowed;
    [System.NonSerialized]
    private bool attackRecoveryMovementAllowed;

    //현재 상태 확인 함수
    public bool isNormal => currentState == PlayerActionType.Normal;
    public bool isAttacking => currentState == PlayerActionType.Attacking;
    public bool isDashing => currentState == PlayerActionType.Dashing;
    public bool isSkillActive => currentState == PlayerActionType.Skill;
    public bool isAwakening => currentState == PlayerActionType.Awakening;
    public bool isHitStunned => currentState == PlayerActionType.HitStunned;
    public bool isDead => currentState == PlayerActionType.Dead;

    //지금 뭔가 행동 중이면?
    public bool IsBusy()
    {
        return currentState != PlayerActionType.Normal;
    }
    
    //지금 동작 가능? 하고 물어봄
    //세부 플래그를 여기서 지정
    public bool CanMove() //이동 아무것도 안 하고 있어야 작동
    {
        if (SceneFader.IsPlayerControlBlocked) return false;

        return currentState == PlayerActionType.Normal
            || (isSkillActive && skillMovementAllowed)
            || (isAttacking && attackRecoveryMovementAllowed);
    }

    public bool CanJump() //점프도 아무것도 안 하고 있어야 작동
    {
        if (SceneFader.IsPlayerControlBlocked) return false;

        return currentState == PlayerActionType.Normal;
    }

    public bool CanAttack() //공격도 아무것도 안 하고 있어야 작동
    {
        if (SceneFader.IsPlayerControlBlocked) return false;

        return currentState == PlayerActionType.Normal;
    }

    public bool CanDash() //대쉬는 cc기 아니면 다 발동
    {
        if (SceneFader.IsPlayerControlBlocked) return false;

        return currentState != PlayerActionType.Dead
            && currentState != PlayerActionType.HitStunned
            && currentState != PlayerActionType.Dashing;
    }

    public bool CanSkill() //스킬은 평캔이 가능
    {
        if (SceneFader.IsPlayerControlBlocked) return false;

        return currentState == PlayerActionType.Normal
            || currentState == PlayerActionType.Attacking;
    }

    public bool CanAwakening() //각성은 아무것도 안 하고 있어야 작동
    {
        if (SceneFader.IsPlayerControlBlocked) return false;

        return currentState == PlayerActionType.Normal;
    }

    public bool CanTakeHit() //피격은 대쉬중엔 무시됨, 죽어있지 않으면 다 작동
    {
        return currentState != PlayerActionType.Dead
            && currentState != PlayerActionType.Dashing;
    }

    public bool CanDie()
    {
        return currentState != PlayerActionType.Dead;
    }

    //상태 전환
    public void SetAttackRecoveryMovement(bool allowed)
    {
        attackRecoveryMovementAllowed = allowed && isAttacking;
    }

    public void ChangeState(PlayerActionType newState)
    {

        // Clear older input when another action or an interruption takes over.
        if (newState != PlayerActionType.Normal && newState != PlayerActionType.Attacking)
            GetComponent<Player>()?.ClearBufferedActionInputs();
        attackRecoveryMovementAllowed = false;
        currentState = newState;
        if (newState != PlayerActionType.Skill) skillMovementAllowed = false;
    }

    //동작을 들어갈 때 실행하는 함수
    //논외로 EnterNormal은 대쉬 끝, 공격 끝 등에 들어가야 겠죠?
    public void EnterNormal()
    {
        Debug.Log("<color=white>Normal State</color>");
        ChangeState(PlayerActionType.Normal);
    }

    public void EnterAttack()
    {
        Debug.Log("<color=yellow>Attack State</color>");
        ChangeState(PlayerActionType.Attacking);
    }

    public void EnterDash()
    {
        Debug.Log("<color=red>Dash State</color>");
        ChangeState(PlayerActionType.Dashing);
    }

    public void EnterSkill() { EnterSkill(false); }

    public void EnterSkill(bool allowMovement)
    {
        Debug.Log("<color=orange>Skill State</color>");
        skillMovementAllowed = allowMovement;
        ChangeState(PlayerActionType.Skill);
    }

    public void EnterAwakening()
    {
        Debug.Log("<color=green>Awakening State</color>");
        ChangeState(PlayerActionType.Awakening);
    }

    public void EnterHitStun()
    {
        Debug.Log("<color=purple>HitStun State</color>");
        ChangeState(PlayerActionType.HitStunned);
    }

    public void EnterDead()
    {
        Debug.Log("<color=black>Dead State</color>");
        ChangeState(PlayerActionType.Dead);
    }

    public void RespawnToNormal()
    {
        Debug.Log("<color=white>Respawn Normal State</color>");
        ChangeState(PlayerActionType.Normal);
    }
}
#pragma warning restore CS0108
