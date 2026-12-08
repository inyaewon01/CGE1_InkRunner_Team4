using UnityEngine;

namespace InkRunner.Character
{
    // Running is latched on entry, so other action animations do not pause the world.
    public sealed class InkRunnerRunState : StateMachineBehaviour
    {
        public override void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
        {
            var driver = animator.GetComponent<InkRunnerAnimation>();
            if (driver != null)
                driver.NotifyRunStarted();
        }
    }
}
