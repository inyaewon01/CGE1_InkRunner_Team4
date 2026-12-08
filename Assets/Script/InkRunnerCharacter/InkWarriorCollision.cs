using UnityEngine;

namespace InkRunner.Character
{
    public class InkWarriorCollision : MonoBehaviour
    {
        private bool isDead = false;

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (isDead) return;

            if (other.gameObject.tag == "Obstacle" || other.GetComponentInParent<InkRunnerObstacle>() != null)
            {
                Die();
            }
        }

        private void Die()
        {
            isDead = true;

            var animationDriver = GetComponent<InkRunnerAnimation>();
            if (animationDriver != null)
                animationDriver.TriggerCollision();
        }
    }
}
