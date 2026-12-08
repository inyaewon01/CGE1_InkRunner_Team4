using System.Collections.Generic;
using UnityEngine;

namespace InkRunner.Character
{
    [DefaultExecutionOrder(-100)]
    [RequireComponent(typeof(Rigidbody2D), typeof(CapsuleCollider2D))]
    public sealed class InkRunnerMotor2D : MonoBehaviour
    {
        [SerializeField] private LayerMask groundLayer;
        // Quarter gravity gives roughly twice the fall time over the same distance.
        [SerializeField, Min(0f)] private float gravityScale = 0.5f;
        [SerializeField, Range(0f, 80f)] private float maxSlopeAngle = 55f;
        [SerializeField, Min(0.01f)] private float groundSnapDistance = 0.12f;
        [SerializeField, Min(0.01f)] private float maxStepHeight = 0.15f;
        [SerializeField, Min(0.001f)] private float skinWidth = 0.02f;
        [SerializeField, Min(1f)] private float maxFallSpeed = 12.5f;
        [SerializeField] private bool lockHorizontalPosition = true;

        private readonly List<RaycastHit2D> groundHits = new List<RaycastHit2D>(8);
        private Rigidbody2D body;
        private CapsuleCollider2D capsule;

        public bool IsGrounded { get; private set; }
        public Vector2 GroundNormal { get; private set; } = Vector2.up;

        private void Awake()
        {
            groundLayer = InkRunnerGround.Resolve(groundLayer);
            body = GetComponent<Rigidbody2D>();
            capsule = GetComponent<CapsuleCollider2D>();
            body.bodyType = RigidbodyType2D.Dynamic;
            body.gravityScale = gravityScale;
            body.constraints = RigidbodyConstraints2D.FreezeRotation |
                (lockHorizontalPosition ? RigidbodyConstraints2D.FreezePositionX : RigidbodyConstraints2D.None);
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            capsule.isTrigger = false;
        }

        private void FixedUpdate()
        {
            SimulateMovement(Time.fixedDeltaTime);
        }

        // Physics support is intentionally independent of the Fall animation's 1/2 and 1/4 thresholds.
        public void SimulateMovement(float deltaTime)
        {
            if (deltaTime <= 0f || !body.simulated || !capsule.enabled) return;
            var velocity = body.linearVelocity;
            if (lockHorizontalPosition) velocity.x = 0f;

            var bounds = capsule.bounds;
            var size = new Vector2(Mathf.Max(0.02f, bounds.size.x - skinWidth * 2f),
                Mathf.Max(0.02f, bounds.size.y - skinWidth * 2f));
            var origin = (Vector2)bounds.center + Vector2.up * maxStepHeight;
            var filter = new ContactFilter2D();
            filter.SetLayerMask(groundLayer);
            filter.useTriggers = false;
            groundHits.Clear();
            Physics2D.CapsuleCast(origin, size, capsule.direction, 0f, Vector2.down,
                filter, groundHits, maxStepHeight + groundSnapDistance + skinWidth);

            bool wasGrounded = IsGrounded;
            IsGrounded = false;
            GroundNormal = Vector2.up;
            float minimumNormalY = Mathf.Cos(maxSlopeAngle * Mathf.Deg2Rad);
            foreach (var hit in groundHits)
            {
                if (hit.collider == null || hit.collider.transform.IsChildOf(transform) ||
                    hit.distance <= 0f || hit.normal.y < minimumNormalY) continue;

                float correctionY = hit.centroid.y + skinWidth - bounds.center.y;
                if (correctionY < -groundSnapDistance || correctionY > maxStepHeight) continue;

                Vector2 surfaceVelocity = hit.rigidbody != null
                    ? hit.rigidbody.GetPointVelocity(hit.point)
                    : Vector2.zero;

                // Relative horizontal travel along a slope requires matching vertical travel.
                float slopeVelocityY = surfaceVelocity.y +
                    (surfaceVelocity.x - velocity.x) * hit.normal.x / hit.normal.y;
                // Do not pull a body that is deliberately moving upwards back onto the floor.
                if (!wasGrounded && velocity.y > slopeVelocityY + 1f && correctionY < -skinWidth) continue;

                IsGrounded = true;
                GroundNormal = hit.normal;
                velocity.y = slopeVelocityY + correctionY / deltaTime
                    - Physics2D.gravity.y * body.gravityScale * deltaTime;
                break;
            }

            if (!IsGrounded)
                velocity.y = Mathf.Max(velocity.y, -maxFallSpeed);
            body.linearVelocity = velocity;
        }
    }
}
