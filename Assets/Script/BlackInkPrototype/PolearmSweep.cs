using UnityEngine;

namespace InkRunner.BlackInkPrototype
{
    [DisallowMultipleComponent]
    public sealed class PolearmSweep : MonoBehaviour
    {
        internal const float WarningSeconds = 2f;
        internal const float SweepSeconds = 1.45f;
        private const float EntryViewportX = 1.045f;
        internal const float TimeToPlayer = WarningSeconds + SweepSeconds * 0.70f;
        internal static readonly Vector2 WarningViewport = new Vector2(0.952f, 0.56f);
        private const float RadiusToWeaponLength = 0.04356f;
        private const int ArcSegments = 40;
        private static readonly Color Paper = new Color(1f, 0.92f, 0.77f);
        private enum Phase { Waiting, Warning, Swing, Afterglow, Parried, Done }

        internal bool Rising { get; private set; }
        internal Vector2 WarningPosition => Rising ? (Vector2)game.drawingCamera.WorldToViewportPoint(
            new Vector3(AnchorX, floor, 0f)) : WarningViewport;
        private float risingSpeed;
        private float spearOffsetA, spearOffsetB;
        private readonly System.Collections.Generic.List<SpriteRenderer> spearVisuals = new System.Collections.Generic.List<SpriteRenderer>();
        private Vector2 risingStart;
        private Sprite risingSprite;
        private Phase phase;
        private BlackInkTestController game;
        private SpriteRenderer art;
        private AudioSource sound;
        private LineRenderer ring;
        private TrailRenderer inkTrail, edgeTrail;
        private PolearmInkFan fan;
        private Vector2 tip, bladeBase, bladeEnd, previousRunner, parryPoint;
        private Vector3 authoredScale;
        private float floor, radius, bladeRadius, previousProgress;
        private Vector2 previousCamera;
        private double phaseStarted;
        private bool lethal;
        internal float AnchorX { get; private set; }
        internal float WarningTime => phase == Phase.Warning ? (float)(Time.timeAsDouble - phaseStarted) : -1f;

        internal void Configure(BlackInkTestController controller, ObstacleKinematic rotating)
        {
            game = controller;
            floor = transform.parent.position.y;
            AnchorX = transform.position.x;
            lethal = rotating.IsInstantKill;
            rotating.enabled = false;
            GetComponent<Rigidbody2D>().simulated = false;
            authoredScale = transform.localScale;
            var edge = GetComponent<EdgeCollider2D>();
            foreach (var p in edge.points)
            {
                Vector2 v = Vector2.Scale(p + edge.offset, transform.lossyScale);
                if (v.sqrMagnitude > tip.sqrMagnitude) tip = v;
            }
            art = GetComponentInChildren<SpriteRenderer>(true);
            art.enabled = false;
            if (TryGetComponent<Obstacle3Sound>(out var legacySound)) legacySound.enabled = false;
            sound = GetComponentInChildren<AudioSource>(true);
            if (sound) sound.Stop();
        }

        internal void ConfigureRising(BlackInkTestController controller, Sprite source, float speed, float ground, Material outlineMaterial)
        {
            game = controller;
            Rising = true;
            risingSpeed = speed;
            floor = ground;
            AnchorX = transform.position.x;
            lethal = true;
            art = GetComponent<SpriteRenderer>();
            // The original crop is relative to the spear sprite, not the entire atlas page.
            Rect region = source.textureRect;
            var blade = new Rect(region.x + region.width * 0.44f, region.y + region.height * 0.06f,
                region.width * 0.18f, region.height * 0.86f);
            risingSprite = Sprite.Create(source.texture, blade, new Vector2(0.5f, 0f), 100f, 0, SpriteMeshType.FullRect);
            art.sprite = risingSprite;
            float scale = game.characterBodyHeight * 1.5f / risingSprite.bounds.size.y;
            transform.localScale = Vector3.one * scale;
            tip = Vector2.up * (risingSprite.bounds.size.y * scale);
            bladeRadius = game.characterBodyHeight * 0.035f;
            spearOffsetA = 0f;
            spearOffsetB = game.characterBodyHeight * 0.30f;
            for (int spear = 0; spear < 2; spear++)
            {
                float x = (spear == 0 ? spearOffsetA : spearOffsetB) / scale;
                if (spear == 1)
                {
                    var other = new GameObject("Second spear").AddComponent<SpriteRenderer>();
                    other.transform.SetParent(transform, false);
                    other.transform.localPosition = Vector3.right * x;
                    other.sprite = risingSprite;
                    other.sharedMaterial = art.sharedMaterial;
                    other.sortingLayerID = art.sortingLayerID;
                    other.sortingOrder = art.sortingOrder;
                    spearVisuals.Add(other);
                }
                if (!outlineMaterial) continue;
                for (int edge = 0; edge < 8; edge++)
                {
                    float angle = edge * Mathf.PI / 4f;
                    var outline = new GameObject("Spear red outline").AddComponent<SpriteRenderer>();
                    outline.transform.SetParent(transform, false);
                    outline.transform.localPosition = new Vector3(x + Mathf.Cos(angle) * game.characterBodyHeight * 0.06f / scale,
                        Mathf.Sin(angle) * game.characterBodyHeight * 0.06f / scale, 0f);
                    outline.sprite = risingSprite;
                    outline.sharedMaterial = outlineMaterial;
                    outline.sortingLayerID = art.sortingLayerID;
                    outline.sortingOrder = art.sortingOrder - 1;
                    spearVisuals.Add(outline);
                }
            }
            SetSpearVisuals(false);
            art.enabled = false;
        }

        private void SetSpearVisuals(bool visible)
        {
            foreach (var visual in spearVisuals) if (visual) visual.enabled = visible;
        }

        private void OnDestroy()
        {
            if (risingSprite) Destroy(risingSprite);
        }

        internal void Begin()
        {
            phase = Phase.Warning;
            phaseStarted = Time.timeAsDouble;
            radius = Mathf.Clamp(game.drawingCamera.orthographicSize * 0.11f, 0.16f, 0.26f);
        }

        private Vector2 WarningWorld()
        {
            var cam = game.drawingCamera;
            if (Rising) return new Vector2(AnchorX, floor);
            return cam.ViewportToWorldPoint(new Vector3(WarningViewport.x, WarningViewport.y,
                -cam.transform.position.z));
        }

        // The handle is the moving centre of the arc. Project the full weapon from it to the rim.
        private Vector2 WeaponPose(float t, Vector2 cameraPosition, out Vector2 arm)
        {
            var cam = game.drawingCamera;
            float height = 2f * cam.orthographicSize;
            float width = height * cam.aspect;
            float centerY = cameraPosition.y + 0.525f * height;
            float clearance = Mathf.Min(0.025f * height, 0.16f * game.characterBodyHeight);
            float vertical = Mathf.Max(0.1f, centerY - floor - clearance);
            float reach = Mathf.Clamp(vertical / width, 0.22f, 0.40f);
            float player = game.runnerViewportX;

            // Register the rising cutting edge with the running lane at different Game View sizes.
            float contactSin = Mathf.Clamp((centerY - floor - 0.6f * game.characterBodyHeight) /
                (0.98f * vertical), 0.72f, 0.995f);
            float contact = 1f - Mathf.Asin(contactSin) / Mathf.PI;
            float contactCos = Mathf.Cos(Mathf.PI * contact);
            float contactCenter = player - 0.98f * reach * contactCos;
            // Carry the same centre velocity through contact and off screen.
            float centerX = Mathf.LerpUnclamped(EntryViewportX - reach, contactCenter, t / contact);
            float angle = Mathf.PI * t;
            arm = new Vector2(reach * width * Mathf.Cos(angle), -vertical * Mathf.Sin(angle));
            return new Vector2(cameraPosition.x + (centerX - 0.5f) * width, centerY);
        }

        internal void GetSweepBounds(float runnerSpeed, out float left, out float right)
        {
            if (Rising) { left = AnchorX - bladeRadius; right = AnchorX + bladeRadius; return; }
            Vector2 startCamera = (Vector2)game.drawingCamera.transform.position + Vector2.right * (runnerSpeed * WarningSeconds);
            Vector2 endCamera = startCamera + Vector2.right * (runnerSpeed * SweepSeconds);
            Vector2 start = WeaponPose(0f, startCamera, out Vector2 reach);
            Vector2 end = WeaponPose(1f, endCamera, out _);
            left = Mathf.Min(start.x, end.x) - reach.x;
            right = Mathf.Max(start.x, end.x) + reach.x;
        }

        private TrailRenderer Trail(string name, Vector2 position, float width, Color color, float lifetime)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.position = position;
            var line = go.AddComponent<TrailRenderer>();
            line.sharedMaterial = art.sharedMaterial;
            line.sortingLayerID = art.sortingLayerID;
            line.sortingOrder = art.sortingOrder - 1;
            line.time = lifetime;
            line.minVertexDistance = 0.025f;
            line.numCapVertices = 3;
            line.widthMultiplier = width;
            line.widthCurve = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);
            line.startColor = color;
            color.a = 0f;
            line.endColor = color;
            line.Clear();
            return line;
        }

        private static void Arc(LineRenderer l, Vector2 center, float r, float fraction)
        {
            for (int i = 0; i <= ArcSegments; i++)
            {
                float angle = Mathf.PI * (0.5f - 2f * fraction * i / ArcSegments);
                l.SetPosition(i, center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r);
            }
        }

        // Called after the camera follow, only during a running trial.
        internal bool Advance()
        {
            float elapsed = (float)(Time.timeAsDouble - phaseStarted);
            if (phase == Phase.Afterglow)
            {
                float fade = Mathf.Clamp01(elapsed / 0.22f);
                fan.Draw(1f, 1f - fade);
                return fade >= 1f;
            }
            if (phase == Phase.Parried)
            {
                float f = Mathf.Clamp01(elapsed / 0.22f);
                Arc(ring, parryPoint, radius * (0.75f + f), 1f);
                Color c = Paper; c.a = 1f - f;
                ring.startColor = ring.endColor = c;
                return f >= 1f;
            }
            if (phase == Phase.Warning)
            {
                CheckInk();
                if (phase == Phase.Parried || elapsed < WarningSeconds) return false;
                phase = Phase.Swing;
                phaseStarted = Time.timeAsDouble;
                art.enabled = true;
                if (sound && sound.clip) sound.Play();
                previousCamera = game.drawingCamera.transform.position;
                previousProgress = 0f;
                if (Rising)
                {
                    risingStart = new Vector2(AnchorX, game.drawingCamera.ViewportToWorldPoint(
                        new Vector3(0f, 0f, -game.drawingCamera.transform.position.z)).y - tip.y);
                    PoseRising(0f);
                }
                else
                {
                    fan = gameObject.AddComponent<PolearmInkFan>();
                    fan.Initialize(art, game.drawingCamera);
                    Pose(0f, previousCamera);
                }
                if (Rising)
                {
                    inkTrail = Trail("First spear wake", bladeBase + Vector2.right * spearOffsetA,
                        bladeRadius * 1.4f, new Color(0.65f, 0.04f, 0.08f, 0.55f), 0.14f);
                    edgeTrail = Trail("Second spear wake", bladeBase + Vector2.right * spearOffsetB,
                        bladeRadius * 1.4f, new Color(0.65f, 0.04f, 0.08f, 0.55f), 0.14f);
                }
                else
                {
                inkTrail = Trail("Ink wake", Vector2.Lerp(bladeBase, bladeEnd, 0.40f), bladeRadius * 2.6f,
                    new Color(0.27f, 0.13f, 0.16f, 0.60f), 0.48f);
                edgeTrail = Trail("Blade glint", bladeEnd, bladeRadius * 0.54f,
                    new Color(1f, 0.90f, 0.74f, 0.85f), 0.40f);
                }
                previousRunner = game.character.position;
                elapsed = 0f;
            }
            if (phase != Phase.Swing) return true;
            if (Rising)
            {
                Vector2 oldBase = bladeBase, oldEnd = bladeEnd;
                PoseRising(elapsed);
                CheckSweep(oldBase, oldEnd, Vector2.zero, Vector2.zero);
                if (phase != Phase.Swing) return phase == Phase.Done;
                return game.drawingCamera.WorldToViewportPoint(transform.position).y > 1.1f;
            }
            float progress = Mathf.Clamp01(elapsed / SweepSeconds);
            Vector2 cameraNow = game.drawingCamera.transform.position;
            Vector2 runnerNow = game.character.position;
            Vector2 delta = runnerNow - previousRunner;
            // Subdivide the actual arc (and camera travel) so a slow frame cannot cut across the bowl.
            int slices = Mathf.Max(1, Mathf.CeilToInt((progress - previousProgress) * 72f));
            for (int i = 1; i <= slices; i++)
            {
                float f = (float)i / slices;
                Vector2 oldBase = bladeBase, oldEnd = bladeEnd;
                Pose(Mathf.Lerp(previousProgress, progress, f), Vector2.Lerp(previousCamera, cameraNow, f));
                float left = Mathf.Min(Mathf.Min(oldBase.x, oldEnd.x), Mathf.Min(bladeBase.x, bladeEnd.x));
                float right = Mathf.Max(Mathf.Max(oldBase.x, oldEnd.x), Mathf.Max(bladeBase.x, bladeEnd.x));
                if (game.endlessWorld.BridgeOverlaps(left - bladeRadius, right + bladeRadius)) return true;
                CheckSweep(oldBase, oldEnd, delta * (1f - (float)(i - 1) / slices), delta * (1f - f));
                if (phase != Phase.Swing) return phase == Phase.Done;
            }
            previousRunner = runnerNow;
            previousCamera = cameraNow;
            previousProgress = progress;
            fan.Draw(progress, 1f);
            if (progress >= 1f)
            {
                phase = Phase.Afterglow;
                phaseStarted = Time.timeAsDouble;
                art.enabled = false;
                inkTrail.emitting = edgeTrail.emitting = false;
            }
            return false;
        }

        private void PoseRising(float elapsed)
        {
            SetSpearVisuals(true);
            transform.position = risingStart + Vector2.up * (risingSpeed * elapsed);
            bladeBase = (Vector2)transform.position + tip * 0.68f;
            bladeEnd = (Vector2)transform.position + tip * 0.98f;
        }

        private void Pose(float t, Vector2 cameraPosition)
        {
            Vector2 pivot = WeaponPose(t, cameraPosition, out Vector2 blade);
            Quaternion turn = Quaternion.Euler(0f, 0f, Vector2.SignedAngle(tip, blade));
            transform.localScale = authoredScale * (blade.magnitude / Mathf.Max(0.001f, tip.magnitude));
            transform.SetPositionAndRotation(pivot, turn);
            bladeRadius = Mathf.Max(0.001f, blade.magnitude * RadiusToWeaponLength);
            bladeBase = pivot + blade * 0.68f;
            bladeEnd = pivot + blade * 0.98f;
            fan.Sample(t, pivot + blade * 0.06f, bladeEnd, cameraPosition);
        }

        // Cover the sharpened third of the artwork, including the gap between rendered frames.
        private void CheckSweep(Vector2 oldBase, Vector2 oldEnd, Vector2 runnerOffsetA, Vector2 runnerOffsetB)
        {
            if (!Rising) { CheckSweepBlade(oldBase, oldEnd, runnerOffsetA, runnerOffsetB); return; }
            Vector2 centreBase = bladeBase, centreEnd = bladeEnd;
            for (int i = 0; i < 2 && phase == Phase.Swing; i++)
            {
                Vector2 offset = Vector2.right * (i == 0 ? spearOffsetA : spearOffsetB);
                bladeBase = centreBase + offset;
                bladeEnd = centreEnd + offset;
                CheckSweepBlade(oldBase + offset, oldEnd + offset, runnerOffsetA, runnerOffsetB);
            }
            bladeBase = centreBase;
            bladeEnd = centreEnd;
        }

        private void CheckSweepBlade(Vector2 oldBase, Vector2 oldEnd, Vector2 runnerOffsetA, Vector2 runnerOffsetB)
        {
            float runnerTravel = Vector2.Distance(runnerOffsetA, runnerOffsetB);
            float travel = Mathf.Max(Vector2.Distance(oldBase, bladeBase), Vector2.Distance(oldEnd, bladeEnd));
            int steps = Mathf.Max(1, Mathf.CeilToInt((travel + runnerTravel) / bladeRadius));
            int across = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(bladeBase, bladeEnd) / (1.5f * bladeRadius)));
            var body = game.characterBody;
            bool canHit = lethal && game.State == BlackInkTestController.TrialState.Running &&
                !game.DebugRunning && body && body.isActiveAndEnabled;
            for (int i = 0; i <= steps; i++)
            {
                float t = (float)i / steps;
                Vector2 a = Vector2.Lerp(oldBase, bladeBase, t);
                Vector2 b = Vector2.Lerp(oldEnd, bladeEnd, t);
                if (CheckWeaponInk(a, b)) return;
                bool hit = false;
                Vector2 contact = default, direction = default;
                for (int j = 0; j <= across; j++)
                {
                    float along = (float)j / across;
                    Vector2 p = Vector2.Lerp(a, b, along);
                    if (!canHit || hit) continue;
                    Vector2 relative = p + Vector2.Lerp(runnerOffsetA, runnerOffsetB, t);
                    contact = body.ClosestPoint(relative);
                    hit = (contact - relative).sqrMagnitude <= bladeRadius * bladeRadius;
                    if (hit) direction = bladeEnd - oldEnd;
                }
                if (hit)
                {
                    phase = Phase.Done;
                    bool white = game.CurrentFormIsWhite;
                    if (game.character.TryGetComponent<InkWarriorCollision>(out var player))
                        player.Die("장애물(언월도) 충돌");
                    else game.Fail("장애물(언월도) 충돌");
                    if (game.State == BlackInkTestController.TrialState.Failed &&
                        TryGetComponent<PolearmInkBurst>(out var burst))
                        burst.Emit(contact, direction, white, game.characterBodyHeight, game.character);
                    return;
                }
            }
        }

        private float MarkRadius => Mathf.Max(radius, game.drawingCamera.orthographicSize * 0.145f);

        internal void CheckInk()
        {
            if (phase == Phase.Warning)
            {
                Vector2 mark = WarningWorld();
                if (game.TryUseWhiteInkAt(mark, MarkRadius)) Block(mark);
            }
            else if (phase == Phase.Swing) CheckWeaponInk(bladeBase, bladeEnd);
        }

        // White ink can catch the shaft as well as the cutting edge. Only the edge hurts the runner.
        private bool CheckWeaponInk(Vector2 edgeStart, Vector2 edgeEnd)
        {
            Vector2 grip = Vector2.LerpUnclamped(edgeStart, edgeEnd, -0.68f / (0.98f - 0.68f));
            return CheckInkAlong(grip, edgeStart, bladeRadius * 0.55f) ||
                   CheckInkAlong(edgeStart, edgeEnd, bladeRadius);
        }

        private bool CheckInkAlong(Vector2 a, Vector2 b, float contactRadius)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / contactRadius));
            for (int i = 0; i <= steps; i++)
            {
                Vector2 point = Vector2.Lerp(a, b, (float)i / steps);
                if (!game.TryUseWhiteInkAt(point, contactRadius)) continue;
                Block(point);
                return true;
            }
            return false;
        }

        internal void Paint(Vector2 a, Vector2 b, float thickness, Vector2 direction)
        {
            Vector2 depth = (direction == Vector2.zero ? Vector2.down : direction) * thickness;
            if (phase == Phase.Warning)
            {
                Vector2 mark = WarningWorld();
                if (InkPathMath.BrushTouchesCircle(a, b, depth, mark, MarkRadius)) Block(mark);
            }
            else if (phase == Phase.Swing)
            {
                if (Rising)
                {
                    for (int j = 0; j < 2; j++)
                    {
                        Vector2 offset = Vector2.right * (j == 0 ? spearOffsetA : spearOffsetB);
                        Vector2 gripPoint = (Vector2)transform.position + offset;
                        Vector2 endPoint = bladeEnd + offset;
                        int samples = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(gripPoint, endPoint) / bladeRadius));
                        for (int i = 0; i <= samples; i++)
                        {
                            Vector2 point = Vector2.Lerp(gripPoint, endPoint, (float)i / samples);
                            if (InkPathMath.BrushTouchesCircle(a, b, depth, point, bladeRadius)) { Block(point); return; }
                        }
                    }
                    return;
                }
                Vector2 grip = transform.position;
                int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(grip, bladeEnd) / (bladeRadius * 0.55f)));
                for (int i = 0; i <= steps; i++)
                {
                    float fraction = (float)i / steps;
                    Vector2 p = Vector2.Lerp(grip, bladeEnd, fraction);
                    float contactRadius = fraction < 0.68f / 0.98f ? bladeRadius * 0.55f : bladeRadius;
                    if (InkPathMath.BrushTouchesCircle(a, b, depth, p, contactRadius)) { Block(p); return; }
                }
            }
        }

        private void Block(Vector2 point)
        {
            SetSpearVisuals(false);
            art.enabled = false;
            if (fan) fan.Hide();
            if (inkTrail) inkTrail.gameObject.SetActive(false);
            if (edgeTrail) edgeTrail.gameObject.SetActive(false);
            if (sound) sound.Stop();
            phase = Phase.Parried;
            game.AwardObstacleRemoval();
            phaseStarted = Time.timeAsDouble;
            parryPoint = point;
            var go = new GameObject("White ink deflection");
            go.transform.SetParent(transform, false);
            ring = go.AddComponent<LineRenderer>();
            ring.useWorldSpace = true;
            ring.sharedMaterial = art.sharedMaterial;
            ring.sortingLayerID = art.sortingLayerID;
            ring.sortingOrder = 111;
            ring.startWidth = ring.endWidth = radius * 0.18f;
            ring.positionCount = ArcSegments + 1;
            ring.startColor = ring.endColor = Paper;
            Arc(ring, point, radius, 1f);
        }
    }
}
