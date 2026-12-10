using System;
using InkRunner.BlackInkPrototype;
using UnityEngine;

namespace InkRunner
{
    [DefaultExecutionOrder(220)]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class ForegroundCrags : MonoBehaviour
    {
        [SerializeField] private BlackInkTestController runner;
        [SerializeField] private Sprite[] lowerCrags;
        [SerializeField] private Sprite overheadPine;
        private const int ScoreWindow = 500;

        private readonly System.Random random = new System.Random();
        private SpriteRenderer art;
        private Camera view;
        private int[] bag;
        private int remaining;
        private int previous = -1;
        private bool overhead;
        private float heightFraction;
        private int window = -1;
        private int entryScore;
        private int passPoints;

        private void Awake()
        {
            art = GetComponent<SpriteRenderer>();
            art.enabled = false;
            view = runner ? runner.drawingCamera : null;
            if (!view || !overheadPine || lowerCrags == null || lowerCrags.Length == 0 || Array.Exists(lowerCrags, sprite => !sprite))
            {
                enabled = false;
                return;
            }
            bag = new int[lowerCrags.Length + 1];
        }

        private void LateUpdate()
        {
            if (runner.SceneryFrozen) return;
            if (runner.State == BlackInkTestController.TrialState.Preparing)
            {
                window = -1;
                art.enabled = false;
                return;
            }
            if (runner.State == BlackInkTestController.TrialState.Running)
                DisplayAt(runner.SceneryProgress);
        }

        private void DisplayAt(double score)
        {
            int currentWindow = (int)(score / ScoreWindow);
            if (currentWindow != window)
            {
                window = currentWindow;
                entryScore = random.Next(45, 301);
                passPoints = random.Next(108, 127);
                ChooseCrag();
            }
            float progress = (float)((score - (double)window * ScoreWindow - entryScore) / passPoints);
            art.enabled = progress >= 0f && progress <= 1f;
            if (!art.enabled) return;
            float height = 2f * view.orthographicSize;
            float width = height * view.aspect;
            Vector3 bounds = art.sprite.bounds.size;
            float scale = Mathf.Min(heightFraction * height / bounds.y, 0.36f * width / bounds.x);
            float halfWidth = 0.5f * bounds.x * scale / width;
            float halfHeight = 0.5f * bounds.y * scale / height;
            float x = Mathf.Lerp(1f + halfWidth, -halfWidth, progress);
            float y = overhead ? 1.005f - halfHeight : halfHeight - 0.005f;
            float depth = Vector3.Dot(transform.position - view.transform.position, view.transform.forward);
            transform.SetPositionAndRotation(view.ViewportToWorldPoint(new Vector3(x, y, depth)), view.transform.rotation);
            transform.localScale = new Vector3(scale, scale, 1f);
        }

        private void ChooseCrag()
        {
            if (remaining == 0)
            {
                for (int i = 0; i < bag.Length; i++) bag[i] = i;
                for (int i = bag.Length - 1; i > 0; i--)
                {
                    int j = random.Next(i + 1);
                    int swap = bag[i]; bag[i] = bag[j]; bag[j] = swap;
                }
                int last = bag.Length - 1;
                if (bag[last] == previous)
                {
                    int j = random.Next(last);
                    bag[last] = bag[j]; bag[j] = previous;
                }
                remaining = bag.Length;
            }
            previous = bag[--remaining];
            overhead = previous == lowerCrags.Length;
            art.sprite = overhead ? overheadPine : lowerCrags[previous];
            float variation = (float)random.NextDouble();
            heightFraction = overhead ? Mathf.Lerp(0.24f, 0.35f, variation)
                : Mathf.Lerp(0.27f, 0.38f, variation);
        }
    }
}
