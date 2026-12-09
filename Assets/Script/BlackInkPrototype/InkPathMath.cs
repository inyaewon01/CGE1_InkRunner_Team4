using UnityEngine;

namespace InkRunner.BlackInkPrototype
{
    /// <summary>Shared generation rules. All distances are in world units, never screen pixels.</summary>
    public static class InkPathMath
    {
        public static float AffordableLength(float available, float costPerUnit)
        {
            return costPerUnit > 0f ? Mathf.Max(0f, available) / costPerUnit : 0f;
        }

        public static Vector2 ClipToBudget(Vector2 start, Vector2 end, float available, float costPerUnit)
        {
            Vector2 delta = end - start;
            float length = delta.magnitude;
            return length > 0f ? start + delta * Mathf.Min(1f, AffordableLength(available, costPerUnit) / length) : start;
        }

        public static bool GentleSegment(Vector2 a, Vector2 b, float maximumSlope)
        {
            Vector2 delta = b - a;
            return Mathf.Abs(delta.x) > 0.00001f &&
                   Mathf.Abs(delta.y) <= Mathf.Abs(delta.x) * Mathf.Tan(maximumSlope * Mathf.Deg2Rad);
        }

        // SAT against the whole convex platform quad, not only its sampled endpoints.
        // Character AABBs are deliberately conservative around the actual capsule.
        public static Vector2 BrushDirection(Vector2 a, Vector2 b) =>
            Mathf.Abs(b.x - a.x) <= 0.00001f ? Vector2.right : Vector2.down;

        internal static bool BrushTouchesCircle(Vector2 a, Vector2 b, Vector2 depth, Vector2 p, float radius)
        {
            Vector2 along = b - a;
            Vector2 delta = p - a;
            float determinant = Cross(along, depth);
            if (Mathf.Abs(determinant) > 0.000001f)
            {
                float u = Cross(delta, depth) / determinant;
                float v = Cross(along, delta) / determinant;
                if (u >= 0f && u <= 1f && v >= 0f && v <= 1f) return true;
            }
            float squared = radius * radius;
            return DistanceToSegmentSquared(p, a, b) <= squared ||
                   DistanceToSegmentSquared(p, a + depth, b + depth) <= squared ||
                   DistanceToSegmentSquared(p, a, a + depth) <= squared ||
                   DistanceToSegmentSquared(p, b, b + depth) <= squared;
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        private static float DistanceToSegmentSquared(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 edge = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, edge) / Mathf.Max(edge.sqrMagnitude, 0.0000001f));
            return (p - (a + edge * t)).sqrMagnitude;
        }

        public static bool BodyIntersectsBounds(Vector2 a, Vector2 b, float thickness, Bounds bounds,
            Vector2 brushDirection = default)
        {
            if (brushDirection == Vector2.zero) brushDirection = Vector2.down;
            Vector2[] quad = { a, b, b + brushDirection * thickness, a + brushDirection * thickness };
            Vector2 center = bounds.center;
            Vector2 extents = bounds.extents;
            if (Separated(quad, center, extents, Vector2.right) || Separated(quad, center, extents, Vector2.up))
                return false;
            for (int i = 0; i < 4; i++)
            {
                Vector2 edge = quad[(i + 1) % 4] - quad[i];
                if (Separated(quad, center, extents, new Vector2(-edge.y, edge.x))) return false;
            }
            return true;
        }

        private static bool Separated(Vector2[] polygon, Vector2 center, Vector2 extents, Vector2 axis)
        {
            float minimum = float.PositiveInfinity, maximum = float.NegativeInfinity;
            foreach (Vector2 point in polygon)
            {
                float projection = Vector2.Dot(point, axis);
                minimum = Mathf.Min(minimum, projection);
                maximum = Mathf.Max(maximum, projection);
            }
            float middle = Vector2.Dot(center, axis);
            float radius = Mathf.Abs(axis.x) * extents.x + Mathf.Abs(axis.y) * extents.y;
            return maximum < middle - radius || minimum > middle + radius;
        }
    }
}
