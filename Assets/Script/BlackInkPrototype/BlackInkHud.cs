using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace InkRunner.BlackInkPrototype
{
    /// <summary>Self-contained test HUD; it never changes any of the shared game UI.</summary>
    public sealed class BlackInkHud : MonoBehaviour
    {
        [Tooltip("Serialized by the test scene so the UI shader also remains available in a player build.")]
        public Shader gaugeShader;
        [Header("Ingame layout (1920 x 1080)")]
        public Vector2 scorePosition = new Vector2(-30f, -30f);
        public Vector2 scoreSize = new Vector2(460f, 70f);
        [Min(1f)] public float scoreFontSize = 44f;
        [Header("Ink selection rings")]
        public Sprite blackRingSprite;
        public Sprite whiteRingSprite;
        public Vector2 mainRingPosition = new Vector2(168f, 156f);
        public Vector2 standbyRingPosition = new Vector2(316.5f, 216.75f);
        public float mainRingSize = 270f;
        public float standbyRingSize = 135f;
        private Image blackRing, whiteRing;
        private RectTransform blackRingRoot, whiteRingRoot;
        private bool selectedWhite;
        [Header("Wind inventory UI")]
        public Sprite windIconSprite;
        public Vector2 windUIPosition = new Vector2(-40f, 10f);
        public Vector2 windUISize = new Vector2(260f, 128f);
        public float windIconSize = 128f;
        public float windDigitHeight = 56f;
        private RectTransform windRoot;
        private Image windIcon;
        private readonly List<Image> windDigits = new List<Image>(2);
        private int displayedWind = -1;
        [Header("Countdown: frames in atlas order (3 / 2 / 1 / Start)")]
        public Sprite[] countdownThreeFrames = new Sprite[0];
        public Sprite[] countdownTwoFrames = new Sprite[0];
        public Sprite[] countdownOneFrames = new Sprite[0];
        public Sprite[] countdownStartFrames = new Sprite[0];
        [Min(0.1f)] public float countdownStartScale = 0.75f;
        [Min(0.1f)] public float countdownEndScale = 1.15f;
        public Vector2 countdownSize = new Vector2(320f, 240f);
        public Vector2 countdownPosition = Vector2.zero;
        public AudioClip countdownBeepSound;
        public AudioClip countdownStartSound;
        private AudioSource countdownAudioSource;
        private int lastCountdownStage = -1;
        private RectTransform countdownRoot;
        private Image countdownImage;
        private TextMeshProUGUI countdownFallback;
        private RectTransform scoreRoot;
        public Sprite[] scoreHeadingSprites = new Sprite[0];
        public Sprite[] scoreDigitSprites = new Sprite[10];
        [Min(0f)] public float scoreSpriteSpacing = 8f;
        private readonly List<Image> scoreImages = new List<Image>();
        private readonly List<Image> digitImages = new List<Image>();
        private int displayedScore = -1;
        private static readonly Color Paper = new Color(0.97f, 0.95f, 0.90f, 0.97f);
        private static readonly Color Ink = new Color(0.13f, 0.12f, 0.11f, 1f);
        private static readonly Color Red = new Color(0.57f, 0.12f, 0.10f, 1f);
        private readonly List<RaycastResult> raycastResults = new List<RaycastResult>(12);
        private readonly List<RectTransform> blockingRects = new List<RectTransform>(4);
        private Canvas hudCanvas;
        private GraphicRaycaster raycaster;
        private TextMeshProUGUI inkReadout;
        private TextMeshProUGUI whiteInkReadout;
        private TextMeshProUGUI inkColorLabel;
        private TextMeshProUGUI measurements;
        private TextMeshProUGUI stateLabel;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private TextMeshProUGUI debugRunCaption;
        public void ShowDebugRunning(bool active)
        {
            if (debugRunCaption) debugRunCaption.text = active ? "Debug Run: ON" : "Debug Run: OFF";
        }
#endif
        private TextMeshProUGUI feedbackLabel;
        private Texture2D fillTexture;
        private Texture2D whiteFillTexture;
        private RawImage deathVignette;
        private Texture2D deathMask;
        private RawImage polearmGlow;
        private TextMeshProUGUI polearmMark;
        private static readonly int InkFraction = Shader.PropertyToID("_InkFraction");
        private Material blackRingMaterial;
        private Material whiteRingMaterial;
        private GameObject ownedEventSystem;
        private Action resetAction;
        private Action refillAction;
        private int lastPoints;
        private int lastStrokes;
        private const float FillWidth = 438f;

        public void Build(Texture2D gaugeSource, Action reset, Action refill)
        {
            resetAction = reset;
            refillAction = refill;
            ClearVisuals();
            EnsureEventSystem();

            var canvasObject = new GameObject("BlackInkHudCanvas", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            hudCanvas = canvasObject.GetComponent<Canvas>();
            hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            hudCanvas.sortingOrder = 100;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            raycaster = canvasObject.GetComponent<GraphicRaycaster>();

            var panel = Panel("Ink and test measurements", canvasObject.transform, new Vector2(22f, 22f),
                new Vector2(546f, 335f));
            Label("INK / ENDLESS RUNNER", panel, new Vector2(20f, 12f), new Vector2(506f, 25f),
                18f, Red, FontStyles.Bold);
            inkColorLabel = Label("", panel, new Vector2(405f, 12f), new Vector2(121f, 25f),
                18f, Red, FontStyles.Bold);
            inkColorLabel.alignment = TextAlignmentOptions.TopRight;
            inkReadout = Label("", panel, new Vector2(22f, 100f), new Vector2(504f, 27f), 18f, Ink,
                FontStyles.Bold);
            whiteInkReadout = Label("", panel, new Vector2(22f, 189f), new Vector2(504f, 27f), 18f, Ink,
                FontStyles.Bold);
            measurements = Label("", panel, new Vector2(22f, 222f), new Vector2(504f, 64f), 16f, Ink);
            Button("Reset", panel, new Vector2(22f, 293f), () => resetAction?.Invoke());
            Button("Refill", panel, new Vector2(164f, 293f), () => refillAction?.Invoke());
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var controller = GetComponent<BlackInkTestController>();
            if (controller)
                debugRunCaption = Button("Debug Run: OFF", panel, new Vector2(306f, 293f),
                    () => controller.SetDebugRunning(!controller.DebugRunning), 215f);
#else
            Label("Reset starts a fresh run.", panel, new Vector2(310f, 300f),
                new Vector2(215f, 20f), 13f, new Color(0.37f, 0.32f, 0.27f));
#endif

            var instructions = Panel("Drawing instructions", canvasObject.transform, new Vector2(-22f, 22f),
                new Vector2(462f, 111f), new Vector2(1f, 1f));
            Label("RUN AND DRAW INK", instructions, new Vector2(18f, 12f), new Vector2(210f, 28f),
                18f, Red, FontStyles.Bold);
            scoreRoot = Rect("Score", canvasObject.transform, Vector2.zero, scoreSize, new Vector2(1f, 1f));
            scoreImages.Clear();
            digitImages.Clear();
            foreach (var sprite in scoreHeadingSprites)
                CreateScoreImage("Score heading", sprite);
            for (int i = 0; i < 6; i++)
            {
                var digit = CreateScoreImage("Score digit " + i, null);
                digitImages.Add(digit);
                digit.gameObject.SetActive(false);
            }
            displayedScore = -1;
            ShowSpriteScore(0);
            Label("Left drag draws ink.\nRight-click or press R to switch ink. Refill restores ink.\nReset starts a fresh run.",
                instructions, new Vector2(18f, 43f), new Vector2(426f, 58f), 16f, Ink);

            var status = Panel("Run status", canvasObject.transform, new Vector2(0f, -22f),
                new Vector2(760f, 76f), new Vector2(0.5f, 0f));
            stateLabel = Label("", status, new Vector2(19f, 10f), new Vector2(722f, 27f),
                22f, Red, FontStyles.Bold);
            feedbackLabel = Label("", status, new Vector2(19f, 43f), new Vector2(722f, 23f),
                16f, Ink);
            // Preserve the existing callbacks and readouts without displaying debug UI.
            panel.gameObject.SetActive(false);
            instructions.gameObject.SetActive(false);
            status.gameObject.SetActive(false);
            blackRing = BuildRing("Black ink gauge", canvasObject.transform, blackRingSprite, false,
                out blackRingRoot, out blackRingMaterial);
            whiteRing = BuildRing("White ink gauge", canvasObject.transform, whiteRingSprite, true,
                out whiteRingRoot, out whiteRingMaterial);
            UpdateRings(false);
            BuildCountdown(canvasObject.transform);
            BuildWindUI(canvasObject.transform);
            ApplyLayout();
            BuildDeathVignette(canvasObject.transform);
            BuildPolearmWarning(canvasObject.transform);
            Canvas.ForceUpdateCanvases();
        }

        private void BuildDeathVignette(Transform parent)
        {
            const int size = 128;
            deathMask = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Death vignette mask",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (2f * x / (size - 1)) - 1f;
                float dy = (2f * y / (size - 1)) - 1f;
                float edge = dx * dx + dy * dy - dx * dx * dy * dy;
                float alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.48f, 1f, edge));
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255f * alpha));
            }
            deathMask.SetPixels32(pixels);
            deathMask.Apply(false, true);

            var overlay = new GameObject("Death vignette", typeof(RectTransform), typeof(RawImage));
            var rect = (RectTransform)overlay.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            deathVignette = overlay.GetComponent<RawImage>();
            deathVignette.texture = deathMask;
            deathVignette.color = new Color(0.62f, 0.04f, 0.09f, 0.78f);
            deathVignette.raycastTarget = false;
            HideDeathVignette();
        }

        public void FlashDeathVignette()
        {
            if (!deathVignette) return;
            deathVignette.enabled = true;
            deathVignette.CrossFadeAlpha(1f, 0f, true);
            deathVignette.CrossFadeAlpha(0f, 0.6f, true);
        }

        private void BuildPolearmWarning(Transform canvas)
        {
            var go = new GameObject("Polearm approach", typeof(RectTransform), typeof(RawImage));
            var rect = (RectTransform)go.transform;
            rect.SetParent(canvas, false);
            rect.SetAsFirstSibling();
            rect.anchorMin = new Vector2(0.80f, 0f);
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            polearmGlow = go.GetComponent<RawImage>();
            polearmGlow.texture = deathMask;
            // Sample the right-hand falloff of the death effect, across the incoming edge only.
            polearmGlow.uvRect = new Rect(0.74f, 0.47f, 0.26f, 0.06f);
            polearmGlow.raycastTarget = false;

            polearmMark = Label("!", canvas, Vector2.zero, Vector2.zero, 120f, Paper, FontStyles.Bold);
            polearmMark.name = "Incoming polearm";
            var mark = polearmMark.rectTransform;
            mark.pivot = new Vector2(0.5f, 0.5f);
            mark.anchorMin = PolearmSweep.WarningViewport - new Vector2(0.04f, 0.085f);
            mark.anchorMax = PolearmSweep.WarningViewport + new Vector2(0.04f, 0.085f);
            mark.offsetMin = mark.offsetMax = Vector2.zero;
            polearmMark.alignment = TextAlignmentOptions.Center;
            polearmMark.enableAutoSizing = true;
            polearmMark.fontSizeMin = 12f;
            polearmMark.fontSizeMax = 145f;
            polearmMark.outlineColor = new Color32(95, 17, 27, 255);
            polearmMark.outlineWidth = 0.19f;
            ShowPolearmWarning(-1f);
        }

        internal void BlowAwayWarning(float seconds)
        {
            WindUsePresentation.FadeWarning(polearmMark, seconds, 150f);
            WindUsePresentation.FadeWarning(polearmGlow, seconds, 150f);
        }

        internal void ShowPolearmWarning(float elapsed)
        {
            if (!polearmGlow) return;
            bool show = elapsed >= 0f;
            polearmGlow.enabled = polearmMark.enabled = show;
            if (!show) return;
            var world = GetComponent<BlackInkTestController>().endlessWorld;
            bool rising = world && world.RisingSpearWarning;
            Vector2 warning = world ? world.PolearmWarningViewport : PolearmSweep.WarningViewport;
            var markRect = polearmMark.rectTransform;
            markRect.anchorMin = warning - new Vector2(0.04f, 0.085f);
            markRect.anchorMax = warning + new Vector2(0.04f, 0.085f);
            markRect.offsetMin = markRect.offsetMax = Vector2.zero;
            var glowRect = polearmGlow.rectTransform;
            glowRect.anchorMin = rising ? new Vector2(warning.x - 0.07f, 0f) : new Vector2(0.80f, 0f);
            glowRect.anchorMax = rising ? new Vector2(warning.x + 0.07f, 0.24f) : Vector2.one;
            glowRect.offsetMin = glowRect.offsetMax = Vector2.zero;
            polearmGlow.uvRect = rising ? new Rect(0.47f, 0f, 0.06f, 0.26f) : new Rect(0.74f, 0.47f, 0.26f, 0.06f);
            float pulse = 0.5f + 0.5f * Mathf.Cos(2f * Mathf.PI * 1.5f * elapsed);
            var red = deathVignette.color;
            red.a = Mathf.Lerp(0.43f, 0.81f, pulse);
            polearmGlow.color = red;
            polearmMark.alpha = Mathf.SmoothStep(0.04f, 1f, Mathf.InverseLerp(0.16f, 0.67f, pulse));
        }

        public void HideDeathVignette()
        {
            if (!deathVignette) return;
            deathVignette.CrossFadeAlpha(0f, 0f, true);
            deathVignette.enabled = false;
        }

        public void Present(float current, float maximum, float bodyHeight, float thickness, float costPerUnit,
            bool replace, int points, int strokes, string state, string feedback, string inkColor,
            float whiteCurrent = 0f, float whiteMaximum = 250f, float whiteCostPerUnit = 10f, int score = 0)
        {
            if (hudCanvas == null)
                return;

            lastPoints = points;
            lastStrokes = strokes;
            float value = Mathf.Clamp(current, 0f, Mathf.Max(0f, maximum));
            float fraction = maximum > 0f ? Mathf.Clamp01(value / maximum) : 0f;
            SetRemaining(blackRing, blackRingMaterial, fraction);
            float availableLength = costPerUnit > 0f ? value / costPerUnit : 0f;
            inkReadout.text = $"BLACK  {value:0.0} / {Mathf.Max(0f, maximum):0.0}   |   {availableLength:0.00} u available";
            float whiteValue = Mathf.Clamp(whiteCurrent, 0f, Mathf.Max(0f, whiteMaximum));
            float whiteFraction = whiteMaximum > 0f ? Mathf.Clamp01(whiteValue / whiteMaximum) : 0f;
            SetRemaining(whiteRing, whiteRingMaterial, whiteFraction);
            float whiteAvailableLength = whiteCostPerUnit > 0f ? whiteValue / whiteCostPerUnit : 0f;
            whiteInkReadout.text = $"WHITE  {whiteValue:0.0} / {Mathf.Max(0f, whiteMaximum):0.0}   |   {whiteAvailableLength:0.00} u available";
            inkColorLabel.text = inkColor;
            UpdateRings(string.Equals(inkColor, "WHITE", StringComparison.OrdinalIgnoreCase));
            measurements.text = $"BODY  {bodyHeight:0.000} u     |     THICKNESS  {thickness:0.000} u\n" +
                                $"COST  {costPerUnit:0.0} / u     |     PREVIOUS  {(replace ? "REPLACE" : "KEEP")}\n" +
                                $"POINTS  {points}     |     STROKES  {strokes}";
            ShowSpriteScore(score);
            stateLabel.text = state ?? string.Empty;
            feedbackLabel.text = feedback ?? string.Empty;
        }

        /// <summary>Extra runner metrics, using measured current Game view pixels.</summary>
        public void PresentRunner(float distance, float bodyPx, float inkPx, int platforms, int obstacles)
        {
            if (hudCanvas == null || measurements == null)
                return;

            measurements.text = $"BODY  {bodyPx:0.#} px     |     INK  {inkPx:0.#} px  (screen pixels)\n" +
                                $"DISTANCE  {Mathf.Max(0f, distance):0.0} u     |     PLATFORMS  {platforms}     |     DECOR  {obstacles}\n" +
                                $"POINTS  {lastPoints}     |     STROKES  {lastStrokes}";
        }

        /// <summary>Uses actual scaled uGUI geometry, including panel backgrounds and buttons.</summary>
        public bool IsScreenPointOverUI(Vector2 screenPoint)
        {
            if (hudCanvas == null || !hudCanvas.isActiveAndEnabled)
                return false;
            if (EventSystem.current != null && raycaster != null)
            {
                raycastResults.Clear();
                var pointer = new PointerEventData(EventSystem.current) { position = screenPoint };
                raycaster.Raycast(pointer, raycastResults);
                return raycastResults.Count > 0;
            }

            // Also works immediately during scene setup, before EventSystem's first Update.
            foreach (var rect in blockingRects)
                if (rect != null && rect.gameObject.activeInHierarchy &&
                    RectTransformUtility.RectangleContainsScreenPoint(rect, screenPoint, null))
                    return true;
            return false;
        }

        private Image CreateScoreImage(string name, Sprite sprite)
        {
            var rect = Rect(name, scoreRoot, Vector2.zero, Vector2.one);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            scoreImages.Add(image);
            SizeScoreImage(image);
            return image;
        }

        private void SizeScoreImage(Image image)
        {
            float aspect = image.sprite ? image.sprite.rect.width / image.sprite.rect.height : 0.7f;
            if (digitImages.Contains(image))
            {
                aspect = 0f;
                foreach (var digit in scoreDigitSprites)
                    if (digit) aspect = Mathf.Max(aspect, digit.rect.width / digit.rect.height);
                if (aspect <= 0f) aspect = 0.7f;
            }
            image.rectTransform.sizeDelta = new Vector2(scoreSize.y * aspect, scoreSize.y);
        }

        private void ShowSpriteScore(int score)
        {
            score = Mathf.Clamp(score, 0, 999999);
            if (displayedScore == score) return;
            displayedScore = score;
            string rawDigits = score.ToString(System.Globalization.CultureInfo.InvariantCulture);
            string digits = rawDigits.PadLeft(6, '0');
            for (int i = 0; i < digitImages.Count; i++)
            {
                var image = digitImages[i];
                // Keep all six slots in the layout, including invisible leading places.
                image.gameObject.SetActive(true);
                image.enabled = i >= 6 - rawDigits.Length;
                int number = digits[i] - '0';
                image.sprite = number < scoreDigitSprites.Length ? scoreDigitSprites[number] : null;
            }
            LayoutScoreSprites();
        }

        private void BuildCountdown(Transform canvas)
        {
            countdownRoot = Rect("Start countdown", canvas, Vector2.zero, countdownSize, new Vector2(0.5f, 0.5f));
            var imageRect = Rect("Countdown animation", countdownRoot, Vector2.zero, Vector2.zero);
            imageRect.pivot = new Vector2(0.5f, 0.5f);
            imageRect.anchorMin = Vector2.zero;
            imageRect.anchorMax = Vector2.one;
            imageRect.offsetMin = imageRect.offsetMax = Vector2.zero;
            countdownImage = imageRect.gameObject.AddComponent<Image>();
            countdownImage.preserveAspect = true;
            countdownImage.raycastTarget = false;
            countdownFallback = Label("3", countdownRoot, Vector2.zero, countdownSize, 100f, Paper, FontStyles.Bold);
            var textRect = countdownFallback.rectTransform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = textRect.offsetMax = Vector2.zero;
            countdownFallback.alignment = TextAlignmentOptions.Center;
            countdownFallback.outlineColor = new Color32(30, 25, 25, 255);
            countdownFallback.outlineWidth = 0.15f;
            countdownRoot.gameObject.SetActive(false);
        }

        public void ShowCountdown(bool preparing, float remaining, float total)
        {
            if (!countdownRoot) return;
            countdownRoot.gameObject.SetActive(preparing && total > 0f);
            if (!preparing || total <= 0f)
            {
                lastCountdownStage = -1;
                return;
            }
            countdownRoot.sizeDelta = countdownSize;
            countdownRoot.anchoredPosition = countdownPosition;
            float phase = Mathf.Clamp((total - remaining) * 4f / total, 0f, 3.99999f);
            int stage = Mathf.FloorToInt(phase);
            if (stage != lastCountdownStage)
            {
                lastCountdownStage = stage;
                PlayCountdownSound(stage < 3 ? countdownBeepSound : countdownStartSound);
            }
            float phaseProgress = phase - stage;
            float growth = Mathf.SmoothStep(0f, 1f, phaseProgress);
            countdownRoot.localScale = Vector3.one * Mathf.Lerp(countdownStartScale, countdownEndScale, growth);
            float alpha = stage == 3 ? 1f - Mathf.InverseLerp(0.8f, 1f, phaseProgress) : 1f;
            countdownImage.color = new Color(1f, 1f, 1f, alpha);
            countdownFallback.alpha = alpha;
            Sprite[] frames = stage == 0 ? countdownThreeFrames : stage == 1 ? countdownTwoFrames :
                stage == 2 ? countdownOneFrames : countdownStartFrames;
            bool hasFrames = frames != null && frames.Length > 0;
            Sprite sprite = hasFrames ? frames[Mathf.Min(frames.Length - 1,
                Mathf.FloorToInt((phase - stage) * frames.Length))] : null;
            countdownImage.enabled = sprite;
            countdownImage.sprite = sprite;
            countdownFallback.enabled = !sprite;
            countdownFallback.text = stage < 3 ? (3 - stage).ToString() : "시작!";
        }

        private void PlayCountdownSound(AudioClip clip)
        {
            if (!clip) return;
            if (!countdownAudioSource)
            {
                countdownAudioSource = gameObject.AddComponent<AudioSource>();
                countdownAudioSource.spatialBlend = 0f;
                countdownAudioSource.playOnAwake = false;
                countdownAudioSource.loop = false;
            }
            countdownAudioSource.PlayOneShot(clip);
        }

        private void BuildWindUI(Transform canvas)
        {
            windRoot = Rect("Wind inventory", canvas, Vector2.zero, windUISize, new Vector2(1f, 0f));
            windDigits.Clear();
            windIcon = Rect("Wind icon", windRoot, Vector2.zero, Vector2.one).gameObject.AddComponent<Image>();
            windIcon.sprite = windIconSprite;
            windIcon.preserveAspect = true;
            windIcon.raycastTarget = false;
            for (int i = 0; i < 2; i++)
            {
                var digit = Rect("Wind count " + i, windRoot, Vector2.zero, Vector2.one).gameObject.AddComponent<Image>();
                digit.preserveAspect = true;
                digit.raycastTarget = false;
                windDigits.Add(digit);
            }
            displayedWind = -1;
            PresentWind(0);
        }

        public void PresentWind(int count)
        {
            if (!windRoot) return;
            count = Mathf.Clamp(count, 0, 99);
            if (displayedWind == count) return;
            displayedWind = count;
            string digits = count.ToString("D2", System.Globalization.CultureInfo.InvariantCulture);
            for (int i = 0; i < 2; i++)
            {
                int number = digits[i] - '0';
                windDigits[i].sprite = number < scoreDigitSprites.Length ? scoreDigitSprites[number] : null;
                windDigits[i].enabled = i != 0 || count >= 10;
            }
            LayoutWindUI();
        }

        private void LayoutWindUI()
        {
            if (!windRoot) return;
            windRoot.anchoredPosition = windUIPosition;
            windRoot.sizeDelta = windUISize;
            var icon = windIcon.rectTransform;
            icon.anchorMin = icon.anchorMax = icon.pivot = new Vector2(0f, 0.5f);
            icon.anchoredPosition = Vector2.zero;
            icon.sizeDelta = Vector2.one * windIconSize;
            float aspect = 0.7f;
            foreach (var sprite in scoreDigitSprites) if (sprite) aspect = Mathf.Max(aspect, sprite.rect.width / sprite.rect.height);
            float width = windDigitHeight * aspect;
            int first = displayedWind >= 10 ? 0 : 1;
            int places = 2 - first;
            float contentWidth = windIconSize + 14f + places * width + (places - 1) * 6f;
            float start = (windUISize.x - contentWidth) * 0.5f;
            icon.anchoredPosition = new Vector2(start, 0f);
            for (int i = 0; i < windDigits.Count; i++)
            {
                var rect = windDigits[i].rectTransform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 0.5f);
                rect.anchoredPosition = new Vector2(start + windIconSize + 14f + (i - first) * (width + 6f), 0f);
                rect.sizeDelta = new Vector2(width, windDigitHeight);
            }
        }
        private void LayoutScoreSprites()
        {
            if (!scoreRoot || scoreImages.Count == 0) return;
            float total = scoreSpriteSpacing * (scoreImages.Count - 1);
            foreach (var image in scoreImages)
            {
                SizeScoreImage(image);
                total += image.rectTransform.sizeDelta.x;
            }
            // Fit the full six-digit maximum inside the right-anchored score box.
            // Disabled leading digits still have a permanent place; no layout group can drop them.
            float scale = Mathf.Min(1f, scoreSize.x / Mathf.Max(1f, total));
            float height = scoreSize.y * scale;
            float x = scoreSize.x - total * scale;
            foreach (var image in scoreImages)
            {
                var rect = image.rectTransform;
                float width = rect.sizeDelta.x * scale;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
                rect.sizeDelta = new Vector2(width, height);
                rect.anchoredPosition = new Vector2(x, -(scoreSize.y - height) * 0.5f);
                x += width + scoreSpriteSpacing * scale;
            }
        }

        private void ApplyLayout()
        {
            if (!scoreRoot) return;
            UpdateRings(selectedWhite);
            scoreRoot.anchoredPosition = scorePosition;
            scoreRoot.sizeDelta = scoreSize;
            LayoutWindUI();
            LayoutScoreSprites();
        }

        private static void SetRemaining(Image fill, Material ink, float amount)
        {
            if (fill.fillAmount == amount) return;
            fill.fillAmount = amount;
            if (ink) ink.SetFloat(InkFraction, fill.fillAmount);
        }

        private Image BuildRing(string name, Transform canvas, Sprite sprite, bool white,
            out RectTransform root, out Material ink)
        {
            root = Rect(name, canvas, Vector2.zero, Vector2.one, Vector2.zero);
            root.pivot = new Vector2(0.5f, 0.5f);
            CreateRingImage("Empty ring", root, sprite, white ? 0.15f : 0.42f);
            var fill = CreateRingImage("Remaining ink", root, sprite, 1f);

            // Radial360 is the meter. The shader just feathers its two cut edges.
            ink = null;
            if (gaugeShader && gaugeShader.isSupported && sprite)
            {
                var uv = UnityEngine.Sprites.DataUtility.GetOuterUV(sprite);
                ink = new Material(gaugeShader) { name = name + " tip" };
                ink.SetFloat("_SourceMode", 3f);
                ink.SetVector("_StrokeRect", new Vector4((uv.x + uv.z) * 0.5f, (uv.y + uv.w) * 0.5f,
                    2f / (uv.z - uv.x), 2f / (uv.w - uv.y)));
                fill.material = ink;
                fill.color = white ? new Color32(250, 238, 222, 255) : new Color32(36, 22, 28, 255);
            }

            // A soft contact edge keeps a thin stroke visible over the stone floor.
            var outline = fill.gameObject.AddComponent<Outline>();
            outline.effectColor = white ? new Color(0.14f, 0.09f, 0.11f, 0.45f)
                                        : new Color(0.76f, 0.71f, 0.67f, 0.24f);
            outline.effectDistance = Vector2.one * 0.95f;
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Radial360;
            fill.fillOrigin = (int)Image.Origin360.Bottom;
            // Remaining ink occupies the clockwise arc; depletion opens counterclockwise from 6 o'clock.
            fill.fillClockwise = true;
            fill.fillAmount = 1f;
            return fill;
        }

        private static Image CreateRingImage(string name, RectTransform parent, Sprite sprite, float alpha)
        {
            var rect = Rect(name, parent, Vector2.zero, Vector2.zero);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = new Color(1f, 1f, 1f, alpha);
            image.raycastTarget = false;
            return image;
        }

        private void UpdateRings(bool white)
        {
            selectedWhite = white;
            if (!blackRing || !whiteRing) return;
            var main = white ? whiteRingRoot : blackRingRoot;
            var standby = white ? blackRingRoot : whiteRingRoot;
            main.anchoredPosition = mainRingPosition;
            standby.anchoredPosition = standbyRingPosition;
            main.sizeDelta = Vector2.one * mainRingSize;
            standby.sizeDelta = Vector2.one * standbyRingSize;
            // Keep the two gauges in front without rebuilding the canvas every frame.
            int last = main.parent.childCount - 1;
            if (main.GetSiblingIndex() != last || standby.GetSiblingIndex() != last - 1)
            {
                standby.SetAsLastSibling();
                main.SetAsLastSibling();
            }
        }

        private static float GaugeHeight(Image image, float width)
        {
            return image && image.sprite ? width * image.sprite.rect.height / image.sprite.rect.width : width / 10f;
        }

        private void OnValidate() => ApplyLayout();

        private static void SourcePart(string name, Transform parent, Texture2D source, Rect pixelsFromTop,
            Vector2 position, Vector2 size, Material material)
        {
            var rect = Rect(name, parent, position, size);
            var raw = rect.gameObject.AddComponent<RawImage>();
            raw.texture = source;
            raw.material = material;
            raw.uvRect = new Rect(pixelsFromTop.x / source.width,
                1f - (pixelsFromTop.y + pixelsFromTop.height) / source.height,
                pixelsFromTop.width / source.width, pixelsFromTop.height / source.height);
            raw.raycastTarget = false;
        }

        private static Texture2D CreateInkTexture(bool white)
        {
            const int width = 512;
            const int height = 32;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = (white ? "WhiteInk" : "BlackInk") + " Gauge Grain (runtime)",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                // Opaque pigment with horizontal grain; only the mask changes width.
                uint hash = (uint)(x * 374761393u + y * 668265263u);
                hash = (hash ^ (hash >> 13)) * 1274126177u;
                byte shade = (byte)(7 + ((hash >> 25) & 7) + (y % 5 == 0 ? 4 : 0));
                pixels[y * width + x] = white ?
                    new Color32((byte)(255 - shade), (byte)(254 - shade), (byte)(255 - shade), 255) :
                    new Color32(shade, (byte)(shade + 1), shade, 255);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private RectTransform Panel(string name, Transform parent, Vector2 position, Vector2 size,
            Vector2? anchor = null)
        {
            var rect = Rect(name, parent, position, size, anchor);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = Paper;
            image.raycastTarget = true;
            var outline = rect.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.39f, 0.27f, 0.21f, 0.22f);
            outline.effectDistance = new Vector2(1f, -1f);
            blockingRects.Add(rect);
            return rect;
        }

        private static TextMeshProUGUI Label(string value, Transform parent, Vector2 position, Vector2 size,
            float fontSize, Color color, FontStyles style = FontStyles.Normal)
        {
            var rect = Rect(value.Length > 0 ? value.Split('\n')[0] : "Readout", parent, position, size);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = TMP_Settings.defaultFontAsset;
            text.text = value;
            text.fontSize = fontSize;
            text.color = color;
            text.fontStyle = style;
            text.alignment = TextAlignmentOptions.TopLeft;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.raycastTarget = false;
            text.margin = Vector4.zero;
            return text;
        }

        private TextMeshProUGUI Button(string caption, Transform parent, Vector2 position, Action callback, float width = 128f)
        {
            var rect = Rect(caption + " button", parent, position, new Vector2(width, 30f));
            var image = rect.gameObject.AddComponent<Image>();
            image.color = Red;
            var button = rect.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.25f, 1.10f, 1.06f, 1f);
            colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            button.colors = colors;
            button.onClick.AddListener(() => callback());
            var text = Label(caption, rect, new Vector2(0f, 1f), new Vector2(width, 28f), 17f, Paper,
                FontStyles.Bold);
            text.alignment = TextAlignmentOptions.Center;
            blockingRects.Add(rect);
            return text;
        }

        private static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size,
            Vector2? anchor = null)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            var point = anchor ?? new Vector2(0f, 1f);
            rect.anchorMin = point;
            rect.anchorMax = point;
            rect.pivot = point;
            rect.sizeDelta = size;
            rect.anchoredPosition = new Vector2(position.x, -position.y);
            return rect;
        }

        private void EnsureEventSystem()
        {
            var eventSystem = EventSystem.current;
            if (eventSystem == null)
                eventSystem = FindFirstObjectByType<EventSystem>();
            if (eventSystem == null)
            {
                ownedEventSystem = new GameObject("BlackInkPrototype EventSystem", typeof(EventSystem),
                    typeof(InputSystemUIInputModule));
                ownedEventSystem.transform.SetParent(transform, false);
                eventSystem = ownedEventSystem.GetComponent<EventSystem>();
            }
            var module = eventSystem.GetComponent<InputSystemUIInputModule>();
            if (module == null)
                module = eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
            module.enabled = true;
            foreach (var other in eventSystem.GetComponents<BaseInputModule>())
                if (other != module)
                    other.enabled = false;
            if (module.actionsAsset == null)
                module.AssignDefaultActions();
        }

        private void ClearVisuals()
        {
            if (hudCanvas != null)
            {
                hudCanvas.gameObject.SetActive(false);
                Release(hudCanvas.gameObject);
            }
            hudCanvas = null;
            raycaster = null;
            blockingRects.Clear();
            blackRingRoot = whiteRingRoot = scoreRoot = null;
            deathVignette = null;
            polearmGlow = null;
            polearmMark = null;
            Release(deathMask);
            deathMask = null;
            Release(fillTexture);
            Release(whiteFillTexture);
            Release(blackRingMaterial);
            Release(whiteRingMaterial);
            fillTexture = null;
            whiteFillTexture = null;
            blackRingMaterial = null;
            whiteRingMaterial = null;
        }

        private static void Release(UnityEngine.Object value)
        {
            if (value == null)
                return;
            if (Application.isPlaying)
                Destroy(value);
            else
                DestroyImmediate(value);
        }

        private void OnDestroy()
        {
            ClearVisuals();
            if (ownedEventSystem != null)
                Release(ownedEventSystem);
        }
    }
}
