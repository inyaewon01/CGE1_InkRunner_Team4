using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Scenes = UnityEngine.SceneManagement.SceneManager;

namespace InkRunner
{
    public sealed class InkSceneTransition : MonoBehaviour
    {
        private enum Phase { Idle, Capture, Reveal, Cover, StageCover, StageHold, StageReveal }
        private const float RevealSeconds = 1.15f;
        private static InkSceneTransition instance;
        internal static bool IsTransitionActive => instance && instance.phase != Phase.Idle;
        private Canvas overlay;
        private RawImage sheet;
        private Material ink;
        private RenderTexture impression;
        private Material stageBrush;
        private string stageDestination;
        private Phase phase;
        private int captureAfter;
        private double began;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            if (instance) return;
            var host = new GameObject("Ink scene transition", typeof(RectTransform), typeof(Canvas));
            DontDestroyOnLoad(host);
            instance = host.AddComponent<InkSceneTransition>();
        }

        private void Awake()
        {
            overlay = GetComponent<Canvas>();
            overlay.renderMode = RenderMode.ScreenSpaceOverlay;
            overlay.overrideSorting = true;
            overlay.sortingOrder = 30000;
            var panel = new GameObject("Paper and ink", typeof(RectTransform), typeof(RawImage));
            panel.transform.SetParent(transform, false);
            sheet = panel.GetComponent<RawImage>();
            sheet.raycastTarget = false;
            var rect = sheet.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            ink = new Material(Resources.Load<Shader>("InkSceneWipe")) { name = "Scene wash (runtime)" };
            sheet.material = ink;
            overlay.enabled = false;
        }

        private void OnEnable()
        {
            instance = this;
            Scenes.sceneLoaded += OnSceneLoaded;
        }

        private void OnDisable()
        {
            Scenes.sceneLoaded -= OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // The guide is an additive popup over the title.
            if (mode != LoadSceneMode.Single) return;
            sheet.uvRect = new Rect(0f, 0f, 1f, 1f);
            if (phase == Phase.StageHold && scene.name == stageDestination)
            {
                phase = Phase.StageReveal;
                began = Time.unscaledTimeAsDouble;
                return;
            }
            if (scene.name != "Ingame")
            {
                Clear();
                return;
            }
            bool fromInk = phase == Phase.Cover;
            sheet.material = ink;
            ReleaseImpression();
            ink.SetFloat("_Cover", 0);
            ink.SetFloat("_FromInk", fromInk ? 1 : 0);
            ink.SetFloat("_Progress", 0);
            overlay.enabled = true;
            phase = Phase.Capture;
            // Present the fully covered destination for one frame, including its Start-created HUD.
            captureAfter = Time.frameCount + 1;
        }

        internal static void LoadWithBrushes(string destination)
        {
            if (!instance) Install();
            instance.BeginStageCover(destination);
        }

        private void BeginStageCover(string destination)
        {
            if (!stageBrush)
                stageBrush = new Material(Resources.Load<Shader>("StageBrushWipe"));
            ReleaseImpression();
            stageDestination = destination;
            stageBrush.SetFloat("_Seed", (float)(Time.realtimeSinceStartupAsDouble % 47.0));
            stageBrush.SetFloat("_Progress", 0f);
            // Mirror only the incoming ink. Restore normal UVs while the scene is fully covered.
            sheet.uvRect = new Rect(1f, 0f, -1f, 1f);
            sheet.material = stageBrush;
            overlay.enabled = true;
            began = Time.unscaledTimeAsDouble;
            phase = Phase.StageCover;
        }

        private IEnumerator LoadCoveredStage(string destination)
        {
            // Keep one fully painted frame on screen before requesting the new scene.
            yield return null;
            if (phase == Phase.StageHold && stageDestination == destination)
                Scenes.LoadSceneAsync(destination);
        }

        private void LateUpdate()
        {
            if (phase == Phase.StageCover || phase == Phase.StageReveal)
            {
                bool covering = phase == Phase.StageCover;
                float progress = Mathf.Clamp01((float)((Time.unscaledTimeAsDouble - began) / (covering ? 0.94 : 0.74)));
                stageBrush.SetFloat("_Progress", covering ? progress : 1f - progress);
                if (progress >= 1f)
                {
                    if (covering)
                    {
                        phase = Phase.StageHold;
                        StartCoroutine(LoadCoveredStage(stageDestination));
                    }
                    else Clear();
                }
                return;
            }
            if (phase == Phase.Capture && Time.frameCount >= captureAfter)
            {
                CaptureScene();
                began = Time.unscaledTimeAsDouble;
                phase = Phase.Reveal;
            }
            if (phase != Phase.Reveal) return;
            float t = (float)((Time.unscaledTimeAsDouble - began) / RevealSeconds);
            ink.SetFloat("_Progress", Mathf.Clamp01(t));
            if (t >= 1f) Clear();
        }

        private void CaptureScene()
        {
            Camera camera = Camera.main;
            if (!camera) return;
            float scale = Mathf.Min(1f, 1600f / Mathf.Max(Screen.width, Screen.height));
            impression = RenderTexture.GetTemporary(Mathf.Max(1, Mathf.RoundToInt(Screen.width * scale)),
                Mathf.Max(1, Mathf.RoundToInt(Screen.height * scale)), 24, RenderTextureFormat.ARGB32);
            impression.wrapMode = TextureWrapMode.Clamp;
            impression.filterMode = FilterMode.Bilinear;
            var request = new RenderPipeline.StandardRequest { destination = impression };
            if (!RenderPipeline.SupportsRenderRequest(camera, request)) { ReleaseImpression(); return; }

            // Include overlay artwork and typography in the impression. Restore canvas settings
            // before the regular camera and UI render this frame.
            var canvases = new List<(Canvas canvas, Camera camera, float distance)>();
            try
            {
                foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                {
                    if (canvas == overlay || !canvas.isRootCanvas || !canvas.isActiveAndEnabled ||
                        canvas.renderMode != RenderMode.ScreenSpaceOverlay || canvas.targetDisplay != camera.targetDisplay) continue;
                    canvases.Add((canvas, canvas.worldCamera, canvas.planeDistance));
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = camera;
                    canvas.planeDistance = camera.nearClipPlane + 0.1f;
                }
                Canvas.ForceUpdateCanvases();
                RenderPipeline.SubmitRenderRequest(camera, request);
                sheet.texture = impression;
            }
            catch (System.Exception error)
            {
                Debug.LogWarning("Could not capture the scene for the ink reveal: " + error.Message, this);
                ReleaseImpression();
            }
            finally
            {
                foreach (var entry in canvases)
                {
                    if (!entry.canvas) continue;
                    entry.canvas.planeDistance = entry.distance;
                    entry.canvas.worldCamera = entry.camera;
                    entry.canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                }
                overlay.enabled = false;
                overlay.enabled = true;
                Canvas.ForceUpdateCanvases();
            }
        }

        internal static IEnumerator CoverGameOver()
        {
            double started = Time.realtimeSinceStartupAsDouble;
            yield return new WaitForSecondsRealtime(0.82f);
            if (instance)
            {
                instance.ReleaseImpression();
                instance.phase = Phase.Cover;
                instance.ink.SetFloat("_Cover", 1);
                instance.ink.SetFloat("_Progress", 0);
                instance.overlay.enabled = true;
                double flowStart = Time.unscaledTimeAsDouble;
                float t;
                do
                {
                    t = Mathf.Clamp01((float)((Time.unscaledTimeAsDouble - flowStart) / 0.96));
                    instance.ink.SetFloat("_Progress", t);
                    yield return null;
                } while (t < 1f && instance && instance.phase == Phase.Cover);
            }
            // Preserve the existing two-second death animation and sound window.
            while (Time.realtimeSinceStartupAsDouble - started < 2.0) yield return null;
        }

        internal static void CancelCover()
        {
            if (instance && instance.phase == Phase.Cover) instance.Clear();
        }

        private void ReleaseImpression()
        {
            sheet.texture = null;
            if (!impression) return;
            RenderTexture.ReleaseTemporary(impression);
            impression = null;
        }

        private void Clear()
        {
            phase = Phase.Idle;
            stageDestination = null;
            sheet.material = ink;
            overlay.enabled = false;
            ReleaseImpression();
        }

        private void OnDestroy()
        {
            Scenes.sceneLoaded -= OnSceneLoaded;
            if (sheet) ReleaseImpression();
            if (ink) Destroy(ink);
            if (stageBrush) Destroy(stageBrush);
            if (instance == this) instance = null;
        }
    }
}
