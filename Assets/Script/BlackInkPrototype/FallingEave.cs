using UnityEngine;

namespace InkRunner.BlackInkPrototype
{
    [RequireComponent(typeof(SpriteRenderer), typeof(BoxCollider2D), typeof(Rigidbody2D))]
    public sealed class FallingEave : MonoBehaviour
    {
        private const int BurningFrame = 4;
        private const float ImpactFrameSeconds = 0.09f;
        private Sprite[] frames;
        private SpriteRenderer art;
        private BoxCollider2D hitbox;
        private Rigidbody2D body;
        private BlackInkTestController game;
        private Vector2 landing;
        private float travelSpeed, frameTime;
        private int frame;

        internal void Launch(Sprite[] sequence, Vector2 target, float flightSeconds, Material material,
            BlackInkTestController controller)
        {
            frames = sequence;
            landing = target;
            game = controller;
            art = GetComponent<SpriteRenderer>();
            art.sortingOrder = 4;
            art.flipX = target.x > transform.position.x;
            if (material) art.sharedMaterial = material;
            hitbox = GetComponent<BoxCollider2D>();
            hitbox.isTrigger = true;
            body = GetComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            body.gravityScale = 0f;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            body.position = transform.position;
            travelSpeed = Vector2.Distance(body.position, landing) / flightSeconds;
            transform.localScale = Vector3.one * (0.76f / frames[BurningFrame].bounds.size.x);
            Show(0);
            gameObject.AddComponent<Obstacle>();
        }

        private void FixedUpdate()
        {
            if (frames == null || frame == BurningFrame ||
                (game && game.State != BlackInkTestController.TrialState.Running)) return;

            if (frame == 0)
            {
                Vector2 next = Vector2.MoveTowards(body.position, landing, travelSpeed * Time.fixedDeltaTime);
                body.MovePosition(next);
                if (next == landing) Show(1);
                return;
            }

            frameTime += Time.fixedDeltaTime;
            if (frameTime >= ImpactFrameSeconds)
            {
                frameTime -= ImpactFrameSeconds;
                Show(frame + 1);
            }
        }

        private void Show(int index)
        {
            frame = index;
            art.sprite = frames[frame];
            Bounds bounds = art.sprite.bounds;
            hitbox.size = Vector2.Scale(bounds.size, new Vector2(0.84f, 0.87f));
            hitbox.offset = new Vector2(art.flipX ? -bounds.center.x : bounds.center.x, bounds.center.y);
        }
    }
}