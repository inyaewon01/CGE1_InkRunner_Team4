using System.Collections.Generic;
using UnityEngine;

namespace InkRunner.BlackInkPrototype
{
    /// <summary>
    /// A bounded stream of stationary platform art. The runner and camera advance through
    /// world coordinates; generated ink therefore stays attached to the place it was drawn.
    /// </summary>
    public sealed class EndlessInkWorld : MonoBehaviour
    {
        [Header("Original supplied artwork, in numeric filename order")]
        public Sprite[] platformSprites = new Sprite[6];
        public Sprite[] obstacleSprites = new Sprite[2];
        public Material spriteMaterial;

        [System.Serializable]
        private struct TerrainVariant
        {
            public Sprite deck;
            public Sprite frontRail;
            [Tooltip("Walk heights sampled from left to right, in fractions of deck width.")]
            public float[] deckHeights;
            public Sprite leftApproach;
            public Sprite rightApproach;
        }

        [Tooltip("A deck uses a left-edge pivot on its walking plane. Bridge approaches share that plane.")]
        [SerializeField] private TerrainVariant[] terrainVariants = new TerrainVariant[0];
        [SerializeField] private Sprite startPlatformSprite;

        [Header("Platform dimensions (100 screen pixels = 1 world unit)")]
        [Min(0.5f)] public float minimumPlatformWidth = 2.0f;
        [Min(0.5f)] public float maximumPlatformWidth = 3.6f;
        [Tooltip("Scales platform art and its walkable edge together.")]
        [Min(0.01f)] public float platformScale = 1f;
        [Tooltip("Minimum clear distance between walking edges. 1.5 units = 150 pixels at the test scene's 100 PPU.")]
        [Min(0f)] public float minimumPlatformGap = 1.5f;
        [Tooltip("Maximum clear distance between walking edges. Each gap is sampled independently; 2.5 units = 250 pixels.")]
        [Min(0f)] public float maximumPlatformGap = 2.5f;
        [Min(1f)] public float generateAheadDistance = 6f;
        [Min(1f)] public float cleanupBehindDistance = 4f;
        [Min(8)] public int maximumActivePlatforms = 32;

        [Header("Obstacle spawning settings")]
        [Range(1, 6)] public int minimumPlatformsBetweenObstacles = 1;
        [Range(1, 6)] public int maximumPlatformsBetweenObstacles = 3;
        [Min(0.1f)] public float minimumObstacleHeight = 0.55f;
        [Min(0.1f)] public float maximumObstacleHeight = 0.95f;
        [Tooltip("Height of the rotating polearm pivot above its supporting platform.")]
        [Min(0.1f)] public float polearmPivotHeight = 1.8f;

        [Tooltip("?? obstacle_1, obstacle_2 . ? ????? ?? ? ??? ?????.\n" +
                 "SpriteRenderer · BoxCollider2D · Obstacle ????? ??? ????? ?????.\n" +
                 "?? ?? ?? ??? ??(?? ??) ???? ?????.")]
        public GameObject[] obstaclePrefabs = new GameObject[0];
        [Tooltip("Unique painted cells required out of ten cells across an obstacle's base.")]
        [Range(0.1f, 1f)] public float whiteInkCoverageThreshold = 0.6f;

        [Header("Rising spears (later stages only)")]
        public Texture2D risingSpearTexture;
        [Min(0.1f)] public float risingSpearSpeed = 1.5f;
        [Min(10f)] public float risingSpearCooldown = 10f;
        public Material risingSpearMaterial;
        [Header("Falling eaves (stage three)")]
        [SerializeField] private Sprite[] fallingEaveFrames = new Sprite[0];
        private int eaveSitesPassed;
        [Header("Stage 3 falling eave start (viewport coordinates)")]
        public Vector2 eaveSpawnViewportX = new Vector2(0.2f, 1f);
        public Vector2 eaveSpawnViewportY = new Vector2(1.03f, 1.18f);
        private double nextEaveReady;

        private double nextSpearReady;
        internal Vector2 PolearmWarningViewport => activePolearm != null ? activePolearm.sweep.WarningPosition : PolearmSweep.WarningViewport;
        internal bool RisingSpearWarning => activePolearm != null && activePolearm.sweep.Rising;

        [Header("Wind pickups")]
        public Sprite windItemSprite;
        public Vector2 windItemSize = new Vector2(0.5f, 0.5f);
        [Min(1)] public int windPlatformInterval = 4;
        public AudioClip windPickupSound;

        [Header("Wind use presentation")]
        public Texture2D windEffectAtlas;
        public AudioClip windUseSound;
        [Min(0.05f)] public float windEffectDuration = 1.2f;
        [Min(1f)] public float windAnimationFPS = 21.6667f;
        public float windScreenTravel = 2600f;
        [Range(0f, 1f)] public float windOpacity = 0.3f;
        [Min(0.01f)] public float windRemovalDuration = 0.3f;
        public float windObstacleDrift = 0.5f;

        private int ObstacleVariantCount => Mathf.Max(obstacleSprites.Length, obstaclePrefabs != null ? obstaclePrefabs.Length : 0);

        public int ActivePlatformCount => platforms.Count;
        internal float PolearmWarningTime => activePolearm != null ? activePolearm.sweep.WarningTime : -1f;
        public int ActiveObstacleCount { get; private set; }
        public int TotalPlatformsCreated { get; private set; }
        /// <summary>Bit N records whether platform_N+1 has appeared since the last Reset.</summary>
        public int VisibleVariantsMask { get; private set; }
        /// <summary>Bit N records whether obstacle_N+1 has appeared since the last Reset.</summary>
        public int ObstacleVariantsMask { get; private set; }
        public float ActiveLeftmost => platforms.Count > 0 ? platforms[0].left : spawnPoint.x;
        public float Rightmost => platforms.Count > 0 ? platforms[platforms.Count - 1].right : spawnPoint.x;
        public float DistanceTravelled => runner ? Mathf.Max(0f, runner.position.x - spawnPoint.x) : 0f;

        // Full PNGs retain their original transparent margins. These source landmarks
        // identify the stone lip's left/right edges and walking plane, without changing pixels.
        // Each vector is (left / image width, right / image width, top / image height),
        // where top is measured from the BOTTOM as in Unity's Sprite coordinate system.
        private static readonly Vector3[] PlatformLandmarks =
        {
            new Vector3(42f / 768f, 734f / 768f, 1f - 232f / 2048f),
            new Vector3(59f / 768f, 710f / 768f, 1f - 260f / 2048f),
            new Vector3(74f / 992f, 913f / 992f, 1f - 284f / 1586f),
            new Vector3(82f / 992f, 930f / 992f, 1f - 203f / 1586f),
            new Vector3(59f / 1659f, 1600f / 1659f, 1f - 173f / 948f),
            new Vector3(70f / 1659f, 1613f / 1659f, 1f - 220f / 948f)
        };

        // (bottom, top) of the visible object, normalized from the bottom of its PNG.
        private static readonly Vector2[] ObstacleLandmarks =
        {
            new Vector2(1f - 1148f / 1215f, 1f - 80f / 1215f),
            new Vector2(1f - 1526f / 1536f, 1f - 20f / 1536f)
        };

        private sealed class Platform
        {
            public GameObject root;
            public float left, right;
            public bool hasObstacle;
            public bool isBridge;
            public GameObject obstacle;
            public PolearmSweep sweep;
            public float? eaveLandingX;
            public FallingEave eave;
            public int paintedCells;
            public int paintedCellCount;
        }

        private readonly List<Platform> platforms = new List<Platform>();
        private readonly List<GameObject> flyingObstacles = new List<GameObject>();
        private readonly List<int> variantBag = new List<int>();
        private readonly List<int> bridgeVariants = new List<int>();
        // Fixed world dimensions for both colourways; only the masonry uses platformScale.
        private const float BridgeLength = 3.74f;
        private const float BridgeSeatDepth = 0.039f;
        private int platformsBeforeBridge;
        [SerializeField, HideInInspector] private Transform generatedRoot;
        internal bool IsPlatformSurface(Collider2D surface) =>
            generatedRoot && surface is EdgeCollider2D && surface.transform.parent == generatedRoot;
        private Camera worldCamera;
        private Rigidbody2D runner;
        private BuildingSpawner buildings;
        private BlackInkTestController controller;
        private Platform activePolearm;
        private PhysicsMaterial2D groundMaterial;
        private System.Random random;
        private Vector2 spawnPoint;
        private float nextLeft, previousGap, previousDeckY;
        private int platformsUntilObstacle, nextObstacleVariant, previousPlatformVariant = -1;
        private bool hasRunnerStartedMoving;
        private bool flyingObstacleSpawned;

        private EdgeCollider2D exitSurface;

        internal bool StageExitQueued { get; set; }

        internal void FinishExitApproach()
        {
            CancelPolearm();
            foreach (var flying in flyingObstacles)
                RemoveOwnedObject(flying);
            flyingObstacles.Clear();
        }

        internal bool HasReachedExit()
        {
            return exitSurface && runner && runner.position.x >= exitSurface.bounds.min.x;
        }

        public void Initialize(Camera camera, Rigidbody2D character, PhysicsMaterial2D material,
            BlackInkTestController game = null)
        {
            worldCamera = camera;
            runner = character;
            groundMaterial = material;
            controller = game;
            foreach (var spawner in FindObjectsByType<BuildingSpawner>(FindObjectsSortMode.None))
            {
                if (spawner.gameObject.scene != gameObject.scene) continue;
                buildings = spawner;
                break;
            }
        }

        /// <param name="bodyFoot">World position of the runner's feet at the start.</param>
        public void ResetWorld(Vector2 bodyFoot)
        {
            exitSurface = null;
            StageExitQueued = false;
            nextSpearReady = 0d;
            eaveSitesPassed = 0;
            nextEaveReady = 0d;
            ClearGeneratedPlatforms();
            if (buildings) buildings.ResetLayout();
            spawnPoint = bodyFoot;
            random = new System.Random(System.Guid.NewGuid().GetHashCode());
            variantBag.Clear();
            bridgeVariants.Clear();
            for (int i = 0; i < terrainVariants.Length; i++)
                if (terrainVariants[i].deck && terrainVariants[i].frontRail &&
                    terrainVariants[i].leftApproach && terrainVariants[i].rightApproach &&
                    terrainVariants[i].deckHeights != null && terrainVariants[i].deckHeights.Length >= 2)
                    bridgeVariants.Add(i);
            if (bridgeVariants.Count > 0)
            {
                platformsBeforeBridge = random.Next(8, 11);
            }
            previousPlatformVariant = -1;
            TotalPlatformsCreated = ActiveObstacleCount = 0;
            VisibleVariantsMask = ObstacleVariantsMask = 0;
            platformsUntilObstacle = 2;
            previousGap = 0f;
            hasRunnerStartedMoving = false;
            flyingObstacleSpawned = false;
            nextObstacleVariant = random.Next(Mathf.Max(1, ObstacleVariantCount));
            float left = worldCamera ? CameraEdge(0f) : bodyFoot.x - 2f;
            nextLeft = Mathf.Min(left - 1f, bodyFoot.x - 0.75f);
            var container = new GameObject("Generated platforms (bounded stream)");
            generatedRoot = container.transform;
            generatedRoot.SetParent(transform, false);
            Tick();
            Physics2D.SyncTransforms();
        }

        /// <summary>Call after advancing the camera; generates ahead and releases offscreen art.</summary>
        public void Tick()
        {
            if (random == null || !generatedRoot) return;
            float cameraLeft = worldCamera ? CameraEdge(0f) : spawnPoint.x - 2f;
            float cameraRight = worldCamera ? CameraEdge(1f) : spawnPoint.x + 20f;
            float safeBehind = Mathf.Min(cameraLeft - cleanupBehindDistance,
                runner ? runner.position.x - cleanupBehindDistance : cameraLeft - cleanupBehindDistance);
            while (platforms.Count > 0 && platforms[0].right < safeBehind)
                ReleaseFirst();

            // A reset, test teleport, or large camera jump should populate the new view
            // immediately instead of spending frames allocating already invisible tiles.
            if (platforms.Count == 0)
            {
                float visibleStart = Mathf.Min(cameraLeft - 1f,
                    runner ? runner.position.x - 0.75f : cameraLeft - 1f);
                nextLeft = Mathf.Max(nextLeft, visibleStart);
            }

            float targetRight = cameraRight + generateAheadDistance;
            int limit = Mathf.Max(8, maximumActivePlatforms);
            while (!exitSurface && nextLeft < targetRight && platforms.Count < limit)
            {
                if (StageExitQueued)
                    nextLeft = Mathf.Max(nextLeft, cameraRight + 0.25f);
                CreatePlatform(StageExitQueued);
            }

            // Inkwarrior? ???? ??? ???? ?? ???(obstacle_4)? ??? ???? ????
            if (!hasRunnerStartedMoving && runner && runner.position.x > spawnPoint.x + 0.05f)
            {
                hasRunnerStartedMoving = true;
            }

            if (!StageExitQueued && hasRunnerStartedMoving && !flyingObstacleSpawned)
            {
                flyingObstacleSpawned = true;
                SpawnFlyingObstaclesFromPrefabs(cameraRight);
            }

            if (hasRunnerStartedMoving && !StageExitQueued && fallingEaveFrames.Length == 5)
                TryDropEave();
            if (hasRunnerStartedMoving && controller && (!StageExitQueued || activePolearm != null)) TickPolearm();
        }

        private void TryDropEave()
        {
            if (!worldCamera || !runner || Time.timeAsDouble < nextEaveReady) return;
            float depth = Mathf.Abs(worldCamera.transform.position.z - transform.position.z);
            Vector3 top = worldCamera.ViewportToWorldPoint(new Vector3(0.8f, 1.02f, depth));
            float minLead = Mathf.Max(1.25f, controller ? controller.CurrentRunSpeed * 0.85f : 1.5f);
            foreach (var platform in platforms)
            {
                if (!platform.eaveLandingX.HasValue) continue;
                float x = platform.eaveLandingX.Value;
                if (x > top.x) break;
                platform.eaveLandingX = null;
                if (x < runner.position.x + minLead) continue;

                Vector2 target = new Vector2(x, platform.root.transform.position.y);
                float height = Mathf.Max(1f, top.y - target.y) + RandomRange(0f, 0.3f);
                Vector2 start = target + new Vector2(height * RandomRange(0.65f, 0.95f), height);
                if (gameObject.scene.name == "Ingame3")
                {
                    float minX = Mathf.Min(eaveSpawnViewportX.x, eaveSpawnViewportX.y);
                    float maxX = Mathf.Max(eaveSpawnViewportX.x, eaveSpawnViewportX.y);
                    float targetX = worldCamera.WorldToViewportPoint(target).x;
                    bool fromLeft = random.Next(2) == 0;
                    bool canStartLeft = minX < targetX - 0.05f;
                    bool canStartRight = maxX > targetX + 0.05f;
                    if (!canStartLeft) fromLeft = false;
                    else if (!canStartRight) fromLeft = true;
                    float startX = canStartLeft || canStartRight
                        ? (fromLeft ? RandomRange(minX, Mathf.Min(maxX, targetX - 0.05f))
                            : RandomRange(Mathf.Max(minX, targetX + 0.05f), maxX))
                        : RandomRange(minX, maxX);
                    float minY = Mathf.Max(1.03f, Mathf.Min(eaveSpawnViewportY.x, eaveSpawnViewportY.y));
                    float maxY = Mathf.Max(minY, Mathf.Max(eaveSpawnViewportY.x, eaveSpawnViewportY.y));
                    start = worldCamera.ViewportToWorldPoint(new Vector3(startX, RandomRange(minY, maxY), depth));
                }
                var debris = new GameObject("Falling eave");
                debris.transform.SetParent(platform.root.transform, false);
                debris.transform.position = new Vector3(start.x, start.y, platform.root.transform.position.z);
                platform.eave = debris.AddComponent<FallingEave>();
                platform.eave.Launch(fallingEaveFrames, target, RandomRange(0.80f, 1.04f), spriteMaterial, controller);
                platform.obstacle = debris;
                platform.hasObstacle = true;
                ActiveObstacleCount++;
                nextEaveReady = Time.timeAsDouble + 2.8f;
                return;
            }
        }

        private void TickPolearm()
        {
            if (activePolearm != null)
            {
                if (activePolearm.sweep.Advance()) CancelPolearm();
                return;
            }

            float runnerX = runner.position.x;
            float speed = controller.CurrentRunSpeed;
            foreach (var platform in platforms)
            {
                if (!platform.hasObstacle || !platform.sweep) continue;
                float ahead = platform.sweep.AnchorX - runnerX;
                float triggerLead = PolearmSweep.TimeToPlayer + (platform.sweep.Rising ? 0.6f : 0f);
                if (ahead > speed * triggerLead) return;
                // Skip encounters passed by a teleport or whose predicted slash crosses a bridge.
                platform.sweep.GetSweepBounds(speed, out float left, out float right);
                if (ahead < 0f || BridgeOverlaps(left - 0.25f, right + 0.25f))
                {
                    RemovePlatformObstacle(platform);
                    continue;
                }
                if (platform.sweep.Rising && Time.timeAsDouble < nextSpearReady)
                {
                    RemovePlatformObstacle(platform);
                    continue;
                }
                activePolearm = platform;
                platform.sweep.Begin();
                if (platform.sweep.Rising)
                    nextSpearReady = Time.timeAsDouble + PolearmSweep.WarningSeconds + Mathf.Max(10f, risingSpearCooldown);
                return;
            }
        }

        internal bool BridgeOverlaps(float left, float right)
        {
            foreach (var p in platforms)
                if (p.isBridge && left <= p.right && right >= p.left) return true;
            return false;
        }

        internal void ClearVisibleObstacles()
        {
            if (!worldCamera) return;
            WindUsePresentation.Play(generatedRoot, worldCamera, windEffectAtlas, windUseSound,
                windEffectDuration, windAnimationFPS, windScreenTravel, windOpacity);
            var planes = GeometryUtility.CalculateFrustumPlanes(worldCamera);
            // A visible warning owns its future attack; cancel the encounter, not just its UI.
            if (activePolearm != null && activePolearm.sweep.WarningTime >= 0f)
            {
                Vector2 warning = activePolearm.sweep.WarningPosition;
                if (warning.x >= 0f && warning.x <= 1f && warning.y >= 0f && warning.y <= 1f)
                {
                    WindUsePresentation.FadeObstacle(activePolearm.obstacle, generatedRoot, windRemovalDuration, windObstacleDrift);
                    CancelPolearm();
                }
            }
            foreach (var platform in platforms)
            {
                if (!platform.hasObstacle || !VisibleObstacle(platform.obstacle, planes)) continue;
                WindUsePresentation.FadeObstacle(platform.obstacle, generatedRoot, windRemovalDuration, windObstacleDrift);
                if (platform == activePolearm) CancelPolearm();
                else RemovePlatformObstacle(platform);
            }
            foreach (var flying in flyingObstacles)
            {
                if (!VisibleObstacle(flying, planes)) continue;
                WindUsePresentation.FadeObstacle(flying, generatedRoot, windRemovalDuration, windObstacleDrift);
                ClearMovingObstacle(flying);
            }
            // Also cover authored hazards outside the world's generated lists.
            foreach (var behaviour in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                if (!(behaviour is Obstacle) && !(behaviour is ObstacleKinematic) &&
                    !(behaviour is InkRunner.Character.InkRunnerObstacle)) continue;
                if (behaviour.gameObject.scene != gameObject.scene || !VisibleObstacle(behaviour.gameObject, planes)) continue;
                WindUsePresentation.FadeObstacle(behaviour.gameObject, generatedRoot, windRemovalDuration, windObstacleDrift);
                ClearMovingObstacle(behaviour.gameObject);
            }
        }

        private static bool VisibleObstacle(GameObject obstacle, Plane[] planes)
        {
            if (!obstacle || !obstacle.activeInHierarchy) return false;
            foreach (var renderer in obstacle.GetComponentsInChildren<Renderer>())
                if (renderer.enabled && GeometryUtility.TestPlanesAABB(planes, renderer.bounds)) return true;
            return false;
        }

        private static void ClearMovingObstacle(GameObject obstacle)
        {
            var flying = obstacle.GetComponentInParent<ObstacleFlyLeft>();
            // Retain the existing delayed respawn cycle; never respawn at the cleared position.
            if (flying) flying.ReturnToPool();
            else obstacle.SetActive(false);
        }
        internal void CheckPolearmInk()
        {
            if (activePolearm != null) activePolearm.sweep.CheckInk();
        }

        internal void CancelPolearm()
        {
            if (activePolearm == null) return;
            var platform = activePolearm;
            activePolearm = null;
            RemovePlatformObstacle(platform);
        }

        private void RemovePlatformObstacle(Platform platform, bool erased = false)
        {
            if (!platform.hasObstacle) return;
            platform.hasObstacle = false;
            ActiveObstacleCount--;
            if (platform.obstacle) platform.obstacle.SetActive(false);
            if (erased && controller) controller.AwardObstacleRemoval();
        }

        private static bool IsFlyingObstaclePrefab(GameObject prefab) =>
            prefab != null && (prefab.GetComponent<ObstacleFlyLeft>() != null ||
                               prefab.name.StartsWith("obstacle_4", System.StringComparison.OrdinalIgnoreCase));

        private void SpawnFlyingObstaclesFromPrefabs(float cameraRight)
        {
            if (obstaclePrefabs == null || !generatedRoot) return;

            for (int i = 0; i < obstaclePrefabs.Length; i++)
            {
                GameObject prefab = obstaclePrefabs[i];
                if (!IsFlyingObstaclePrefab(prefab)) continue;

                GameObject instance = Object.Instantiate(prefab, generatedRoot);
                instance.name = $"obstacle_{i + 1}";

                if (instance.TryGetComponent<ObstacleFlyLeft>(out var flyLeft))
                {
                    flyLeft.SpawnAt(flyLeft.GetNextSpawnPosition());
                }
                else
                {
                    float x = ClearBridgeSpawnX(cameraRight + 1.5f, instance.GetComponentInChildren<SpriteRenderer>());
                    instance.transform.position = new Vector3(x, RandomRange(0.2843376f, 3.5f), 0f);
                    instance.SetActive(true);
                }

                flyingObstacles.Add(instance);
                ObstacleVariantsMask |= 1 << i;
            }
        }

        private float CameraEdge(float viewportX)
        {
            float distance = Mathf.Abs(worldCamera.transform.position.z - transform.position.z);
            return worldCamera.ViewportToWorldPoint(new Vector3(viewportX, 0.5f, distance)).x;
        }

        private void CreatePlatform(bool stageExit = false)
        {
            bool useStartSprite = (stageExit || TotalPlatformsCreated == 0) && startPlatformSprite;
            int variant = useStartSprite ? -1 : TakePlatformVariant();
            TerrainVariant terrain = default;
            if (useStartSprite)
                terrain.deck = startPlatformSprite;
            else if (terrainVariants.Length > 0 && variant >= 0)
                terrain = terrainVariants[variant];
            bool useTerrainVariants = terrain.deck != null;
            Sprite sprite = useTerrainVariants ? terrain.deck : (variant >= 0 ? platformSprites[variant] : null);
            float deckWidth = useTerrainVariants
                ? (terrain.frontRail ? BridgeLength : WalkingWidth(sprite) * platformScale)
                : RandomRange(Mathf.Max(0.5f, minimumPlatformWidth),
                    Mathf.Max(minimumPlatformWidth, maximumPlatformWidth)) * platformScale;
            int deckCount = 1;
            if (TotalPlatformsCreated == 0 && !terrain.frontRail)
            {
                float requiredWidth = (spawnPoint.x - nextLeft + 1.5f) * Mathf.Max(1f, platformScale);
                if (!useStartSprite && useTerrainVariants && !terrain.frontRail)
                    deckCount = Mathf.Max(1, Mathf.CeilToInt(requiredWidth / deckWidth));
                else
                    deckWidth = Mathf.Max(deckWidth, requiredWidth);
            }
            if (stageExit)
            {
                // Repeat the start artwork at its native scale across the entire fixed-camera exit.
                float exitWidth = CameraEdge(1f) - CameraEdge(0f) + 4f;
                deckCount = Mathf.Max(1, Mathf.CeilToInt(exitWidth / deckWidth));
            }
            float width = deckWidth * deckCount;
            float leftWidth = 0f, rightWidth = 0f, deckStart = 0f, rightStart = 0f;
            Vector2[] walkingEdge;
            if (terrain.frontRail)
            {
                leftWidth = WalkingWidth(terrain.leftApproach) * platformScale;
                rightWidth = WalkingWidth(terrain.rightApproach) * platformScale;
                var exposed = ExposedBridgeProfile(terrain.deckHeights);
                deckStart = leftWidth - exposed[0].x;
                rightStart = deckStart + exposed[exposed.Count - 1].x;
                width = rightStart + rightWidth;
                walkingEdge = new Vector2[exposed.Count + 2];
                for (int i = 0; i < exposed.Count; i++)
                    walkingEdge[i + 1] = exposed[i] + Vector2.right * deckStart;
                walkingEdge[walkingEdge.Length - 1] = Vector2.right * width;
            }
            else walkingEdge = new[] { Vector2.zero, Vector2.right * width };
            float gapAfter = RandomRange(Mathf.Max(0f, minimumPlatformGap),
                Mathf.Max(Mathf.Max(0f, minimumPlatformGap), maximumPlatformGap));
            string platformName = stageExit ? "Stage exit" : useStartSprite ? "Start" : $"platform_{variant + 1}";
            GameObject platformObject = new GameObject($"Platform {TotalPlatformsCreated + 1:0000} - {platformName}");
            platformObject.transform.SetParent(generatedRoot, false);
            float deckY = spawnPoint.y;
            if (TotalPlatformsCreated > 0 && controller && worldCamera)
            {
                float limit = controller.characterBodyHeight * 1.1f;
                float depth = Mathf.Abs(worldCamera.transform.position.z - transform.position.z);
                float bottom = worldCamera.ViewportToWorldPoint(new Vector3(0.5f, 0.09f, depth)).y;
                float top = worldCamera.ViewportToWorldPoint(new Vector3(0.5f, 0.62f, depth)).y;
                if (previousGap <= 0.0001f)
                    deckY = previousDeckY;
                else if (stageExit)
                    deckY = Mathf.MoveTowards(previousDeckY, spawnPoint.y, limit);
                else
                {
                    // Preserve the sampled step size by reversing direction at the screen limits.
                    float delta = RandomRange(-limit, limit);
                    deckY = previousDeckY + delta;
                    if (deckY < bottom || deckY > top)
                        deckY = previousDeckY - delta;
                }
                deckY = Mathf.Clamp(deckY, bottom, top);
            }
            previousDeckY = deckY;
            platformObject.transform.position = new Vector3(nextLeft, deckY, transform.position.z);

            // A single edge follows both landings and the bridge crown without collider seams.
            // Adjacent edge hints keep contacts smooth across zero-gap tile boundaries.
            EdgeCollider2D surface = platformObject.AddComponent<EdgeCollider2D>();
            surface.points = walkingEdge;
            if (stageExit)
            {
                exitSurface = surface;
                if (controller) controller.EnterExitRun();
            }
            surface.sharedMaterial = groundMaterial;
            surface.edgeRadius = 0f;
            surface.useAdjacentStartPoint = TotalPlatformsCreated > 0 && previousGap <= 0.0001f;
            surface.useAdjacentEndPoint = gapAfter <= 0.0001f;
            surface.adjacentStartPoint = new Vector2(-1f, 0f);
            surface.adjacentEndPoint = new Vector2(width + 1f, 0f);

            if (useTerrainVariants)
            {
                Transform parent = platformObject.transform;
                if (terrain.frontRail)
                {
                    AddTerrainPiece(parent, terrain.leftApproach, 0f, leftWidth);
                    AddTerrainPiece(parent, terrain.rightApproach, rightStart, rightWidth);
                    float artScale = BridgeLength / WalkingWidth(terrain.deck);
                    AddBridgePiece(parent, terrain.deck, deckStart, artScale, false);
                    AddBridgePiece(parent, terrain.frontRail, deckStart, artScale, true);
                }
                else
                {
                    for (int i = 0; i < deckCount; i++)
                        AddTerrainPiece(parent, terrain.deck, i * deckWidth, deckWidth);
                }
                if (!useStartSprite) VisibleVariantsMask |= 1 << variant;
            }
            else if (sprite)
            {
                Vector3 landmark = variant < PlatformLandmarks.Length ? PlatformLandmarks[variant] : new Vector3(0f, 1f, 1f);
                Bounds bounds = sprite.bounds;
                float scale = width / Mathf.Max(0.001f, bounds.size.x * (landmark.y - landmark.x));
                var visual = new GameObject(sprite.name + " (original aspect ratio)");
                visual.transform.SetParent(platformObject.transform, false);
                visual.transform.localScale = new Vector3(scale, scale, 1f);
                visual.transform.localPosition = new Vector3(
                    -(bounds.min.x + bounds.size.x * landmark.x) * scale,
                    -(bounds.min.y + bounds.size.y * landmark.z) * scale, 0f);
                AddSpriteRenderer(visual, sprite, 1);
                VisibleVariantsMask |= 1 << variant;
            }

            var platform = new Platform { root = platformObject, left = nextLeft, right = nextLeft + width,
                isBridge = terrain.frontRail != null };
            // The first platform is clear, then decorations occur every 1-3 platforms.
            if (!stageExit && !platform.isBridge && TotalPlatformsCreated > 0 && --platformsUntilObstacle <= 0 && ObstacleVariantCount > 0)
            {
                platform.obstacle = CreateObstacle(platformObject.transform, width);
                platform.hasObstacle = platform.obstacle;
                if (platform.hasObstacle) platform.sweep = platform.obstacle.GetComponent<PolearmSweep>();
                if (platform.hasObstacle) ActiveObstacleCount++;
                platformsUntilObstacle = random.Next(Mathf.Max(1, minimumPlatformsBetweenObstacles),
                    Mathf.Max(minimumPlatformsBetweenObstacles, maximumPlatformsBetweenObstacles) + 1);
            }
            if (fallingEaveFrames.Length == 5 && !stageExit && !platform.isBridge &&
                !platform.hasObstacle && TotalPlatformsCreated > 0 && width >= 1f && eaveSitesPassed++ % 2 == 0)
            {
                // Reserve an interior point on this flat walking edge before scheduling gap hazards.
                float margin = Mathf.Min(0.48f, width * 0.4f);
                platform.eaveLandingX = RandomRange(platform.left + margin, platform.right - margin);
            }
            if (!platform.eaveLandingX.HasValue && risingSpearTexture && gameObject.scene.name != "Ingame" && !stageExit &&
                !platform.hasObstacle && !platform.isBridge && TotalPlatformsCreated > 0 && gapAfter > 0.2f)
            {
                platform.obstacle = new GameObject("Rising spear");
                platform.obstacle.transform.SetParent(platformObject.transform, false);
                platform.obstacle.transform.position = new Vector3(platform.right + gapAfter * 0.5f, platformObject.transform.position.y, 0f);
                var renderer = platform.obstacle.AddComponent<SpriteRenderer>();
                renderer.sortingOrder = 4;
                platform.sweep = platform.obstacle.AddComponent<PolearmSweep>();
                platform.sweep.ConfigureRising(controller, risingSpearTexture, risingSpearSpeed, platformObject.transform.position.y, risingSpearMaterial);
                platform.hasObstacle = true;
                ActiveObstacleCount++;
            }
            if (buildings && !platform.isBridge)
                buildings.Decorate(platformObject.transform, width, worldCamera);
            if (!stageExit && TotalPlatformsCreated > 0 &&
                TotalPlatformsCreated % Mathf.Max(1, windPlatformInterval) == 0)
                SpawnWind(platformObject.transform, width, walkingEdge, platform.obstacle);
            platforms.Add(platform);
            TotalPlatformsCreated++;
            nextLeft = platform.right + gapAfter;
            previousGap = gapAfter;
        }

        private void SpawnWind(Transform parent, float width, Vector2[] profile, GameObject obstacle)
        {
            if (!windItemSprite || !controller) return;
            Vector2 size = new Vector2(Mathf.Max(0.01f, windItemSize.x), Mathf.Max(0.01f, windItemSize.y));
            var blockers = obstacle ? obstacle.GetComponentsInChildren<SpriteRenderer>() : new SpriteRenderer[0];
            Vector3 chosen = parent.position;
            bool found = false;
            for (int attempt = 0; attempt < 9; attempt++)
            {
                float x = width * (0.1f + attempt * 0.1f);
                float y = 0f;
                for (int i = 1; i < profile.Length; i++)
                    if (x >= profile[i - 1].x && x <= profile[i].x)
                    {
                        y = Mathf.Lerp(profile[i - 1].y, profile[i].y,
                            Mathf.InverseLerp(profile[i - 1].x, profile[i].x, x));
                        break;
                    }
                Vector3 candidate = parent.TransformPoint(new Vector3(x, y + size.y * 0.5f + 0.05f, 0f));
                var area = new Bounds(candidate, new Vector3(size.x + 0.05f, size.y + 0.05f, 1f));
                bool blocked = false;
                foreach (var renderer in blockers) if (renderer.bounds.Intersects(area)) { blocked = true; break; }
                chosen = candidate;
                if (!blocked) { found = true; break; }
            }
            if (!found)
                foreach (var renderer in blockers) chosen.y = Mathf.Max(chosen.y, renderer.bounds.max.y + size.y * 0.5f + 0.05f);
            var item = new GameObject("Wind pickup", typeof(SpriteRenderer), typeof(CircleCollider2D), typeof(Rigidbody2D));
            item.transform.SetParent(parent, false);
            item.transform.position = chosen;
            var art = item.GetComponent<SpriteRenderer>();
            art.sprite = windItemSprite;
            art.sortingOrder = 8;
            var visual = new GameObject("Wind art", typeof(SpriteRenderer));
            // Keep the trigger's world dimensions independent from the PNG dimensions.
            visual.transform.SetParent(item.transform, false);
            visual.transform.localScale = new Vector3(size.x / windItemSprite.bounds.size.x, size.y / windItemSprite.bounds.size.y, 1f);
            visual.GetComponent<SpriteRenderer>().sprite = windItemSprite;
            visual.GetComponent<SpriteRenderer>().sortingOrder = 8;
            art.enabled = false;
            var trigger = item.GetComponent<CircleCollider2D>();
            trigger.isTrigger = true;
            trigger.radius = Mathf.Min(size.x, size.y) * 0.5f;
            var body = item.GetComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            body.gravityScale = 0f;
            item.AddComponent<WindPickup>().Initialize(controller, windPickupSound);
        }
        // Clip the fixed arch at the height of the two stone caps. Both the renderer
        // placement and the single continuous collider use these same intersections.
        private static List<Vector2> ExposedBridgeProfile(float[] heights)
        {
            var points = new List<Vector2>(heights.Length);
            Vector2 prev = new Vector2(0f, heights[0] * BridgeLength - BridgeSeatDepth);
            for (int i = 1; i < heights.Length; i++)
            {
                var next = new Vector2(BridgeLength * i / (heights.Length - 1),
                    heights[i] * BridgeLength - BridgeSeatDepth);
                if ((prev.y > 0f) != (next.y > 0f))
                    points.Add(new Vector2(Mathf.Lerp(prev.x, next.x, -prev.y / (next.y - prev.y)), 0f));
                if (next.y > 0f) points.Add(next);
                prev = next;
            }
            // A flat replacement deck still sits inside both abutments.
            if (points.Count == 0)
            {
                points.Add(new Vector2(0.07f * BridgeLength, 0f));
                points.Add(new Vector2(0.93f * BridgeLength, 0f));
            }
            return points;
        }

        internal float ClearBridgeSpawnX(float x, SpriteRenderer renderer)
        {
            float margin = 0.05f;
            if (renderer && renderer.sprite)
                margin += renderer.sprite.bounds.extents.magnitude * Mathf.Max(
                    Mathf.Abs(renderer.transform.lossyScale.x), Mathf.Abs(renderer.transform.lossyScale.y));
            foreach (var platform in platforms)
            {
                if (platform.isBridge && x + margin >= platform.left && x - margin <= platform.right)
                    x = platform.right + margin + 0.01f;
            }
            return x;
        }

        private GameObject CreateObstacle(Transform platform, float platformWidth)
        {
            int count = ObstacleVariantCount;
            int index = -1;
            for (int attempt = 0; attempt < count; attempt++)
            {
                int candidate = nextObstacleVariant++ % count;
                GameObject candidatePrefab = (obstaclePrefabs != null && candidate < obstaclePrefabs.Length)
                    ? obstaclePrefabs[candidate] : null;
                if (!IsFlyingObstaclePrefab(candidatePrefab))
                {
                    index = candidate;
                    break;
                }
            }
            if (index < 0) return null;

            // ?? ??? ??: obstaclePrefabs[index]? ???? ??? ????? ??
            GameObject prefab = (obstaclePrefabs != null && index < obstaclePrefabs.Length)
                ? obstaclePrefabs[index] : null;
            if (prefab != null)
                return CreateObstacleFromPrefab(prefab, platform, platformWidth, index);

            // ?? ??? ??: ??? ?? (?? ??) ??
            Sprite sprite = index < obstacleSprites.Length ? obstacleSprites[index] : null;
            if (!sprite) return null;
            Bounds bounds = sprite.bounds;
            Vector2 landmark = index < ObstacleLandmarks.Length ? ObstacleLandmarks[index] : new Vector2(0f, 1f);
            float height = RandomRange(minimumObstacleHeight, Mathf.Max(minimumObstacleHeight, maximumObstacleHeight));
            float scale = height / Mathf.Max(0.001f, bounds.size.y * (landmark.y - landmark.x));
            var obstacle = new GameObject($"obstacle_{index + 1} (visual only - no collision)");
            obstacle.transform.SetParent(platform, false);
            obstacle.transform.localScale = new Vector3(scale, scale, 1f);
            obstacle.transform.localPosition = new Vector3(RandomRange(platformWidth * 0.3f, platformWidth * 0.7f),
                -(bounds.min.y + bounds.size.y * landmark.x) * scale, 0f);
            AddSpriteRenderer(obstacle, sprite, 4);
            ObstacleVariantsMask |= 1 << index;
            return obstacle;
        }

        /// <summary>
        /// obstaclePrefabs ??? ??? ???? ??????? ??? ?? ?????.
        /// ????? SpriteRenderer, BoxCollider2D, Obstacle ????? ????? ???.
        /// </summary>
        private GameObject CreateObstacleFromPrefab(GameObject prefab, Transform platform, float platformWidth, int index)
        {
            // ????? ?? ??? ???? SpriteRenderer?? ?????.
            var sr = prefab.GetComponentInChildren<SpriteRenderer>(true);
            if (!sr || !sr.sprite)
            {
                Debug.LogWarning($"[EndlessInkWorld] obstaclePrefabs[{index}] ? SpriteRenderer ?? Sprite? ????. " +
                                 "???(??? ??) ???? ?????.", prefab);
                // ??? ??? ??
                Sprite fallback = index < obstacleSprites.Length ? obstacleSprites[index] : null;
                if (!fallback) return null;
                Bounds fb = fallback.bounds;
                Vector2 flm = index < ObstacleLandmarks.Length ? ObstacleLandmarks[index] : new Vector2(0f, 1f);
                float fh = RandomRange(minimumObstacleHeight, Mathf.Max(minimumObstacleHeight, maximumObstacleHeight));
                float fs = fh / Mathf.Max(0.001f, fb.size.y * (flm.y - flm.x));
                var fo = new GameObject($"obstacle_{index + 1} (visual only - no collision)");
                fo.transform.SetParent(platform, false);
                fo.transform.localScale = new Vector3(fs, fs, 1f);
                fo.transform.localPosition = new Vector3(RandomRange(platformWidth * 0.3f, platformWidth * 0.7f),
                    -(fb.min.y + fb.size.y * flm.x) * fs, 0f);
                AddSpriteRenderer(fo, fallback, 4);
                ObstacleVariantsMask |= 1 << index;
                return fo;
            }

            Sprite sprite = sr.sprite;
            Bounds bounds = sprite.bounds;
            Vector2 landmark = index < ObstacleLandmarks.Length ? ObstacleLandmarks[index] : new Vector2(0f, 1f);
            float visibleHeight = bounds.size.y * (landmark.y - landmark.x);
            float footY = bounds.min.y + bounds.size.y * landmark.x;
            if (sr.transform != prefab.transform)
            {
                // Ground prop art uses a foot pivot on its child. Keep the physics root and its colliders in place.
                Matrix4x4 toRoot = prefab.transform.worldToLocalMatrix * sr.transform.localToWorldMatrix;
                visibleHeight = Mathf.Abs(toRoot.MultiplyVector(Vector3.up * bounds.size.y).y);
                footY = toRoot.MultiplyPoint3x4(Vector3.zero).y;
            }

            // ???? ??????? ??? ???? ?????.
            GameObject instance = Object.Instantiate(prefab, platform);
            instance.name = $"obstacle_{index + 1}";

            Vector3 prefabScale = prefab.transform.localScale;

            // 1. ??/??? ?? ?? (obstacle_3: ?? ?)
            if (prefab.name.Contains("3") || index == 2)
            {
                instance.transform.localScale = (prefabScale != Vector3.one) ? prefabScale : Vector3.one;
                instance.transform.localPosition = new Vector3(
                    RandomRange(platformWidth * 0.3f, platformWidth * 0.7f),
                    polearmPivotHeight,
                    0f);
            }
            // 2. ?? ?? ??? (obstacle_1, obstacle_2 ? ?? ??? ?? ????)
            else
            {
                // ??? ??: ???? ??? ???? ???? ??? ????, ??(1,1,1)?? ?? ?? ????
                float scaleY;
                if (prefabScale != Vector3.one)
                {
                    instance.transform.localScale = prefabScale;
                    scaleY = Mathf.Abs(prefabScale.y);
                }
                else
                {
                    float height = RandomRange(minimumObstacleHeight, Mathf.Max(minimumObstacleHeight, maximumObstacleHeight));
                    float scale = height / Mathf.Max(0.001f, visibleHeight);
                    instance.transform.localScale = new Vector3(scale, scale, 1f);
                    scaleY = scale;
                }

                // ?? ??: ??? Transform? ??? localPosition.y? ????,
                // ?????? ???(landmark.x)? ?? ??(Y = 0)? ??? ????? ??
                float groundY = -footY * scaleY;

                instance.transform.localPosition = new Vector3(
                    RandomRange(platformWidth * 0.3f, platformWidth * 0.7f),
                    groundY,
                    0f);
            }

            // SpriteRenderer ?? ??? ??? ???? ????.
            var instSr = instance.GetComponentInChildren<SpriteRenderer>(true);
            if (instSr) instSr.sortingOrder = 4;

            // Rigidbody2D? ??? Static?? ????? (Obstacle.cs ?? ??? ??).
            if (!instance.GetComponent<Rigidbody2D>())
            {
                var rb = instance.AddComponent<Rigidbody2D>();
                rb.bodyType = RigidbodyType2D.Static;
            }

            instance.SetActive(true);
            if (instance.TryGetComponent<ObstacleArtVariants>(out var variants))
                variants.SeatOnDeck(platform, platformWidth);
            if (index == 2 && controller && instance.TryGetComponent<ObstacleKinematic>(out var rotating))
                instance.AddComponent<PolearmSweep>().Configure(controller, rotating);
            ObstacleVariantsMask |= 1 << index;
            return instance;
        }

        private static bool IsSingleTouchEraseObstacle(GameObject obstacle)
        {
            return obstacle.GetComponent<ObstacleFlyLeft>() != null ||
                   obstacle.name.StartsWith("obstacle_4", System.StringComparison.OrdinalIgnoreCase);
        }

        public void PaintWhiteInk(Vector2 start, Vector2 end, float thickness, Vector2 brushDirection = default)
        {
            if (thickness <= 0f) return;
            int required = Mathf.Clamp(Mathf.CeilToInt(whiteInkCoverageThreshold * 10f - 0.00001f), 1, 10);
            foreach (Platform platform in platforms)
            {
                if (!platform.hasObstacle || !platform.obstacle || !platform.obstacle.activeInHierarchy) continue;
                if (platform.sweep)
                {
                    platform.sweep.Paint(start, end, thickness, brushDirection);
                    continue;
                }
                Collider2D collider = platform.obstacle.GetComponent<Collider2D>();
                SpriteRenderer renderer = platform.obstacle.GetComponentInChildren<SpriteRenderer>(true);
                if (!collider && !renderer) continue;
                Bounds bounds = collider ? collider.bounds : renderer.bounds;
                if (!InkPathMath.BodyIntersectsBounds(start, end, thickness, bounds, brushDirection)) continue;

                // obstacle_4(?? ???)? 1? ?? ? ?? ?? (?? A)
                if (platform.eave || IsSingleTouchEraseObstacle(platform.obstacle))
                {
                    RemovePlatformObstacle(platform, true);
                    continue;
                }

                float cellWidth = bounds.size.x / 10f;
                if (cellWidth <= 0f) continue;

                for (int cell = 0; cell < 10; cell++)
                {
                    int bit = 1 << cell;
                    if ((platform.paintedCells & bit) != 0) continue;
                    Bounds area = new Bounds(new Vector3(bounds.min.x + (cell + 0.5f) * cellWidth,
                        bounds.center.y), new Vector3(cellWidth * 0.999f, bounds.size.y, 1f));
                    if (!InkPathMath.BodyIntersectsBounds(start, end, thickness, area, brushDirection)) continue;
                    platform.paintedCells |= bit;
                    platform.paintedCellCount++;
                }
                if (platform.paintedCellCount < required) continue;
                RemovePlatformObstacle(platform, true);
            }

            foreach (GameObject flying in flyingObstacles)
            {
                if (!flying || !flying.activeInHierarchy) continue;
                Collider2D collider = flying.GetComponent<Collider2D>();
                SpriteRenderer renderer = flying.GetComponentInChildren<SpriteRenderer>(true);
                if (!collider && !renderer) continue;
                Bounds bounds = collider ? collider.bounds : renderer.bounds;
                if (!InkPathMath.BodyIntersectsBounds(start, end, thickness, bounds, brushDirection)) continue;

                if (flying.TryGetComponent<ObstacleFlyLeft>(out var flyLeft))
                    flyLeft.ReturnToPool();
                else
                    flying.SetActive(false);
                if (controller) controller.AwardObstacleRemoval();
            }
        }
        private SpriteRenderer AddSpriteRenderer(GameObject target, Sprite sprite, int sortingOrder)
        {
            SpriteRenderer renderer = target.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = sortingOrder;
            if (spriteMaterial) renderer.sharedMaterial = spriteMaterial;
            return renderer;
        }

        private static float WalkingWidth(Sprite sprite) =>
            (sprite.rect.width - sprite.border.x - sprite.border.z) / sprite.pixelsPerUnit;

        private void AddTerrainPiece(Transform parent, Sprite sprite, float offset, float width)
        {
            var piece = new GameObject(sprite.name);
            piece.transform.SetParent(parent, false);
            piece.transform.localPosition = new Vector3(offset, 0f, 0f);
            float ppu = sprite.pixelsPerUnit;
            float sourceWidth = WalkingWidth(sprite);
            float scaleY = platformScale;
            piece.transform.localScale = new Vector3(width / sourceWidth, scaleY, 1f);
            var renderer = AddSpriteRenderer(piece, sprite, 1);
            // Only stretch the deep foundation. The upper masonry and walk edge retain their proportions.
            float coverage = 12f;
            if (worldCamera)
            {
                float depth = Mathf.Abs(worldCamera.transform.position.z - parent.position.z);
                float bottom = worldCamera.ViewportToWorldPoint(new Vector3(0.5f, 0f, depth)).y;
                coverage = parent.position.y - bottom + Mathf.Max(2f, worldCamera.orthographicSize);
            }
            float originalHeight = sprite.rect.height / ppu;
            float height = Mathf.Max(originalHeight, coverage / scaleY + (sprite.rect.height - sprite.pivot.y) / ppu);
            renderer.drawMode = SpriteDrawMode.Sliced;
            renderer.size = new Vector2(sprite.rect.width / ppu, height);
            float fractionAbovePivot = 1f - sprite.pivot.y / sprite.rect.height;
            piece.transform.localPosition += Vector3.up * ((originalHeight - height) * fractionAbovePivot * scaleY);
        }

        private void AddBridgePiece(Transform parent, Sprite sprite, float x, float scale, bool inFront)
        {
            var piece = new GameObject(sprite.name);
            piece.transform.SetParent(parent, false);
            piece.transform.localPosition = new Vector3(x, -BridgeSeatDepth, 0f);
            piece.transform.localScale = new Vector3(scale, scale, 1f);
            // The stone caps cover the buried ends of the deck; the rail stays in front of the runner.
            var renderer = AddSpriteRenderer(piece, sprite, 0);
            if (!inFront) return;

            var group = runner ? runner.GetComponentInChildren<UnityEngine.Rendering.SortingGroup>() : null;
            var playerSprite = runner ? runner.GetComponentInChildren<SpriteRenderer>() : null;
            renderer.sortingLayerID = group ? group.sortingLayerID : (playerSprite ? playerSprite.sortingLayerID : 0);
            renderer.sortingOrder = 1 + (group ? group.sortingOrder : (playerSprite ? playerSprite.sortingOrder : 10));
        }

        private int TakePlatformVariant()
        {
            if (bridgeVariants.Count > 0 && platformsBeforeBridge-- == 0)
            {
                int bridge = bridgeVariants[random.Next(bridgeVariants.Count)];
                platformsBeforeBridge = random.Next(8, 11);
                return bridge;
            }
            if (variantBag.Count == 0)
            {
                bool useTerrainVariants = terrainVariants.Length > 0;
                int count = useTerrainVariants ? terrainVariants.Length : platformSprites.Length;
                for (int i = 0; i < count; i++)
                    if (useTerrainVariants ? terrainVariants[i].deck && !terrainVariants[i].frontRail : platformSprites[i])
                        variantBag.Add(i);
                for (int i = variantBag.Count - 1; i > 0; i--)
                {
                    int other = random.Next(i + 1);
                    int value = variantBag[i]; variantBag[i] = variantBag[other]; variantBag[other] = value;
                }
                // Avoid repeating the same appearance at the shuffle-bag boundary.
                int last = variantBag.Count - 1;
                if (last > 0 && variantBag[last] == previousPlatformVariant)
                {
                    int value = variantBag[last]; variantBag[last] = variantBag[0]; variantBag[0] = value;
                }
            }
            if (variantBag.Count == 0) return -1;
            int end = variantBag.Count - 1;
            int selected = variantBag[end];
            variantBag.RemoveAt(end);
            previousPlatformVariant = selected;
            return selected;
        }

        private float RandomRange(float minimum, float maximum) =>
            Mathf.Lerp(minimum, maximum, (float)random.NextDouble());

        private void ReleaseFirst()
        {
            Platform platform = platforms[0];
            if (platform == activePolearm) CancelPolearm();
            if (platform.hasObstacle) ActiveObstacleCount--;
            RemoveOwnedObject(platform.root);
            platforms.RemoveAt(0);
        }

        private void ClearGeneratedPlatforms()
        {
            activePolearm = null;
            if (!generatedRoot) generatedRoot = transform.Find("Generated platforms (bounded stream)");
            if (generatedRoot) RemoveOwnedObject(generatedRoot.gameObject);
            generatedRoot = null;
            platforms.Clear();
            flyingObstacles.Clear();
        }

        private static void RemoveOwnedObject(GameObject target)
        {
            if (!target) return;
            target.SetActive(false);
            if (Application.isPlaying) Destroy(target);
            else DestroyImmediate(target);
        }

        private void OnValidate()
        {
            minimumPlatformWidth = Mathf.Max(0.5f, minimumPlatformWidth);
            maximumPlatformWidth = Mathf.Max(minimumPlatformWidth, maximumPlatformWidth);
            minimumPlatformGap = Mathf.Max(0f, minimumPlatformGap);
            maximumPlatformGap = Mathf.Max(minimumPlatformGap, maximumPlatformGap);
            maximumActivePlatforms = Mathf.Max(8, maximumActivePlatforms);
            maximumPlatformsBetweenObstacles = Mathf.Max(minimumPlatformsBetweenObstacles, maximumPlatformsBetweenObstacles);
            maximumObstacleHeight = Mathf.Max(minimumObstacleHeight, maximumObstacleHeight);
        }
    }
}
