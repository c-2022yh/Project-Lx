using UnityEngine;

namespace ProjectLx.PlayerRuntime
{
    /// <summary>Attach to the DoubleJump Animator state. Clip progress releases locomotion transitions.</summary>
    public sealed class PlayerDoubleJumpAnimationState : StateMachineBehaviour
    {
        private static readonly int IsDoubleJumping = Animator.StringToHash("IsDoubleJumping");
        private static readonly int DoubleJump = Animator.StringToHash("DoubleJump");

        public override void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
        {
            animator.SetBool(IsDoubleJumping, true);
            animator.ResetTrigger(DoubleJump);
        }

        public override void OnStateUpdate(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
        {
            if (stateInfo.normalizedTime >= 1f)
                animator.SetBool(IsDoubleJumping, false);
        }

        public override void OnStateExit(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
        {
            animator.SetBool(IsDoubleJumping, false);
        }
    }
}
