using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

namespace InkRunner.BlackInkPrototype
{
    /// <summary>Black ink drawing plus a camera-following endless preview of the original Inkwarrior.</summary>
    public sealed class BlackInkTestController : MonoBehaviour
    {
        [Header("Scene references (test scene only)")]
        public Rigidbody2D character;
        public CapsuleCollider2D characterBody;
        public Animator characterAnimator;
        public InkLineStroke blackStrokeEffect;
        public InkLineStroke whiteStrokeEffect;
        private InkLineStroke activeEffect;
        private InkLineStroke pressEffect;
        private InkRunner.Character.InkRunnerAnimation sceneCharacter;
        public Camera drawingCamera;
        public Transform inkRoot;
        public Collider2D arrivalPlatform;
        public Transform topSurfaceGuide;
        public Collider2D[] noDrawZones = new Collider2D[0];
        public Material inkMaterial;
        public PhysicsMaterial2D surfaceMaterial;
        public Texture2D gaugeSource;

        [Header("Endless runner / actual Game-view pixels")]
        public bool endlessMode = true;
        public EndlessInkWorld endlessWorld;
        public bool lockToScreenPixels = true;
        [Min(1f)] public float pixelsPerWorldUnit = 100f;
        [Min(1f)] public float referencePixelHeight = 1080f;
        [Min(1f)] public float characterHeightPixels = 40f;
        [HideInInspector] public float inkThicknessPixels = 10f;
        [Min(0.1f)] public float originalCharacterBodyHeight = 2.10f;
        [Range(0.03f, 0.4f)] public float runnerViewportX = 0.08f;
        [Range(0.15f, 0.55f)] public float groundViewportY = 0.27f;

        [Header("Ink / measured reference pose")]
        [InspectorName("Black Maximum Ink"), Min(0.01f)] public float maximumInk = 100f;
        [InspectorName("Black Cost Per Unit"), Min(0.01f)] public float costPerUnit = 10f;
        [Min(0f)] public float blackInkRecoveryPerSecond = 25f;
        [Min(0.01f)] public float maximumWhiteInk = 250f;
        [Min(0.01f)] public float whiteCostPerUnit = 10f;
        [Min(0f)] public float whiteInkRecoveryPerSecond = 75f;
        [Min(0f)] public float inkRegenerationDelay = 0f;
        [FormerlySerializedAs("inkRegenerationRate"), SerializeField, HideInInspector]
        private float legacyInkRegenerationRate = -1f;

        // Preserve the normalized black-ink API used by existing editor tools.
        public float inkRegenerationRate
        {
            get => blackInkRecoveryPerSecond / maximumInk;
            set => blackInkRecoveryPerSecond = maximumInk * Mathf.Max(0f, value);
        }
        [Tooltip("run_01: head to boot sole, approximately 210 pixels / 100 PPU; excludes sword and cape.")]
        [Min(0.1f)] public float characterBodyHeight = 2.10f;
        [Range(0.05f, 1.5f)] public float thicknessRatio = 0.25f;
        [Min(0.001f)] public float minimumPointSpacingRatio = 0.025f;
        [Tooltip("Minimum cursor-driven length before a new stroke is created, in world units.")]
        [Min(0.001f)] public float minimumStrokeLength = 0.1f;
        public bool clearPreviousOnNewStroke;

        [Tooltip("Local ink surface sampling radius relative to body height; smooths tiny mouse-sampling corners for movement only.")]
        [Range(0.02f, 0.3f)] public float inkSlopeSampleRatio = 0.15f;

        [Header("Trial")]
        [Min(0f)] public float preparationSeconds = 5.2f;
        [Min(0.1f)] public float runSpeed = 1.8f;
        [Min(1f), SerializeField] private float maximumRunMultiplier = 1.5f;
        [Min(1f), SerializeField] private float thirdStageMaximumRunMultiplier = 2f;
        [Min(1f), SerializeField] private float secondsToMaximumSpeed = 120f;
        private float stageRunCap = 1f;
        private float stageRunningSeconds;
        public float CurrentRunSpeed => runSpeed * Mathf.Lerp(1f, stageRunCap,
            Mathf.Clamp01(stageRunningSeconds / Mathf.Max(1f, secondsToMaximumSpeed)));
        [Tooltip("Legacy two-platform trial only. In endless mode use EndlessInkWorld Minimum / Maximum Platform Gap.")]
        [Min(0f)] public float platformGap = 3f;
        [Tooltip("Maximum walkable slope. Steeper contacts block forward movement.")]
        [Range(5f, 80f)] public float maximumSlope = 55f;
        [Tooltip("Maximum grounded step height as a fraction of the fixed character body height.")]
        [Range(0f, 0.8f)] public float maximumStepRatio = 0.6f;
        [Tooltip("Continuous grounded blockage time before game over, in seconds.")]
        [Min(0.01f)] public float stuckGameOverDelay = 0.7f;

        [Tooltip("Connected blocking ink must rise above this multiple of the fixed body height.")]
        [Range(0f, 1f)] public float inkWallDeathHeightRatio = 1f;
        public float failureY = -5f;
        public Rect drawingBounds = new Rect(-12f, -3f, 28f, 7.5f);

        [Header("Brush appearance / bounded storage")]
        [Min(0.05f)] public float textureScale = 0.7f;
        [Range(0f, 1f)] public float edgeRoughness = 0.5f;
        [Min(1f)] public float offscreenCleanupDistance = 8f;
        [Min(2)] public int maximumPoints = 2048;
        [Min(1)] public int maximumSegments = 1984;
        [Min(1)] public int maximumStrokes = 64;

        public enum TrialState { Preparing, Running, Failed, Complete }
        public TrialState State { get; private set; }
        private const double PointsPerSecond = 52.5;
        private const double WhiteStrokeLifetime = 2.0;
        [Header("Wind inventory")]
        [Range(1, 99)] public int maximumWind = 99;
        [Header("Audio")]
        public AudioClip obstacleEraseSound;
        private AudioSource sfxSource;
        public int WindCount { get; private set; }
        public bool TryCollectWind()
        {
            if (State != TrialState.Running || WindCount >= Mathf.Clamp(maximumWind, 1, 99) ||
                (sceneCharacter && sceneCharacter.IsDead)) return false;
            WindCount++;
            if (hud) hud.PresentWind(WindCount);
            return true;
        }
        private void TryUseWind()
        {
            if (State != TrialState.Running || WindCount <= 0 || !endlessWorld ||
                (sceneCharacter && sceneCharacter.IsDead)) return;
            WindCount--;
            if (hud && endlessWorld.PolearmWarningTime >= 0f)
            {
                Vector2 warning = endlessWorld.PolearmWarningViewport;
                if (warning.x >= 0f && warning.x <= 1f && warning.y >= 0f && warning.y <= 1f)
                    hud.BlowAwayWarning(endlessWorld.windRemovalDuration);
            }
            endlessWorld.ClearVisibleObstacles();
            if (hud) hud.PresentWind(WindCount);
            UpdateHud();
        }
        private double earnedPoints;
        public int Score => (int)earnedPoints;
        private int obstacleBonus;
        internal double SceneryProgress => earnedPoints - obstacleBonus;

        internal void AwardObstacleRemoval()
        {
            if (State != TrialState.Running || runningOffscreen || loadingNextStage || (sceneCharacter && sceneCharacter.IsDead)) return;
            const int points = 300;
            obstacleBonus += points;
            earnedPoints += points;
            PlayObstacleEraseSound();
        }

        private void PlayObstacleEraseSound()
        {
            if (!obstacleEraseSound) return;
            if (!sfxSource)
            {
                sfxSource = gameObject.AddComponent<AudioSource>();
                sfxSource.spatialBlend = 0f;
                sfxSource.playOnAwake = false;
                sfxSource.loop = false;
            }
            sfxSource.PlayOneShot(obstacleEraseSound);
        }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public bool DebugRunning { get; private set; }
        private RigidbodyType2D normalBodyType;
        private readonly List<Collider2D> debugDisabledColliders = new List<Collider2D>();
#else
        public bool DebugRunning => false;
#endif
        public static int LastRunScore { get; private set; }
        public static int LastRunStage { get; private set; } = 1;
        public static bool LastRunWasWhite { get; private set; }
        private Coroutine scoreTransition;
        private const string FirstStage = "Ingame";
        private const string SecondStage = "Ingame2";
        private const string ThirdStage = "Ingame3";
        private const int FirstStageEndScore = 7500;
        private const int ThirdStageStartScore = 25000;
        private bool loadingNextStage;
        private bool runningOffscreen;
        public bool SceneryFrozen => runningOffscreen;
        private struct RunContinuation
        {
            public string destination;
            public double score;
            public int windCount;
            public int obstacleBonus;
            public bool white;
            public float blackInk, whiteInk;
            public float blackRecoveryAt, whiteRecoveryAt;
        }
        private static RunContinuation? nextRun;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ClearLastRunScore()
        {
            LastRunScore = 0;
            LastRunStage = 1;
            LastRunWasWhite = false;
            nextRun = null;
        }
        public float BlackInk { get; private set; }
        public float WhiteInk { get; private set; }
        internal bool CurrentFormIsWhite => sceneCharacter ? sceneCharacter.IsWhite : whiteInk;
        public float CurrentInk
        {
            get => whiteInk ? WhiteInk : BlackInk;
            private set
            {
                if (whiteInk) WhiteInk = value;
                else BlackInk = value;
            }
        }
        public float SelectedCostPerUnit => whiteInk ? whiteCostPerUnit : costPerUnit;
        public float Thickness => characterBodyHeight * thicknessRatio;
        public float MinimumPointSpacing => characterBodyHeight * minimumPointSpacingRatio;
        public int StrokeCount => strokes.Count;
        public int PointCount { get; private set; }
        public int SegmentCount { get; private set; }
        public float CreatedLength { get; private set; }
        public float PreparationRemaining => preparationRemaining;
        public float DistanceTravelled => Mathf.Max(0f, character.position.x - startPosition.x);
        public float ProjectedBodyHeightPixels => characterBodyHeight * drawingCamera.pixelHeight / (2f * drawingCamera.orthographicSize);
        public float ProjectedInkThicknessPixels => Thickness * drawingCamera.pixelHeight / (2f * drawingCamera.orthographicSize);
        public bool IsUsingInk =>
            enabled &&
            gameObject.activeInHierarchy &&
            State == TrialState.Running &&
            Time.timeScale > 0f &&
            held &&
            !suppressUntilRelease &&
            activeStroke != null &&
            CurrentInk > 0f &&
            Time.time - lastInkUseTime <= inkUseAudioGraceSeconds;
        public event System.Action InkSwitched;
        public event System.Action GameOver;
        [System.NonSerialized] public bool manualPointerForValidation;

        private readonly List<InkStrokeGeometry> strokes = new List<InkStrokeGeometry>();
        private readonly List<Vector2> activePoints = new List<Vector2>();
        private InkStrokeGeometry activeStroke;
        // Direction changes can split a single drag into multiple geometry objects.
        private readonly List<InkStrokeGeometry> openWhiteParts = new List<InkStrokeGeometry>();
        private bool whiteInk;
        private BlackInkHud hud;
        private Vector2 startPosition;
        private Vector2 anchor;
        private Vector2 anchorViewOrigin;
        private Vector2 previousScreen;
        private bool held, suppressUntilRelease, hasAnchor, focused = true;
        private bool validDrawHeld;
        private bool drawingWhiteInk;
        private float inkRegenerationReadyAt;
        private float whiteInkRegenerationReadyAt;
        private float lastInkUseTime = float.NegativeInfinity;
        private const float inkUseAudioGraceSeconds = 0.08f;
        private int strokeDirection;
        private bool verticalStroke;
        private float preparationRemaining;
        private bool countdownPaused;
        private float timeScaleBeforeCountdown = 1f;
        private readonly ContactPoint2D[] groundContacts = new ContactPoint2D[32];
        private readonly RaycastHit2D[] groundHits = new RaycastHit2D[16];
        private bool wasSupported;
        private float stuckElapsed;
        private float stuckClearElapsed;
        private bool trackingBlockage;
        private float stuckCheckpointX;
        private float stuckCheckpointY;
        private bool stepLiftPending;
        private readonly RaycastHit2D[] stepHits = new RaycastHit2D[16];
        private readonly Collider2D[] stepOverlaps = new Collider2D[16];
        private struct InkWallFace
        {
            public PolygonCollider2D collider;
            public Vector2 start, end;
            public Bounds reach;
            public bool connected;
        }
        private readonly List<InkWallFace> inkWallFaces = new List<InkWallFace>();
        private readonly List<int> connectedInkWallFaces = new List<int>();
        private string feedback = "Draw across the gap before the runner arrives.";
        private string failureReason;

        private void Awake()
        {
            MigrateInkRecovery();
            if (!character || !characterBody || !drawingCamera || !inkRoot || !inkMaterial)
            {
                Debug.LogError("Ingame has missing references. Use Tools > InkRunner > Rebuild Black Ink Test Scene.", this);
                enabled = false;
                return;
            }
            if (endlessMode && !endlessWorld)
            {
                Debug.LogError("Endless world is missing. Rebuild Black Ink Test Scene from Tools > InkRunner.", this);
                enabled = false;
                return;
            }
            if (endlessMode)
            {
                characterBodyHeight = characterHeightPixels / pixelsPerWorldUnit;
                inkThicknessPixels = characterHeightPixels * thicknessRatio;
                character.transform.localScale = Vector3.one * (characterBodyHeight / originalCharacterBodyHeight);
                Physics2D.SyncTransforms();
                UpdateRunnerCamera();
                endlessWorld.Initialize(drawingCamera, character, surfaceMaterial, this);
            }
            sceneCharacter = character.GetComponent<InkRunner.Character.InkRunnerAnimation>();
            startPosition = character.position;
            if (!endlessMode && arrivalPlatform)
            {
                Vector3 position = arrivalPlatform.transform.position;
                position.x += platformGap - arrivalPlatform.bounds.min.x;
                arrivalPlatform.transform.position = position;
            }
            if (topSurfaceGuide) topSurfaceGuide.localScale = new Vector3(platformGap / 3f, 1f, 1f);
            hud = GetComponent<BlackInkHud>();
            if (!hud) hud = gameObject.AddComponent<BlackInkHud>();
            hud.Build(gaugeSource, ResetTrial, Refill);
            var continuation = nextRun?.destination == gameObject.scene.name ? nextRun : null;
            nextRun = null;
            ResetTrial(continuation);
        }

        private void ResetStageSpeed(string stage)
        {
            stageRunningSeconds = 0f;
            stageRunCap = stage == ThirdStage ? thirdStageMaximumRunMultiplier :
                stage == SecondStage ? maximumRunMultiplier : 1f;
        }

        internal void EnterExitRun()
        {
            stageRunningSeconds = 0f;
            stageRunCap = 1f;
        }

        private void AdvanceRunningTime(float seconds)
        {
            earnedPoints += (double)seconds * PointsPerSecond;
            if (stageRunCap > 1f)
                stageRunningSeconds = Mathf.Min(stageRunningSeconds + seconds, secondsToMaximumSpeed);
        }

        private void Update()
        {
            if (loadingNextStage) return;
            if (State == TrialState.Running && !runningOffscreen && endlessWorld && endlessWorld.StageExitQueued &&
                endlessWorld.HasReachedExit())
            {
                runningOffscreen = true;
                endlessWorld.FinishExitApproach();
                EndInkInput();
                EndStroke();
                held = false;
            }
            if (State == TrialState.Running && !runningOffscreen && (!sceneCharacter || !sceneCharacter.IsDead))
                AdvanceRunningTime(Time.deltaTime);

            // Losing pointer focus ends painting, but must not pause the countdown or run.
            if (State == TrialState.Preparing && !InkSceneTransition.IsTransitionActive)
            {
                preparationRemaining = Mathf.Max(0f, preparationRemaining - Time.unscaledDeltaTime);
                if (preparationRemaining <= preparationSeconds * 0.25f)
                {
                    ResumeAfterCountdown();
                    State = TrialState.Running;
                    feedback = "Left drag draws ink. Right-click or press R to switch ink.";
                    if (characterAnimator) characterAnimator.speed = 1f;
                    if (sceneCharacter) sceneCharacter.BeginRun();
                }
            }
            else if (State == TrialState.Running && preparationRemaining > 0f && !InkSceneTransition.IsTransitionActive)
            {
                preparationRemaining = Mathf.Max(0f, preparationRemaining - Time.unscaledDeltaTime);
            }
            if (State == TrialState.Running && (character.position.y < failureY || (sceneCharacter && sceneCharacter.IsDead)))
                Finish(TrialState.Failed);
            if (State == TrialState.Running)
            {
                string stage = gameObject.scene.name;
                bool leavingFirst = stage == FirstStage && Score > FirstStageEndScore;
                bool leavingSecond = stage == SecondStage && Score >= ThirdStageStartScore;
                if (leavingFirst || leavingSecond)
                {
                    endlessWorld.StageExitQueued = true;
                    if (runningOffscreen && drawingCamera.WorldToViewportPoint(
                        character.position - Vector2.right * characterBodyHeight).x >= 1f)
                    {
                        LoadNextStage(leavingFirst ? SecondStage : ThirdStage);
                        return;
                    }
                }
            }
            if (!endlessMode && State == TrialState.Running && arrivalPlatform &&
                characterBody.bounds.center.x > arrivalPlatform.bounds.min.x + 0.65f &&
                characterBody.IsTouching(arrivalPlatform)) Finish(TrialState.Complete);

            if (!manualPointerForValidation)
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                if (Keyboard.current?.f5Key.wasPressedThisFrame == true)
                    SetDebugRunning(!DebugRunning);
#endif
                if (Keyboard.current?.cKey.wasPressedThisFrame == true) TryUseWind();
                Mouse mouse = Mouse.current;
                bool switchInk = Keyboard.current?.rKey.wasPressedThisFrame == true ||
                                 mouse?.rightButton.wasPressedThisFrame == true;
                ProcessPointer(mouse?.position.ReadValue() ?? Vector2.zero, mouse?.leftButton.wasPressedThisFrame == true,
                    mouse?.leftButton.isPressed == true, mouse?.leftButton.wasReleasedThisFrame == true, switchInk);
            }
            RegenerateInk();
            CleanupStrokes();
            UpdateHud();
        }

        private void LoadNextStage(string destination)
        {
            nextRun = new RunContinuation
            {
                destination = destination,
                score = earnedPoints,
                windCount = WindCount,
                obstacleBonus = this.obstacleBonus,
                white = whiteInk,
                blackInk = BlackInk,
                whiteInk = WhiteInk,
                blackRecoveryAt = inkRegenerationReadyAt,
                whiteRecoveryAt = whiteInkRegenerationReadyAt
            };
            loadingNextStage = true;
            InkSceneTransition.LoadWithBrushes(destination);
        }

        private void PauseForCountdown()
        {
            if (!countdownPaused) timeScaleBeforeCountdown = Time.timeScale;
            countdownPaused = true;
            Time.timeScale = 0f;
        }

        private void ResumeAfterCountdown()
        {
            if (!countdownPaused) return;
            Time.timeScale = timeScaleBeforeCountdown;
            countdownPaused = false;
        }

        private void RegenerateInk()
        {
            if (State != TrialState.Running) return;
            float frameStart = Time.time - Time.deltaTime;
            if (!validDrawHeld || drawingWhiteInk)
            {
                float seconds = Mathf.Max(0f, Time.time - Mathf.Max(inkRegenerationReadyAt, frameStart));
                BlackInk = Mathf.Min(maximumInk, BlackInk + blackInkRecoveryPerSecond * seconds);
            }
            if (!validDrawHeld || !drawingWhiteInk)
            {
                float seconds = Mathf.Max(0f, Time.time - Mathf.Max(whiteInkRegenerationReadyAt, frameStart));
                WhiteInk = Mathf.Min(maximumWhiteInk, WhiteInk + whiteInkRecoveryPerSecond * seconds);
            }
        }

        private void EndInkInput()
        {
            if (validDrawHeld)
            {
                if (drawingWhiteInk) whiteInkRegenerationReadyAt = Time.time + inkRegenerationDelay;
                else inkRegenerationReadyAt = Time.time + inkRegenerationDelay;
            }
            validDrawHeld = false;
        }

        private void MigrateInkRecovery()
        {
            if (legacyInkRegenerationRate < 0f) return;
            blackInkRecoveryPerSecond = maximumInk * legacyInkRegenerationRate;
            whiteInkRecoveryPerSecond = blackInkRecoveryPerSecond;
            legacyInkRegenerationRate = -1f;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public void SetDebugRunning(bool active)
        {
            if (DebugRunning == active || !character) return;
            if (active && (State == TrialState.Failed || State == TrialState.Complete)) return;

            DebugRunning = active;
            if (active)
            {
                normalBodyType = character.bodyType;
                foreach (var col in character.GetComponentsInChildren<Collider2D>(true))
                {
                    if (!col.enabled || col.attachedRigidbody != character) continue;
                    debugDisabledColliders.Add(col);
                    col.enabled = false;
                }
                character.bodyType = RigidbodyType2D.Kinematic;
                character.position = new Vector2(character.position.x, Mathf.Max(startPosition.y, character.position.y));
                if (sceneCharacter && sceneCharacter.IsFallActive) sceneCharacter.SetFalling(false);
                EndInkInput();
                EndStroke();
                held = false;
            }
            else
            {
                character.bodyType = normalBodyType;
                foreach (var col in debugDisabledColliders)
                    if (col) col.enabled = true;
                debugDisabledColliders.Clear();
            }
            character.linearVelocity = Vector2.zero;
            character.angularVelocity = 0f;
            stepLiftPending = false;
            wasSupported = false;
            suppressUntilRelease = Mouse.current != null && Mouse.current.leftButton.isPressed;
            ResetStuckTimer();
            Physics2D.SyncTransforms();
            if (hud) hud.ShowDebugRunning(active);
        }
#endif

        private void FixedUpdate()
        {
            if (!character) return;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (DebugRunning)
            {
                character.linearVelocity = State == TrialState.Running ? Vector2.right * CurrentRunSpeed : Vector2.zero;
                return;
            }
#endif
            Vector2 velocity = character.linearVelocity;
            if (stepLiftPending)
            {
                // MovePosition's lift velocity must not become an airborne jump.
                velocity.y = 0f;
                stepLiftPending = false;
            }
            if (State != TrialState.Running)
            {
                velocity.x = 0f;
                character.linearVelocity = velocity;
                wasSupported = false;
                ResetStuckTimer();
                return;
            }

            float minimumNormalY = Mathf.Cos(maximumSlope * Mathf.Deg2Rad);
            Vector2 normal = Vector2.zero;
            float supportContactX = float.NegativeInfinity;
            bool wall = false;
            bool frontObstruction = false;
            var filter = new ContactFilter2D();
            filter.NoFilter();
            filter.useTriggers = false;
            int count = characterBody.GetContacts(filter, groundContacts);
            int actualContactCount = count;
            for (int i = 0; i < count; i++)
            {
                var contact = groundContacts[i];
                Collider2D surface = contact.collider == characterBody ? contact.otherCollider : contact.collider;
                Vector2 n = SurfaceNormal(surface, contact.point, contact.normal);
                // Physical side/ceiling contacts remain obstruction evidence even when an
                // ink top normal is smoothed for slope movement.
                Vector2 physicalNormal = contact.normal;
                if ((physicalNormal.x < -0.01f && contact.point.x > characterBody.bounds.center.x) ||
                    (physicalNormal.y < -0.01f && contact.point.y > characterBody.bounds.center.y))
                    frontObstruction = true;
                if (n.x < -0.01f && n.y <= minimumNormalY && n.y > -0.1f)
                {
                    bool lowInkEdge = TryInkStepCorner(surface, contact.point.x, out Vector2 entry, out Vector2 entryNormal) &&
                        entryNormal.y > minimumNormalY &&
                        entry.y <= characterBody.bounds.min.y + Mathf.Max(0.001f, characterBodyHeight * 0.025f);
                    if (!lowInkEdge) wall = true;
                }
                if (n.y >= minimumNormalY && contact.point.y <= characterBody.bounds.center.y &&
                    contact.point.x > supportContactX)
                {
                    // At flat-to-ramp seams the forward supporting face defines travel.
                    // Choosing the flattest rear contact drives the body into the incline.
                    supportContactX = contact.point.x;
                    normal = n;
                }
            }

            // Only recover an immediately adjacent support after a grounded step.
            // There is no position snap, long downward ray, or attachment across a cliff.
            if (normal == Vector2.zero && wasSupported && velocity.y <= 0.01f)
            {
                float inkGap = Mathf.Max(0.02f, characterBodyHeight * 0.04f);
                count = characterBody.Cast(Vector2.down, filter, groundHits, inkGap);
                for (int i = 0; i < count; i++)
                {
                    if (groundHits[i].distance > 0.02f && !groundHits[i].collider.GetComponent<InkStrokeGeometry>()) continue;
                    Vector2 n = SurfaceNormal(groundHits[i].collider, groundHits[i].point, groundHits[i].normal);
                    if (n.y > minimumNormalY && n.y > normal.y) normal = n;
                }
            }
            if (normal == Vector2.zero && velocity.y <= 0.01f &&
                TryFindStepSupport(filter, out RaycastHit2D nearbySupport))
                normal = SurfaceNormal(nearbySupport.collider, nearbySupport.point, nearbySupport.normal);
            if (CheckStuckGameOver(frontObstruction || wall)) return;
            // A safely climbable local lip takes precedence over a connected ink wall.
            if (normal != Vector2.zero && TryStepUp(filter))
            {
                wasSupported = false;
                stepLiftPending = true;
                return;
            }
            if (TryKillAtInkWall(actualContactCount)) return;

            wasSupported = normal != Vector2.zero;
            if (wasSupported)
            {
                Vector2 tangent = new Vector2(normal.y, -normal.x);
                // Compensate this step's gravity only while supported. Physics still
                // resolves contacts; airborne motion keeps gravity and vertical momentum.
                velocity = tangent * (wall ? 0f : CurrentRunSpeed) -
                    Physics2D.gravity * character.gravityScale * Time.fixedDeltaTime;
            }
            else velocity.x = wall ? 0f : CurrentRunSpeed;
            character.linearVelocity = velocity;
        }

        private void ResetStuckTimer()
        {
            stuckElapsed = 0f;
            stuckClearElapsed = 0f;
            trackingBlockage = false;
            stuckCheckpointX = character ? character.position.x : 0f;
            stuckCheckpointY = character ? character.position.y : 0f;
        }

        private bool CheckStuckGameOver(bool obstructed)
        {
            // Require meaningful net forward travel; returning from a knockback is not progress.
            float progress = Mathf.Max(0.005f, characterBodyHeight * 0.15f);
            if (CurrentRunSpeed <= 0f)
            {
                ResetStuckTimer();
                return false;
            }
            if (!trackingBlockage)
            {
                if (!obstructed) return false;
                trackingBlockage = true;
                stuckCheckpointX = character.position.x;
                stuckCheckpointY = character.position.y;
            }
            if (character.position.x >= stuckCheckpointX + progress)
            {
                ResetStuckTimer();
                return false;
            }
            // Give genuine climbing progress a fresh interval. Keep the new height as
            // a high-water mark so falling back and returning to it cannot reset again.
            if (character.position.y >= stuckCheckpointY + characterBodyHeight * 0.15f)
            {
                stuckCheckpointY = character.position.y;
                stuckCheckpointX = Mathf.Max(stuckCheckpointX, character.position.x);
                stuckElapsed = 0f;
                stuckClearElapsed = 0f;
                return false;
            }
            if (!obstructed)
            {
                // Brief contact loss during the same wobble pauses, rather than clears, the timer.
                stuckClearElapsed += Time.fixedDeltaTime;
                bool fallingAway = character.position.y < stuckCheckpointY - characterBodyHeight * 0.5f &&
                    character.linearVelocity.y < 0f;
                if (stuckClearElapsed >= 0.2f || fallingAway) ResetStuckTimer();
                return false;
            }
            stuckClearElapsed = 0f;
            stuckElapsed += Time.fixedDeltaTime;
            if (stuckElapsed < stuckGameOverDelay) return false;
            Fail("진로가 막혀 전진할 수 없습니다.");
            return true;
        }
        private bool TryKillAtInkWall(int contactCount)
        {
            Bounds body = characterBody.bounds;
            float normalLimit = Mathf.Cos(maximumSlope * Mathf.Deg2Rad);
            float footY = body.min.y;
            var floorFilter = new ContactFilter2D();
            floorFilter.NoFilter();
            floorFilter.useTriggers = false;
            if (TryFindStepSupport(floorFilter, out RaycastHit2D floor))
                footY = floor.point.y;
            for (int i = 0; i < contactCount; i++)
            {
                ContactPoint2D contact = groundContacts[i];
                Collider2D surface = contact.collider == characterBody ? contact.otherCollider : contact.collider;
                if (!(surface is PolygonCollider2D inkCollider) || !surface.GetComponent<InkStrokeGeometry>()) continue;
                Vector2 n = SurfaceNormal(surface, contact.point, contact.normal);
                if (n.x >= -0.01f || n.y > normalLimit || contact.point.x <= body.center.x) continue;
                // Judge the local entry, not the eventual height of the whole uphill stroke.
                if (HasLowInkLanding(surface, contact.point.x, footY, floorFilter)) continue;
                if (!InkWallExceedsHeight(inkCollider, contact.point, normalLimit, footY)) continue;
                var collision = character.GetComponent<InkWarriorCollision>();
                if (collision) collision.Die("높은 검은 잉크 벽 충돌");
                else Fail("높은 검은 잉크 벽 충돌");
                return true;
            }
            return false;
        }

        private bool HasLowInkLanding(Collider2D ink, float entryX, float footY, ContactFilter2D filter)
        {
            return TryPlanInkEntry(ink, entryX, footY, filter, out _, out _);
        }

        // Inspect a body-height-long prefix of the physical top surface. A distant high
        // endpoint never decides an earlier entry; only the first reachable landing does.
        private bool TryPlanInkEntry(Collider2D struck, float entryX, float footY, ContactFilter2D filter,
            out Vector2 corner, out Vector2 landingNormal)
        {
            corner = landingNormal = Vector2.zero;
            if (!struck || !struck.GetComponent<InkStrokeGeometry>()) return false;
            float h = characterBodyHeight;
            float skin = Mathf.Max(0.001f, h * 0.01f);
            float step = Mathf.Max(skin, h * 0.04f);
            float stepLimit = h * maximumStepRatio;
            float minNormal = Mathf.Cos(maximumSlope * Mathf.Deg2Rad);
            float endX = characterBody.bounds.center.x + h;
            float localReach = Mathf.Max(characterBody.bounds.extents.x, step * 2f);
            float missing = 0f;
            float previousY = footY;
            bool candidate = false, confirmed = false;
            Vector2 first = default, firstNormal = default;
            for (float x = entryX + skin; x <= endX + skin; x += step)
            {
                float ceiling = previousY + h + skin;
                if (!TryStepSurface(new Vector2(x, ceiling), h * 2f + skin, filter,
                    -0.0001f, out RaycastHit2D hit) || hit.distance <= skin)
                {
                    missing += step;
                    if (missing > h * 0.08f) break;
                    candidate = false;
                    continue;
                }
                // Obstacles and disconnected/lower surfaces cannot act as a bridge.
                float rise = hit.point.y - previousY;
                if (rise < -h * 0.08f || rise > stepLimit + skin) break;
                Vector2 n = SurfaceNormal(hit.collider, hit.point, hit.normal);
                if (confirmed) break; // Do not let later terrain revoke a safe local landing.
                bool walkable = n.y >= minNormal;
                bool withinStep = hit.point.y >= footY - skin && hit.point.y <= footY + stepLimit + skin;
                bool local = x - entryX <= localReach + skin;
                if (walkable && withinStep && local)
                {
                    if (candidate && Mathf.Abs(hit.point.y - first.y) <=
                        Mathf.Tan(maximumSlope * Mathf.Deg2Rad) * (x - first.x) + skin)
                        confirmed = true;
                    else { first = hit.point; firstNormal = n; candidate = true; }
                }
                else candidate = false;
                previousY = hit.point.y;
            }
            if (!confirmed) return false;
            corner = first;
            landingNormal = firstNormal;
            return true;
        }

        private bool InkWallExceedsHeight(PolygonCollider2D struck, Vector2 contact, float normalLimit, float footY)
        {
            inkWallFaces.Clear();
            connectedInkWallFaces.Clear();
            int seed = -1;
            float nearest = float.PositiveInfinity;
            float skin = Mathf.Max(0.001f, characterBodyHeight * 0.01f);
            float windowLeft = contact.x - skin;
            float windowRight = characterBody.bounds.center.x + characterBodyHeight;
            foreach (InkStrokeGeometry stroke in strokes)
            {
                if (!stroke || !stroke.isActiveAndEnabled ||
                    !stroke.TryGetComponent(out PolygonCollider2D collider) || !collider.enabled) continue;
                Vector2[] outline = collider.GetPath(0);
                float orientation = Mathf.Sign(collider.transform.lossyScale.x * collider.transform.lossyScale.y);
                for (int edge = 0; edge < outline.Length; edge++)
                {
                    Vector2 a = collider.transform.TransformPoint(outline[edge]);
                    Vector2 b = collider.transform.TransformPoint(outline[(edge + 1) % outline.Length]);
                    if (Mathf.Max(a.x, b.x) < windowLeft || Mathf.Min(a.x, b.x) > windowRight) continue;
                    float dx = b.x - a.x;
                    if (Mathf.Abs(dx) > 0.00001f)
                    {
                        Vector2 originalA = a, originalB = b;
                        float t0 = (windowLeft - originalA.x) / dx;
                        float t1 = (windowRight - originalA.x) / dx;
                        a = Vector2.Lerp(originalA, originalB, Mathf.Clamp01(Mathf.Min(t0, t1)));
                        b = Vector2.Lerp(originalA, originalB, Mathf.Clamp01(Mathf.Max(t0, t1)));
                    }
                    Vector2 delta = b - a;
                    if (delta.sqrMagnitude < 0.00000001f) continue;
                    Vector2 n = orientation * new Vector2(-delta.y, delta.x).normalized;
                    if (n.x >= -0.01f || n.y > normalLimit) continue;
                    Bounds reach = new Bounds((a + b) * 0.5f,
                        new Vector3(Mathf.Abs(delta.x), Mathf.Abs(delta.y), 1f));
                    reach.Expand(Thickness * 2f + skin);
                    inkWallFaces.Add(new InkWallFace { collider = collider, start = a, end = b, reach = reach });
                    if (collider != struck) continue;
                    float t = Mathf.Clamp01(Vector2.Dot(contact - a, delta) / delta.sqrMagnitude);
                    float distance = (contact - a - delta * t).sqrMagnitude;
                    if (distance >= nearest) continue;
                    nearest = distance;
                    seed = inkWallFaces.Count - 1;
                }
            }
            if (seed < 0 || nearest > (Thickness + skin) * (Thickness + skin)) return false;
            InkWallFace first = inkWallFaces[seed];
            first.connected = true;
            inkWallFaces[seed] = first;
            connectedInkWallFaces.Add(seed);
            float heightLimit = footY + characterBodyHeight * Mathf.Clamp01(inkWallDeathHeightRatio);
            for (int cursor = 0; cursor < connectedInkWallFaces.Count; cursor++)
            {
                InkWallFace face = inkWallFaces[connectedInkWallFaces[cursor]];
                if (Mathf.Max(face.start.y, face.end.y) >= heightLimit - 0.0001f) return true;
                for (int next = 0; next < inkWallFaces.Count; next++)
                {
                    InkWallFace candidate = inkWallFaces[next];
                    if (candidate.connected || !face.reach.Intersects(candidate.reach)) continue;
                    // Nearby ribbon bounds alone must not join separate bumps into a tall wall.
                    if (!WallFacesTouch(face.start, face.end, candidate.start, candidate.end, skin * 2f)) continue;
                    if (face.collider != candidate.collider)
                    {
                        ColliderDistance2D separation = face.collider.Distance(candidate.collider);
                        if (!separation.isValid || separation.distance > skin) continue;
                    }
                    candidate.connected = true;
                    inkWallFaces[next] = candidate;
                    connectedInkWallFaces.Add(next);
                }
            }
            return false;
        }
        private static bool WallFacesTouch(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float tolerance)
        {
            Vector2 ab = b - a, cd = d - c;
            float cross = ab.x * cd.y - ab.y * cd.x;
            if (Mathf.Abs(cross) > 0.00000001f)
            {
                Vector2 ac = c - a;
                float t = (ac.x * cd.y - ac.y * cd.x) / cross;
                float u = (ac.x * ab.y - ac.y * ab.x) / cross;
                if (t >= 0f && t <= 1f && u >= 0f && u <= 1f) return true;
            }
            float limit = tolerance * tolerance;
            return WallPointDistance(a, c, d) <= limit || WallPointDistance(b, c, d) <= limit ||
                WallPointDistance(c, a, b) <= limit || WallPointDistance(d, a, b) <= limit;
        }

        private static float WallPointDistance(Vector2 point, Vector2 a, Vector2 b)
        {
            Vector2 delta = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(point - a, delta) / Mathf.Max(0.00000001f, delta.sqrMagnitude));
            return (point - a - delta * t).sqrMagnitude;
        }

        private bool TryFindStepSupport(ContactFilter2D filter, out RaycastHit2D support)
        {
            Bounds body = characterBody.bounds;
            float skin = Mathf.Max(0.001f, characterBodyHeight * 0.01f);
            float minimumNormalY = Mathf.Cos(maximumSlope * Mathf.Deg2Rad);
            support = default;
            // At a seam the centre can be past the old edge while the rear foot is still supported.
            // Search only beneath the body; never reach across a gap or down to a lower platform.
            for (int i = 0; i < 3; i++)
            {
                float x = i == 0 ? body.center.x : body.center.x + (i == 1 ? -1f : 1f) * body.extents.x * 0.65f;
                if (!TryStepSurface(new Vector2(x, body.min.y + skin), characterBodyHeight * 0.5f,
                    filter, minimumNormalY, out RaycastHit2D candidate)) continue;
                Vector2 n = SurfaceNormal(candidate.collider, candidate.point, candidate.normal);
                float clearance = body.extents.x * (1f / n.y - 1f);
                if (body.min.y - candidate.point.y > clearance + Mathf.Max(0.02f, skin * 2f)) continue;
                if (!support.collider || candidate.point.y > support.point.y) support = candidate;
            }
            return support.collider;
        }

        private bool TryStepUp(ContactFilter2D filter)
        {
            float limit = characterBodyHeight * maximumStepRatio;
            if (limit <= 0f || CurrentRunSpeed <= 0f) return false;
            Bounds body = characterBody.bounds;
            float skin = Mathf.Max(0.001f, characterBodyHeight * 0.01f);
            float minimumNormalY = Mathf.Cos(maximumSlope * Mathf.Deg2Rad);
            if (!TryFindStepSupport(filter, out RaycastHit2D support)) return false;
            Vector2 supportPoint = support.point;
            Vector2 groundNormal = SurfaceNormal(support.collider, support.point, support.normal);
            // Allow the capsule's normal clearance on a slope, but not a floor below an airborne body.
            float supportClearance = body.extents.x * (1f / groundNormal.y - 1f);
            if (body.min.y - supportPoint.y > supportClearance + Mathf.Max(0.02f, skin * 2f)) return false;
            int count = characterBody.Cast(Vector2.right, filter, stepHits, CurrentRunSpeed * Time.fixedDeltaTime + skin);
            RaycastHit2D front = default;
            for (int i = 0; i < count; i++)
            {
                RaycastHit2D hit = stepHits[i];
                Vector2 n = SurfaceNormal(hit.collider, hit.point, hit.normal);
                if (n.x < -0.01f && n.y <= minimumNormalY && n.y > -0.1f &&
                    (!front.collider || hit.distance < front.distance)) front = hit;
            }
            if (!front.collider || IsStepObstacle(front.collider)) return false;

            float baseline = supportPoint.y;
            Vector2 probe = new Vector2(front.point.x + skin, baseline + limit + skin);
            bool isInkEntry = front.collider.GetComponent<InkStrokeGeometry>();
            bool inkEntrance = TryPlanInkEntry(front.collider, front.point.x, baseline, filter,
                out Vector2 corner, out Vector2 topNormal);
            if (isInkEntry && !inkEntrance) return false;
            if (!inkEntrance)
            {
                RaycastHit2D top = default;
                topNormal = Vector2.zero;
                float entryReach = Mathf.Min(body.extents.x, characterBodyHeight * 0.20f);
                for (float offset = skin; offset <= entryReach + skin; offset += skin)
                {
                    probe.x = front.point.x + offset;
                    if (!TryStepSurface(probe, limit + skin * 2f, filter, 0.0001f, out top))
                        continue;
                    topNormal = SurfaceNormal(top.collider, top.point, top.normal);
                    if (topNormal.y > minimumNormalY) break;
                }
                if (topNormal.y <= minimumNormalY) return false;
                // A short sharp sample may precede the real walkable top. Step to that
                // nearby top instead of extrapolating a steep edge across the stroke.
                corner = new Vector2(probe.x, top.point.y);
            }
            float height = corner.y - baseline;
            if (height <= skin || height > limit + 0.0001f) return false;
            float entryAdvance = Mathf.Max(skin * 2f, CurrentRunSpeed * Time.fixedDeltaTime);
            Vector2 landingProbe = corner + new Vector2(entryAdvance,
                limit + skin - topNormal.x / topNormal.y * entryAdvance);
            if (!TryStepSurface(landingProbe, limit + skin * 2f,
                    filter, minimumNormalY, out RaycastHit2D landing) ||
                Mathf.Abs(landing.point.y - corner.y) >
                    Mathf.Tan(maximumSlope * Mathf.Deg2Rad) * entryAdvance + skin) return false;
            // Follow the actual lower ink surface rather than extending one contact's slope across the seam.
            float floorY = supportPoint.y;
            float floorReach = skin * (2f + Mathf.Tan(maximumSlope * Mathf.Deg2Rad));
            float missingSupport = 0f;
            for (float x = supportPoint.x; x < front.point.x; x += skin)
            {
                if (!TryStepSurface(new Vector2(x, floorY + floorReach), floorReach * 2f,
                        filter, minimumNormalY, out RaycastHit2D floor))
                {
                    // Tolerate only tiny sampling seams, not platform gaps.
                    missingSupport += skin;
                    if (missingSupport > characterBodyHeight * 0.08f) return false;
                    continue;
                }
                floorY = floor.point.y;
            }

            // A capsule needs clearance above an incline, not just above its entry vertex.
            float slopeClearance = body.extents.x * (1f / topNormal.y - 1f);
            float lift = corner.y - body.min.y + skin + slopeClearance;
            if (lift <= 0f) return false;
            count = characterBody.Cast(Vector2.up, filter, stepHits, lift);
            for (int i = 0; i < count; i++)
                if (stepHits[i].distance < lift && stepHits[i].normal.y < -0.01f) return false;
            count = Physics2D.OverlapCapsule((Vector2)body.center + Vector2.up * lift,
                body.size, characterBody.direction, character.rotation, filter, stepOverlaps);
            if (count == stepOverlaps.Length) return false;
            for (int i = 0; i < count; i++)
                if (stepOverlaps[i].attachedRigidbody != character) return false;

            Vector2 raisedCenter = (Vector2)body.center + Vector2.up * lift;
            float landingDistance = entryAdvance;
            count = Physics2D.CapsuleCast(raisedCenter, body.size, characterBody.direction,
                character.rotation, Vector2.right, filter, stepHits, landingDistance);
            if (count == stepHits.Length) return false;
            for (int i = 0; i < count; i++)
            {
                RaycastHit2D hit = stepHits[i];
                if (hit.collider.attachedRigidbody == character) continue;
                if (IsStepObstacle(hit.collider)) return false;
                if (hit.point.y <= corner.y + skin) continue;
                if (SurfaceNormal(hit.collider, hit.point, hit.normal).y <= minimumNormalY) return false;
            }

            // The raised capsule sweep above already checked the forward landing.
            float advance = isInkEntry ? Mathf.Min(landingDistance, CurrentRunSpeed * Time.fixedDeltaTime) : 0f;
            character.MovePosition(character.position + new Vector2(advance, lift));
            return true;
        }

        private bool TryInkStepCorner(Collider2D surface, float x, out Vector2 corner, out Vector2 normal)
        {
            corner = normal = Vector2.zero;
            if (!surface) return false;
            var ink = surface.GetComponent<InkStrokeGeometry>();
            if (!ink || ink.PointCount < 2) return false;
            float margin = Mathf.Max(0.001f, characterBodyHeight * 0.01f);
            for (int i = 1; i < ink.PointCount; i++)
            {
                Vector2 a = ink.transform.TransformPoint(ink.Points[i - 1]);
                Vector2 b = ink.transform.TransformPoint(ink.Points[i]);
                float dx = b.x - a.x;
                if (Mathf.Abs(dx) <= 0.00001f ||
                    x < Mathf.Min(a.x, b.x) - margin || x > Mathf.Max(a.x, b.x) + margin) continue;
                corner = Vector2.Lerp(a, b, Mathf.Clamp01((x - a.x) / dx));
                normal = SampleInkNormal(ink, i - 1, corner.x);
                return normal.y > 0f;
            }
            return false;
        }
        private bool TryStepSurface(Vector2 origin, float distance, ContactFilter2D filter,
            float minimumNormalY, out RaycastHit2D surface)
        {
            int count = Physics2D.Raycast(origin, Vector2.down, filter, groundHits, distance);
            surface = default;
            for (int i = 0; i < count; i++)
            {
                RaycastHit2D hit = groundHits[i];
                if (hit.collider.attachedRigidbody == character) continue;
                // The nearest physical surface remains authoritative: don't look through walls
                // or obstacles to a walkable floor hidden underneath them.
                if (!surface.collider || hit.distance < surface.distance) surface = hit;
            }
            return surface.collider && !IsStepObstacle(surface.collider) &&
                SurfaceNormal(surface.collider, surface.point, surface.normal).y >= minimumNormalY;
        }

        private static bool IsStepObstacle(Collider2D surface) =>
            surface.GetComponentInParent<Obstacle>() || surface.tag == "Obstacle";

        // Polygon decomposition can return a steep corner normal on a densely
        // sampled, walkable ink top. Use the actual ribbon segment near that top;
        // leave underside contacts and upright endpoint walls to normal physics.
        private Vector2 SurfaceNormal(Collider2D surface, Vector2 point, Vector2 fallback)
        {
            if (!surface || fallback.y < 0f) return fallback;
            var ink = surface.GetComponent<InkStrokeGeometry>();
            if (!ink || ink.PointCount < 2) return fallback;
            Vector2 p = ink.transform.InverseTransformPoint(point);
            var path = ink.Points;
            int low = 0, high = path.Count - 1;
            if (p.x <= path[low].x + 0.00001f || p.x >= path[high].x - 0.00001f)
            {
                // At a stroke seam, use the top tangent only for a foot-level contact.
                int edge = p.x <= path[low].x + 0.00001f ? low : high;
                float skin = characterBodyHeight * 0.025f;
                Vector2 tip = ink.transform.TransformPoint(path[edge]);
                if (Vector2.Distance(tip, point) > skin ||
                    tip.y > characterBody.bounds.min.y + skin) return fallback;
                Vector2 topNormal = SampleInkNormal(ink, edge == low ? low : high - 1, tip.x);
                return topNormal.y > Mathf.Cos(maximumSlope * Mathf.Deg2Rad) ? topNormal : fallback;
            }
            while (high - low > 1)
            {
                int middle = (low + high) / 2;
                if (path[middle].x <= p.x) low = middle; else high = middle;
            }
            Vector2 a = path[low], b = path[high];
            float top = Mathf.Lerp(a.y, b.y, (p.x - a.x) / (b.x - a.x));
            if (Mathf.Abs(p.y - top) > 0.025f) return fallback;
            return SampleInkNormal(ink, low, point.x);
        }

        private Vector2 SampleInkNormal(InkStrokeGeometry ink, int segment, float worldX)
        {
            var path = ink.Points;
            Vector2 a = ink.transform.TransformPoint(path[segment]);
            Vector2 b = ink.transform.TransformPoint(path[segment + 1]);
            Vector2 raw = b - a;
            // Keep genuine vertical/tall faces intact. Only short surface noise is averaged.
            if (raw.x <= 0.00001f || Mathf.Abs(raw.y) > characterBodyHeight * 0.3f)
            {
                Vector2 n = new Vector2(-raw.y, raw.x).normalized;
                return n.y < 0f ? -n : n;
            }
            float radius = characterBodyHeight * inkSlopeSampleRatio;
            int left = segment, right = segment + 1;
            while (left > 0 && ink.transform.TransformPoint(path[left]).x > worldX - radius) left--;
            while (right < path.Count - 1 && ink.transform.TransformPoint(path[right]).x < worldX + radius) right++;
            Vector2 start = ink.transform.TransformPoint(path[left]);
            Vector2 end = ink.transform.TransformPoint(path[right]);
            // Clip the sample to a short local window, never the full stroke's uphill span.
            if (left < segment)
            {
                Vector2 next = ink.transform.TransformPoint(path[left + 1]);
                if (next.x > start.x + 0.00001f)
                    start = Vector2.Lerp(start, next, Mathf.Clamp01((worldX - radius - start.x) / (next.x - start.x)));
            }
            if (right > segment + 1)
            {
                Vector2 previous = ink.transform.TransformPoint(path[right - 1]);
                if (end.x > previous.x + 0.00001f)
                    end = Vector2.Lerp(previous, end, Mathf.Clamp01((worldX + radius - previous.x) / (end.x - previous.x)));
            }
            Vector2 tangent = (end - start).normalized;
            return new Vector2(-tangent.y, tangent.x);
        }

        private void LateUpdate()
        {
            if (State != TrialState.Running || !endlessMode || !drawingCamera || !characterBody) return;
            if (!runningOffscreen) UpdateRunnerCamera();
            if (endlessWorld) endlessWorld.Tick();
        }

        private void UpdateRunnerCamera()
        {
            float targetPixelHeight = lockToScreenPixels ? Mathf.Max(1, Screen.height) : referencePixelHeight;
            drawingCamera.orthographicSize = targetPixelHeight / (2f * pixelsPerWorldUnit);
            float viewWidth = 2f * drawingCamera.orthographicSize * drawingCamera.aspect;
            Vector3 position = drawingCamera.transform.position;
            // Match the interpolated render pose. Physics bounds advance only on fixed steps.
            float runnerX = characterBody.transform.TransformPoint(characterBody.offset).x;
            position.x = runnerX + (0.5f - runnerViewportX) * viewWidth;
            position.y = (0.5f - groundViewportY) * 2f * drawingCamera.orthographicSize;
            drawingCamera.transform.position = position;
        }

        private void UpdateHud()
        {
            string state = State == TrialState.Preparing ? $"READY  {preparationRemaining:0.0}s  / wait for start" :
                State == TrialState.Running ? (endlessMode ? "RUNNING  / endless route" : "RUNNING  / bridge the gap") :
                State == TrialState.Failed ? (!string.IsNullOrEmpty(failureReason) ? $"GAME OVER  / {failureReason} - press Reset" : "GAME OVER  / press Reset to retry") : "CROSSED  / test complete";
            float warningTime = endlessWorld ? endlessWorld.PolearmWarningTime : -1f;
            if (hud) hud.ShowPolearmWarning(warningTime);
            if (hud) hud.PresentWind(WindCount);
            bool showCountdown = (State == TrialState.Preparing ||
                (State == TrialState.Running && preparationRemaining > 0f)) && !InkSceneTransition.IsTransitionActive;
            if (hud) hud.ShowCountdown(showCountdown, preparationRemaining, preparationSeconds);
            string hint = warningTime >= 0f
                ? "POLEARM  /  Draw WHITE ink across the ! or the blade." : feedback;
            if (hud) hud.Present(BlackInk, maximumInk, characterBodyHeight, Thickness, costPerUnit,
                clearPreviousOnNewStroke, PointCount, StrokeCount, state, hint, whiteInk ? "WHITE" : "BLACK",
                WhiteInk, maximumWhiteInk, whiteCostPerUnit, Score);
            if (hud && endlessMode)
                hud.PresentRunner(DistanceTravelled, ProjectedBodyHeightPixels, ProjectedInkThicknessPixels,
                    endlessWorld.ActivePlatformCount, endlessWorld.ActiveObstacleCount);
        }

        // Public input seam also used by deterministic editor validation; no legacy Input API.
        public void ProcessPointer(Vector2 screen, bool pressed, bool down, bool released, bool switchInk = false)
        {
            if (runningOffscreen || DebugRunning || State != TrialState.Running)
            {
                EndInkInput();
                EndStroke();
                held = false;
                suppressUntilRelease = down;
                previousScreen = screen;
                return;
            }
            if (switchInk && focused)
            {
                whiteInk = !whiteInk;
                if (sceneCharacter) sceneCharacter.RequestSceneForm(whiteInk);
                InkSwitched?.Invoke();
                if (held)
                {
                    EndStroke();
                    held = false;
                    if (down) suppressUntilRelease = true;
                }
            }

            if (!pressed && (released || !down))
            {
                if (released && held && !suppressUntilRelease && focused && InWindow(screen))
                    PaintSweep(screen, true);
                EndInkInput();
                EndStroke();
                held = false;
                suppressUntilRelease = false;
                return;
            }
            if (!focused || State == TrialState.Failed || State == TrialState.Complete) return;
            if (pressed)
            {
                EndStroke();
                held = true;
                previousScreen = screen;
                drawingWhiteInk = whiteInk;
                // An empty tank still counts as a draw attempt until the left button is released.
                validDrawHeld = CurrentInk > 0f && !suppressUntilRelease && !IsOverUI(screen) && InWindow(screen) &&
                    PointAllowed(ScreenToInk(screen));
                suppressUntilRelease = suppressUntilRelease || IsOverUI(screen) || !InWindow(screen) || CurrentInk <= 0f;
                if (!suppressUntilRelease) SetAnchorFromScreen(screen);
                var brush = whiteInk ? whiteStrokeEffect : blackStrokeEffect;
                if (validDrawHeld && hasAnchor && brush)
                {
                    pressEffect = Instantiate(brush, inkRoot, false);
                    pressEffect.BeginPress(inkRoot.TransformPoint(anchor), Thickness);
                }
                if (whiteInk && validDrawHeld && hasAnchor && endlessWorld)
                    endlessWorld.CheckPolearmInk();
                if (released || !down)
                {
                    EndInkInput();
                    EndStroke();
                    held = false;
                    suppressUntilRelease = false;
                }
                return;
            }
            if (!held || suppressUntilRelease) return;
            if (!InWindow(screen))
            {
                EndStroke();
                suppressUntilRelease = true;
                return;
            }
            PaintSweep(screen, false);
        }

        private void PaintSweep(Vector2 screen, bool flushEndpoint)
        {
            Vector2 screenDelta = screen - previousScreen;
            // Keep the rightmost screen X through small pointer jitter.
            if (!whiteInk && screenDelta.x < 0f && screenDelta.x >= -2f)
            {
                screen.x = previousScreen.x;
                screenDelta.x = 0f;
            }
            // Pause behind the rightmost cursor point. Resume on the same press.
            if (!whiteInk && screenDelta.x < 0f) return;

            // Sample the entire pointer sweep so a fast event cannot jump over UI or a no-draw zone.
            int steps = Mathf.Max(1, Mathf.CeilToInt(screenDelta.magnitude / 6f));
            Vector2 oldScreen = previousScreen;
            for (int i = 1; i <= steps && !suppressUntilRelease; i++)
            {
                Vector2 sample = Vector2.Lerp(oldScreen, screen, i / (float)steps);
                if (IsOverUI(sample)) { EndStroke(); continue; }
                Vector2 point = ScreenToInk(sample);
                if (!PointAllowed(point)) { EndStroke(); continue; }
                validDrawHeld = true;
                if (!hasAnchor) { anchor = point; anchorViewOrigin = ScreenToInk(Vector2.zero); hasAnchor = true; continue; }
                AppendTo(point, false, ScreenToInk(Vector2.zero) - anchorViewOrigin);
            }
            if (flushEndpoint && hasAnchor && !suppressUntilRelease && !IsOverUI(screen))
                AppendTo(ScreenToInk(screen), true, ScreenToInk(Vector2.zero) - anchorViewOrigin);
            previousScreen = screen;
        }

        private void SetAnchorFromScreen(Vector2 screen)
        {
            Vector2 point = ScreenToInk(screen);
            if (PointAllowed(point)) { anchor = point; anchorViewOrigin = ScreenToInk(Vector2.zero); hasAnchor = true; }
        }

        private Vector2 ScreenToInk(Vector2 screen)
        {
            Ray ray = drawingCamera.ScreenPointToRay(screen);
            Plane plane = new Plane(Vector3.forward, new Vector3(0f, 0f, inkRoot.position.z));
            plane.Raycast(ray, out float distance);
            return inkRoot.InverseTransformPoint(ray.GetPoint(distance));
        }

        private bool IsOverUI(Vector2 screen) => hud && hud.IsScreenPointOverUI(screen);
        private static bool InWindow(Vector2 screen) => screen.x >= 0f && screen.y >= 0f && screen.x < Screen.width && screen.y < Screen.height;

        private Bounds DrawingExclusionBounds()
        {
            Bounds body = characterBody.bounds;
            float feet = body.min.y;
            body.Expand(Thickness * 0.5f + 0.04f);
            // Ink extends below the cursor, so no extra clearance is needed underfoot.
            body.min = new Vector3(body.min.x, feet, body.min.z);
            return body;
        }

        private bool PointAllowed(Vector2 local)
        {
            if (!InsideDrawingArea(local)) return false;
            Vector2 world = inkRoot.TransformPoint(local);
            Bounds body = DrawingExclusionBounds();
            if (body.Contains(new Vector3(world.x, world.y, body.center.z))) return false;
            foreach (Collider2D zone in noDrawZones)
                if (zone && zone.enabled && zone.OverlapPoint(world)) return false;
            return true;
        }

        private bool InsideDrawingArea(Vector2 local)
        {
            if (!endlessMode) return drawingBounds.Contains(local);
            Vector3 viewport = drawingCamera.WorldToViewportPoint(inkRoot.TransformPoint(local));
            return viewport.z > 0f && viewport.x >= 0f && viewport.x <= 1f && viewport.y >= 0f && viewport.y <= 1f;
        }

        public bool AppendTo(Vector2 requestedEnd, bool forceShortSegment = false, Vector2 scrollDelta = default)
        {
            if (State != TrialState.Running || !hasAnchor || CurrentInk <= 0f) return false;
            if (!whiteInk && (requestedEnd.x < anchor.x - 0.00001f ||
                requestedEnd.x - anchor.x - scrollDelta.x < -0.00001f))
                return false;
            float requestedLength = Vector2.Distance(anchor, requestedEnd);
            if (requestedLength < (forceShortSegment ? 0.00001f : MinimumPointSpacing)) return false;
            float requestedWorldLength = Vector2.Distance(inkRoot.TransformPoint(anchor), inkRoot.TransformPoint(requestedEnd));
            if (requestedWorldLength < 0.00001f) return false;
            float fraction = Mathf.Min(1f, CurrentInk / (requestedWorldLength * SelectedCostPerUnit));
            Vector2 end = Vector2.Lerp(anchor, requestedEnd, fraction);
            float length = Vector2.Distance(inkRoot.TransformPoint(anchor), inkRoot.TransformPoint(end));
            if (length < 0.00001f) return false;
            bool vertical = Mathf.Abs(end.x - anchor.x) <= 0.00001f;
            int direction = (vertical ? end.y - anchor.y : end.x - anchor.x) >= 0f ? 1 : -1;
            if (activeStroke && (vertical != verticalStroke || direction != strokeDirection))
            {
                Vector2 previousEnd = anchor;
                Vector2 previousViewOrigin = anchorViewOrigin;
                EndStrokePart();
                anchor = previousEnd;
                anchorViewOrigin = previousViewOrigin;
                hasAnchor = true;
            }
            if (!SegmentAllowed(anchor, end))
            {
                EndStroke();
                feedback = "Blocked: keep the entire thick ink body clear of the runner / forbidden area.";
                return false;
            }

            bool first = !activeStroke;
            if (first && length < minimumStrokeLength) return false;
            bool replaceStrokes = first && clearPreviousOnNewStroke && openWhiteParts.Count == 0;
            int retainedPoints = replaceStrokes ? 0 : PointCount;
            int retainedSegments = replaceStrokes ? 0 : SegmentCount;
            int retainedStrokes = replaceStrokes ? 0 : strokes.Count;
            if (retainedPoints + (first ? 2 : 1) > maximumPoints || retainedSegments + 1 > maximumSegments ||
                (first && retainedStrokes + 1 > maximumStrokes))
            {
                EndStroke();
                suppressUntilRelease = true;
                feedback = "Storage limit reached. Existing platforms are kept. Reset to clear.";
                return false;
            }
            if (first)
            {
                if (replaceStrokes) ClearStrokes();
                GameObject strokeObject = new GameObject($"{(whiteInk ? "White" : "Black")} ink stroke {strokes.Count + 1:00}");
                strokeObject.transform.SetParent(inkRoot, false);
                activeStroke = strokeObject.AddComponent<InkStrokeGeometry>();
                activeStroke.Initialize(inkMaterial, Thickness, textureScale, edgeRoughness, surfaceMaterial, whiteInk);
                InkLineStroke strokeEffect = whiteInk ? whiteStrokeEffect : blackStrokeEffect;
                if (strokeEffect)
                {
                    activeEffect = pressEffect ? pressEffect : Instantiate(strokeEffect, strokeObject.transform, false);
                    if (pressEffect)
                    {
                        activeEffect.transform.SetParent(strokeObject.transform, false);
                        pressEffect = null;
                    }
                    Vector2 center = anchor + InkPathMath.BrushDirection(anchor, end) * (Thickness * 0.5f);
                    activeEffect.BeginOnSurface(inkRoot.TransformPoint(center), Thickness, activeStroke.GetComponent<MeshRenderer>());
                }
                if (sceneCharacter) sceneCharacter.UseInk();
                strokes.Add(activeStroke);
                if (whiteInk) openWhiteParts.Add(activeStroke);
                activePoints.Clear();
                activePoints.Add(anchor);
                PointCount++;
                strokeDirection = direction;
                verticalStroke = vertical;
            }
            Vector2 paintedStart = anchor;
            activePoints.Add(end);
            activeStroke.SetPoints(activePoints);
            if (activeEffect)
            {
                Vector2 center = end + InkPathMath.BrushDirection(activePoints[0], end) * (Thickness * 0.5f);
                activeEffect.Append(inkRoot.TransformPoint(center));
            }
            PointCount++;
            SegmentCount++;
            CreatedLength += length;
            float inkConsumed = length * SelectedCostPerUnit;
            CurrentInk = Mathf.Max(0f, CurrentInk - inkConsumed);
            if (inkConsumed > 0f)
                lastInkUseTime = Time.time;
            anchor = end;
            anchorViewOrigin = ScreenToInk(Vector2.zero);
            Physics2D.SyncTransforms();
            if (whiteInk && endlessWorld)
                endlessWorld.PaintWhiteInk(inkRoot.TransformPoint(paintedStart), inkRoot.TransformPoint(end), Thickness,
                    inkRoot.TransformVector(InkPathMath.BrushDirection(paintedStart, end)));
            feedback = $"Created {CreatedLength:0.00} world units.";
            if (CurrentInk < 0.0001f)
            {
                CurrentInk = 0f;
                EndInkInput();
                EndStroke();
                held = false;
                suppressUntilRelease = true;
                feedback = "Ink empty. Release and click again after recovery.";
            }
            return true;
        }

        private bool SegmentAllowed(Vector2 localStart, Vector2 localEnd)
        {
            if (!InsideDrawingArea(localEnd)) return false;
            Vector2 a = inkRoot.TransformPoint(localStart), b = inkRoot.TransformPoint(localEnd);
            Bounds body = DrawingExclusionBounds();
            Vector2 brushDirection = inkRoot.TransformVector(InkPathMath.BrushDirection(localStart, localEnd));
            if (InkPathMath.BodyIntersectsBounds(a, b, Thickness, body, brushDirection)) return false;
            foreach (Collider2D zone in noDrawZones)
                if (zone && zone.enabled && InkPathMath.BodyIntersectsBounds(a, b, Thickness, zone.bounds, brushDirection)) return false;
            return true;
        }

        public void EndStroke()
        {
            foreach (InkStrokeGeometry part in openWhiteParts)
                if (part) part.ExpiresAt = Time.timeAsDouble + WhiteStrokeLifetime;
            openWhiteParts.Clear();
            EndStrokePart();
        }

        private void EndStrokePart()
        {
            if (pressEffect)
            {
                pressEffect.gameObject.SetActive(false);
                Destroy(pressEffect.gameObject);
                pressEffect = null;
            }
            if (activeEffect) activeEffect.End();
            activeEffect = null;
            activeStroke = null;
            activePoints.Clear();
            hasAnchor = false;
            strokeDirection = 0;
            verticalStroke = false;
            lastInkUseTime = float.NegativeInfinity;
        }

        public void ResetTrial() => ResetTrial(null);

        private void ResetTrial(RunContinuation? continuation)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            SetDebugRunning(false);
#endif
            if (hud) hud.HideDeathVignette();
            if (scoreTransition != null)
            {
                StopCoroutine(scoreTransition);
                scoreTransition = null;
                InkSceneTransition.CancelCover();
            }
            runningOffscreen = false;
            earnedPoints = continuation?.score ?? 0;
            WindCount = Mathf.Clamp(continuation?.windCount ?? 0, 0, Mathf.Clamp(maximumWind, 1, 99));
            obstacleBonus = continuation?.obstacleBonus ?? 0;
            ResetStageSpeed(gameObject.scene.name);
            LastRunScore = 0;
            LastRunStage = 1;
            LastRunWasWhite = false;
            EndStroke();
            ClearStrokes();
            // Reset both transform and physics pose. SyncTransforms can otherwise publish an
            // old interpolated render pose back into a body teleported through position alone.
            RigidbodyInterpolation2D interpolation = character.interpolation;
            character.interpolation = RigidbodyInterpolation2D.None;
            character.simulated = false;
            character.transform.SetPositionAndRotation(
                new Vector3(startPosition.x, startPosition.y, character.transform.position.z), Quaternion.identity);
            character.position = startPosition;
            character.rotation = 0f;
            character.linearVelocity = Vector2.zero;
            character.angularVelocity = 0f;
            character.constraints = RigidbodyConstraints2D.FreezeRotation;
            failureReason = null;
            if (character)
            {
                var warriorCollision = character.GetComponent<InkWarriorCollision>();
                if (warriorCollision) warriorCollision.ResetState();
            }
            character.simulated = true;
            Physics2D.SyncTransforms();
            character.interpolation = interpolation;
            character.WakeUp();
            if (endlessMode)
            {
                UpdateRunnerCamera();
                Vector2 foot = new Vector2(characterBody.bounds.center.x, 0f);
                endlessWorld.ResetWorld(foot);
            }
            BlackInk = continuation?.blackInk ?? maximumInk;
            WhiteInk = continuation?.whiteInk ?? maximumWhiteInk;
            CreatedLength = 0f;
            whiteInk = continuation?.white ?? false;
            validDrawHeld = false;
            drawingWhiteInk = false;
            inkRegenerationReadyAt = continuation?.blackRecoveryAt ?? (Time.time + inkRegenerationDelay);
            whiteInkRegenerationReadyAt = continuation?.whiteRecoveryAt ?? inkRegenerationReadyAt;
            preparationRemaining = continuation.HasValue ? 0f : preparationSeconds;
            bool immediate = preparationRemaining <= 0f;
            State = immediate ? TrialState.Running : TrialState.Preparing;
            ResetStuckTimer();
            if (immediate) ResumeAfterCountdown();
            else PauseForCountdown();
            wasSupported = false;
            stepLiftPending = false;
            inkThicknessPixels = characterHeightPixels * thicknessRatio;
            held = false;
            suppressUntilRelease = Mouse.current != null && Mouse.current.leftButton.isPressed;
            if (sceneCharacter)
            {
                sceneCharacter.ResetForScene();
                if (immediate) sceneCharacter.StartInRunLoop(whiteInk);
            }
            else if (characterAnimator)
            {
                characterAnimator.Play("InkWarrior_Run", 0, 0f);
                characterAnimator.Update(0f);
                characterAnimator.speed = immediate ? 1f : 0f;
            }
            feedback = immediate ? "Left drag draws ink. Right-click or press R to switch ink."
                                 : "Wait for the countdown before drawing.";
            Physics2D.SyncTransforms();
            UpdateHud();
        }

        public void Refill()
        {
            if (State != TrialState.Running) return;
            BlackInk = maximumInk;
            WhiteInk = maximumWhiteInk;
            EndStroke();
            suppressUntilRelease = true;
            feedback = "Ink refilled. Release, then start a new left drag.";
            UpdateHud();
        }

        private void ClearStrokes()
        {
            foreach (InkStrokeGeometry stroke in strokes)
            {
                if (!stroke) continue;
                // Disable immediately; delayed Destroy must not leave a live collider for this frame.
                stroke.gameObject.SetActive(false);
                Destroy(stroke.gameObject);
            }
            strokes.Clear();
            PointCount = SegmentCount = 0;
        }

        private void CleanupStrokes()
        {
            float left = drawingCamera.ViewportToWorldPoint(new Vector3(0f, 0.5f, -drawingCamera.transform.position.z)).x;
            for (int i = strokes.Count - 1; i >= 0; i--)
            {
                InkStrokeGeometry stroke = strokes[i];
                float right = inkRoot.TransformPoint(new Vector3(stroke.RightmostX, 0f)).x;
                bool offscreen = right < left - offscreenCleanupDistance &&
                                 right < characterBody.bounds.min.x - offscreenCleanupDistance;
                if (stroke == activeStroke || (!offscreen && Time.timeAsDouble < stroke.ExpiresAt)) continue;
                PointCount -= stroke.PointCount;
                SegmentCount -= Mathf.Max(0, stroke.PointCount - 1);
                stroke.gameObject.SetActive(false);
                Destroy(stroke.gameObject);
                strokes.RemoveAt(i);
            }
        }

        internal bool TryUseWhiteInkAt(Vector2 center, float radius)
        {
            foreach (var stroke in strokes)
                if (stroke && stroke.isActiveAndEnabled && stroke.WhiteInkTouches(center, radius)) return true;

            // The press already shows a wet mark before the first drag segment exists.
            if (!whiteInk || !held || !validDrawHeld || !hasAnchor || activeStroke || WhiteInk <= 0f)
                return false;
            float contactRadius = radius + Thickness * 0.325f;
            Vector2 stamp = inkRoot.TransformPoint(anchor);
            if ((center - stamp).sqrMagnitude > contactRadius * contactRadius) return false;
            WhiteInk = Mathf.Max(0f, WhiteInk - minimumStrokeLength * whiteCostPerUnit);
            lastInkUseTime = Time.time;
            if (sceneCharacter) sceneCharacter.UseInk();
            return true;
        }

        public void Finish(TrialState result)
        {
            if (loadingNextStage || DebugRunning || State == TrialState.Failed || State == TrialState.Complete) return;
            bool enteredFailed = result == TrialState.Failed;
            if (enteredFailed) ResumeAfterCountdown();
            LastRunScore = Score;
            LastRunWasWhite = CurrentFormIsWhite;
            LastRunStage = gameObject.scene.name switch
            {
                SecondStage => 2,
                ThirdStage => 3,
                _ => 1
            };
            State = result;
            if (endlessWorld) endlessWorld.CancelPolearm();
            validDrawHeld = false;
            EndStroke();
            if (character)
            {
                character.linearVelocity = Vector2.zero;
                character.angularVelocity = 0f;
                if (result == TrialState.Failed)
                {
                    character.constraints = RigidbodyConstraints2D.FreezeAll;
                    character.simulated = false;
                }
            }

            if (sceneCharacter && enteredFailed)
            {
                if (character.position.y < failureY)
                {
                    if (character.TryGetComponent<InkRunner.Character.InkRunnerLifeCycle>(out var lifeCycle))
                        lifeCycle.ReportOutOfBounds();
                    else
                        sceneCharacter.NotifyOutOfBounds();
                }
                else
                    sceneCharacter.TriggerCollision();
                characterAnimator.speed = 1f;
            }
            else if (!sceneCharacter && characterAnimator)
                characterAnimator.speed = 0f;
            if (enteredFailed)
            {
                if (hud) hud.FlashDeathVignette();
                GameOver?.Invoke();
            }
            if (enteredFailed || result == TrialState.Complete)
                scoreTransition = StartCoroutine(ShowScoreAfterRun(enteredFailed));
        }

        private System.Collections.IEnumerator ShowScoreAfterRun(bool failed)
        {
            // Let the collision animation and game-over sound finish before unloading Ingame.
            if (failed) yield return InkSceneTransition.CoverGameOver();
            UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("ScoreScene");
        }

        public void Fail(string customFeedback = null)
        {
            if (DebugRunning || State == TrialState.Failed) return;
            failureReason = customFeedback;
            Finish(TrialState.Failed);
            if (!string.IsNullOrEmpty(customFeedback))
            {
                feedback = customFeedback;
            }
            UpdateHud();
        }

        private void OnApplicationFocus(bool value)
        {
            focused = value;
            EndInkInput();
            EndStroke();
            held = false;
            suppressUntilRelease = true;
        }

        private void OnDisable()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            SetDebugRunning(false);
#endif
            ResetStuckTimer();
            ResumeAfterCountdown();
            EndInkInput();
            EndStroke();
            held = false;
        }

        private void OnValidate()
        {
            MigrateInkRecovery();
            maximumInk = Mathf.Max(0.01f, maximumInk);
            costPerUnit = Mathf.Max(0.01f, costPerUnit);
            inkRegenerationDelay = Mathf.Max(0f, inkRegenerationDelay);
            maximumWhiteInk = Mathf.Max(0.01f, maximumWhiteInk);
            whiteCostPerUnit = Mathf.Max(0.01f, whiteCostPerUnit);
            blackInkRecoveryPerSecond = Mathf.Max(0f, blackInkRecoveryPerSecond);
            whiteInkRecoveryPerSecond = Mathf.Max(0f, whiteInkRecoveryPerSecond);
            BlackInk = Mathf.Clamp(BlackInk, 0f, maximumInk);
            WhiteInk = Mathf.Clamp(WhiteInk, 0f, maximumWhiteInk);
            minimumStrokeLength = Mathf.Max(0.001f, minimumStrokeLength);
            maximumPoints = Mathf.Max(2, maximumPoints);
            maximumSegments = Mathf.Max(1, maximumSegments);
            maximumStrokes = Mathf.Max(1, maximumStrokes);
            pixelsPerWorldUnit = Mathf.Max(1f, pixelsPerWorldUnit);
            characterHeightPixels = Mathf.Max(1f, characterHeightPixels);
            inkThicknessPixels = Mathf.Max(1f, inkThicknessPixels);
            thicknessRatio = Mathf.Clamp(thicknessRatio, 0.05f, 1.5f);
            maximumSlope = Mathf.Clamp(maximumSlope, 5f, 80f);
            stuckGameOverDelay = Mathf.Max(0.01f, stuckGameOverDelay);

            inkWallDeathHeightRatio = Mathf.Clamp01(inkWallDeathHeightRatio);
        }
    }
}
