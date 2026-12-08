using UnityEngine;

namespace InkRunner.Character
{
    public sealed class InkRunnerDeathState : StateMachineBehaviour
    {
        public bool notifyOnCompletion;
        private bool completed;

        public override void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
        {
            completed = false;
            var driver = animator.GetComponent<InkRunnerAnimation>();
            if (driver != null) driver.EnterDeathState();
        }

        public override void OnStateUpdate(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
        {
            if (!notifyOnCompletion || completed || stateInfo.normalizedTime < 1f) return;
            completed = true;
            var driver = animator.GetComponent<InkRunnerAnimation>();
            if (driver != null) driver.NotifyDeathAnimationComplete();
        }
    }
}
