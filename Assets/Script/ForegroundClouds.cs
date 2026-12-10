using UnityEngine;

namespace InkRunner
{
    [DefaultExecutionOrder(200)]
    public sealed class ForegroundClouds : MonoBehaviour
    {
        [SerializeField] private Camera worldCamera;
        [SerializeField] private Sprite[] variants;
        [InspectorName("Front Opacity"), SerializeField, Range(0f, 1f)] private float opacity = 0.46f;
        [SerializeField, Range(0f, 1f)] private float rearOpacity = 0.62f;
        [Tooltip("World units per second of drift in addition to camera movement.")]
        [SerializeField, Min(0f)] private float driftSpeed = 0.18f;
        [SerializeField, Min(0f)] private float parallax = 1.12f;
        [SerializeField] private int sortingOrder = 20;
        [SerializeField] private int rearSortingOrder = -5;
        [SerializeField] private Vector2 viewportHeightRange = new Vector2(0.12f, 0.82f);

        [SerializeField] private Vector2 viewportWidthRange = new Vector2(0.22f, 0.40f);
        private const int RearCloudsPerGroup = 2;
        private readonly int[] widthBands = { 0, 1, 2, 3, 4 };
        private readonly System.Random random = new System.Random();
        private int remainingDraws;
        private int remainingRear;
        private float[] viewportWidths;

        private const float Spacing = 0.63f;
        private const float OffscreenMargin = 0.28f;
        private SpriteRenderer[] clouds;
        private float[] positions;
        private int[] passes;
        private float lastCameraX;
        private BlackInkPrototype.BlackInkTestController runner;

        private void Start()
        {
            if (!worldCamera || variants == null || variants.Length == 0)
            {
                enabled = false;
                return;
            }

            clouds = new SpriteRenderer[variants.Length];
            positions = new float[variants.Length];
            passes = new int[variants.Length];
            viewportWidths = new float[variants.Length];
            runner = FindFirstObjectByType<BlackInkPrototype.BlackInkTestController>();
            lastCameraX = worldCamera.transform.position.x;
            for (int i = 0; i < variants.Length; i++)
            {
                var item = new GameObject("Cloud " + (i + 1));
                item.transform.SetParent(transform, false);
                var renderer = item.AddComponent<SpriteRenderer>();
                renderer.sprite = variants[i];
                clouds[i] = renderer;
                positions[i] = 0.10f + i * Spacing;
                ChooseAppearance(i);
            }
        }

        private void ChooseAppearance(int index)
        {
            // Each group has a range of sizes and both depths. Pick the two independently.
            if (remainingDraws == 0)
            {
                remainingDraws = widthBands.Length;
                remainingRear = RearCloudsPerGroup;
            }

            int pick = random.Next(remainingDraws);
            int band = widthBands[pick];
            bool behind = random.Next(remainingDraws) < remainingRear;
            remainingDraws--;
            widthBands[pick] = widthBands[remainingDraws];
            widthBands[remainingDraws] = band;
            if (behind) remainingRear--;

            float fraction = (band + (float)random.NextDouble()) / widthBands.Length;
            viewportWidths[index] = Mathf.Lerp(viewportWidthRange.x, viewportWidthRange.y, fraction);
            var cloud = clouds[index];
            cloud.sortingOrder = behind ? rearSortingOrder : sortingOrder;
            cloud.color = new Color(1f, 1f, 1f, behind ? rearOpacity : opacity);
        }

        private void LateUpdate()
        {
            if (runner && runner.SceneryFrozen) return;
            float cameraX = worldCamera.transform.position.x;
            float worldWidth = 2f * worldCamera.orthographicSize * worldCamera.aspect;
            if (worldWidth <= 0f) return;
            float move = ((cameraX - lastCameraX) * parallax + driftSpeed * Time.deltaTime) / worldWidth;
            lastCameraX = cameraX;
            float span = clouds.Length * Spacing;
            float depth = Vector3.Dot(transform.position - worldCamera.transform.position, worldCamera.transform.forward);
            for (int i = 0; i < clouds.Length; i++)
            {
                var cloud = clouds[i];
                if (!cloud.sprite) continue;
                float x = positions[i] - move;
                int wraps = Mathf.FloorToInt((x + OffscreenMargin) / span);
                positions[i] = x - wraps * span;
                passes[i] -= wraps;
                if (wraps != 0) ChooseAppearance(i);

                float y = Mathf.Lerp(viewportHeightRange.x, viewportHeightRange.y, Mathf.Repeat(0.30f + i * 0.382f + passes[i] * 0.231f, 1f));
                cloud.transform.position = worldCamera.ViewportToWorldPoint(new Vector3(positions[i], y, depth));
                float scale = worldWidth * viewportWidths[i] / cloud.sprite.bounds.size.x;
                cloud.transform.localScale = new Vector3(scale, scale, 1f);
            }
        }
    }
}
