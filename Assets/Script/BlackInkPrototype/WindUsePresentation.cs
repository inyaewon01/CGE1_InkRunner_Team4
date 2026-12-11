using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
namespace InkRunner.BlackInkPrototype
{
    // Visuals only: no gameplay colliders, particles, shaders or time-scale changes.
    public sealed class WindUsePresentation : MonoBehaviour
    {
        private Camera view;
        private float elapsed, duration, drift, opacity;
        private bool fading;
        private readonly List<SpriteRenderer> sprites = new List<SpriteRenderer>();
        private readonly List<Color> colors = new List<Color>();
        private CanvasGroup uiFade;
        private Vector3 origin;
        private RectTransform uiRect;
        private Vector2 uiOrigin;
        private RawImage[] lanes;
        private RectTransform[] laneRects;
        private AudioSource audioSource;
        private float frameRate;

        internal static void Play(Transform parent, Camera camera, Texture2D atlas, AudioClip sound,
            float seconds, float framesPerSecond, float travel, float alpha)
        {
            var go = new GameObject("Wind use presentation");
            go.transform.SetParent(parent, false);
            var effect = go.AddComponent<WindUsePresentation>();
            effect.view = camera;
            effect.duration = Mathf.Max(0.05f, seconds);
            effect.frameRate = Mathf.Max(1f, framesPerSecond);
            effect.drift = travel;
            effect.opacity = Mathf.Clamp01(alpha);
            if (atlas)
            {
                var canvasObject = new GameObject("Wind screen sweep", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
                canvasObject.transform.SetParent(go.transform, false);
                var canvas = canvasObject.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 90;
                var scaler = canvasObject.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
                effect.lanes = new RawImage[3];
                effect.laneRects = new RectTransform[3];
                for (int i = 0; i < 3; i++)
                {
                    var lane = new GameObject("Wind lane " + i, typeof(RectTransform), typeof(RawImage));
                    lane.transform.SetParent(canvasObject.transform, false);
                    var rect = lane.GetComponent<RectTransform>();
                    rect.anchorMin = rect.anchorMax = new Vector2(0.5f, (i + 0.5f) / 3f);
                    rect.pivot = new Vector2(0.5f, 0.5f);
                    rect.sizeDelta = new Vector2(2100f, 2100f * (atlas.height / 5f) / (atlas.width / 6f));
                    var image = lane.GetComponent<RawImage>();
                    image.texture = atlas;
                    image.raycastTarget = false;
                    image.color = new Color(1f, 1f, 1f, 0f);
                    effect.lanes[i] = image;
                    effect.laneRects[i] = rect;
                }
            }
            if (sound)
            {
                effect.audioSource = go.AddComponent<AudioSource>();
                effect.audioSource.spatialBlend = 0f;
                effect.audioSource.playOnAwake = false;
                effect.audioSource.loop = false;
                effect.audioSource.clip = sound;
                effect.audioSource.Play();
            }
        }

        internal static void FadeObstacle(GameObject source, Transform parent, float seconds, float worldTravel)
        {
            if (!source || !source.activeInHierarchy) return;
            var go = new GameObject("Wind obstacle fade (visual only)");
            go.transform.SetParent(parent, true);
            go.transform.position = source.transform.position;
            var effect = go.AddComponent<WindUsePresentation>();
            effect.fading = true;
            effect.duration = Mathf.Max(0.01f, seconds);
            effect.drift = worldTravel;
            effect.origin = go.transform.position;
            foreach (var original in source.GetComponentsInChildren<SpriteRenderer>())
            {
                if (!original.enabled || !original.sprite) continue;
                var copy = new GameObject(original.name + " fade").AddComponent<SpriteRenderer>();
                copy.transform.SetParent(go.transform, false);
                copy.transform.SetPositionAndRotation(original.transform.position, original.transform.rotation);
                copy.transform.localScale = original.transform.lossyScale;
                copy.sprite = original.sprite;
                copy.sharedMaterial = original.sharedMaterial;
                copy.sortingLayerID = original.sortingLayerID;
                copy.sortingOrder = original.sortingOrder;
                copy.flipX = original.flipX; copy.flipY = original.flipY;
                copy.color = original.color;
                var properties = new MaterialPropertyBlock();
                original.GetPropertyBlock(properties); copy.SetPropertyBlock(properties);
                effect.sprites.Add(copy); effect.colors.Add(copy.color);
            }
        }

        internal static void FadeWarning(Graphic original, float seconds, float pixelTravel)
        {
            if (!original || !original.enabled || !original.gameObject.activeInHierarchy) return;
            var clone = Instantiate(original.gameObject, original.transform.parent, false);
            clone.name = "Wind warning fade (visual only)";
            var graphic = clone.GetComponent<Graphic>();
            graphic.raycastTarget = false;
            graphic.CrossFadeAlpha(1f, 0f, true);
            var effect = clone.AddComponent<WindUsePresentation>();
            effect.fading = true;
            effect.duration = Mathf.Max(0.01f, seconds);
            effect.drift = pixelTravel;
            effect.uiFade = clone.AddComponent<CanvasGroup>();
            effect.uiFade.blocksRaycasts = false;
            effect.uiFade.interactable = false;
            effect.uiRect = (RectTransform)clone.transform;
            effect.uiOrigin = effect.uiRect.anchoredPosition;
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            if (fading)
            {
                if (uiFade)
                {
                    uiFade.alpha = 1f - t;
                    uiRect.anchoredPosition = uiOrigin + Vector2.right * (drift * t);
                }
                else
                {
                    transform.position = origin + Vector3.right * (drift * t);
                    for (int i = 0; i < sprites.Count; i++)
                    {
                        Color color = colors[i]; color.a *= 1f - t; sprites[i].color = color;
                    }
                }
                if (t >= 1f) Destroy(gameObject);
                return;
            }
            if (lanes != null)
            {
                // 6 x 5 atlas: 26 authored frames; the remaining four cells are blank.
                int frame = Mathf.Min(25, Mathf.FloorToInt(elapsed * frameRate));
                var uv = new Rect((frame % 6) / 6f, 1f - (frame / 6 + 1) / 5f, 1f / 6f, 1f / 5f);
                for (int i = 0; i < lanes.Length; i++)
                {
                    float p = Mathf.Clamp01((t - i * 0.035f) / 0.93f);
                    laneRects[i].anchoredPosition = Vector2.right * Mathf.Lerp(-drift * 0.5f, drift * 0.5f, p);
                    lanes[i].uvRect = uv;
                    lanes[i].color = new Color(1f, 1f, 1f, opacity * Mathf.Sin(Mathf.PI * p));
                    lanes[i].enabled = t < 1f;
                }
            }
            if (audioSource && elapsed >= 1.3f) audioSource.Stop();
            if (elapsed >= Mathf.Max(duration, 1.3f)) Destroy(gameObject);
        }
    }
}
