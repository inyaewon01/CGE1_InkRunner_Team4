using System;
using System.Collections.Generic;
using UnityEngine;

namespace InkRunner.BlackInkPrototype
{
    [DisallowMultipleComponent]
    public sealed class ObstacleArtVariants : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer artwork;
        [SerializeField] private Sprite[] alternatives = Array.Empty<Sprite>();
        [SerializeField, Min(0.01f)] private float alternativeScale = 2f;

        [SerializeField, Min(0f)] private float deckInset;

        internal void SeatOnDeck(Transform deck, float width)
        {
            if (deckInset <= 0f || !artwork || !artwork.sprite) return;
            // Use the variant selected by OnEnable, including its imported pivot and mirrored root.
            Bounds art = artwork.bounds;
            float left = deck.position.x + art.extents.x;
            float right = deck.position.x + width - art.extents.x;
            float x = left <= right ? Mathf.Clamp(art.center.x, left, right) : (left + right) * 0.5f;
            Vector3 offset = new Vector3(x - art.center.x, deck.position.y - deckInset - art.min.y, 0f);
            transform.position += offset;
            if (TryGetComponent<Rigidbody2D>(out var body)) body.position = transform.position;
        }

        private sealed class Bag
        {
            public int[] order;
            public int remaining;
            public int previous = -1;
        }

        private static readonly Dictionary<Sprite, Bag> bags = new Dictionary<Sprite, Bag>();
        private static readonly System.Random rng = new System.Random();
        private Sprite original;
        private Vector3 originalScale;
        private BoxCollider2D box;
        private CapsuleCollider2D capsule;
        private Vector2 originalOffset, originalSize;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ClearBags() => bags.Clear();

        private void Awake()
        {
            if (!artwork) return;
            original = artwork.sprite;
            originalScale = artwork.transform.localScale;
            box = GetComponent<BoxCollider2D>();
            capsule = GetComponent<CapsuleCollider2D>();
            if (box) { originalOffset = box.offset; originalSize = box.size; }
            if (capsule) { originalOffset = capsule.offset; originalSize = capsule.size; }
        }

        private void OnEnable()
        {
            if (!original || alternatives.Length == 0) return;
            int index = Draw();
            Sprite next = index == 0 ? original : alternatives[index - 1];
            if (!next) next = original;
            artwork.sprite = next;
            artwork.transform.localScale = next == original ? originalScale :
                Vector3.Scale(originalScale, new Vector3(alternativeScale, alternativeScale, 1f));

            if (!box && !capsule) return;
            Vector2 offset = originalOffset;
            Vector2 size = originalSize;
            if (next != original)
            {
                // Work in the obstacle's local space, including the mirrored rock prefab.
                Bounds b = next.bounds;
                Vector3 center = transform.InverseTransformPoint(artwork.transform.TransformPoint(b.center));
                Vector3 span = transform.InverseTransformVector(artwork.transform.TransformVector(b.size));
                size = new Vector2(Mathf.Abs(span.x) * (box ? 0.88f : 0.84f), Mathf.Abs(span.y) * 0.97f);
                offset = center;
            }
            if (box) { box.offset = offset; box.size = size; }
            if (capsule) { capsule.offset = offset; capsule.size = size; }
        }

        private int Draw()
        {
            int count = alternatives.Length + 1;
            if (!bags.TryGetValue(original, out Bag bag) || bag.order.Length != count)
            {
                bag = new Bag { order = new int[count] };
                bags[original] = bag;
            }
            if (bag.remaining == 0)
            {
                for (int i = 0; i < count; i++) bag.order[i] = i;
                for (int i = count - 1; i > 0; i--)
                {
                    int j = rng.Next(i + 1);
                    (bag.order[i], bag.order[j]) = (bag.order[j], bag.order[i]);
                }
                if (bag.order[count - 1] == bag.previous)
                {
                    int j = rng.Next(count - 1);
                    (bag.order[count - 1], bag.order[j]) = (bag.order[j], bag.order[count - 1]);
                }
                bag.remaining = count;
            }
            return bag.previous = bag.order[--bag.remaining];
        }
    }
}
