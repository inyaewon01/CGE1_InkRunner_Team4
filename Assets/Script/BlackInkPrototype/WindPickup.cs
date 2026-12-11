using UnityEngine;
namespace InkRunner.BlackInkPrototype
{
    public sealed class WindPickup : MonoBehaviour
    {
        private BlackInkTestController owner;
        private bool collected;
        public void Initialize(BlackInkTestController controller) => owner = controller;
        private void OnTriggerEnter2D(Collider2D other) => Collect(other);
        private void OnTriggerStay2D(Collider2D other) => Collect(other);
        private void Collect(Collider2D other)
        {
            if (collected || !isActiveAndEnabled || !owner || other.attachedRigidbody != owner.character) return;
            collected = true;
            if (!owner.TryCollectWind()) { collected = false; return; }
            gameObject.SetActive(false);
            Destroy(gameObject);
        }
    }
}