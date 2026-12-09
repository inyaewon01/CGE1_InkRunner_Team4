using UnityEngine;

namespace InkRunner.BlackInkPrototype
{
    [DisallowMultipleComponent]
    public sealed class PolearmInkBurst : MonoBehaviour
    {
        [SerializeField] private Material inkMaterial;
        [SerializeField] private Sprite blackDrop, whiteDrop;
        [SerializeField] private Sprite blackBead, whiteBead;

        internal void Emit(Vector2 contact, Vector2 direction, bool white, float bodyHeight, Rigidbody2D actor)
        {
            var tear = white ? whiteDrop : blackDrop;
            var bead = white ? whiteBead : blackBead;
            if (!actor || !tear || !bead || !inkMaterial) return;
            var actorArt = actor.GetComponentInChildren<SpriteRenderer>(true);
            if (!actorArt) return;

            var effect = new GameObject("Polearm death ink");
            effect.transform.SetParent(transform.parent, true);
            effect.transform.position = contact;
            effect.AddComponent<PolearmImpactPlayback>().Prepare(actorArt, direction, bodyHeight,
                inkMaterial, tear, bead, GetComponentInParent<BlackInkTestController>(),
                GetComponentInParent<EndlessInkWorld>());
        }
    }
}
