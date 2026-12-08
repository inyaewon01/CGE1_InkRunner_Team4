using UnityEngine;
using UnityEngine.Events;

namespace InkRunner.Character
{
    [RequireComponent(typeof(InkRunnerAnimation), typeof(CapsuleCollider2D))]
    public sealed class InkRunnerLifeCycle : MonoBehaviour
    {
        public enum GameOverReason { FellOutOfMap, Collision }
        [System.Serializable]
        public sealed class GameOverEvent : UnityEvent<GameOverReason> { }

        [SerializeField] private GameOverEvent onGameOver = new GameOverEvent();
        public GameOverEvent OnGameOver => onGameOver;
        [SerializeField] private float mapBottomY = -12f;
        private InkRunnerAnimation animationDriver;
        private CapsuleCollider2D bodyCollider;

        public bool GameOverRequested { get; private set; }

        private void Awake()
        {
            animationDriver = GetComponent<InkRunnerAnimation>();
            bodyCollider = GetComponent<CapsuleCollider2D>();
        }

        private void OnEnable()
        {
            animationDriver.DeathAnimationFinished += OnDeathAnimationFinished;
        }

        private void OnDisable()
        {
            if (animationDriver != null)
                animationDriver.DeathAnimationFinished -= OnDeathAnimationFinished;
        }

        private void Update()
        {
            CheckMapBounds();
        }

        public void ResetForTrial()
        {
            GameOverRequested = false;
        }

        public void CheckMapBounds()
        {
            // A collision death waits for its animation even if the body also falls off the map.
            if (GameOverRequested || animationDriver.IsDead) return;
            if (bodyCollider.bounds.max.y >= mapBottomY) return;
            ReportOutOfBounds();
        }

        public void ReportOutOfBounds()
        {
            if (GameOverRequested || animationDriver.IsDead) return;
            animationDriver.NotifyOutOfBounds();
            RequestGameOver(GameOverReason.FellOutOfMap);
        }

        private void OnDeathAnimationFinished()
        {
            RequestGameOver(GameOverReason.Collision);
        }

        private void RequestGameOver(GameOverReason reason)
        {
            if (GameOverRequested) return;
            GameOverRequested = true;
            onGameOver.Invoke(reason);
        }
    }
}
