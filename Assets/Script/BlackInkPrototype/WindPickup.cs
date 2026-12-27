using UnityEngine;
namespace InkRunner.BlackInkPrototype
{
    public sealed class WindPickup : MonoBehaviour
    {
        private BlackInkTestController owner;
        private AudioClip pickupSound;
        private bool collected;
        public void Initialize(BlackInkTestController controller, AudioClip sound = null)
        {
            owner = controller;
            pickupSound = sound;
        }
        private void OnTriggerEnter2D(Collider2D other) => Collect(other);
        private void OnTriggerStay2D(Collider2D other) => Collect(other);
        private void Collect(Collider2D other)
        {
            if (collected || !isActiveAndEnabled || !owner || other.attachedRigidbody != owner.character) return;
            collected = true;
            if (!owner.TryCollectWind()) { collected = false; return; }
            PlayPickupSound();
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void PlayPickupSound()
        {
            if (!pickupSound) return;
            var sfxObject = new GameObject("Wind pickup SFX");
            var source = sfxObject.AddComponent<AudioSource>();
            source.spatialBlend = 0f;
            source.playOnAwake = false;
            source.loop = false;
            source.clip = pickupSound;
            source.Play();
            Destroy(sfxObject, pickupSound.length + 0.1f);
        }
    }
}