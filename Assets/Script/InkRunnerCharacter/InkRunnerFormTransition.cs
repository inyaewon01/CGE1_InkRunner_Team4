using UnityEngine;

namespace InkRunner.Character
{
    public sealed class InkRunnerFormTransition : StateMachineBehaviour
    {
        private bool targetIsWhite;

        public override void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
        {
            // Keep the starting form throughout ColorChange; switch only on completion.
            targetIsWhite = !animator.GetBool("IsWhite");
        }

        public override void OnStateExit(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
        {
            var driver = animator.GetComponent<InkRunnerAnimation>();
            if (driver == null) return;

            // An interrupted transition (fall/death) must not change the current form.
            if (stateInfo.normalizedTime >= 1f && !driver.IsDead
                && !driver.IsFallActive)
                driver.CompleteFormChange(targetIsWhite);
            else
                driver.CancelFormChange();
        }
    }
}
