using System.Collections;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using UnityEngine.Events;

namespace InkRunner.Character
{
    [DefaultExecutionOrder(-120)]
    [RequireComponent(typeof(Animator), typeof(Collider2D))]
    public sealed class InkRunnerAnimation : MonoBehaviour
    {
        public enum FallPhase { None, Start, Loop, Landing }

        [SerializeField] private AnimatorOverrideController whiteController;
        [SerializeField] private AnimatorOverrideController blackController;
        [SerializeField, Min(0f)] private float startDelay = 3f;
        [SerializeField] private LayerMask groundLayer;
        [SerializeField, Min(0.1f)] private float groundCheckDistance = 5f;
        [SerializeField] private UnityEvent onDeathAnimationFinished = new UnityEvent();

        // Both combined Fall clips: Start 0..3, Loop 4..9, Land 10..13 at 12 FPS.
        private const float FallFps = 12f;
        private const int StartFrames = 4, LoopFrames = 6, LandFrames = 4;
        private const int TotalFallFrames = StartFrames + LoopFrames + LandFrames;
        private const float GroundSkin = 0.02f;
        private const float DistanceTolerance = 0.0001f;
        private static readonly int FallState = Animator.StringToHash("Base Layer.Fall");
        private static readonly int CollisionState = Animator.StringToHash("Base Layer.Collision");

        private readonly List<RaycastHit2D> groundHits = new List<RaycastHit2D>(8);
        private Animator animator;
        private Collider2D bodyCollider;
        private InkRunnerMotor2D motor;
        [SerializeField] private bool sceneControlsInput;
        private bool requestedWhite;
        private bool started;
        private bool hasRun;
        private bool changingForm;
        private bool groundSampled;
        private bool wasNearGround;
        private float phaseTime;
        private float deathResumeTime;

        public bool IsWhite => animator.GetBool("IsWhite");
        public bool IsDead => animator.GetBool("IsDead");
        public bool IsChangingForm => changingForm;
        public bool Running { get; private set; }
        public event System.Action DeathAnimationFinished;
        public bool IsDeathAnimationComplete { get; private set; }
        public FallPhase CurrentFallPhase { get; private set; }
        public bool IsFallActive => CurrentFallPhase != FallPhase.None;
        public bool IsLanding => CurrentFallPhase == FallPhase.Landing;
        public float GroundDistance { get; private set; } = float.PositiveInfinity;

        private void Awake()
        {
            groundLayer = InkRunnerGround.Resolve(groundLayer);
            animator = GetComponent<Animator>();
            bodyCollider = GetComponent<Collider2D>();
            motor = GetComponent<InkRunnerMotor2D>();
            if (blackController != null)
                animator.runtimeAnimatorController = blackController;

            animator.SetBool("IsWhite", false);
            animator.SetBool("IsDead", false);
            animator.SetBool("IsFalling", false);
            animator.SetBool("IsLanding", false);
            animator.SetBool("Running", false);
            animator.SetFloat("FallTime", 0f);
        }

        private IEnumerator Start()
        {
            if (sceneControlsInput) yield break;
            // Prime the proximity latch: spawning on the floor is not a landing.
            RefreshGroundState();
            yield return new WaitForSeconds(startDelay);
            BeginRun();
        }

        private void Update()
        {
            // Finish the previous frame's phase before applying a new ground event.
            AdvanceFallAnimation(Time.deltaTime);
            RefreshGroundState();
            if (sceneControlsInput)
            {
                if (requestedWhite != IsWhite && !changingForm) ChangeForm();
                return;
            }
            #if ENABLE_INPUT_SYSTEM
            if (Mouse.current?.rightButton.wasPressedThisFrame == true ||
                Keyboard.current?.rKey.wasPressedThisFrame == true)
                ChangeForm();
            if (Keyboard.current != null && Keyboard.current.zKey.wasPressedThisFrame)
                UseInk();
            #elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.R))
                ChangeForm();
            if (Input.GetKeyDown(KeyCode.Z))
                UseInk();
            #endif
        }

        public void RequestSceneForm(bool white)
        {
            requestedWhite = white;
        }

        public void ResetForScene()
        {
            started = hasRun = changingForm = groundSampled = wasNearGround = false;
            if (TryGetComponent<InkRunnerLifeCycle>(out var lifeCycle)) lifeCycle.ResetForTrial();
            Running = requestedWhite = IsDeathAnimationComplete = false;
            phaseTime = deathResumeTime = 0f;
            GroundDistance = float.PositiveInfinity;
            CurrentFallPhase = FallPhase.None;
            if (blackController) animator.runtimeAnimatorController = blackController;
            animator.Rebind();
            animator.SetBool("IsWhite", false);
            animator.SetBool("IsDead", false);
            animator.SetBool("Running", false);
            animator.Play("Base Layer.idle", 0, 0f);
            animator.Update(0f);
        }

        public void RefreshGroundState()
        {
            if (bodyCollider == null || !bodyCollider.enabled || groundLayer.value == 0) return;
            var bounds = bodyCollider.bounds;
            if (bounds.size.y <= 0f) return;

            // Probe across the feet. Rays avoid the contact margin added by a shape cast.
            var filter = new ContactFilter2D();
            filter.SetLayerMask(groundLayer);
            filter.useTriggers = false;
            GroundDistance = float.PositiveInfinity;
            for (int probe = 0; probe < 5; probe++)
            {
                float x = bounds.center.x + Mathf.Lerp(-0.49f, 0.49f, probe / 4f) * bounds.size.x;
                var origin = new Vector2(x, bounds.min.y + GroundSkin);
                groundHits.Clear();
                Physics2D.Raycast(origin, Vector2.down, filter, groundHits,
                    Mathf.Max(groundCheckDistance, bounds.size.y * 0.5f + GroundSkin));
                foreach (var hit in groundHits)
                {
                    if (hit.collider == null || hit.collider.transform.IsChildOf(transform)) continue;
                    GroundDistance = Mathf.Min(GroundDistance, Mathf.Max(0f, hit.distance - GroundSkin));
                }
            }

            if (motor != null && motor.IsGrounded)
                GroundDistance = 0f;
            bool nearGround = GroundDistance <= bounds.size.y * 0.25f + DistanceTolerance;
            bool enteredLandingZone = groundSampled && nearGround && !wasNearGround;
            groundSampled = true;
            wasNearGround = nearGround;

            // Landing has priority over every animation, including Collision.
            if (nearGround && (enteredLandingZone || (IsFallActive && !IsLanding)))
                BeginLanding();
            else if (!nearGround && GroundDistance + DistanceTolerance >= bounds.size.y * 0.5f)
                BeginFall();
        }

        public void StartInRunLoop(bool white)
        {
            requestedWhite = white;
            var controller = white ? whiteController : blackController;
            if (controller) animator.runtimeAnimatorController = controller;
            animator.SetBool("IsWhite", white);
            started = true;
            animator.speed = 1f;
            animator.Play("Base Layer.run", 0, 0f);
            animator.Update(0f);
            NotifyRunStarted();
        }

        public void BeginRun()
        {
            if (started || IsDead) return;
            started = true;
            if (!IsFallActive)
                animator.SetTrigger("StartRun");
        }

        private bool CanAct()
        {
            return started && !IsDead && !IsFallActive && !changingForm
                && !animator.IsInTransition(0)
                && animator.GetCurrentAnimatorStateInfo(0).IsName("run");
        }

        // Called by the Run state's behaviour, after RunStart has actually finished.
        public void NotifyRunStarted()
        {
            if (IsDead) return;
            hasRun = true;
            Running = true;
            animator.SetBool("Running", true);
        }

        public void ChangeForm()
        {
            if (!CanAct()) return;
            var currentController = IsWhite ? whiteController : blackController;
            if (currentController != null)
                animator.runtimeAnimatorController = currentController;
            changingForm = true;
            animator.SetTrigger("ChangeForm");
        }

        // The ColorChange behaviour calls this only after its entire clip has played.
        public void CompleteFormChange(bool targetIsWhite)
        {
            if (!changingForm || IsDead || IsFallActive) return;
            changingForm = false;
            var nextController = targetIsWhite ? whiteController : blackController;
            if (nextController != null)
                animator.runtimeAnimatorController = nextController;
            animator.SetBool("IsWhite", targetIsWhite);
        }

        public void CancelFormChange()
        {
            changingForm = false;
            animator.ResetTrigger("ChangeForm");
        }

        public void UseInk()
        {
            if (CanAct())
                animator.SetTrigger("UseInk");
        }

        // Optional entry point for a future movement/ground controller.
        // false requests the landing segment; it does not skip straight to Run.
        public void SetFalling(bool falling)
        {
            if (falling) BeginFall();
            else if (IsFallActive) BeginLanding();
        }

        private void RememberRun()
        {
            var state = animator.GetCurrentAnimatorStateInfo(0);
            if (state.IsName("run") || state.IsName("use_ink") || state.IsName("ColorChange"))
                hasRun = true;
        }

        private void CancelActionTriggers()
        {
            CancelFormChange();
            animator.ResetTrigger("StartRun");
            animator.ResetTrigger("UseInk");
            animator.ResetTrigger("Collision");
        }

        private void BeginFall()
        {
            if (IsDead || CurrentFallPhase == FallPhase.Start || CurrentFallPhase == FallPhase.Loop)
                return;
            RememberRun();
            CurrentFallPhase = FallPhase.Start;
            phaseTime = 0f;
            CancelActionTriggers();
            animator.SetBool("IsFalling", true);
            animator.SetBool("IsLanding", false);
            SampleFall();
            animator.Play(FallState, 0, 0f);
        }

        private void BeginLanding()
        {
            if (IsLanding) return;
            RememberRun();
            var state = animator.GetCurrentAnimatorStateInfo(0);
            if (IsDead && state.IsName("Collision"))
                deathResumeTime = Mathf.Clamp01(state.normalizedTime);

            CurrentFallPhase = FallPhase.Landing;
            phaseTime = 0f;
            CancelActionTriggers();
            animator.SetBool("IsFalling", false);
            animator.SetBool("IsLanding", true);
            SampleFall();
            animator.Play(FallState, 0, (float)(StartFrames + LoopFrames) / TotalFallFrames);
        }

        public void AdvanceFallAnimation(float deltaTime)
        {
            if (!IsFallActive || deltaTime <= 0f) return;
            phaseTime += deltaTime;
            if (CurrentFallPhase == FallPhase.Start && phaseTime >= StartFrames / FallFps)
            {
                phaseTime -= StartFrames / FallFps;
                CurrentFallPhase = FallPhase.Loop;
            }
            if (CurrentFallPhase == FallPhase.Loop)
                phaseTime = Mathf.Repeat(phaseTime, LoopFrames / FallFps);
            if (IsLanding && phaseTime >= LandFrames / FallFps)
            {
                CompleteLanding();
                return;
            }
            SampleFall();
        }

        private void SampleFall()
        {
            float frame = phaseTime * FallFps;
            if (CurrentFallPhase == FallPhase.Loop) frame += StartFrames;
            else if (IsLanding) frame += StartFrames + LoopFrames;
            // A tiny bias prevents roundoff from selecting the previous sprite at a frame boundary.
            animator.SetFloat("FallTime", Mathf.Min(frame, TotalFallFrames - 1f) / TotalFallFrames + 0.00001f);
        }

        private void CompleteLanding()
        {
            CurrentFallPhase = FallPhase.None;
            phaseTime = 0f;
            animator.SetBool("IsFalling", false);
            animator.SetBool("IsLanding", false);
            if (IsDead)
                animator.Play(CollisionState, 0, deathResumeTime);
            else
                animator.Play(!started ? "Base Layer.idle" :
                    hasRun ? "Base Layer.run" : "Base Layer.RunStart", 0, 0f);
        }

        public void DeadCollapse()
        {
            TriggerCollision();
        }

        // Gameplay/obstacle code should use this entry point to stop scrolling immediately.
        public void TriggerCollision()
        {
            if (IsDead) return;
            deathResumeTime = 0f;
            EnterDeathState();
            // Death remains recorded, but cannot preempt the landing segment.
            if (!IsLanding)
                animator.SetTrigger("Collision");
        }

        public void EnterDeathState()
        {
            Running = false;
            animator.SetBool("Running", false);
            animator.SetBool("IsDead", true);
            CancelActionTriggers();
            if (IsLanding) return;
            CurrentFallPhase = FallPhase.None;
            animator.SetBool("IsFalling", false);
            animator.SetBool("IsLanding", false);
        }

        public void NotifyDeathAnimationComplete()
        {
            if (!IsDead || IsLanding || IsDeathAnimationComplete) return;
            IsDeathAnimationComplete = true;
            DeathAnimationFinished?.Invoke();
            onDeathAnimationFinished.Invoke();
        }

        // Preserve the falling pose; falling out of the map does not play Collision.
        public void NotifyOutOfBounds()
        {
            if (IsDead) return;
            Running = false;
            animator.SetBool("Running", false);
            animator.SetBool("IsDead", true);
            CancelActionTriggers();
        }
    }
}
