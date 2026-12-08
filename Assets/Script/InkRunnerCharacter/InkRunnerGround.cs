using UnityEngine;
namespace InkRunner.Character
{
    internal static class InkRunnerGround
    {
        public static LayerMask Resolve(LayerMask configured)
        {
            if (configured.value != 0) return configured;
            int index = LayerMask.NameToLayer("Ground");
            return 1 << (index >= 0 ? index : 0);
        }
    }
}
