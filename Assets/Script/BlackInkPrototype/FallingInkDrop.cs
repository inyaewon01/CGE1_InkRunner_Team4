using System.Collections;
using UnityEngine;

namespace InkRunner.BlackInkPrototype
{
    internal struct FallingInkDrop
    {
        internal Vector2 position, velocity;
        internal readonly float diameter, delay;
        internal readonly bool streak;
        internal bool landed;
        private readonly float drag;

        internal FallingInkDrop(Vector2 origin, Vector2 launch, float size, float birth, bool longDrop, float airDrag)
        {
            position = origin;
            velocity = launch;
            diameter = size;
            delay = birth;
            streak = longDrop;
            drag = airDrag;
            landed = false;
        }

        internal void Step(float dt, float height)
        {
            Vector2 oldVelocity = velocity;
            velocity.x *= Mathf.Exp(-drag * dt);
            velocity.y -= 36f * height * dt;
            position += (oldVelocity + velocity) * (0.5f * dt);
        }

        internal ParticleSystem.Particle AsParticle(float age, float height, float end)
        {
            float t = age - delay;
            float stretch = streak
                ? 1.28f + 1.66f * Mathf.Exp(-t * 12f)
                : 1.04f + 0.44f * Mathf.Exp(-t * 14f);
            // A compact drop stretches again as it turns towards the surface.
            stretch += Mathf.Clamp01(-velocity.y / (6f * height)) * 0.35f;
            float alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(end - 0.055f, end, age));
            return new ParticleSystem.Particle
            {
                position = position,
                velocity = velocity,
                rotation = -Vector2.SignedAngle(Vector2.right, velocity),
                startSize3D = new Vector3(diameter * stretch, diameter / Mathf.Sqrt(stretch), 1f),
                startColor = new Color(1f, 1f, 1f, alpha),
                startLifetime = 1f,
                remainingLifetime = 1f
            };
        }

        internal static IEnumerator Spread(RaycastHit2D hit, Vector2 velocity, float diameter, float height,
            Sprite sprite, Material material, int sortingOrder)
        {
            var surface = hit.collider;
            Vector2 tangent = new Vector2(hit.normal.y, -hit.normal.x);
            float along = Vector2.Dot(velocity, tangent);
            float width = diameter * Mathf.Lerp(1.7f, 3.2f, Mathf.Clamp01(Mathf.Abs(along) / (3f * height)));
            float direction = along < 0f ? -1f : 1f;
            // Deposit most of the ink downstream while keeping the contact end wet.
            float centerX = hit.point.x + direction * width * 0.22f * tangent.x;
            float left = Mathf.Max(surface.bounds.min.x, centerX - width * 0.5f * tangent.x);
            float right = Mathf.Min(surface.bounds.max.x, centerX + width * 0.5f * tangent.x);
            width = (right - left) / tangent.x;
            if (width <= 0f) yield break;
            Vector2 center = hit.point + tangent * (((right + left) * 0.5f - hit.point.x) / tangent.x);
            var stain = new GameObject("Ground ink stain");
            float depth = -0.10f * diameter;
            stain.transform.SetPositionAndRotation(center + hit.normal * depth,
                Quaternion.Euler(0f, 0f, Vector2.SignedAngle(Vector2.right, tangent)));
            var art = stain.AddComponent<SpriteRenderer>();
            art.sprite = sprite;
            art.sharedMaterial = material;
            art.flipX = direction < 0f;
            art.sortingOrder = sortingOrder;
            float thickness = Mathf.Min(width * 0.52f, diameter * 0.55f);
            stain.transform.localScale = new Vector3(width / sprite.bounds.size.x, thickness / sprite.bounds.size.y, 1f);
            if (diameter >= height * 0.09f)
            {
                // A little ink laps over the near lip of the stone as the main blot spreads.
                var lip = new GameObject("Ink at surface lip");
                var lipArt = lip.AddComponent<SpriteRenderer>();
                lipArt.sprite = sprite;
                lipArt.sharedMaterial = material;
                lipArt.sortingOrder = sortingOrder;
                lipArt.flipX = direction < 0f;
                float branchWidth = width * Random.Range(0.32f, 0.52f);
                Vector2 branchCenter = center + tangent * (direction * width * 0.11f) - hit.normal * (thickness * 0.33f);
                lip.transform.SetPositionAndRotation(branchCenter,
                    stain.transform.rotation * Quaternion.Euler(0f, 0f, -direction * Random.Range(11f, 23f)));
                lip.transform.localScale = new Vector3(branchWidth / sprite.bounds.size.x, thickness * 0.63f / sprite.bounds.size.y, 1f);
                lip.transform.SetParent(stain.transform, true);
            }
            stain.transform.SetParent(surface.transform, true);
            Vector3 settledScale = stain.transform.localScale;
            Vector3 settledPosition = stain.transform.localPosition;
            Vector3 contactPosition = surface.transform.InverseTransformPoint(hit.point + hit.normal * depth);
            float duration = Mathf.Lerp(0.052f, 0.105f, Mathf.Clamp01(diameter / (height * 0.15f)));
            float start = Time.unscaledTime;
            while (stain)
            {
                float progress = Mathf.Clamp01((Time.unscaledTime - start) / duration);
                float flow = 1f - Mathf.Pow(1f - progress, 3f);
                stain.transform.localPosition = Vector3.Lerp(contactPosition, settledPosition, flow);
                stain.transform.localScale = Vector3.Scale(settledScale,
                    new Vector3(Mathf.Lerp(0.29f, 1f, flow), Mathf.Lerp(1.55f, 1f, flow), 1f));
                if (progress >= 1f) yield break;
                yield return null;
            }
        }
    }
}
