using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>One native LineRenderer and one brush atlas. All inputs use world XY.</summary>
[DisallowMultipleComponent, RequireComponent(typeof(LineRenderer))]
public sealed class InkLineStroke : MonoBehaviour
{
    [SerializeField, Min(0.03f)] private float inkWidth = 0.27f;
    [SerializeField, Min(0.01f)] private float sampleSpacing = 0.07f;
    [SerializeField] private Material inkMaterial = null;
    [Header("Ink bleed")]
    [Tooltip("Maximum spread on either side, as a fraction of the brush texture height.")]
    [SerializeField, Range(0f, 0.16f)] private float bleedSpread = 0.085f;
    [SerializeField, Range(0f, 1f)] private float bleedOpacity = 0.32f;
    [Tooltip("Seconds for freshly deposited ink to settle.")]
    [SerializeField, Min(0.05f)] private float bleedDuration = 0.42f;

    private static readonly int Bleed = Shader.PropertyToID("_InkBleed");
    private static readonly int RecentTips = Shader.PropertyToID("_InkTipHistory0");
    private static readonly int OlderTips = Shader.PropertyToID("_InkTipHistory1");
    // Each sample is (seconds since Begin, distance along the rendered line).
    private readonly List<Vector2> tipHistory = new List<Vector2>(64);
    private double beganAt;
    private float lastMotionAt, tipLength;
    private bool settling;
    private static readonly int Layout = Shader.PropertyToID("_BrushLayout");
    private static readonly int Variants = Shader.PropertyToID("_BrushVariants");
    private LineRenderer line;
    private InkRunner.BlackInkPrototype.InkStrokeGeometry surfaceStroke;
    private Renderer surfaceRenderer;
    private MaterialPropertyBlock surfaceProperties;
    private static readonly int SurfaceWidth = Shader.PropertyToID("_BrushSurfaceWidth");
    private MaterialPropertyBlock properties;
    private Vector2 origin, anchor, cursor, firstDirection;
    private int anchorCount;
    private float anchoredLength;
    private bool drawing, pressOnly;
    private uint seed;
    private int tail = -1, body = -1, head = -1;

    /// <summary>Use indices 0..2, 0..5, 0..2 respectively. -1 chooses automatically.</summary>
    public void SetVariants(int tailIndex, int bodyIndex, int headIndex)
    {
        tail = Mathf.Clamp(tailIndex, -1, 2);
        body = Mathf.Clamp(bodyIndex, -1, 5);
        head = Mathf.Clamp(headIndex, -1, 2);
        if (line) ApplyVariants();
    }

    /// <summary>Place an ink mark at the click and start accepting positions.</summary>
    public void Begin(Vector2 start)
    {
        line = GetComponent<LineRenderer>();
        properties ??= new MaterialPropertyBlock();
        surfaceStroke = null;
        surfaceRenderer = null;
        properties.SetFloat(SurfaceWidth, 0f);
        line.sharedMaterial = inkMaterial;
        line.useWorldSpace = false;
        line.alignment = LineAlignment.TransformZ;
        line.textureMode = LineTextureMode.Tile;
        line.textureScale = Vector2.one;
        line.numCornerVertices = 3;
        line.numCapVertices = 0;
        line.loop = false;
        line.widthCurve = AnimationCurve.Constant(0f, 1f, 1f);
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.sortingOrder = 5;
        line.enabled = true;
        drawing = true;
        beganAt = Time.unscaledTimeAsDouble;
        tipHistory.Clear();
        origin = anchor = cursor = ToLocal(start);
        firstDirection = Vector2.right;
        anchoredLength = 0;
        anchorCount = 1;
        line.positionCount = 2;
        line.SetPosition(1, cursor);
        if (!pressOnly) seed = unchecked((seed + (uint)GetInstanceID() + 17u) * 1664525u + 1013904223u);
        pressOnly = false;
        ApplyVariants();
        UpdateLayout(0);
    }

    public void BeginPress(Vector2 position, float width)
    {
        inkWidth = Mathf.Max(0.001f, width);
        Begin(position);
        pressOnly = true;
        // A wet brush heel under the pointer, until a segment is accepted or the button is released.
        float size = inkWidth * 0.65f;
        line.SetPosition(0, origin - Vector2.right * (size * 0.5f));
        line.SetPosition(1, origin + Vector2.right * (size * 0.5f));
        line.widthMultiplier = inkWidth * 1.42f;
        properties.SetVector(Layout, new Vector4(size, size * 0.65f, size * 0.65f, inkWidth));
        line.SetPropertyBlock(properties);
    }

    public void BeginOnSurface(Vector2 start, float width, Renderer surface)
    {
        inkWidth = Mathf.Max(0.001f, width);
        Begin(start);
        line.sortingLayerID = surface.sortingLayerID;
        line.sortingOrder = surface.sortingOrder + 1;
        if (inkMaterial && surface.TryGetComponent(out surfaceStroke))
        {
            surfaceRenderer = surface;
            surfaceProperties ??= new MaterialPropertyBlock();
            surfaceRenderer.sharedMaterial = inkMaterial;
            line.enabled = false;
            UpdateLayout(surfaceStroke.WorldLength);
        }
    }

    private void ApplyVariants()
    {
        int tailIndex = tail < 0 ? (int)(seed % 3u) : tail;
        int bodyIndex = body < 0 ? (int)((seed >> 8) % 6u) : body;
        int bodyStep = body < 0 ? (((seed >> 16) & 1u) == 0 ? 1 : 5) : 0;
        int headIndex = head < 0 ? (int)((seed >> 17) % 3u) : head;
        Vector4 selection = new Vector4(tailIndex, bodyIndex, bodyStep, headIndex);
        properties.SetVector(Variants, selection);
        if (surfaceRenderer)
        {
            surfaceRenderer.GetPropertyBlock(surfaceProperties);
            surfaceProperties.SetVector(Variants, selection);
            surfaceRenderer.SetPropertyBlock(surfaceProperties);
        }
        line.SetPropertyBlock(properties);
    }

    /// <summary>Move the live tip and preserve curves and sharp changes in drag direction.</summary>
    public void Append(Vector2 position)
    {
        if (!drawing) return;
        if (surfaceStroke)
        {
            UpdateLayout(surfaceStroke.WorldLength);
            return;
        }
        Vector2 next = ToLocal(position);
        Vector2 motion = next - cursor;
        if (motion.sqrMagnitude < 0.000001f) return;
        Vector2 pending = cursor - anchor;
        if (pending.sqrMagnitude > sampleSpacing * sampleSpacing * 0.12f &&
            Vector2.Dot(motion.normalized, pending.normalized) < 0.72f)
            Commit(cursor);
        cursor = next;
        float extra = Vector2.Distance(cursor, anchor);
        if (anchorCount == 1 && extra > 0.0001f) firstDirection = (cursor - origin).normalized;
        if (extra >= sampleSpacing)
        {
            Commit(cursor);
            UpdateLayout(anchoredLength);
        }
        else
        {
            line.positionCount = anchorCount + 1;
            line.SetPosition(anchorCount, cursor);
            UpdateLayout(anchoredLength + extra);
        }
    }

    private void Commit(Vector2 point)
    {
        line.positionCount = anchorCount + 1;
        line.SetPosition(anchorCount, point);
        if (anchorCount == 1) firstDirection = (point - origin).normalized;
        anchorCount++;
        anchoredLength += Vector2.Distance(anchor, point);
        anchor = point;
    }

    private void UpdateLayout(float traveled)
    {
        float extension = surfaceStroke ? inkWidth * 0.36f : Mathf.Max(0, inkWidth * 1.15f - traveled);
        // A single click leaves a small stamp; even during this phase the head reaches the pointer.
        if (!surfaceStroke) line.SetPosition(0, origin - firstDirection * extension);
        float length = traveled + extension;
        float tailSpan = inkWidth * 1.10f;
        float headSpan = inkWidth * 1.35f;
        float scale = Mathf.Min(1f, length / (tailSpan + headSpan));
        if (!surfaceStroke) line.widthMultiplier = inkWidth * (96f / 42f) * Mathf.Lerp(0.70f, 1f, scale);
        float headStart = Mathf.Max(tailSpan * scale, length - headSpan * scale);
        properties.SetVector(Layout, new Vector4(length, tailSpan * scale, headStart,
                                                   inkWidth * (256f / 42f)));
        tipLength = length;
        lastMotionAt = (float)(Time.unscaledTimeAsDouble - beganAt);
        settling = true;
        UpdateBleed(lastMotionAt);
    }

    private void LateUpdate()
    {
        if (drawing || settling)
            UpdateBleed((float)(Time.unscaledTimeAsDouble - beganAt));
    }

    private void UpdateBleed(float now)
    {
        float duration = Mathf.Max(0.05f, bleedDuration);
        // Keep one sample before the start of the time window for interpolation.
        int discard = 0;
        while (discard + 1 < tipHistory.Count && tipHistory[discard + 1].x <= now - duration)
            discard++;
        if (discard > 0) tipHistory.RemoveRange(0, discard);

        var sample = new Vector2(now, tipLength);
        int last = tipHistory.Count - 1;
        if (last >= 0 && tipHistory[last].x == now) tipHistory[last] = sample;
        else tipHistory.Add(sample);

        Vector4 recent = Vector4.zero, older = Vector4.zero;
        int right = 0;
        for (int i = 7; i >= 0; i--)
        {
            float time = now - duration * (i / 7f);
            while (right + 1 < tipHistory.Count && tipHistory[right].x < time) right++;
            Vector2 a = tipHistory[Mathf.Max(0, right - 1)], b = tipHistory[right];
            float distance = Mathf.Lerp(a.y, b.y, Mathf.InverseLerp(a.x, b.x, time));
            if (i < 4) recent[i] = distance;
            else older[i - 4] = distance;
        }
        properties.SetVector(RecentTips, recent);
        properties.SetVector(OlderTips, older);
        properties.SetVector(Bleed, new Vector4(bleedSpread, bleedOpacity, Mathf.Clamp01(now / duration), 0));
        if (surfaceRenderer)
        {
            // Rebuild owns the UV scale and direction. Preserve them and only add brush appearance.
            surfaceRenderer.GetPropertyBlock(surfaceProperties);
            surfaceProperties.SetFloat(SurfaceWidth, inkWidth);
            surfaceProperties.SetVector(Variants, properties.GetVector(Variants));
            surfaceProperties.SetVector(Layout, properties.GetVector(Layout));
            surfaceProperties.SetVector(RecentTips, recent);
            surfaceProperties.SetVector(OlderTips, older);
            surfaceProperties.SetVector(Bleed, properties.GetVector(Bleed));
            surfaceRenderer.SetPropertyBlock(surfaceProperties);
        }
        else line.SetPropertyBlock(properties);
        settling = now - lastMotionAt < duration;
    }

    private Vector2 ToLocal(Vector2 world)
    {
        return transform.InverseTransformPoint(new Vector3(world.x, world.y, transform.position.z));
    }

    /// <summary>Leave the stroke and its chosen brush variants in place.</summary>
    public void End() => drawing = false;
}
