using UnityEngine;

namespace InkRunner.BlackInkPrototype
{
    public sealed class PolearmImpactPlayback : MonoBehaviour
    {
        private SpriteRenderer actorArt;
        private GameObject coatMark;
        private Animator animator;
        private Material material;
        private Sprite tear, bead;
        private BlackInkTestController game;
        private EndlessInkWorld world;
        private Vector2 travel;
        private float height;
        private readonly FallingInkDrop[] drops = new FallingInkDrop[10];
        private readonly ParticleSystem.Particle[] streaks = new ParticleSystem.Particle[8];
        private readonly ParticleSystem.Particle[] dots = new ParticleSystem.Particle[8];
        private readonly System.Collections.Generic.List<RaycastHit2D> hits = new System.Collections.Generic.List<RaycastHit2D>(8);
        private ParticleSystem brush, specks;
        private float age;
        private int dropCount;
        private const float LastAirTime = 0.36f;
        private static readonly int Collision = Animator.StringToHash("Collision");

        internal void Prepare(SpriteRenderer actor, Vector2 direction, float bodyHeight, Material ink,
            Sprite longDrop, Sprite roundDrop, BlackInkTestController controller, EndlessInkWorld terrain)
        {
            actorArt = actor;
            animator = actor.GetComponentInParent<Animator>();
            travel = direction.sqrMagnitude > 1e-10f ? direction.normalized : new Vector2(-1f, 0.4f).normalized;
            height = bodyHeight;
            material = ink;
            tear = longDrop;
            bead = roundDrop;
            game = controller;
            world = terrain;
        }

        // The blade can disappear during Fail, and a landing animation can defer Collision.
        // Sample the animator after evaluation and before the first impact pose is rendered.
        private void LateUpdate()
        {
            if (!actorArt || (game && game.State != BlackInkTestController.TrialState.Failed))
            {
                Destroy(gameObject);
                return;
            }
            if (!brush)
            {
                if (animator && animator.isActiveAndEnabled && animator.runtimeAnimatorController &&
                    animator.GetCurrentAnimatorStateInfo(0).shortNameHash != Collision &&
                    animator.GetNextAnimatorStateInfo(0).shortNameHash != Collision) return;
                BeginSpray();
                MarkCoat();
            }
            else
            {
                float end = Mathf.Min(age + Time.unscaledDeltaTime, LastAirTime);
                while (age < end)
                {
                    float next = Mathf.Min(age + 1f / 90f, end);
                    AdvanceDrops(next);
                    age = next;
                }
                if (age >= LastAirTime)
                {
                    brush.Clear();
                    specks.Clear();
                    enabled = false;
                    StartCoroutine(Finish());
                    return;
                }
            }
            DrawDrops();
        }

        private void BeginSpray()
        {
            brush = MakeSystem("Brush drops", tear);
            specks = MakeSystem("Scattered beads", bead);
            float bearing = Vector2.SignedAngle(Vector2.right, travel);
            float split = Random.Range(11f, 21f) * Mathf.Sign(travel.x);
            float mainAngle = bearing + Mathf.Sign(travel.x) * Random.Range(4f, 9f);
            float sideAngle = mainAngle - split;
            AddDrop(mainAngle, Random.Range(4.85f, 5.35f), 0.15f, 0f, true);
            AddDrop(sideAngle, Random.Range(3.45f, 3.95f), 0.10f, 0.006f, true);
            int satellites = Random.Range(4, 7);
            for (int i = 0; i < satellites; i++)
            {
                float angle = (i % 3 == 0 ? sideAngle : mainAngle) + Random.Range(-9f, 10f);
                float diameter = Random.Range(0.031f, 0.067f);
                AddDrop(angle, Random.Range(4.1f, 6.15f), diameter, Random.Range(0.005f, 0.022f), i == 0);
            }
        }

        private void AddDrop(float angle, float speed, float diameter, float delay, bool streak)
        {
            Vector2 axis = Quaternion.Euler(0f, 0f, angle) * Vector2.right;
            // Fine droplets peel away from the same moving tongue of ink.
            Vector2 origin = (Vector2)transform.position + travel * (height * (0.035f + 3.2f * delay));
            drops[dropCount++] = new FallingInkDrop(origin, axis * (height * speed),
                height * diameter, delay, streak, Random.Range(1.3f, 2.45f));
        }

        private void AdvanceDrops(float next)
        {
            var filter = new ContactFilter2D { useTriggers = false };
            for (int i = 0; i < dropCount; i++)
            {
                ref FallingInkDrop drop = ref drops[i];
                float dt = next - Mathf.Max(age, drop.delay);
                if (dt <= 0f || drop.landed) continue;
                Vector2 previous = drop.position;
                drop.Step(dt, height);
                if (drop.position.y >= previous.y) continue;
                Physics2D.Linecast(previous, drop.position, filter, hits);
                foreach (var hit in hits)
                {
                    if (hit.normal.y < 0.55f || hit.fraction <= 0f) continue;
                    bool terrain = world && world.IsPlatformSurface(hit.collider);
                    if (!terrain && !hit.collider.TryGetComponent<InkStrokeGeometry>(out _)) continue;
                    drop.landed = true;
                    if (i < 2 && Vector2.Dot(drop.velocity, hit.normal) < -2f * height)
                    {
                        Vector2 tangent = new Vector2(hit.normal.y, -hit.normal.x);
                        float skid = Vector2.Dot(drop.velocity, tangent) * Random.Range(0.30f, 0.48f);
                        Vector2 kick = tangent * skid + hit.normal * (height * Random.Range(1.05f, 1.45f));
                        drops[dropCount++] = new FallingInkDrop(hit.point + hit.normal * (drop.diameter * 0.12f),
                            kick, drop.diameter * 0.33f, next, false, 2.6f);
                    }
                    StartCoroutine(FallingInkDrop.Spread(hit, drop.velocity, drop.diameter, height,
                        drop.streak ? tear : bead, material, terrain ? 2 : 7));
                    break;
                }
            }
        }

        private void DrawDrops()
        {
            int brushCount = 0, beadCount = 0;
            for (int i = 0; i < dropCount; i++)
            {
                var drop = drops[i];
                if (drop.landed || age < drop.delay) continue;
                var particle = drop.AsParticle(age, height, LastAirTime);
                if (drop.streak) streaks[brushCount++] = particle;
                else dots[beadCount++] = particle;
            }
            brush.SetParticles(streaks, brushCount);
            specks.SetParticles(dots, beadCount);
        }

        private ParticleSystem MakeSystem(string label, Sprite sprite)
        {
            var child = new GameObject(label);
            child.SetActive(false);
            child.transform.SetParent(transform, false);
            var ps = child.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.30f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.useUnscaledTime = true;
            main.startSize3D = true;
            main.maxParticles = drops.Length;
            var emission = ps.emission; emission.enabled = false;
            var shape = ps.shape; shape.enabled = false;
            var sheet = ps.textureSheetAnimation;
            sheet.enabled = true;
            sheet.mode = ParticleSystemAnimationMode.Sprites;
            sheet.AddSprite(sprite);
            var renderer = child.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingLayerID = actorArt.sortingLayerID;
            renderer.sortingOrder = actorArt.sortingOrder + 1;
            child.SetActive(true);
            ps.Play(false);
            // Flight and swept contacts share one clock; render the sampled world-space particles.
            ps.Pause(false);
            return ps;
        }

        private void MarkCoat()
        {
            var sprite = actorArt.sprite;
            if (!sprite) return;
            // In the shared impact canvas the trailing sleeve is near (32%, 29%) from bottom-left.
            Vector2 local = (Vector2.Scale(sprite.rect.size, new Vector2(0.32f, 0.29f)) - sprite.pivot) / sprite.pixelsPerUnit;
            if (actorArt.flipX) local.x = -local.x;
            if (actorArt.flipY) local.y = -local.y;
            var mark = new GameObject("Sleeve ink");
            mark.transform.position = actorArt.transform.TransformPoint(local);
            mark.transform.rotation = Quaternion.Euler(0f, 0f, Vector2.SignedAngle(Vector2.right, travel));
            var art = mark.AddComponent<SpriteRenderer>();
            art.sprite = tear;
            art.sharedMaterial = material;
            art.sortingLayerID = actorArt.sortingLayerID;
            art.sortingOrder = actorArt.sortingOrder + 1;
            mark.transform.localScale = Vector3.one * (height * 0.14f / tear.bounds.size.x);
            mark.transform.SetParent(actorArt.transform, true);
            coatMark = mark;
            StartCoroutine(RemoveCoatMark(mark, sprite));
        }

        private System.Collections.IEnumerator RemoveCoatMark(GameObject mark, Sprite firstPose)
        {
            while (actorArt && actorArt.sprite == firstPose) yield return null;
            if (mark) Destroy(mark);
        }

        private void OnDestroy()
        {
            if (coatMark) Destroy(coatMark);
        }

        private System.Collections.IEnumerator Finish()
        {
            yield return new WaitForSecondsRealtime(0.13f);
            Destroy(gameObject);
        }
    }
}